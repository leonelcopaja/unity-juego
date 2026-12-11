using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class ESISRuntimeNoteSpawner : MonoBehaviour
{
    private const string RuntimeRootName = "Hojas aleatorias ESIS [runtime]";
    private const string EditorRootName = "Hojas aleatorias ESIS [generadas]";
    private const string RedId = "HojaPistaRed";
    private const string NotesId = "HojaPistas";

    private const float SurfaceLift = .02f;
    private const float EdgeMargin = .035f;
    private const float ObstacleClearance = .04f;
    private const int TargetCount = 5;
    private const int SpotsPerSurface = 4;
    private const int AttemptsPerSurface = 96;
    private const int SearchNodeLimit = 80000;

    private static readonly HashSet<Scene> processedScenes = new HashSet<Scene>();

    public static event Action<ESISWorksheetSession> RunPrepared;

    private Material redMaterial;
    private Material notesMaterial;

    private sealed class SurfaceCandidate
    {
        public Transform furniture;
        public Renderer surfaceRenderer;
        public Renderer[] nearbyRenderers;
        public Transform roomScope;
        public Transform floorScope;
        public int floorNumber;
    }

    private sealed class Placement
    {
        public SurfaceCandidate surface;
        public Vector3 position;
        public Quaternion rotation;
        public Bounds footprint;
        public float width;
        public float height;
    }

    private sealed class PlannedSheet
    {
        public Placement placement;
        public ESISWorldSheetKind kind;
        public int cipherIndex = -1;
    }

    private struct SelectionPolicy
    {
        public int maxPerRoom;
        public int maxPerFloor;
        public bool uniqueFurniture;

        public SelectionPolicy(int maxPerRoom, int maxPerFloor, bool uniqueFurniture)
        {
            this.maxPerRoom = maxPerRoom;
            this.maxPerFloor = maxPerFloor;
            this.uniqueFurniture = uniqueFurniture;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneCallbacks()
    {
        processedScenes.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HandleAlreadyLoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            TrySpawnForScene(SceneManager.GetSceneAt(i));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TrySpawnForScene(scene);
    }

    private static void OnSceneUnloaded(Scene scene)
    {
        processedScenes.Remove(scene);
    }

    private static void TrySpawnForScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || !SceneContainsNoteReader(scene))
            return;
        if (!processedScenes.Add(scene) || SceneHasRuntimeSpawner(scene))
            return;

        var random = new System.Random(unchecked(Environment.TickCount ^ scene.name.GetHashCode()));
        List<SurfaceCandidate> surfaces = FindSurfaceCandidates(scene);

        if (surfaces.Count == 0)
        {
            Debug.LogError("ESIS: no se encontraron mesas de Puesto o tableros de Carpeta para las hojas.");
            return;
        }

        List<ESISPCConsoleEndpoint> consoleTargets = FindConsoleTargetCandidates(surfaces);
        if (consoleTargets.Count < 2)
        {
            Debug.LogError(
                $"ESIS: se encontraron {consoleTargets.Count} puestos de laboratorio válidos; se necesitan al menos dos para vincular las pistas cifradas.");
            return;
        }

        if (!TryBuildLayout(surfaces, random, out List<Placement> placements, out bool usedFallback))
        {
            Debug.LogError("ESIS: no se pudieron encontrar cinco posiciones despejadas en las superficies del mapa. Se conservaron las hojas precolocadas.");
            return;
        }

        Material red = CreateSheetMaterial(
            "Sprites/Hojas/HojaPistaRed_Mundo",
            "Sprites/Hojas/Guía de redes cubierta de sangre",
            new Color(.62f, .18f, .16f));
        Material notes = CreateSheetMaterial(
            "Sprites/Hojas/HojaPistas_Mundo",
            "Sprites/Hojas/Papel envejecido con manchas oscuras",
            new Color(.76f, .68f, .48f));

        if (red == null || notes == null)
        {
            if (red != null) Destroy(red);
            if (notes != null) Destroy(notes);
            Debug.LogError("ESIS: no se pudieron crear los materiales de las hojas. Se conservaron las hojas precolocadas.");
            return;
        }

        int redIndex = random.Next(placements.Count);
        List<PlannedSheet> plannedSheets = PlanSheetKinds(placements, redIndex, random);
        PlannedSheet examSheet = plannedSheets.First(sheet => sheet.kind == ESISWorldSheetKind.Exam);

        var generatedRoot = new GameObject(RuntimeRootName);
        SceneManager.MoveGameObjectToScene(generatedRoot, scene);
        ESISRuntimeNoteSpawner spawner = generatedRoot.AddComponent<ESISRuntimeNoteSpawner>();
        spawner.redMaterial = red;
        spawner.notesMaterial = notes;

        var worksheetSession = generatedRoot.AddComponent<ESISWorksheetSession>();
        if (!worksheetSession.BeginNewRun(
                examSheet.placement.surface.floorNumber, random.Next(), consoleTargets))
        {
            Destroy(generatedRoot);
            return;
        }

        RemovePreviousSheets(scene, generatedRoot);
        foreach (PlannedSheet planned in plannedSheets)
        {
            bool isRed = planned.kind == ESISWorldSheetKind.RedClue;
            CreateSheet(generatedRoot.transform, planned.placement,
                GetHierarchyName(planned),
                isRed ? red : notes,
                planned.kind,
                planned.cipherIndex);
        }

        Physics.SyncTransforms();
        Debug.Log(
            $"ESIS: raíz '{generatedRoot.name}' activa={generatedRoot.activeInHierarchy}, hojas hijas={generatedRoot.transform.childCount}.",
            generatedRoot);
        RunPrepared?.Invoke(worksheetSession);
        if (usedFallback)
            Debug.LogWarning("ESIS: se sortearon las cinco hojas usando el respaldo; se relajó algún tope de distribución o se redujo su tamaño.");
        Debug.Log("ESIS: partida preparada con 1 HojaPistaRed y HojaPistas (IP incompleta), (Examen), (Cifrado 1) y (Cifrado 2).");
    }

    private void OnDestroy()
    {
        if (redMaterial != null) Destroy(redMaterial);
        if (notesMaterial != null) Destroy(notesMaterial);
    }

    private static bool SceneContainsNoteReader(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponentsInChildren<LectorHojas>(true).Length > 0)
                return true;
        return false;
    }

    private static bool SceneHasRuntimeSpawner(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponent<ESISRuntimeNoteSpawner>() != null)
                return true;
        return false;
    }

    private static List<SurfaceCandidate> FindSurfaceCandidates(Scene scene)
    {
        Transform[] transforms = Resources.FindObjectsOfTypeAll<Transform>();
        var furnitureRoots = new List<Transform>();

        foreach (Transform transform in transforms)
        {
            if (transform.gameObject.scene != scene || !transform.gameObject.activeInHierarchy)
                continue;
            if (GetSurfaceName(transform.name) != null)
                furnitureRoots.Add(transform);
        }

        Renderer[] sceneRenderers = FindSceneRenderers(scene);
        var result = new List<SurfaceCandidate>(furnitureRoots.Count);
        foreach (Transform furniture in furnitureRoots)
        {
            string surfaceName = GetSurfaceName(furniture.name);
            Transform surface = furniture.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == surfaceName);
            Renderer surfaceRenderer = surface != null ? surface.GetComponent<Renderer>() : null;
            if (surfaceRenderer == null || !surfaceRenderer.enabled ||
                !surfaceRenderer.gameObject.activeInHierarchy)
                continue;

            Transform room = null;
            Transform floor = null;
            for (Transform ancestor = furniture.parent; ancestor != null; ancestor = ancestor.parent)
            {
                if (room == null && IsRoomName(ancestor.name)) room = ancestor;
                if (floor == null && ancestor.name.StartsWith("Nivel ", StringComparison.Ordinal))
                    floor = ancestor;
            }

            Transform floorScope = floor != null ? floor : furniture.root;
            Transform roomScope = room != null ? room : floorScope;
            result.Add(new SurfaceCandidate
            {
                furniture = furniture,
                surfaceRenderer = surfaceRenderer,
                nearbyRenderers = FindNearbyRenderers(surfaceRenderer, sceneRenderers),
                roomScope = roomScope,
                floorScope = floorScope,
                floorNumber = GetFloorNumber(floor)
            });
        }
        return result;
    }

    private static List<ESISPCConsoleEndpoint> FindConsoleTargetCandidates(
        List<SurfaceCandidate> surfaces)
    {
        var candidates = new List<ESISPCConsoleEndpoint>();
        var labPuestos = surfaces
            .Where(surface =>
                surface.furniture != null &&
                HasNumberedPrefix(surface.furniture.name, "Puesto ") &&
                surface.roomScope != null &&
                surface.floorNumber >= 1 &&
                surface.floorNumber <= 3 &&
                surface.roomScope.name.StartsWith("Laboratorio ", StringComparison.Ordinal))
            .GroupBy(surface => surface.roomScope);

        foreach (var labGroup in labPuestos)
        {
            int labNumber = labGroup.Key.name == "Laboratorio A" ? 1 :
                labGroup.Key.name == "Laboratorio B" ? 2 : 0;
            if (labNumber == 0)
                continue;

            var stations = labGroup.ToArray();
            Vector3[] localPositions = stations
                .Select(surface => labGroup.Key.InverseTransformPoint(surface.furniture.position))
                .ToArray();
            float minX = localPositions.Min(position => position.x);
            float maxX = localPositions.Max(position => position.x);
            float minZ = localPositions.Min(position => position.z);
            float maxZ = localPositions.Max(position => position.z);

            for (int i = 0; i < stations.Length; i++)
            {
                SurfaceCandidate station = stations[i];
                Transform screen = station.furniture.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(transform =>
                        string.Equals(transform.name, "Pantalla", StringComparison.OrdinalIgnoreCase));
                int columnIndex = GetTernaryPositionIndex(localPositions[i].x, minX, maxX);
                int rowIndex = 2 - GetTernaryPositionIndex(localPositions[i].z, minZ, maxZ);
                candidates.Add(new ESISPCConsoleEndpoint(
                    station.furniture,
                    screen,
                    station.floorNumber,
                    labNumber,
                    rowIndex,
                    columnIndex));
            }
        }

        return candidates;
    }

    private static int GetTernaryPositionIndex(float position, float minimum, float maximum)
    {
        float span = maximum - minimum;
        if (span < .001f)
            return 1;
        float normalized = Mathf.Clamp01((position - minimum) / span);
        return Mathf.Clamp(Mathf.FloorToInt(normalized * 3f), 0, 2);
    }

    private static string GetSurfaceName(string furnitureName)
    {
        if (HasNumberedPrefix(furnitureName, "Puesto "))
            return "Mesa";
        if (HasNumberedPrefix(furnitureName, "Carpeta "))
            return "Tablero de madera";
        return null;
    }

    private static bool HasNumberedPrefix(string objectName, string prefix)
    {
        return objectName.StartsWith(prefix, StringComparison.Ordinal) &&
               int.TryParse(objectName.Substring(prefix.Length), out _);
    }

    private static bool IsRoomName(string objectName)
    {
        return objectName.StartsWith("Laboratorio ", StringComparison.Ordinal) ||
               objectName.StartsWith("Aula ", StringComparison.Ordinal);
    }

    private static int GetFloorNumber(Transform floor)
    {
        if (floor == null) return 0;
        string suffix = floor.name.Substring("Nivel ".Length);
        int separator = suffix.IndexOf(' ');
        string number = separator >= 0 ? suffix.Substring(0, separator) : suffix;
        return int.TryParse(number, out int result) ? result : 0;
    }

    private static List<PlannedSheet> PlanSheetKinds(
        List<Placement> placements, int redIndex, System.Random random)
    {
        var result = new List<PlannedSheet>(placements.Count);
        for (int i = 0; i < placements.Count; i++)
        {
            result.Add(new PlannedSheet
            {
                placement = placements[i],
                kind = i == redIndex ? ESISWorldSheetKind.RedClue : ESISWorldSheetKind.IpPair
            });
        }

        int[] noteIndexes = Enumerable.Range(0, placements.Count)
            .Where(index => index != redIndex)
            .ToArray();
        var roles = new List<PlannedSheet>
        {
            new PlannedSheet { kind = ESISWorldSheetKind.IpPair },
            new PlannedSheet { kind = ESISWorldSheetKind.Exam },
            new PlannedSheet { kind = ESISWorldSheetKind.CipherMessage, cipherIndex = 0 },
            new PlannedSheet { kind = ESISWorldSheetKind.CipherMessage, cipherIndex = 1 }
        };
        Shuffle(roles, random);

        for (int i = 0; i < noteIndexes.Length; i++)
        {
            PlannedSheet role = roles[i];
            role.placement = placements[noteIndexes[i]];
            result[noteIndexes[i]] = role;
        }
        return result;
    }

    private static string GetHierarchyName(PlannedSheet sheet)
    {
        switch (sheet.kind)
        {
            case ESISWorldSheetKind.RedClue:
                return RedId;
            case ESISWorldSheetKind.IpPair:
                return NotesId + " (IP incompleta)";
            case ESISWorldSheetKind.Exam:
                return NotesId + " (Examen)";
            case ESISWorldSheetKind.CipherMessage:
                return NotesId + " (Cifrado " + (sheet.cipherIndex + 1) + ")";
            default:
                return NotesId;
        }
    }

    private static Renderer[] FindSceneRenderers(Scene scene)
    {
        return Resources.FindObjectsOfTypeAll<Renderer>()
            .Where(renderer => renderer != null &&
                               renderer.gameObject.scene == scene &&
                               renderer.enabled &&
                               renderer.gameObject.activeInHierarchy &&
                               !IsSheetObjectName(renderer.gameObject.name))
            .ToArray();
    }

    private static Renderer[] FindNearbyRenderers(Renderer surface, Renderer[] renderers)
    {
        Bounds neighborhood = surface.bounds;
        neighborhood.Expand(new Vector3(1.2f, .6f, 1.2f));
        return renderers.Where(renderer =>
        {
            if (renderer == surface) return false;
            Bounds bounds = renderer.bounds;
            if (bounds.size.x > 2f || bounds.size.y > 2f || bounds.size.z > 2f)
                return false;
            return bounds.Intersects(neighborhood);
        }).ToArray();
    }

    private static bool TryBuildLayout(
        List<SurfaceCandidate> surfaces,
        System.Random random,
        out List<Placement> selected,
        out bool usedFallback)
    {
        SelectionPolicy[] policies =
        {
            new SelectionPolicy(2, 2, true),
            new SelectionPolicy(2, int.MaxValue, true),
            new SelectionPolicy(int.MaxValue, 2, true),
            new SelectionPolicy(int.MaxValue, int.MaxValue, true),
            new SelectionPolicy(2, 2, false),
            new SelectionPolicy(2, int.MaxValue, false),
            new SelectionPolicy(int.MaxValue, 2, false),
            new SelectionPolicy(int.MaxValue, int.MaxValue, false)
        };
        Vector2[] sizes =
        {
            new Vector2(.16f, .24f),
            new Vector2(.12f, .18f),
            new Vector2(.09f, .135f),
            new Vector2(.06f, .09f),
            new Vector2(.04f, .06f)
        };

        for (int sizeIndex = 0; sizeIndex < sizes.Length; sizeIndex++)
        {
            List<Placement> candidates = FindPlacements(
                surfaces, sizes[sizeIndex].x, sizes[sizeIndex].y, random);
            for (int policyIndex = 0; policyIndex < policies.Length; policyIndex++)
            {
                Shuffle(candidates, random);
                if (!TrySelect(candidates, policies[policyIndex], out selected))
                    continue;

                usedFallback = sizeIndex > 0 || policyIndex > 0;
                return true;
            }
        }

        selected = null;
        usedFallback = true;
        return false;
    }

    private static List<Placement> FindPlacements(
        List<SurfaceCandidate> surfaces, float width, float height, System.Random random)
    {
        var result = new List<Placement>();
        foreach (SurfaceCandidate surface in surfaces)
        {
            Bounds surfaceBounds = surface.surfaceRenderer.bounds;
            Vector3 axisX = Vector3.ProjectOnPlane(surface.surfaceRenderer.transform.right, Vector3.up).normalized;
            Vector3 axisZ = Vector3.ProjectOnPlane(surface.surfaceRenderer.transform.forward, Vector3.up).normalized;
            if (axisX.sqrMagnitude < .99f || axisZ.sqrMagnitude < .99f)
                continue;

            float rangeX = ExtentAlong(surfaceBounds, axisX) - width * .5f - EdgeMargin;
            float rangeZ = ExtentAlong(surfaceBounds, axisZ) - height * .5f - EdgeMargin;
            if (rangeX <= 0f || rangeZ <= 0f)
                continue;

            Quaternion rotation = Quaternion.LookRotation(Vector3.up, axisZ);
            var spotsOnSurface = new List<Placement>(SpotsPerSurface);
            for (int attempt = 0;
                 attempt < AttemptsPerSurface && spotsOnSurface.Count < SpotsPerSurface;
                 attempt++)
            {
                Vector3 position = surfaceBounds.center +
                                   axisX * RandomRange(random, -rangeX, rangeX) +
                                   axisZ * RandomRange(random, -rangeZ, rangeZ);
                position.y = surfaceBounds.max.y + SurfaceLift;
                Bounds footprint = GetFootprint(position, surfaceBounds.max.y, rotation, width, height);

                if (IsBlocked(footprint, surfaceBounds.max.y, surface.nearbyRenderers) ||
                    spotsOnSurface.Any(spot => spot.footprint.Intersects(footprint)))
                    continue;

                spotsOnSurface.Add(new Placement
                {
                    surface = surface,
                    position = position,
                    rotation = rotation,
                    footprint = footprint,
                    width = width,
                    height = height
                });
            }
            result.AddRange(spotsOnSurface);
        }
        return result;
    }

    private static float ExtentAlong(Bounds bounds, Vector3 axis)
    {
        return Mathf.Abs(axis.x) * bounds.extents.x +
               Mathf.Abs(axis.z) * bounds.extents.z;
    }

    private static Bounds GetFootprint(
        Vector3 position, float surfaceTop, Quaternion rotation, float width, float height)
    {
        Vector3 pageRight = rotation * Vector3.right;
        Vector3 pageUp = rotation * Vector3.up;
        float footprintX = Mathf.Abs(pageRight.x) * width +
                           Mathf.Abs(pageUp.x) * height + 2f * EdgeMargin;
        float footprintZ = Mathf.Abs(pageRight.z) * width +
                           Mathf.Abs(pageUp.z) * height + 2f * EdgeMargin;
        return new Bounds(
            new Vector3(position.x, surfaceTop + (ObstacleClearance - .005f) * .5f, position.z),
            new Vector3(footprintX, ObstacleClearance + .005f, footprintZ));
    }

    private static bool IsBlocked(Bounds footprint, float surfaceTop, Renderer[] blockers)
    {
        foreach (Renderer blocker in blockers)
        {
            Bounds bounds = blocker.bounds;
            if (bounds.max.y < surfaceTop - .005f ||
                bounds.min.y > surfaceTop + ObstacleClearance)
                continue;
            if (bounds.Intersects(footprint))
                return true;
        }
        return false;
    }

    private static bool TrySelect(
        List<Placement> candidates, SelectionPolicy policy, out List<Placement> selected)
    {
        selected = new List<Placement>(TargetCount);
        var usedFurniture = new HashSet<Transform>();
        var roomCounts = new Dictionary<Transform, int>();
        var floorCounts = new Dictionary<Transform, int>();
        int searchedNodes = 0;

        return SelectRecursive(
            candidates, 0, policy, selected, usedFurniture, roomCounts, floorCounts, ref searchedNodes);
    }

    private static bool SelectRecursive(
        List<Placement> candidates,
        int startIndex,
        SelectionPolicy policy,
        List<Placement> selected,
        HashSet<Transform> usedFurniture,
        Dictionary<Transform, int> roomCounts,
        Dictionary<Transform, int> floorCounts,
        ref int searchedNodes)
    {
        if (selected.Count == TargetCount)
            return true;
        if (candidates.Count - startIndex < TargetCount - selected.Count ||
            searchedNodes >= SearchNodeLimit)
            return false;

        for (int i = startIndex; i < candidates.Count; i++)
        {
            if (++searchedNodes > SearchNodeLimit)
                return false;

            Placement candidate = candidates[i];
            Transform furniture = candidate.surface.furniture;
            if (policy.uniqueFurniture && usedFurniture.Contains(furniture))
                continue;
            if (CountFor(roomCounts, candidate.surface.roomScope) >= policy.maxPerRoom ||
                CountFor(floorCounts, candidate.surface.floorScope) >= policy.maxPerFloor)
                continue;
            if (selected.Any(placement => placement.footprint.Intersects(candidate.footprint)))
                continue;

            selected.Add(candidate);
            usedFurniture.Add(furniture);
            Increment(roomCounts, candidate.surface.roomScope);
            Increment(floorCounts, candidate.surface.floorScope);

            if (SelectRecursive(
                    candidates, i + 1, policy, selected, usedFurniture,
                    roomCounts, floorCounts, ref searchedNodes))
                return true;

            selected.RemoveAt(selected.Count - 1);
            if (!selected.Any(placement => placement.surface.furniture == furniture))
                usedFurniture.Remove(furniture);
            Decrement(roomCounts, candidate.surface.roomScope);
            Decrement(floorCounts, candidate.surface.floorScope);
        }
        return false;
    }

    private static int CountFor(Dictionary<Transform, int> counts, Transform key)
    {
        return counts.TryGetValue(key, out int count) ? count : 0;
    }

    private static void Increment(Dictionary<Transform, int> counts, Transform key)
    {
        counts[key] = CountFor(counts, key) + 1;
    }

    private static void Decrement(Dictionary<Transform, int> counts, Transform key)
    {
        int count = CountFor(counts, key) - 1;
        if (count <= 0) counts.Remove(key);
        else counts[key] = count;
    }

    private static void Shuffle<T>(IList<T> items, System.Random random)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static float RandomRange(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private static Material CreateSheetMaterial(
        string sourceMaterialPath, string texturePath, Color fallbackColor)
    {
        Material source = Resources.Load<Material>(sourceMaterialPath);
        Shader shader = source != null ? source.shader : Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("ESIS: no hay un shader disponible para mostrar las hojas.");
            return null;
        }

        var material = source != null ? new Material(source) : new Material(shader);
        Texture2D texture = Resources.Load<Texture2D>(texturePath);
        if (texture == null)
        {
            Sprite sprite = Resources.LoadAll<Sprite>(texturePath).FirstOrDefault();
            if (sprite != null) texture = sprite.texture;
        }

        material.color = texture != null ? Color.white : fallbackColor;
        if (texture != null)
        {
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        }
        else Debug.LogWarning($"ESIS: no se cargó {texturePath}; se usará una hoja de color sólido.");

        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        return material;
    }

    private static void CreateSheet(
        Transform parent,
        Placement placement,
        string name,
        Material material,
        ESISWorldSheetKind kind,
        int cipherIndex)
    {
        GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
        sheet.name = name;
        sheet.transform.SetParent(parent, false);
        sheet.transform.SetPositionAndRotation(placement.position, placement.rotation);
        sheet.transform.localScale = new Vector3(placement.width, placement.height, 1f);

        Collider primitiveCollider = sheet.GetComponent<Collider>();
        if (primitiveCollider != null)
        {
            primitiveCollider.enabled = false;
            Destroy(primitiveCollider);
        }
        BoxCollider sheetCollider = sheet.AddComponent<BoxCollider>();
        sheetCollider.size = new Vector3(1f, 1f, .02f);

        MeshRenderer renderer = sheet.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        sheet.AddComponent<ESISWorldSheet>().Configure(kind, cipherIndex);

        string roomName = placement.surface.roomScope != null
            ? placement.surface.roomScope.name
            : "sala no identificada";
        string position = sheet.transform.position.ToString("F3");
        Debug.Log(
            $"ESIS: hoja '{sheet.name}' | piso {placement.surface.floorNumber} | sala '{roomName}' | posición {position}.",
            sheet);
    }

    private static void RemovePreviousSheets(Scene scene, GameObject rootToKeep)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == rootToKeep || !IsGeneratedRootName(root.name)) continue;
            root.SetActive(false);
            Destroy(root);
        }

        foreach (Transform transform in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (transform.gameObject.scene != scene ||
                IsGeneratedRootName(transform.root.name) ||
                !IsSheetObjectName(transform.name))
                continue;
            transform.gameObject.SetActive(false);
            Destroy(transform.gameObject);
        }
    }

    private static bool IsGeneratedRootName(string name)
    {
        return name == RuntimeRootName || name == EditorRootName;
    }

    private static bool IsSheetObjectName(string name)
    {
        return IsSheetObjectName(name, RedId) || IsSheetObjectName(name, NotesId);
    }

    private static bool IsSheetObjectName(string objectName, string sheetId)
    {
        return objectName == sheetId ||
               objectName == sheetId + "(Clone)" ||
               (objectName.StartsWith(sheetId + " (", StringComparison.Ordinal) &&
                objectName.EndsWith(")", StringComparison.Ordinal));
    }
}
