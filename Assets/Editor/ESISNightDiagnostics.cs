using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using System.IO;
using System.Linq;
[InitializeOnLoad]
public static class ESISNightDiagnostics
{
    static ESISNightDiagnostics(){EditorApplication.delayCall+=Dump;}
    [MenuItem("ESIS Horror/Inspeccionar balcon y luces")]
    static void Dump()
    {
        if(!File.Exists("Temp/ESISInspect.request"))return;File.Delete("Temp/ESISInspect.request");
        var lines=new System.Collections.Generic.List<string>{"Scene="+SceneManager.GetActiveScene().path,"Playing="+EditorApplication.isPlaying};
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name.Contains("balcón")||t.name.Contains("Balcón")))lines.Add(t.name+" LOCAL="+t.localPosition+" WORLD="+t.position+" SCALE="+t.localScale);
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))lines.Add("LIGHT "+l.name+" parent="+l.transform.parent?.name+" type="+l.type+" intensity="+l.intensity+" mode="+l.lightmapBakeType);
        File.WriteAllLines("ESIS_inspeccion_noche.txt",lines);
    }
}
