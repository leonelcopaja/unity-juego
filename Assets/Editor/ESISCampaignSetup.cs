using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Assisted setup: all physical positions are supplied/checked in the real scene first.
public static class ESISCampaignSetup
{
    static Scene scene;
    static readonly List<string> errors = new List<string>();
    static readonly string[] Panels={"P01_Tablero_UPS","P02_Tablero_Lectura","P03_Tablero_Evaluacion"};
    static readonly string[] Computers={"PASS_PR_A","PASS_PR_B","PASS_PC01","PASS_PC02"};
    static readonly string[] Pickups={"P01_Llave_Mantenimiento","P02_Llave_Evaluacion","P01_Pila_01","P01_Pila_02","P02_Pila_03","P02_Pila_04","P03_Pila_05","P03_Pila_06","P01_Fusible_01","P02_Fusible_02","P02_Fusible_Reserva","P03_Fusible_03","PASS_Nota01","PASS_Nota02","PASS_Nota03","PASS_Nota04","PASS_Nota05"};
    static readonly string[] Doors={"P01_Puerta_UPS","P03_Puerta_Laboratorio06_01","P03_Puerta_Laboratorio06_02"};
    static readonly string[][] CircuitNames={
        new[]{"P01_Interruptor_Laboratorio01_01","P01_Interruptor_Pasillo"},
        new[]{"P01_Interruptor_Almacen","P01_Interruptor_Auditorio","P01_Interruptor_Aula01_01","P01_Interruptor_Aula02_01","P01_Interruptor_Banos","P01_Interruptor_Exterior","P01_Interruptor_Laboratorio02_01","P01_Interruptor_OficinasIngreso","P01_Interruptor_UPS"},
        new[]{"P02_Interruptor_Laboratorio03_01","P02_Interruptor_Laboratorio04_01"},
        new[]{"P02_Interruptor_Aula03_01","P02_Interruptor_Aula04_01","P02_Interruptor_Banos","P02_Interruptor_OficinasAcademicas","P02_Interruptor_Pasillo","P02_Interruptor_SalaLecturaOficinas","P02_Interruptor_SalaReuniones"},
        new[]{"P03_Interruptor_Laboratorio05_01","P03_Interruptor_Laboratorio06_01"},
        new[]{"P03_Interruptor_Aula05_01","P03_Interruptor_Aula06_01","P03_Interruptor_Banos","P03_Interruptor_Pasillo","P03_Interruptor_SalaEstudio","P03_Interruptor_SalaReuniones"}
    };
    static T[] All<T>() where T:Component => scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
    static bool Live(Behaviour b)=>b!=null&&b.enabled&&b.gameObject.activeInHierarchy;
    static T Named<T>(string name) where T:Component
    {
        var found=All<T>().Where(t=>t.gameObject.name==name&&t.gameObject.activeInHierarchy).ToArray();
        if(found.Length!=1){errors.Add(name+" · "+typeof(T).Name+": encontrados "+found.Length+", se requiere 1 activo.");return null;}
        return found[0];
    }
    static T One<T>() where T:Behaviour
    {
        var found=All<T>().Where(t=>Live(t)).ToArray();
        if(found.Length!=1){errors.Add(typeof(T).Name+": se requiere 1 activo; encontrados "+found.Length);return null;}
        return found[0];
    }
    static void SaveObject(Object obj)
    {EditorUtility.SetDirty(obj); PrefabUtility.RecordPrefabInstancePropertyModifications(obj);}
    static void Set(Object obj, Action<SerializedObject> fn)
    {Undo.RecordObject(obj,"Configurar PASS V14");var so=new SerializedObject(obj);fn(so);so.ApplyModifiedProperties();SaveObject(obj);}
    static SerializedProperty Field(SerializedObject so,string field)
    {var p=so.FindProperty(field);if(p==null)throw new InvalidOperationException("Campo no encontrado: "+so.targetObject.name+" / "+field);return p;}
    static void Timer(SerializedProperty t,bool active,float seconds)
    {t.FindPropertyRelative("enabled").boolValue=active;t.FindPropertyRelative("seconds").floatValue=seconds;t.FindPropertyRelative("firstErrorPenalty").floatValue=5;t.FindPropertyRelative("secondErrorPenalty").floatValue=10;t.FindPropertyRelative("jumpscareOnFailure").boolValue=false;}
    static ESISPickup.Kind Kind(int i)=>i<2?ESISPickup.Kind.Key:i<8?ESISPickup.Kind.Battery:i<12?ESISPickup.Kind.Fuse:ESISPickup.Kind.Note;
    static readonly string[] NoteIds={"orden_contingencia","registro_ups","acceso_cifrado","practica_red","evaluacion_final"};
    static readonly string[] NoteTitles={"Orden de contingencia","Registro del incidente","Instrucciones cifradas","Protocolo de comunicación","Última evaluación"};
    static readonly string[] NoteTexts={
        "Si estás leyendo esto, no sigas la convocatoria. El edificio fue evacuado antes de medianoche.\n\nLa llave de mantenimiento está en el escritorio del Aula 01. Ve a la sala UPS. No hay comunicación con el exterior.",
        "01:47 — Sobrecarga detectada.\n01:52 — Fallo de comunicación externa.\n01:59 — PASS sigue ejecutándose sin autorización.\n\nHay fusibles en el almacén. Repara el tablero de UPS. Las instrucciones de recuperación están en el Aula 03; el tablero del segundo piso está en la sala de lectura.",
        "PASS está registrando nuestros mensajes. Descifra el código para localizar la llave de evaluación y el fusible. Después repara el tablero de la sala de lectura y accede al Laboratorio 03.",
        "Prueba de comunicación local.\nPR-A (receptora): 192.168.0.30\nPR-B (emisora): 192.168.0.40\n\nEn PR-A: ip 192.168.0.30\nEn PR-B: ip 192.168.0.40; ping 192.168.0.30; send 192.168.0.30 examen.txt (un comando por línea).\n\nLas instrucciones finales están en el Aula 05.",
        "Ningún profesor envió la convocatoria. PASS exige una evaluación válida para cerrar la sesión. El fusible está en el Aula 05. Repara el tablero de la sala de estudio.\n\nPC 01 — Laboratorio 05: ip 192.168.0.10\nPC 02 — Laboratorio 06: aprueba el examen, configura ip 192.168.0.20, ejecuta ping 192.168.0.10 y send 192.168.0.10 examen.txt.\n\nConfirma la entrega en PC 01 y abandona el edificio. No esperes a nadie."
    };
    [MenuItem("GameObject/ESIS/Campana V14 - Analizar",false,80)] static void Analyze()=>Run(false);
    [MenuItem("GameObject/ESIS/Campana V14 - Configurar",false,81)] static void Apply()=>Run(true);
    static void Run(bool apply)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        scene=SceneManager.GetActiveScene(); errors.Clear();
        if(scene.name!="SampleScene"||!scene.isLoaded){Debug.LogError("Abre SampleScene fuera de Play.");return;}
        var player=One<FirstPersonMapController>();
        var enemies=All<PatrullaNavMesh>().Where(e=>Live(e)).ToArray();
        var h=enemies.Where(e=>e.territory==PatrullaNavMesh.Territory.GroundFloor).ToArray();
        var f=enemies.Where(e=>e.territory==PatrullaNavMesh.Territory.UpperFloors).ToArray();
        if(h.Length!=1||f.Length!=1||enemies.Length!=2)errors.Add("Se requieren exactamente dos enemigos activos de territorios distintos.");
        var pickups=Pickups.Select(Named<ESISPickup>).ToArray();
        var panels=Panels.Select(Named<ESISElectricalPanel>).ToArray();
        var pcs=Computers.Select(Named<ESISComputerMinigame>).ToArray();
        var doors=Doors.Select(Named<ESISDoor>).ToArray();
        var confirm=Named<Transform>("PASS_Punto_Confirmacion");var exit=Named<Transform>("PASS_Punto_Salida");
        var switches=CircuitNames.Select(g=>g.Select(Named<ESISLightSwitch>).ToArray()).ToArray();
        var missionExisting=All<ESISMissionSystem>().Where(Live).ToArray();
        var campaignExisting=All<ESISCampaign>().Where(Live).ToArray();
        if(missionExisting.Any(m=>m.name!="PASS_Campana")||missionExisting.Length>1)errors.Add("Desactiva los sistemas de misión de prueba, no sus escritorios.");
        if(campaignExisting.Length>1||campaignExisting.Any(c=>c.name!="PASS_Campana"))errors.Add("Hay otro controlador de campaña activo.");
        foreach(var extra in All<ESISPickup>().Where(Live))if(!pickups.Contains(extra))errors.Add("Recogible de prueba activo: "+extra.name);
        foreach(var extra in All<ESISElectricalPanel>().Where(Live))if(!panels.Contains(extra))errors.Add("Tablero de prueba activo: "+extra.name);
        foreach(var extra in All<ESISComputerMinigame>().Where(Live))if(!pcs.Contains(extra))errors.Add("PC de prueba activa: "+extra.name);
        for(int i=0;i<pickups.Length;i++)if(pickups[i]!=null)
        {
            if(!Live(pickups[i]))errors.Add("Recogible desactivado: "+Pickups[i]);
            if(pickups[i].GetComponentInChildren<Collider>()==null)errors.Add("Recogible sin collider: "+Pickups[i]);
            if(pickups[i].GetComponent<ESISCipherNote>()!=null && i!=14)errors.Add("Cifrado fuera de la nota 03: "+Pickups[i]);
            if(pickups[i].GetComponent<ESISRandomPlacement>()!=null && pickups[i].GetComponent<ESISRandomPlacement>().enabled)errors.Add("Desactiva aleatoriedad para la primera validación: "+Pickups[i]);
        }
        foreach(var panel in panels)if(panel!=null&&(!Live(panel)||panel.GetComponentInChildren<Collider>()==null))errors.Add("Tablero desactivado o sin collider: "+panel.name);
        foreach(var pc in pcs)if(pc!=null&&(!Live(pc)||pc.GetComponentInChildren<Collider>()==null))errors.Add("PC desactivada o sin collider: "+pc.name);
        foreach(var d in doors)if(d!=null&&(!Live(d)||d.leaf==null))errors.Add("Puerta desactivada o sin hoja: "+d.name);
        var allFixtures=new HashSet<ESISFixture>();
        for(int i=0;i<switches.Length;i++)
        {
            var group=new HashSet<ESISFixture>();
            foreach(var sw in switches[i])if(sw!=null)
            {
                if(sw.fixtures==null||sw.fixtures.Length==0||sw.fixtures.Any(x=>x==null)){errors.Add("Interruptor sin luminarias válidas: "+sw.name);continue;}
                foreach(var fixture in sw.fixtures)group.Add(fixture);
            }
            foreach(var fixture in group)if(!allFixtures.Add(fixture))errors.Add("Luminaria compartida entre circuitos: "+fixture.name);
            Debug.Log("PASS circuito "+(i/2+1)+"/"+(i%2)+": "+group.Count+" luminarias.");
        }
        foreach(var fixture in All<ESISFixture>().Where(Live))if(!allFixtures.Contains(fixture))errors.Add("Luminaria activa sin circuito: "+fixture.name);
        if(errors.Count>0){Debug.LogError("PASS V14: no se modificó la escena.\n"+string.Join("\n",errors));return;}
        Debug.Log("PASS V14: referencias correctas; "+allFixtures.Count+" luminarias, 17 recogibles, 4 PC, 3 tableros, 2 enemigos. La accesibilidad física requiere revisión visual y Play.");
        if(!apply)return;
        if(!EditorUtility.DisplayDialog("PASS V14","Configurar las referencias y componentes de campaña en SampleScene. No se modifican posiciones, mallas o prefabs originales. Guarda una copia antes de continuar.","Configurar","Cancelar"))return;
        Undo.IncrementCurrentGroup(); int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("PASS V14 campaña");
        try
        {
            for(int i=0;i<pickups.Length;i++)
            {
                int n=i;var p=pickups[i];
                Set(p,so=>{Field(so,"kind").enumValueIndex=(int)Kind(n);Field(so,"itemId").stringValue=n==0?"mantenimiento":n==1?"evaluacion":n<8?"battery":n<12?"fuse":NoteIds[n-12];Field(so,"displayName").stringValue=n==0?"Llave de mantenimiento":n==1?"Llave de evaluación":n<8?"Pila":n<12?"Fusible":NoteTitles[n-12];Field(so,"description").stringValue=n<2?"Permite abrir su zona asignada.":n<8?"Recupera un 25 % de la linterna.":n<12?"Repara un circuito eléctrico.":NoteTexts[n-12];});
            }
            var cipher=pickups[14].GetComponent<ESISCipherNote>()??Undo.AddComponent<ESISCipherNote>(pickups[14].gameObject);
            Undo.RecordObject(cipher,"Activar cifrado");cipher.enabled=true;
            Set(cipher,so=>{Field(so,"solution").stringValue="AULA 04";Field(so,"hint").stringValue="Usa la clave de símbolos. Descubre el aula donde se guardó la llave.";Field(so,"showKey").boolValue=true;Timer(Field(so,"timer"),true,90);});
            foreach(var d in All<ESISDoor>().Where(Live))
            {
                int n=Array.IndexOf(doors,d);
                Set(d,so=>{Field(so,"startsLocked").boolValue=n>=0;if(n>=0){Field(so,"requiredKeyId").stringValue=n==0?"mantenimiento":"evaluacion";Field(so,"requiredKeyName").stringValue=n==0?"Llave de mantenimiento":"Llave de evaluación";}});
            }
            string[] titles={"Tablero UPS · Piso 1","Tablero lectura · Piso 2","Tablero evaluación · Piso 3"};
            string[] circuits={"Alimentación principal","Servicios auxiliares","Laboratorios 03–04","Servicios auxiliares","Laboratorios 05–06","Servicios auxiliares"};
            for(int i=0;i<panels.Length;i++)
            {
                var p=panels[i];Undo.RecordObject(p,"Configurar tablero");p.panelName=titles[i];p.circuits=new[]{new ESISPowerCircuit{circuitName=circuits[i*2],startsFaulted=true,switches=switches[i*2]},new ESISPowerCircuit{circuitName=circuits[i*2+1],startsFaulted=false,switches=switches[i*2+1]}};SaveObject(p);
            }
            var bank=Resources.Load<ESISQuestionBank>("ESIS/ESISQuestionBank");
            int[] octets={30,40,10,20};var modes=new[]{ESISComputerMinigame.Mode.NetworkTerminal,ESISComputerMinigame.Mode.NetworkTerminal,ESISComputerMinigame.Mode.Receiver,ESISComputerMinigame.Mode.ExamAndNetwork};
            string[] pcTitles={"PASS PR-A · Receptora de prueba","PASS PR-B · Emisora de prueba","PASS PC 01 · Receptora","PASS PC 02 · Evaluación y envío"};
            for(int i=0;i<pcs.Length;i++)
            {
                int n=i;Set(pcs[i],so=>{Field(so,"mode").enumValueIndex=(int)modes[n];Field(so,"computerName").stringValue=pcTitles[n];Field(so,"lastOctet").intValue=octets[n];Field(so,"remoteComputer").objectReferenceValue=pcs[n^1];Field(so,"powerPanel").objectReferenceValue=panels[n<2?1:2];Field(so,"powerCircuitIndex").intValue=0;Field(so,"passingScore").intValue=6;if(bank!=null)Field(so,"questionBank").objectReferenceValue=bank;Timer(Field(so,"examTimerSettings"),n==3,180);Timer(Field(so,"consoleTimerSettings"),false,180);});
            }
            Set(player,so=>{Field(so,"walkSpeed").floatValue=3.6f;Field(so,"runSpeed").floatValue=5.4f;Field(so,"crouchSpeed").floatValue=1.8f;Field(so,"sprintDuration").floatValue=8;Field(so,"flashlightBatterySeconds").floatValue=240;});
            var root=missionExisting.Length==1?missionExisting[0].gameObject:campaignExisting.Length==1?campaignExisting[0].gameObject:new GameObject("PASS_Campana");
            if(missionExisting.Length==0&&campaignExisting.Length==0)Undo.RegisterCreatedObjectUndo(root,"Crear campaña");
            var m=root.GetComponent<ESISMissionSystem>()??Undo.AddComponent<ESISMissionSystem>(root);Undo.RecordObject(m,"Configurar misión");
            m.Configure("01 · La convocatoria",player,new[]{
                Step(ESISMissionSystem.ObjectiveKind.ReadNote,"Investiga las oficinas del ingreso.",pickup:pickups[12]),
                Step(ESISMissionSystem.ObjectiveKind.CollectKey,"Encuentra la llave de mantenimiento en el Aula 01.",pickup:pickups[0]),
                Step(ESISMissionSystem.ObjectiveKind.UnlockDoor,"Accede a la sala UPS.",door:doors[0]),
                Step(ESISMissionSystem.ObjectiveKind.ReadNote,"Consulta el registro del incidente eléctrico.",pickup:pickups[13]),
                Step(ESISMissionSystem.ObjectiveKind.RestorePower,"Busca un fusible en el almacén y repara el tablero UPS.",panel:panels[0]),
                Step(ESISMissionSystem.ObjectiveKind.SolveCipher,"Sube al segundo piso y descifra el documento del Aula 03.",pickup:pickups[14]),
                Step(ESISMissionSystem.ObjectiveKind.CollectKey,"Recupera la llave de evaluación.",pickup:pickups[1]),
                Step(ESISMissionSystem.ObjectiveKind.RestorePower,"Busca el fusible y repara el tablero de la sala de lectura.",panel:panels[1]),
                Step(ESISMissionSystem.ObjectiveKind.ReadNote,"Lee el protocolo de comunicación del Laboratorio 03.",pickup:pickups[15]),
                Step(ESISMissionSystem.ObjectiveKind.CompleteComputer,"Configura PR-A y PR-B; completa la transferencia de prueba.",computer:pcs[1]),
                Step(ESISMissionSystem.ObjectiveKind.ReadNote,"Sube al tercer piso y lee las instrucciones del Aula 05.",pickup:pickups[16]),
                Step(ESISMissionSystem.ObjectiveKind.RestorePower,"Repara el tablero de la sala de estudio.",panel:panels[2]),
                Step(ESISMissionSystem.ObjectiveKind.CompleteComputer,"Configura PC 01, aprueba el examen en PC 02 y envíalo.",computer:pcs[3]),
                Step(ESISMissionSystem.ObjectiveKind.ReachPoint,"Regresa a la PC 01 del Laboratorio 05 para confirmar la entrega.",point:confirm,radius:1.5f),
                Step(ESISMissionSystem.ObjectiveKind.ReachPoint,"PASS ha cerrado la sesión. Evacúa por la entrada principal.",point:exit,radius:2f)
            });
            SaveObject(m);Set(m,so=>{Field(so,"hudVisibleSeconds").floatValue=5;Field(so,"hudFadeSeconds").floatValue=1.25f;});
            var c=root.GetComponent<ESISCampaign>()??Undo.AddComponent<ESISCampaign>(root);Undo.RecordObject(c,"Vincular campaña");c.mission=m;c.player=player;c.groundEnemy=h[0];c.upperEnemy=f[0];c.practiceReceiver=pcs[0];c.practiceSender=pcs[1];c.examReceiver=pcs[2];c.examSender=pcs[3];c.initialLights=new[]{Named<ESISLightSwitch>("P01_Interruptor_OficinasIngreso"),Named<ESISLightSwitch>("P02_Interruptor_Pasillo"),Named<ESISLightSwitch>("P03_Interruptor_Pasillo")};c.exteriorLight=Named<ESISLightSwitch>("P01_Interruptor_Exterior");c.spareFuse=pickups[10];SaveObject(c);
            Undo.CollapseUndoOperations(undo);EditorSceneManager.MarkSceneDirty(scene);Selection.activeGameObject=root;
            Debug.Log("PASS V14 configurada. Revisa posiciones y referencias. La escena NO se guardó automáticamente.",root);
        }
        catch(Exception e){Undo.RevertAllDownToGroup(undo);Debug.LogError("PASS V14: cambios revertidos por error: "+e);}
    }
    static ESISMissionSystem.Objective Step(ESISMissionSystem.ObjectiveKind kind,string desc,ESISPickup pickup=null,ESISDoor door=null,ESISElectricalPanel panel=null,ESISComputerMinigame computer=null,Transform point=null,float radius=1.5f)
    {return new ESISMissionSystem.Objective{kind=kind,description=desc,pickup=pickup,door=door,powerPanel=panel,powerCircuitIndex=0,computer=computer,point=point,radius=radius};}
}
