using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

// Opt-in review uses the real Update loops. It never runs in a player build.
[InitializeOnLoad]
public static class ESISRuntimeReview
{
    static double start;static int stage;static ESISDoor door;static ESISFixture[] fixtures;
    static FirstPersonMapController player;static readonly HashSet<int> switchedOff=new HashSet<int>();
    static readonly List<string> results=new List<string>();
    static ESISRuntimeReview(){EditorApplication.playModeStateChanged+=Changed;}
    static void Changed(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Review;return;}
        if(state!=PlayModeStateChange.EnteredPlayMode||!File.Exists("Temp/ESISRuntime.request"))return;
        File.Delete("Temp/ESISRuntime.request");start=EditorApplication.timeSinceStartup;stage=0;results.Clear();switchedOff.Clear();
        player=UnityEngine.Object.FindFirstObjectByType<FirstPersonMapController>();player.enabled=false;
        door=UnityEngine.Object.FindObjectsByType<ESISDoor>(FindObjectsSortMode.None).First(d=>d.roomName=="Laboratorio A"&&d.transform.position.y<1);
        fixtures=UnityEngine.Object.FindObjectsByType<ESISFixture>(FindObjectsSortMode.None);
        var cc=player.GetComponent<CharacterController>();cc.enabled=false;player.transform.position=door.transform.TransformPoint(new Vector3(door.width/2,.04f,2));player.transform.rotation=Quaternion.LookRotation(-door.transform.forward);player.GetComponentInChildren<Camera>().transform.localRotation=Quaternion.identity;cc.enabled=true;
        door.SetImmediate(false);EditorApplication.update+=Review;
    }
    static void Review()
    {
        if(!EditorApplication.isPlaying||door==null){EditorApplication.update-=Review;return;}
        double elapsed=EditorApplication.timeSinceStartup-start;
        foreach(var f in fixtures)if(f.flickers&&!f.source.enabled)switchedOff.Add(f.seed);
        if(stage==0&&elapsed>1){door.Toggle(player.transform.position);stage=1;}
        if(stage==1&&elapsed>3){results.Add((door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)>95?"OK ":"ERROR ")+"Apertura animada en Play");door.Toggle(player.transform.position);stage=2;}
        if(stage==2&&elapsed>5){results.Add((!door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)<.5f?"OK ":"ERROR ")+"Cierre animado en Play");stage=3;}
        if(elapsed<24)return;
        results.Add((switchedOff.Count>0?"OK ":"ERROR ")+"Parpadeos reales registrados: "+switchedOff.Count);
        bool synced=fixtures.All(f=>{var block=new MaterialPropertyBlock();f.emitter.GetPropertyBlock(block);return (block.GetColor("_EmissionColor").maxColorComponent>.1f)==f.source.enabled;});
        results.Add((synced?"OK ":"ERROR ")+"Emisión visible sincronizada con la luz");
        File.WriteAllLines("ESIS_prueba_Play.txt",results);player.enabled=true;EditorApplication.update-=Review;Debug.Log("ESIS prueba Play terminada");
    }
}
