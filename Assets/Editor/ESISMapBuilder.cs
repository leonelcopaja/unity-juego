using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ESISMapBuilder
{
    private const string PrefabPath = "Assets/Map/Pabellon/PabellonESIS.prefab";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("ESIS Horror/Abrir mapa explorable")]
    public static void OpenMap()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(ScenePath);
    }

    [MenuItem("ESIS Horror/Construir mapa explorable")]
    public static void BuildMap()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("No se encontró el prefab del pabellón en " + PrefabPath);
            return;
        }

        // Generate a fresh editable scene. The saved game map stays available while editing.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        PrefabUtility.InstantiatePrefab(prefab, scene);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.63f, 0.69f, 0.76f);
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.52f);
        RenderSettings.ambientGroundColor = new Color(0.39f, 0.36f, 0.32f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 62f;
        RenderSettings.fogEndDistance = 150f;
        RenderSettings.fogColor = new Color(0.48f, 0.56f, 0.64f);
        EditorSceneManager.MarkSceneDirty(scene);
    }
}

