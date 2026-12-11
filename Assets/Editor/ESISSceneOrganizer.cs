using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Corrección conservadora: cambia nombres y carteles; retira únicamente las
// tres piezas de asiento de cada marco. No mueve objetos ni altera referencias.
public static class ESISSceneOrganizer
{
    const string PreviewPath = @"C:\Users\ID\Documents\Codex\2026-11-26\nes\organizacion_vista_previa.csv";
    const string ResultPath = @"C:\Users\ID\Documents\Codex\2026-11-26\nes\organizacion_resultado.txt";
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string MatDir = "Assets/Map/Pabellon/Acabados/PlacasNumeradas";
    const string TexDir = "Assets/Map/Pabellon/Texturas/PlacasNumeradas";

    sealed class Rename
    {
        public GameObject go;
        public string before, after, category;
    }

    sealed class Sign
    {
        public Renderer renderer;
        public string code;
    }

    sealed class Plan
    {
        public readonly List<Rename> renames = new List<Rename>();
        public readonly List<GameObject> delete = new List<GameObject>();
        public readonly List<Sign> signs = new List<Sign>();
        public readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        public readonly HashSet<GameObject> planned = new HashSet<GameObject>();
        public void Add(GameObject go, string name, string category)
        {
            if (go == null || !planned.Add(go)) throw new InvalidOperationException("Objeto repetido en plan: " + go);
            if (go.name != name) renames.Add(new Rename {go=go,before=go.name,after=name,category=category});
            counts[category] = counts.ContainsKey(category) ? counts[category] + 1 : 1;
        }
    }

    [MenuItem("ESIS Horror/Organización/01 Vista previa")]
    public static void Preview() { Run(false); }

    [MenuItem("ESIS Horror/Organización/02 Aplicar corrección")]
    public static void Apply() { Run(true); }

