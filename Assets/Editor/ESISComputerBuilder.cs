using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ESISComputerBuilder
{
    [MenuItem("GameObject/ESIS/Computadora - Terminal de red",false,41)]
    private static void Terminal() => Add(ESISComputerMinigame.Mode.NetworkTerminal);
    [MenuItem("GameObject/ESIS/Computadora - Examen",false,42)]
    private static void Exam() => Add(ESISComputerMinigame.Mode.Exam);
    private static void Add(ESISComputerMinigame.Mode mode)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject target=Selection.activeGameObject;
        if(target==null || EditorUtility.IsPersistent(target) || !target.scene.IsValid() || !target.scene.isLoaded || target.scene.name!="SampleScene")
        { EditorUtility.DisplayDialog("ESIS","Selecciona un monitor de SampleScene en Hierarchy, fuera de Play.","Aceptar"); return; }
        if(target.GetComponent<ESISComputerMinigame>()!=null || target.GetComponentInParent<ESISComputerMinigame>()!=null || target.GetComponentInChildren<ESISComputerMinigame>()!=null)
        { EditorUtility.DisplayDialog("ESIS","Este equipo o su jerarquía ya contiene una computadora interactiva.","Aceptar"); return; }
        if(target.GetComponentInParent<ESISPickup>()!=null || target.GetComponentInParent<ESISDoor>()!=null || target.GetComponentInParent<ESISLightSwitch>()!=null)
        { EditorUtility.DisplayDialog("ESIS","Selecciona un monitor, no un objeto interactivo existente.","Aceptar"); return; }
        if(target.GetComponentInChildren<Collider>()==null)
        {
            if(target.GetComponent<MeshFilter>()==null)
            { EditorUtility.DisplayDialog("ESIS","Selecciona la pieza visible del monitor (con MeshFilter o Collider).","Aceptar"); return; }
            var hit=Undo.AddComponent<BoxCollider>(target); hit.isTrigger=true;
        }
        var computer=Undo.AddComponent<ESISComputerMinigame>(target);
        Undo.RecordObject(computer,"Configurar computadora ESIS");
        computer.Configure(mode,target.name);
        PrefabUtility.RecordPrefabInstancePropertyModifications(computer);
        EditorUtility.SetDirty(computer); EditorSceneManager.MarkSceneDirty(target.scene);
        Selection.activeGameObject=target;
    }
}
