using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool. Creates one collectible without rebuilding the map.
public static class ESISPickupBuilder
{
    private const string MaterialsFolder = "Assets/ESISPickupMaterials";

    [MenuItem("GameObject/ESIS/Pila recogible", false, 10)]
    private static void CreateBattery()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Sal de Play antes de crear una pila."); return; }
        GameObject selected = Selection.activeGameObject;
        Vector3 position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        if (selected != null && selected.scene.IsValid())
        {
            position = selected.transform.position + Vector3.up * .06f;
            Renderer[] renderers = selected.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                position = new Vector3(bounds.center.x, bounds.max.y + .05f, bounds.center.z);
            }
        }
        Material body = GetMaterial("Pila_Cuerpo", new Color(.22f,.23f,.23f), .60f);
        Material band = GetMaterial("Pila_Banda", new Color(.76f,.50f,.13f), .50f);
        Material metal = GetMaterial("Pila_Metal", new Color(.64f,.65f,.65f), .80f);
        GameObject root = new GameObject("Pila recogible");
        root.transform.position = position;
        Cylinder(root.transform, "Cuerpo", Vector3.zero, new Vector3(.072f,.085f,.072f), body);
        Cylinder(root.transform, "Banda", new Vector3(.055f,0,0), new Vector3(.074f,.028f,.074f), band);
        Cylinder(root.transform, "Polo positivo", new Vector3(.091f,0,0), new Vector3(.035f,.010f,.035f), metal);
        Cylinder(root.transform, "Base", new Vector3(-.085f,0,0), new Vector3(.071f,.004f,.071f), metal);
        BoxCollider hit = root.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.size = new Vector3(.23f,.11f,.12f);
        root.AddComponent<ESISPickup>();
        Undo.RegisterCreatedObjectUndo(root, "Crear pila ESIS");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Repaint();
    }

    private static Material GetMaterial(string name, Color color, float metallic)
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder("Assets", "ESISPickupMaterials");
        string path = MaterialsFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .40f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .40f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
    private static void Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(0,0,90);
        part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.GetComponent<Renderer>().sharedMaterial = material;
    }
}
