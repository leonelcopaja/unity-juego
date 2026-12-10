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
        Check("Luces apagadas al iniciar",UnityEngine.Object.FindObjectsByType<ESISFixture>(FindObjectsSortMode.None).All(f=>!f.IsLit&&!f.source.enabled));
        Check("Pasos y efectos cargados",Resources.Load<AudioClip>("ESISAudio/steps_tile")!=null&&Resources.Load<AudioClip>("ESISAudio/door_creak")!=null&&Resources.Load<AudioClip>("ESISAudio/switch_click")!=null);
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
        if(stage==0&&elapsed>1)
        {
            var ambience=UnityEngine.Object.FindFirstObjectByType<ESISGameAtmosphere>();
            Check("Ambiente sonoro activo",ambience!=null&&ambience.GetComponents<AudioSource>().Any(a=>a.clip!=null&&a.isPlaying));
            Check("Enemigos con audio espacial",UnityEngine.Object.FindObjectsByType<PatrullaNavMesh>(FindObjectsSortMode.None).All(e=>e.GetComponents<AudioSource>().Length>=2&&e.GetComponents<AudioSource>().All(a=>a.spatialBlend>.99f)));
            Check("Interactuar quieto a 55 cm",player.TryInteract());
            Check("Puerta reproduce sonido",door.GetComponent<AudioSource>()!=null&&door.GetComponent<AudioSource>().isPlaying);stage=1;
        }
        if(stage==1&&elapsed>3){results.Add((door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)>95?"OK ":"ERROR ")+"Apertura animada en Play");door.Toggle(player.transform.position);stage=2;}
        if(stage==2&&elapsed>5){Check("Cierre animado",!door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)<.5f);PlacePlayer(-.55f);Check("Interactuar desde dentro sin correr",player.TryInteract());stage=3;}
        if(stage==3&&elapsed>7){Check("Abrir desde dentro",door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)>95);door.Toggle(player.transform.position);stage=4;}
        if(stage==4&&elapsed>9)
        {
            Check("Cerrar desde dentro",!door.IsOpen&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)<.5f);
            wallSwitch=UnityEngine.Object.FindObjectsByType<ESISLightSwitch>(FindObjectsSortMode.None).First(s=>s.circuitName.Contains("Laboratorio A")&&s.transform.position.y<2);
            var cc=player.GetComponent<CharacterController>();cc.enabled=false;player.transform.position=wallSwitch.transform.position+wallSwitch.transform.forward*1.5f-Vector3.up*1.26f;player.transform.rotation=Quaternion.LookRotation(-wallSwitch.transform.forward);player.GetComponentInChildren<Camera>().transform.LookAt(wallSwitch.transform.position);cc.enabled=true;Physics.SyncTransforms();
            cc.enabled=false;player.transform.position=wallSwitch.transform.position+wallSwitch.transform.forward*2.5f-Vector3.up*1.26f;cc.enabled=true;Physics.SyncTransforms();Check("Clic fuera de 2 m no activa",!player.TryClickSwitch()&&!wallSwitch.IsOn);
            cc.enabled=false;player.transform.position=wallSwitch.transform.position-wallSwitch.transform.forward*1.5f-Vector3.up*1.26f;player.GetComponentInChildren<Camera>().transform.LookAt(wallSwitch.transform.position);cc.enabled=true;Physics.SyncTransforms();Check("Pared bloquea el interruptor",!player.TryClickSwitch()&&!wallSwitch.IsOn);
            cc.enabled=false;player.transform.position=wallSwitch.transform.position+wallSwitch.transform.forward*1.5f-Vector3.up*1.26f;cc.enabled=true;Physics.SyncTransforms();
            player.GetComponentInChildren<Camera>().transform.LookAt(wallSwitch.transform.position);Physics.SyncTransforms();
            var camera=player.GetComponentInChildren<Camera>();
            Physics.Raycast(camera.transform.position,camera.transform.forward,out var switchHit,3.25f);
            results.Add("DIAGNÓSTICO interruptor: "+(switchHit.collider!=null?switchHit.collider.name:"sin impacto")+" a "+switchHit.distance.ToString("F2")+" m; posición "+camera.transform.position+"; objetivo "+wallSwitch.transform.position);
            var hitSwitch=switchHit.collider!=null?switchHit.collider.GetComponentInParent<ESISLightSwitch>():null;
            results.Add("DIAGNÓSTICO mismo interruptor: "+(hitSwitch==wallSwitch)+"; encendido antes: "+wallSwitch.IsOn);
            bool clicked=player.TryClickSwitch();results.Add("DIAGNÓSTICO clic: "+clicked+"; encendido después: "+wallSwitch.IsOn);
            Check("Encender con clic simulado del jugador",clicked&&wallSwitch.IsOn);expected=fixtures.Select(f=>f.IsLit).ToArray();stage=5;
            Check("Interruptor reproduce sonido espacial",wallSwitch.GetComponent<AudioSource>()!=null&&wallSwitch.GetComponent<AudioSource>().spatialBlend>.99f&&wallSwitch.GetComponent<AudioSource>().isPlaying);
        }
        if(elapsed<15)return;
        Check("Las luces conservan su estado sin parpadeos",expected!=null&&fixtures.Select((f,i)=>f.IsLit==expected[i]).All(b=>b));
        Check("Apagar con clic simulado del jugador",player.TryClickSwitch()&&!wallSwitch.IsOn);
        bool synced=fixtures.All(f=>{var block=new MaterialPropertyBlock();f.emitter.GetPropertyBlock(block);return (block.GetColor("_EmissionColor").maxColorComponent>.1f)==f.source.enabled;});
        results.Add((synced?"OK ":"ERROR ")+"Emisión visible sincronizada con la luz");
        File.WriteAllLines("ESIS_prueba_noche_Play.txt",results);PlacePlayer(2f);player.enabled=true;EditorApplication.update-=Review;Debug.Log("ESIS prueba nocturna Play terminada");
    }
}
