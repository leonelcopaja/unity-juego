using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Creates only a note. Never regenerates the building, NavMesh or menu.
public static class ESISNoteBuilder
{
    private const string Folder = "Assets/ESISPickupMaterials";

    [MenuItem("GameObject/ESIS/Nota interactiva", false, 12)]
    private static void CreateNote() { Create(false); }

    [MenuItem("GameObject/ESIS/Documento cifrado B", false, 13)]
    private static void CreateCipher() { Create(true); }

    private static void Create(bool cipher)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Sal de Play antes de crear una nota.");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        GameObject selected = Selection.activeGameObject;
        Vector3 position = SceneView.lastActiveSceneView != null
            ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        if (selected != null && selected.scene.IsValid() && selected.scene.isLoaded)
        {
            scene = selected.scene;
            position = selected.transform.position + Vector3.up * .03f;
            Renderer[] renderers = selected.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                position = new Vector3(bounds.center.x, bounds.max.y + .012f, bounds.center.z);
            }
        }
        if (!scene.IsValid() || !scene.isLoaded) return;
        Material paper = GetMaterial("Nota_Papel", new Color(.84f,.78f,.63f));
        Material ink = GetMaterial("Nota_Tinta", new Color(.23f,.19f,.14f));
        GameObject root = new GameObject(cipher ? "Documento cifrado" : "Nota interactiva");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = position;
        Part(root.transform,"Papel",Vector3.zero,new Vector3(.19f,.003f,.26f),paper);
        Part(root.transform,"Encabezado",new Vector3(-.023f,.002f,.085f),new Vector3(.105f,.001f,.009f),ink);
        for (int i=0; i<7; i++)
        {
            float length = i==6 ? .085f : .145f - (i%3)*.012f;
            Part(root.transform,"Linea "+(i+1),new Vector3(-.075f+length*.5f,.002f,.05f-i*.018f),
                new Vector3(length,.001f,.003f),ink);
        }
        BoxCollider hit = root.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.size = new Vector3(.22f,.065f,.29f);
        ESISPickup pickup = root.AddComponent<ESISPickup>();
        SerializedObject so = new SerializedObject(pickup);
        so.FindProperty("kind").enumValueIndex = (int)ESISPickup.Kind.Note;
        so.FindProperty("itemId").stringValue = "nota_" + System.Guid.NewGuid().ToString("N");
        so.FindProperty("displayName").stringValue = cipher ? "Mensaje cifrado" : "Nota del vigilante";
        so.FindProperty("description").stringValue = "Si encuentras esta nota, no recorras los pasillos sin cuidado.\n\nBusca las llaves antes de entrar a las habitaciones cerradas.";
        so.ApplyModifiedPropertiesWithoutUndo();
        if (cipher) root.AddComponent<ESISCipherNote>();
        Undo.RegisterCreatedObjectUndo(root,"Crear nota ESIS");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Repaint();
    }

    private static Material GetMaterial(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","ESISPickupMaterials");
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.12f);
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    private static void Part(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent,false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.GetComponent<Renderer>().sharedMaterial = material;
    }
}
