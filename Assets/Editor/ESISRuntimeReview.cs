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
    static FirstPersonMapController player;static ESISLightSwitch wallSwitch;static bool[] expected;
    static readonly List<string> results=new List<string>();
    static ESISRuntimeReview(){EditorApplication.playModeStateChanged+=Changed;}
    static void Changed(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Review;return;}
        if(state!=PlayModeStateChange.EnteredPlayMode||!File.Exists("Temp/ESISRuntime.request"))return;
        File.Delete("Temp/ESISRuntime.request");start=EditorApplication.timeSinceStartup;stage=0;results.Clear();expected=null;
        player=UnityEngine.Object.FindFirstObjectByType<FirstPersonMapController>();player.enabled=false;
        door=UnityEngine.Object.FindObjectsByType<ESISDoor>(FindObjectsSortMode.None).First(d=>d.roomName=="Laboratorio A"&&d.transform.position.y<1);
        fixtures=UnityEngine.Object.FindObjectsByType<ESISFixture>(FindObjectsSortMode.None);
        PlacePlayer(.55f);
        door.SetImmediate(false);EditorApplication.update+=Review;
    }
    static void PlacePlayer(float side)
    {
        var cc=player.GetComponent<CharacterController>();cc.enabled=false;player.transform.position=door.transform.TransformPoint(new Vector3(door.width/2,.04f,side));player.transform.rotation=Quaternion.LookRotation(side>0?-door.transform.forward:door.transform.forward);player.GetComponentInChildren<Camera>().transform.localRotation=Quaternion.identity;cc.enabled=true;Physics.SyncTransforms();
    }
    static void Check(string name,bool value){results.Add((value?"OK ":"ERROR ")+name);}
    static void Review()
    {
        if(!EditorApplication.isPlaying||door==null){EditorApplication.update-=Review;return;}
        double elapsed=EditorApplication.timeSinceStartup-start;
        if(stage==0&&elapsed>1){Check("Interactuar quieto a 55 cm",player.TryInteract());stage=1;}
        if(stage==1&&elapsed>3){results.Add((door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)>95?"OK ":"ERROR ")+"Apertura animada en Play");door.Toggle(player.transform.position);stage=2;}
        if(stage==2&&elapsed>5){Check("Cierre animado",!door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)<.5f);PlacePlayer(-.55f);Check("Interactuar desde dentro sin correr",player.TryInteract());stage=3;}
        if(stage==3&&elapsed>7){Check("Abrir desde dentro",door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)>95);door.Toggle(player.transform.position);stage=4;}
        if(stage==4&&elapsed>9)
        {
            Check("Cerrar desde dentro",!door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)<.5f);
            wallSwitch=UnityEngine.Object.FindObjectsByType<ESISLightSwitch>(FindObjectsSortMode.None).First(s=>s.circuitName.Contains("Laboratorio A")&&s.transform.position.y<2);
            var cc=player.GetComponent<CharacterController>();cc.enabled=false;player.transform.position=wallSwitch.transform.position+wallSwitch.transform.forward*1.5f-Vector3.up*1.26f;player.transform.rotation=Quaternion.LookRotation(-wallSwitch.transform.forward);player.GetComponentInChildren<Camera>().transform.LookAt(wallSwitch.transform.position);cc.enabled=true;Physics.SyncTransforms();
            Check("Apagar con la interacción del jugador",player.TryInteract()&&!wallSwitch.IsOn);expected=fixtures.Select(f=>f.IsLit).ToArray();stage=5;
        }
        if(elapsed<24)return;
        Check("Las luces conservan su estado sin parpadeos",expected!=null&&fixtures.Select((f,i)=>f.IsLit==expected[i]).All(b=>b));
        Check("Encender con la interacción del jugador",player.TryInteract()&&wallSwitch.IsOn);
        bool synced=fixtures.All(f=>{var block=new MaterialPropertyBlock();f.emitter.GetPropertyBlock(block);return (block.GetColor("_EmissionColor").maxColorComponent>.1f)==f.source.enabled;});
        results.Add((synced?"OK ":"ERROR ")+"Emisión visible sincronizada con la luz");
        File.WriteAllLines("ESIS_prueba_noche_Play.txt",results);PlacePlayer(2f);player.enabled=true;EditorApplication.update-=Review;Debug.Log("ESIS prueba nocturna Play terminada");
    }
}
