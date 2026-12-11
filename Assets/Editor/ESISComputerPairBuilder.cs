using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ESISComputerPairBuilder
{
    [MenuItem("GameObject/ESIS/Vincular examen y receptor (2 PC)", false, 43)]
    private static void Pair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ESIS", "Sal de Play antes de configurar las terminales.", "Aceptar");
            return;
        }
        var selected = Selection.gameObjects;
        if (selected.Length != 2)
        {
            EditorUtility.DisplayDialog("ESIS", "Selecciona exactamente las dos computadoras en Hierarchy con Ctrl.", "Aceptar");
            return;
        }
        var pcs = selected.Select(go => go.GetComponent<ESISComputerMinigame>()).ToArray();
        if (pcs.Any(pc => pc == null || EditorUtility.IsPersistent(pc) || !pc.gameObject.scene.IsValid() || !pc.gameObject.scene.isLoaded) || pcs[0] == pcs[1] || pcs[0].gameObject.scene != pcs[1].gameObject.scene)
        {
            EditorUtility.DisplayDialog("ESIS", "Selecciona los dos objetos que tienen ESIS Computer Minigame en la misma escena.", "Aceptar");
            return;
        }
        Array.Sort(pcs, (a,b) => string.CompareOrdinal(a.gameObject.name,b.gameObject.name));
        if (pcs[0].gameObject.name == pcs[1].gameObject.name)
        {
            EditorUtility.DisplayDialog("ESIS", "Usa nombres diferentes para identificar el orden de las terminales.", "Aceptar");
            return;
        }
        for (int i=0; i<2; i++)
        {
            var so = new SerializedObject(pcs[i]);
            var remote = so.FindProperty("remoteComputer").objectReferenceValue;
            if (remote != null && remote != pcs[1-i])
            {
                EditorUtility.DisplayDialog("ESIS", "Una terminal ya está vinculada a otro equipo. Desvincúlala en Inspector si quieres cambiar la pareja.", "Aceptar");
                return;
            }
        }
        if (!EditorUtility.DisplayDialog("Vincular terminales", pcs[0].gameObject.name + " = PC 01 receptora (192.168.0.10)\n" + pcs[1].gameObject.name + " = PC 02 examen y envío (192.168.0.20)\n\nSe vincularán entre sí. No se moverán ni renombrarán los objetos.", "Vincular", "Cancelar")) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Vincular dos terminales ESIS");
        for (int i=0; i<2; i++)
        {
            var pc = pcs[i];
            var so = new SerializedObject(pc);
            so.FindProperty("mode").enumValueIndex = i == 0 ? (int)ESISComputerMinigame.Mode.Receiver : (int)ESISComputerMinigame.Mode.ExamAndNetwork;
            so.FindProperty("computerName").stringValue = i == 0 ? "PC 01 · Receptora" : "PC 02 · Examen y envío";
            so.FindProperty("lastOctet").intValue = i == 0 ? 10 : 20;
            if (i == 1) so.FindProperty("passingScore").intValue = 6;
            so.FindProperty("remoteComputer").objectReferenceValue = pcs[1-i];
            so.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(pc);
            EditorUtility.SetDirty(pc);
            EditorSceneManager.MarkSceneDirty(pc.gameObject.scene);
        }
        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("ESIS", "PC 01 receptora y PC 02 con examen y envío vinculadas. Guarda la escena con Ctrl+S y prueba en Play.", "Aceptar");
    }
}
