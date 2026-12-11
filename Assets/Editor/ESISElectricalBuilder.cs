using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ESISElectricalBuilder
{
    const string Folder = "Assets/ESISElectricalMaterials";
    static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetActiveScene().isLoaded;
    static Material Mat(string name, Color color, float metal)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "ESISElectricalMaterials");
        string path = Folder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        mat = new Material(shader) { color = color };
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",metal);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.30f);
        AssetDatabase.CreateAsset(mat,path); return mat;
    }
    static void Part(Transform root, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Quaternion rot)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name; part.transform.SetParent(root,false);
        part.transform.localPosition = pos; part.transform.localRotation = rot; part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.GetComponent<Renderer>().sharedMaterial = mat;
    }
    static GameObject Root(string name)
    {
        var root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root,SceneManager.GetActiveScene());
        return root;
    }
    static Vector3 Pivot() => SceneView.lastActiveSceneView == null ? Vector3.zero : SceneView.lastActiveSceneView.pivot;
    static void Finish(GameObject root,string undo)
    {
        Undo.RegisterCreatedObjectUndo(root,undo);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        SceneView.RepaintAll();
    }
    [MenuItem("GameObject/ESIS/Tablero electrico V12",false,16)]
    static void CreatePanel()
    {
        if (!Ready()) return;
        var selected = Selection.activeGameObject;
        var sw = selected != null && selected.scene == SceneManager.GetActiveScene() ? selected.GetComponentInParent<ESISLightSwitch>() : null;
        var root = Root("Tablero eléctrico");
        root.transform.position = sw != null ? sw.transform.position + sw.transform.right*.50f + sw.transform.forward*.09f : Pivot();
        if (sw != null) root.transform.rotation = sw.transform.rotation;
        var shell = Mat("Tablero_Gabinete",new Color(.24f,.27f,.27f),.55f);
        var face = Mat("Tablero_Puerta",new Color(.34f,.37f,.36f),.45f);
        var dark = Mat("Tablero_Negro",new Color(.055f,.065f,.065f),.2f);
        var yellow = Mat("Tablero_Advertencia",new Color(.77f,.59f,.15f),.1f);
        Part(root.transform,"Gabinete",PrimitiveType.Cube,Vector3.zero,new Vector3(.42f,.54f,.14f),shell,Quaternion.identity);
        Part(root.transform,"Puerta",PrimitiveType.Cube,new Vector3(0,0,.076f),new Vector3(.39f,.51f,.025f),face,Quaternion.identity);
        Part(root.transform,"Ventana oscura",PrimitiveType.Cube,new Vector3(0,.075f,.093f),new Vector3(.26f,.15f,.014f),dark,Quaternion.identity);
        Part(root.transform,"Manija",PrimitiveType.Cube,new Vector3(.145f,-.06f,.10f),new Vector3(.025f,.12f,.04f),dark,Quaternion.identity);
        Part(root.transform,"Franja de advertencia",PrimitiveType.Cube,new Vector3(0,-.17f,.093f),new Vector3(.20f,.034f,.012f),yellow,Quaternion.identity);
        var hit = root.AddComponent<BoxCollider>(); hit.isTrigger = true; hit.center = new Vector3(0,0,.015f); hit.size = new Vector3(.46f,.58f,.20f);
        var panel = root.AddComponent<ESISElectricalPanel>();
        if (sw != null)
        {
            panel.circuits[0].switches = new[] {sw};
            panel.circuits[0].circuitName = sw.gameObject.name;
        }
        Finish(root,"Crear tablero ESIS");
    }
    [MenuItem("GameObject/ESIS/Fusible recogible V12",false,17)]
    static void CreateFuse()
    {
        if (!Ready()) return;
        var selected = Selection.activeGameObject;
        Vector3 pos = Pivot();
        if (selected != null && selected.scene == SceneManager.GetActiveScene())
        {
            pos = selected.transform.position + Vector3.up*.06f;
            var rs = selected.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                pos = new Vector3(b.center.x,b.max.y+.045f,b.center.z);
            }
        }
        var root = Root("Fusible recogible"); root.transform.position = pos;
        var ceramic = Mat("Fusible_Ceramica",new Color(.78f,.74f,.57f),.05f);
        var metal = Mat("Fusible_Metal",new Color(.66f,.68f,.69f),.75f);
        var ring = Mat("Fusible_Anillo",new Color(.65f,.24f,.17f),.15f);
        var horizontal = Quaternion.Euler(0,0,90);
        Part(root.transform,"Cuerpo cerámico",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.055f,.07f,.055f),ceramic,horizontal);
        Part(root.transform,"Terminal A",PrimitiveType.Cylinder,new Vector3(.078f,0,0),new Vector3(.060f,.016f,.060f),metal,horizontal);
        Part(root.transform,"Terminal B",PrimitiveType.Cylinder,new Vector3(-.078f,0,0),new Vector3(.060f,.016f,.060f),metal,horizontal);
        Part(root.transform,"Anillo",PrimitiveType.Cylinder,new Vector3(.025f,0,0),new Vector3(.058f,.006f,.058f),ring,horizontal);
        var hit = root.AddComponent<BoxCollider>(); hit.isTrigger = true; hit.size = new Vector3(.23f,.12f,.12f);
        var pickup = root.AddComponent<ESISPickup>();
        var so = new SerializedObject(pickup);
        so.FindProperty("kind").enumValueIndex = (int)ESISPickup.Kind.Fuse;
        so.FindProperty("itemId").stringValue = "fuse";
        so.FindProperty("displayName").stringValue = "Fusible";
        so.FindProperty("description").stringValue = "Repara un circuito en un tablero eléctrico.";
        so.ApplyModifiedPropertiesWithoutUndo();
        Finish(root,"Crear fusible ESIS");
    }
}