    static void Run(bool apply)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Sal de Play antes de organizar la escena.");
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath) throw new InvalidOperationException("Abre SampleScene antes de ejecutar este menú.");
        var root = scene.GetRootGameObjects().FirstOrDefault(x => x.name.StartsWith("Pabellón ESIS"));
        if (root == null) throw new InvalidOperationException("No se encontró el pabellón.");
        var levels = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Nivel ") && t.name.Contains("·"))
            .OrderBy(t => t.position.y).ToArray();
        if (levels.Length != 3) throw new InvalidOperationException("Se esperaban exactamente tres pisos.");
        var plan = Build(root, levels);
        string[] expected = {"Ambiente:12", "MarcoLockers:12", "Cartel:24", "Puerta:37", "Interruptor:40", "Luminaria:76", "EscritorioAlumno:312", "EscritorioDocente:12", "Computadora:156", "CPU:156"};
        foreach (string item in expected)
        {
            var pair = item.Split(':');
            int found = plan.counts.ContainsKey(pair[0]) ? plan.counts[pair[0]] : 0;
            if (found != int.Parse(pair[1])) throw new InvalidOperationException(pair[0] + ": esperado " + pair[1] + ", observado " + found);
        }
        if (plan.delete.Count != 36) throw new InvalidOperationException("Se esperaban 36 piezas de asiento; encontradas " + plan.delete.Count);
        if (plan.signs.Count != 24) throw new InvalidOperationException("Se esperaban 24 carteles.");
        if (plan.renames.Select(x => x.after).Distinct().Count() != plan.renames.Count)
            throw new InvalidOperationException("El plan contiene nombres duplicados.");
        var lines = new List<string> {"ACCION;CATEGORIA;OBJETO_ANTERIOR;OBJETO_NUEVO;RUTA"};
        foreach (var r in plan.renames)
            lines.Add("RENOMBRAR;" + r.category + ";" + Csv(r.before) + ";" + Csv(r.after) + ";" + Csv(PathOf(r.go.transform)));
        foreach (var d in plan.delete)
            lines.Add("RETIRAR;AsientoIncorrecto;" + Csv(d.name) + ";;" + Csv(PathOf(d.transform)));
        foreach (var s in plan.signs)
            lines.Add("MATERIAL;Cartel;" + Csv(s.renderer.sharedMaterial.name) + ";" + Csv("Placa"+s.code) + ";" + Csv(PathOf(s.renderer.transform)));
        File.WriteAllLines(PreviewPath, lines, Encoding.UTF8);
        if (!apply) { Debug.Log("ORGANIZADOR_VISTA_PREVIA " + plan.renames.Count + " nombres, 12 espacios, 36 piezas; " + PreviewPath); return; }
        if (!File.Exists(PreviewPath)) throw new InvalidOperationException("Genera primero la vista previa.");
        var backup = @"C:\Users\ID\Documents\Codex\2026-11-26\nes\unity_scene_backup_2026-12-11\SampleScene_after_user_save.unity";
        if (!File.Exists(backup)) throw new InvalidOperationException("Falta el respaldo de la escena.");
        foreach (var sign in plan.signs)
        {
            Material material = GetNumberedMaterial(sign.code);
            sign.renderer.sharedMaterial = material;
            EditorUtility.SetDirty(sign.renderer);
        }
        foreach (var d in plan.delete) UnityEngine.Object.DestroyImmediate(d);
        foreach (var r in plan.renames)
        {
            r.go.name = r.after;
            if (PrefabUtility.IsPartOfPrefabInstance(r.go)) PrefabUtility.RecordPrefabInstancePropertyModifications(r.go);
            EditorUtility.SetDirty(r.go);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllLines(ResultPath, new[] {
            "Renombrados: " + plan.renames.Count,
            "Marcos corregidos: 12",
            "Piezas de asiento retiradas: 36",
            "Carteles numerados: 24",
            "Referencias de misión modificadas: 0",
            "Item Id / Required Key Id modificados: 0",
            "Escena: " + ScenePath,
            "Vista previa: " + PreviewPath
        }, Encoding.UTF8);
        Debug.Log("ORGANIZADOR_APLICADO " + plan.renames.Count + " renombrados, 12 marcos, 24 carteles. " + ResultPath);
    }

    static Plan Build(GameObject root, Transform[] levels)
    {
        var plan = new Plan();
        var fixtureArea = new Dictionary<ESISFixture, string>();
        var rooms = new Dictionary<Transform, string>();
        for (int floor=1; floor<=3; floor++)
        {
            var level = levels[floor-1];
            foreach (Transform child in level)
            {
                string code = RoomCode(floor, child.name);
                if (code != null) { rooms.Add(child, code); plan.Add(child.gameObject, Prefix(floor)+"_"+code, "Ambiente"); }
                else
                {
                    string area = AreaCode(child.name);
                    if (area != null) plan.Add(child.gameObject, Prefix(floor)+"_"+area, "AmbienteAuxiliar");
                }
            }
            int lockerIndex = 1;
            foreach (var room in rooms.Where(r => Floor(r.Key)==floor).OrderBy(r => r.Value))
            {
                Transform t = room.Key;
                var bench = t.Find("Banco mural elevado");
                if (bench == null) throw new InvalidOperationException("Falta marco en " + room.Value);
                var children = bench.Cast<Transform>().ToArray();
                if (children.Count(x=>x.name=="Marco ocre del banco")!=2 ||
                    children.Count(x=>x.name=="Dintel ocre del banco")!=1 ||
                    children.Count(x=>x.name=="Asiento a 47 cm")!=1 ||
                    children.Count(x=>x.name=="Ménsula del asiento")!=2 || children.Length!=6)
                    throw new InvalidOperationException("Componentes inesperados en " + PathOf(bench));
                plan.Add(bench.gameObject, Prefix(floor)+"_MarcoLockers_"+Num(lockerIndex++), "MarcoLockers");
                plan.delete.AddRange(children.Where(x=>x.name=="Asiento a 47 cm"||x.name=="Ménsula del asiento").Select(x=>x.gameObject));
                var plaques = t.GetComponentsInChildren<Transform>(true).Where(x=>x.name=="Placa del ambiente").OrderBy(x=>x.position.x).ToArray();
                if (plaques.Length!=2) throw new InvalidOperationException("Se esperaban dos carteles en " + room.Value);
                for (int i=0;i<plaques.Length;i++)
                {
                    plan.Add(plaques[i].gameObject, Prefix(floor)+"_Cartel_"+room.Value+"_"+Num(i+1), "Cartel");
                    var renderer=plaques[i].GetComponent<Renderer>();
                    if(renderer==null) throw new InvalidOperationException("Cartel sin renderer: " + PathOf(plaques[i]));
                    plan.signs.Add(new Sign{renderer=renderer,code=room.Value});
                }
                var desks=t.GetComponentsInChildren<Transform>(true).Where(x=>x.name.StartsWith("Carpeta ")||x.name.StartsWith("Puesto "))
                    .OrderBy(x=>x.name).ToArray();
                if(desks.Length!=26) throw new InvalidOperationException("Se esperaban 26 escritorios en " + room.Value);
                for(int i=0;i<desks.Length;i++)
                {
                    string suffix=Num(i+1);
                    plan.Add(desks[i].gameObject, Prefix(floor)+"_Escritorio_"+room.Value+"_"+suffix,"EscritorioAlumno");
                    if(room.Value.StartsWith("Laboratorio"))
                    {
                        var monitor=desks[i].GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="Monitor");
                        var cpu=desks[i].GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="CPU");
                        if(monitor==null||cpu==null) throw new InvalidOperationException("Puesto incompleto: "+PathOf(desks[i]));
                        plan.Add(monitor.gameObject,Prefix(floor)+"_Computadora_"+room.Value+"_"+suffix,"Computadora");
                        plan.Add(cpu.gameObject,Prefix(floor)+"_CPU_"+room.Value+"_"+suffix,"CPU");
                    }
                }
                var teacher=t.Find("Mesa docente");
                if(teacher==null) throw new InvalidOperationException("Mesa docente ausente en "+room.Value);
                plan.Add(teacher.gameObject,Prefix(floor)+"_EscritorioDocente_"+room.Value+"_01","EscritorioDocente");
            }
        }
        var doors = root.GetComponentsInChildren<ESISDoor>(true).GroupBy(d => {
            int floor=Floor(d.transform); return Prefix(floor)+"|"+(RoomCode(floor,d.roomName)??AreaCode(d.roomName)??"Ambiente");
        });
        foreach(var group in doors)
        {
            var members=group.OrderBy(x=>x.transform.position.x).ThenBy(x=>x.transform.position.z).ToArray();
            var parts=group.Key.Split('|');
            for(int i=0;i<members.Length;i++)
                plan.Add(members[i].gameObject,parts[0]+"_Puerta_"+parts[1]+(members.Length>1?"_"+Num(i+1):""),"Puerta");
        }
        var switches = root.GetComponentsInChildren<ESISLightSwitch>(true).GroupBy(s => {
            int floor=Floor(s.transform); return Prefix(floor)+"|"+(RoomCode(floor,SwitchRoom(s.circuitName))??AreaCode(SwitchRoom(s.circuitName))??"Pasillo");
        });
        foreach(var group in switches)
        {
            var members=group.OrderBy(x=>x.transform.position.x).ThenBy(x=>x.transform.position.z).ToArray();
            var parts=group.Key.Split('|');
            for(int i=0;i<members.Length;i++)
            {
                plan.Add(members[i].gameObject,parts[0]+"_Interruptor_"+parts[1]+(members.Length>1?"_"+Num(i+1):""),"Interruptor");
                foreach(var f in members[i].fixtures??Array.Empty<ESISFixture>()) if(f!=null && !fixtureArea.ContainsKey(f)) fixtureArea.Add(f,parts[1]);
            }
        }
        var fixtures = root.GetComponentsInChildren<ESISFixture>(true).GroupBy(f => {
            int floor=Floor(f.transform);
            var room=AncestorRoom(f.transform,rooms);
            string area=room??(fixtureArea.ContainsKey(f)?fixtureArea[f]:null)??"Pasillo";
            return Prefix(floor)+"|"+area;
        });
        foreach(var group in fixtures)
        {
            var members=group.OrderBy(x=>x.transform.position.x).ThenBy(x=>x.transform.position.z).ToArray();
            var parts=group.Key.Split('|');
            for(int i=0;i<members.Length;i++)
                plan.Add(members[i].gameObject,parts[0]+"_Luminaria_"+parts[1]+"_"+Num(i+1),"Luminaria");
        }
        foreach(var t in root.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)))
        {
            if(t.name.StartsWith("Punto objetivo")) plan.Add(t.gameObject,Prefix(Floor(t))+"_PuntoObjetivo_01","PuntoObjetivo");
            else if(t.name.Contains("Armario")||t.name=="Estante")
            {
                int floor=Floor(t); string area=AncestorRoom(t,rooms)??"General";
                string code=Prefix(floor)+"_Armario_"+area+"_"+Num(plan.counts.ContainsKey("Armario")?plan.counts["Armario"]+1:1);
                plan.Add(t.gameObject,code,"Armario");
            }
        }
        return plan;
    }

    static string Prefix(int floor) { return "P"+floor.ToString("00"); }
    static string Num(int n) { return n.ToString("00"); }
    static int Floor(Transform t)
    {
        for(var p=t;p!=null;p=p.parent)
            if(p.name.StartsWith("Nivel 1 ")) return 1;
            else if(p.name.StartsWith("Nivel 2 ")) return 2;
            else if(p.name.StartsWith("Nivel 3 ")) return 3;
        float y=t.position.y;
        return y<2f?1:y<5.8f?2:3;
    }
    static string AncestorRoom(Transform t, Dictionary<Transform,string> rooms)
    { for(var p=t;p!=null;p=p.parent) if(rooms.TryGetValue(p,out var code))return code; return null; }
    static string RoomCode(int floor,string name)
    {
        int a=2*floor-1,b=2*floor;
        if(name=="Laboratorio A") return "Laboratorio"+Num(a);
        if(name=="Laboratorio B") return "Laboratorio"+Num(b);
        if(floor==1&&name=="Aula con desnivel" || floor>1&&name=="Aula de teoría")return "Aula"+Num(a);
        if(floor==1&&name=="Aula normal" || floor>1&&name=="Aula de trabajo")return "Aula"+Num(b);
        return null;
    }
    static string AreaCode(string name)
    {
        if(name.StartsWith("Escalera 1 -"))return "Escalera01";
        if(name.StartsWith("Escalera 2 -"))return "Escalera02";
        switch(name)
        {
            case "Baños": return "Banos";
            case "Almacén": return "Almacen";
            case "UPS grande": return "UPS";
            case "Gran auditorio - teatro universitario": return "Auditorio";
            case "Oficinas junto al ingreso": return "OficinasIngreso";
            case "Oficinas académicas": return "OficinasAcademicas";
            case "Sala de lectura y oficinas": return "SalaLecturaOficinas";
            case "Sala de reuniones": return "SalaReuniones";
            case "Sala de estudio": return "SalaEstudio";
            case "Terraza abierta": return "Terraza";
            case "oficina bajo escalera": return "OficinaBajoEscalera";
            case "pasillos": return "Pasillo";
            case "alumbrado exterior": return "Exterior";
            default: return null;
        }
    }
    static string SwitchRoom(string circuit)
    {
        const string start="luces de ";
        if(circuit.StartsWith(start,StringComparison.OrdinalIgnoreCase))return circuit.Substring(start.Length);
        if(circuit.Contains("pasillos"))return "pasillos";
        return circuit;
    }
    static Material GetNumberedMaterial(string code)
    {
        string path=MatDir+"/Placa"+code+".mat";
        Material mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat!=null)return mat;
        string original=code.StartsWith("Aula")?"PlacaAULA":"PlacaLABORATORIO";
        Material source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Map/Pabellon/Acabados/"+original+".mat");
        Texture2D texture=AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir+"/Placa"+code+".png");
        if(source==null||texture==null)throw new InvalidOperationException("Falta material o textura del cartel "+code);
        if(!AssetDatabase.IsValidFolder(MatDir))AssetDatabase.CreateFolder("Assets/Map/Pabellon/Acabados","PlacasNumeradas");
        mat=new Material(source);mat.name="Placa"+code;
        mat.SetTexture("_BaseMap",texture);mat.SetTexture("_MainTex",texture);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
    static string Csv(string text) {return "\""+(text??"").Replace("\"","\"\"")+"\"";}
    static string PathOf(Transform t) {var l=new List<string>();for(var p=t;p!=null;p=p.parent)l.Add(p.name);l.Reverse();return string.Join("/",l);}
}
