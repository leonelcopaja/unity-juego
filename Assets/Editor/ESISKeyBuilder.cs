using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Independent editor utility; does not regenerate the map or change doors.
public static class ESISKeyBuilder
{
    private const string Folder = "Assets/ESISPickupMaterials";

    [MenuItem("GameObject/ESIS/Llave recogible", false, 11)]
    private static void CreateKey()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Sal de Play antes de crear una llave."); return; }
        Vector3 position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        GameObject selected = Selection.activeGameObject;
        if (selected != null && selected.scene.IsValid())
        {
            position = selected.transform.position + Vector3.up * .06f;
            Renderer[] renderers = selected.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                position = new Vector3(bounds.center.x, bounds.max.y + .025f, bounds.center.z);
            }
        }
        Material gold = GetMaterial();
        GameObject root = new GameObject("Llave recogible · Laboratorio A");
        root.transform.position = position;
        // Open octagonal bow, shaft and teeth. The key lies flat on a desk.
        Vector3 bow = new Vector3(-.055f,0,0);
        const float radius = .034f;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f, b = (i+1) * Mathf.PI / 4f;
            Vector3 p = bow + new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)) * radius;
            Vector3 q = bow + new Vector3(Mathf.Cos(b),0,Mathf.Sin(b)) * radius;
            Vector3 d = q-p;
            float yaw = -Mathf.Atan2(d.z,d.x)*Mathf.Rad2Deg;
            Part(root.transform,"Aro " + i,(p+q)*.5f,new Vector3(d.magnitude+.007f,.010f,.013f),Quaternion.Euler(0,yaw,0),gold);
        }
        Part(root.transform,"Vástago",new Vector3(.035f,0,0),new Vector3(.117f,.012f,.021f),Quaternion.identity,gold);
        Part(root.transform,"Diente 1",new Vector3(.065f,0,.018f),new Vector3(.018f,.012f,.028f),Quaternion.identity,gold);
        Part(root.transform,"Diente 2",new Vector3(.087f,0,.012f),new Vector3(.014f,.012f,.023f),Quaternion.identity,gold);
        BoxCollider hit = root.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.size = new Vector3(.23f,.075f,.115f);
        ESISPickup pickup = root.AddComponent<ESISPickup>();
        SerializedObject so = new SerializedObject(pickup);
        so.FindProperty("kind").enumValueIndex = (int)ESISPickup.Kind.Key;
        so.FindProperty("itemId").stringValue = "laboratorio_a";
        so.FindProperty("displayName").stringValue = "Llave del Laboratorio A";
        so.FindProperty("description").stringValue = "Abre las puertas asignadas a esta llave. Se conserva después de usarla.";
        so.ApplyModifiedPropertiesWithoutUndo();
        Undo.RegisterCreatedObjectUndo(root,"Crear llave ESIS");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Repaint();
    }

    private static Material GetMaterial()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","ESISPickupMaterials");
        string path = Folder + "/Llave_Laton.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        mat = new Material(shader);
        mat.color = new Color(.76f,.56f,.25f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",.45f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.45f);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    private static void Part(Transform parent,string name,Vector3 position,Vector3 scale,Quaternion rotation,Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent,false);
        part.transform.localPosition = position;
        part.transform.localRotation = rotation;
        part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.GetComponent<Renderer>().sharedMaterial = material;
    }
}
