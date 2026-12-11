using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Opt-in only. Moves the existing pickup, never clones or changes its ID.
[DisallowMultipleComponent, RequireComponent(typeof(ESISPickup))]
public sealed class ESISRandomPlacement : MonoBehaviour
{
    [Serializable]
    public sealed class Spot
    {
        public Transform anchor;
        public Vector3 localSurfacePoint;
        public Vector3 WorldPoint => anchor.TransformPoint(localSurfacePoint);
    }
    [Tooltip("Only approved points. LocalSurfacePoint is on the top of the support, not the pickup pivot.")]
    public List<Spot> allowedSpots = new List<Spot>();
    [Min(0f)] public float surfaceGap = 0.025f;
    [Min(0f)] public float clearance = 0.015f;
    private static readonly HashSet<Scene> processed = new HashSet<Scene>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        processed.Clear();
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        SceneManager.sceneUnloaded -= OnUnloaded;
        SceneManager.sceneUnloaded += OnUnloaded;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AlreadyLoaded()
    {
        for (int i=0;i<SceneManager.sceneCount;i++) Shuffle(SceneManager.GetSceneAt(i));
    }
    private static void OnLoaded(Scene scene, LoadSceneMode mode) { Shuffle(scene); }
    private static void OnUnloaded(Scene scene) { processed.Remove(scene); }

    // AABB of visible model; fallback to collider for custom pickups.
    public static bool TryBounds(ESISPickup item, out Bounds bounds)
    {
        bounds = default;
        bool found=false;
        foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!found) { bounds=r.bounds; found=true; } else bounds.Encapsulate(r.bounds);
        }
        if (!found) foreach (Collider c in item.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled) continue;
            if (!found) { bounds=c.bounds; found=true; } else bounds.Encapsulate(c.bounds);
        }
        return found && bounds.size.sqrMagnitude > 0.000001f;
    }

    public static Bounds CandidateBounds(Bounds model, Vector3 surface, float gap)
    {
        return new Bounds(new Vector3(surface.x, surface.y + gap + model.extents.y, surface.z), model.size);
    }

    public static bool ClearOfGeometry(Bounds candidate, ESISPickup item, float clearance)
    {
        // Do not include the support in the bottom padding; check walls and objects above it.
        Vector3 half = candidate.extents + new Vector3(clearance, 0f, clearance);
        half.y = Mathf.Max(half.y, .002f);
        foreach (Collider c in Physics.OverlapBox(candidate.center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c == null || c.transform.IsChildOf(item.transform)) continue;
            return false;
        }
        return true;
    }

    private static bool HasSupport(Vector3 point, Bounds model, ESISPickup item)
    {
        // Recheck after scene changes; also reject manual points floating in the air.
        foreach(float sx in new[]{-1f,1f}) foreach(float sz in new[]{-1f,1f})
        {
            Vector3 origin=point+new Vector3(sx*model.extents.x,.08f,sz*model.extents.z);
            if(!Physics.Raycast(origin,Vector3.down,out RaycastHit hit,.13f,~0,QueryTriggerInteraction.Ignore)) return false;
            if(hit.collider.transform.IsChildOf(item.transform) || hit.collider.GetComponentInParent<ESISPickup>()!=null || Mathf.Abs(hit.point.y-point.y)>.035f || Vector3.Dot(hit.normal,Vector3.up)<.85f) return false;
        }
        return true;
    }

    private sealed class Reserved
    {
        public ESISPickup item;
        public Bounds bounds;
    }
    private static void Shuffle(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || !processed.Add(scene)) return;
        var pickups = new List<ESISPickup>();
        var randomizers = new List<ESISRandomPlacement>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            pickups.AddRange(root.GetComponentsInChildren<ESISPickup>());
            randomizers.AddRange(root.GetComponentsInChildren<ESISRandomPlacement>());
        }
        if (randomizers.Count == 0) return;
        Physics.SyncTransforms();
        var reserved = new List<Reserved>();
        // Keep original locations reserved so a failed placement can safely stay put.
        foreach (ESISPickup p in pickups)
            if (p.Available && TryBounds(p,out Bounds b)) reserved.Add(new Reserved { item=p, bounds=b });
        var rng = new System.Random(Guid.NewGuid().GetHashCode());
        Mix(randomizers,rng);
        int moved=0, fallback=0;
        foreach (ESISRandomPlacement randomizer in randomizers)
        {
            if (!randomizer.isActiveAndEnabled) continue;
            ESISPickup item=randomizer.GetComponent<ESISPickup>();
            if (item==null || !item.Available) continue;
            if (!TryBounds(item,out Bounds original) || randomizer.allowedSpots==null)
            { fallback++; continue; }
            var spots=new List<Spot>(randomizer.allowedSpots);
            Mix(spots,rng);
            bool placed=false;
            foreach (Spot spot in spots)
            {
                if (spot==null || spot.anchor==null || !spot.anchor.gameObject.activeInHierarchy || spot.anchor.gameObject.scene!=scene || spot.anchor.IsChildOf(item.transform)) continue;
                // Anchors must not be on other pickups that may move later.
                if (spot.anchor.GetComponentInParent<ESISPickup>()!=null) continue;
                Vector3 point=spot.WorldPoint;
                Bounds candidate=CandidateBounds(original,point,randomizer.surfaceGap);
                Bounds expanded=candidate; expanded.Expand(randomizer.clearance*2f);
                bool occupied=false;
                foreach (Reserved r in reserved)
                    if (r.item!=item && r.bounds.Intersects(expanded)) { occupied=true; break; }
                if (occupied || !HasSupport(point,original,item) || !ClearOfGeometry(candidate,item,randomizer.clearance)) continue;
                // Translate only: retain rotation, scale, parent and serialised references.
                item.transform.position += candidate.center-original.center;
                reserved.Add(new Reserved { item=item, bounds=candidate });
                Physics.SyncTransforms();
                placed=true; moved++; break;
            }
            if (!placed)
            {
                fallback++;
                Debug.LogWarning("ESIS C: sin punto libre autorizado para "+item.name+"; conserva su ubicación original.",item);
            }
        }
        Debug.Log("ESIS C: objetos colocados="+moved+", conservados por respaldo="+fallback+".");
    }
    private static void Mix<T>(List<T> list,System.Random rng)
    {
        for(int i=list.Count-1;i>0;i--) { int j=rng.Next(i+1); T temp=list[i]; list[i]=list[j]; list[j]=temp; }
    }
    private void OnDrawGizmosSelected()
    {
        if (allowedSpots==null) return;
        Gizmos.color=new Color(.35f,.9f,.65f,.9f);
        foreach (Spot spot in allowedSpots)
            if (spot!=null && spot.anchor!=null) Gizmos.DrawWireSphere(spot.WorldPoint+Vector3.up*.04f,.065f);
    }
}
