using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Creates a mission and a locator only. Never rebuilds the scene.
public sealed class ESISMissionBuilder : EditorWindow
{
    private ESISPickup note, key;
    private ESISDoor door;
    private Transform destination;
    private FirstPersonMapController player;
    private string missionTitle = "El encierro";
    private string destinationName = "Entra al laboratorio";

    [MenuItem("GameObject/ESIS/Mision de prueba V10", false, 14)]
    private static void ShowWizard()
    {
        var window = GetWindow<ESISMissionBuilder>("Misión ESIS");
        window.minSize = new Vector2(360, 350);
        window.Show();
    }

    [MenuItem("GameObject/ESIS/Punto de objetivo V10", false, 15)]
    private static void CreatePoint()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        var marker = new GameObject("Punto objetivo - destino");
        SceneManager.MoveGameObjectToScene(marker, scene);
        // The marker has no collider or renderer. Position it manually at floor level.
        if (Selection.activeGameObject != null && Selection.activeGameObject.scene == scene)
            marker.transform.position = Selection.activeGameObject.transform.position;
        else if (SceneView.lastActiveSceneView != null)
            marker.transform.position = SceneView.lastActiveSceneView.pivot;
        Undo.RegisterCreatedObjectUndo(marker, "Crear punto de objetivo");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = marker;
    }

    private static T FindSingle<T>(Scene scene) where T : Component
    {
        T result = null;
        if (!scene.IsValid() || !scene.isLoaded) return null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (T component in root.GetComponentsInChildren<T>(true))
            {
                if (result != null) return null;
                result = component;
            }
        return result;
    }

    private static bool InScene(Component component, Scene scene) => component != null && component.gameObject.scene == scene;

    private string Validate(Scene scene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Sal del modo Play.";
        if (!scene.IsValid() || !scene.isLoaded) return "Abre SampleScene.";
        if (!InScene(player, scene)) return "Asigna el jugador de esta escena.";
        if (!InScene(note, scene) || note.ItemKind != ESISPickup.Kind.Note || string.IsNullOrWhiteSpace(note.ItemId))
            return "Asigna una nota con Kind = Note e Item Id válido.";
        if (!InScene(key, scene) || key.ItemKind != ESISPickup.Kind.Key || string.IsNullOrWhiteSpace(key.ItemId))
            return "Asigna una llave con Kind = Key e Item Id válido.";
        if (!note.Available || !key.Available) return "La nota y la llave deben estar activas.";
        if (!InScene(door, scene) || !door.IsLocked) return "Asigna una puerta de la escena con Starts Locked activado.";
        if (door.RequiredKeyId != key.ItemId) return "Required Key Id de la puerta no coincide con Item Id de la llave.";
        if (!InScene(destination, scene)) return "Asigna un punto de destino de la escena.";
        if (destination == player.transform || destination.IsChildOf(player.transform)) return "El destino no debe moverse con el jugador.";
        if (string.IsNullOrWhiteSpace(missionTitle) || string.IsNullOrWhiteSpace(destinationName)) return "Completa los textos.";
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<ESISMissionSystem>(true) != null)
                return "Ya existe un sistema de objetivos. Edítalo en Hierarchy o elimínalo antes de crear otro.";
            foreach (ESISPickup item in root.GetComponentsInChildren<ESISPickup>(true))
            {
                if (item != note && item.ItemKind == ESISPickup.Kind.Note && item.ItemId == note.ItemId)
                    return "Hay otra nota con el mismo Item Id. Usa un ID único.";
            }
        }
        return null;
    }

    private void OnGUI()
    {
        Scene scene = SceneManager.GetActiveScene();
        EditorGUILayout.LabelField("Crear misión de prueba", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Usa una nota y una llave existentes. La nota debe ser accesible antes de abrir la puerta. Sitúa el destino dentro de la habitación, a nivel del suelo.", MessageType.Info);
        missionTitle = EditorGUILayout.TextField("Nombre de misión", missionTitle);
        if (player == null) player = FindSingle<FirstPersonMapController>(scene);
        player = (FirstPersonMapController)EditorGUILayout.ObjectField("Jugador", player, typeof(FirstPersonMapController), true);
        note = (ESISPickup)EditorGUILayout.ObjectField("1. Nota", note, typeof(ESISPickup), true);
        key = (ESISPickup)EditorGUILayout.ObjectField("2. Llave", key, typeof(ESISPickup), true);
        door = (ESISDoor)EditorGUILayout.ObjectField("3. Puerta bloqueada", door, typeof(ESISDoor), true);
        destination = (Transform)EditorGUILayout.ObjectField("4. Punto de destino", destination, typeof(Transform), true);
        destinationName = EditorGUILayout.TextField("Texto del destino", destinationName);
        string error = Validate(scene);
        if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
        else EditorGUILayout.HelpBox("Todo asignado. Se crearán cuatro objetivos consecutivos.", MessageType.Info);
        using (new EditorGUI.DisabledScope(error != null))
        {
            if (GUILayout.Button("Crear misión", GUILayout.Height(30)))
            {
                var go = new GameObject("ESIS - Sistema de objetivos");
                SceneManager.MoveGameObjectToScene(go, scene);
                Undo.RegisterCreatedObjectUndo(go, "Crear misión ESIS");
                var system = Undo.AddComponent<ESISMissionSystem>(go);
                system.Configure(missionTitle, player, new[] {
                    new ESISMissionSystem.Objective { kind = ESISMissionSystem.ObjectiveKind.ReadNote, description = "Lee: " + note.DisplayName, pickup = note },
                    new ESISMissionSystem.Objective { kind = ESISMissionSystem.ObjectiveKind.CollectKey, description = "Encuentra: " + key.DisplayName, pickup = key },
                    new ESISMissionSystem.Objective { kind = ESISMissionSystem.ObjectiveKind.UnlockDoor, description = "Desbloquea: " + (string.IsNullOrWhiteSpace(door.roomName) ? door.name : door.roomName), door = door },
                    new ESISMissionSystem.Objective { kind = ESISMissionSystem.ObjectiveKind.ReachPoint, description = destinationName, point = destination, radius = 1.5f }
                });
                EditorUtility.SetDirty(system);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = go;
                Close();
            }
        }
    }
}
