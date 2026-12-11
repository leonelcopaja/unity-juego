using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ESISOrganizerVerify
{
    const string Report = @"C:\Users\ID\Documents\Codex\2026-11-26\nes\organizacion_verificacion.txt";
    const string PlayReport = @"C:\Users\ID\Documents\Codex\2026-11-26\nes\organizacion_prueba_juego.txt";

    [MenuItem("ESIS Horror/Organización/03 Verificar corrección")]
    public static void Verify()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Abre SampleScene.");
        Transform[] all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var lines = new List<string>();
        var errors = new List<string>();
        int Count(string prefix) { return all.Count(t => t.name.StartsWith(prefix, StringComparison.Ordinal)); }
        for (int floor = 1; floor <= 3; floor++)
        {
            string p = "P0" + floor + "_";
            int first = floor * 2 - 1;
            foreach (string kind in new[] { "Aula", "Laboratorio" })
                for (int n = first; n <= first + 1; n++)
                {
                    string name = p + kind + n.ToString("00");
                    int found = all.Count(t => t.name == name);
                    lines.Add("AMBIENTE " + name + " " + found);
                    if (found != 1) errors.Add(name + ": esperado uno, encontrado " + found);
                }
            var frames = all.Where(t => t.name.StartsWith(p + "MarcoLockers_", StringComparison.Ordinal)).ToArray();
            lines.Add("MARCOS " + p + frames.Length);
            if (frames.Length != 4) errors.Add(p + "MarcoLockers: " + frames.Length);
            foreach (var frame in frames)
            {
                string children = string.Join(" | ", frame.Cast<Transform>().Select(t => t.name));
                lines.Add("MARCO " + frame.name + " HIJOS " + children);
                if (frame.childCount != 3 || frame.Cast<Transform>().Any(t => t.name.Contains("Asiento") || t.name.Contains("Ménsula")))
                    errors.Add(frame.name + " contiene piezas de asiento o ha perdido su marco");
            }
            lines.Add("CARTEL_AULA " + p + Count(p + "Cartel_Aula"));
            lines.Add("CARTEL_LAB " + p + Count(p + "Cartel_Laboratorio"));
            if (Count(p + "Cartel_Aula") != 4 || Count(p + "Cartel_Laboratorio") != 4)
                errors.Add(p + "carteles: cantidad incorrecta");
        }
        int remainingSeats = all.Count(t => t.name == "Asiento a 47 cm" || t.name == "Ménsula del asiento");
        lines.Add("ASIENTOS_INCORRECTOS " + remainingSeats);
        if (remainingSeats != 0) errors.Add("Quedaron asientos incorrectos");

        ESISDoor[] doors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ESISDoor>(true)).ToArray();
        ESISLightSwitch[] switches = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ESISLightSwitch>(true)).ToArray();
        ESISFixture[] fixtures = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ESISFixture>(true)).ToArray();
        ESISMissionSystem[] missions = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ESISMissionSystem>(true)).ToArray();
        ESISPickup[] pickups = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ESISPickup>(true)).ToArray();
        lines.Add("PUERTAS " + doors.Length + " HOJAS_INVALIDAS " + doors.Count(d => d.leaf == null));
        lines.Add("INTERRUPTORES " + switches.Length + " CIRCUITOS_INVALIDOS " + switches.Count(s => s.fixtures == null || s.fixtures.Length == 0 || s.fixtures.Any(f => f == null)));
        lines.Add("LUMINARIAS " + fixtures.Length);
        lines.Add("MISIONES " + missions.Length + " OBJETIVOS " + missions.Sum(m => m.TotalCount));
        lines.Add("RECOGIBLES " + pickups.Length);
        foreach (var d in doors) lines.Add("PUERTA " + d.name + " LLAVE " + d.RequiredKeyId + " SALA " + d.roomName);
        foreach (var p in pickups) lines.Add("RECOGIBLE " + p.name + " ID " + p.ItemId);
        if (doors.Length != 37 || doors.Any(d => d.leaf == null)) errors.Add("Puertas o sus hojas: cantidad/referencia incorrecta");
        if (switches.Length != 40 || switches.Any(s => s.fixtures == null || s.fixtures.Length == 0 || s.fixtures.Any(f => f == null)))
            errors.Add("Interruptores o circuitos: cantidad/referencia incorrecta");
        if (fixtures.Length != 76) errors.Add("Luminarias: cantidad incorrecta");

        var signs = all.Where(t => t.name.Contains("_Cartel_")).Select(t => t.GetComponent<Renderer>()).Where(r => r != null).ToArray();
        lines.Add("CARTELES_RENDERER " + signs.Length);
        foreach (var r in signs)
        {
            string material = AssetDatabase.GetAssetPath(r.sharedMaterial);
            lines.Add("CARTEL " + r.name + " MATERIAL " + material);
            if (!material.Contains("/PlacasNumeradas/")) errors.Add(r.name + " sin material numerado");
        }
        if (signs.Length != 24) errors.Add("Cantidad de carteles con renderer incorrecta");
        lines.Add("ERRORES " + errors.Count);
        lines.AddRange(errors.Select(e => "ERROR " + e));
        File.WriteAllLines(Report, lines, Encoding.UTF8);
        if (errors.Count > 0) throw new InvalidOperationException("Verificación fallida: " + errors.Count + " errores. " + Report);
        Debug.Log("ORGANIZADOR_VERIFICADO: " + Report);
    }

    [MenuItem("ESIS Horror/Organización/04 Enfocar marco piso 1")]
    public static void Focus1() { Focus(1); }
    [MenuItem("ESIS Horror/Organización/05 Enfocar marco piso 2")]
    public static void Focus2() { Focus(2); }
    [MenuItem("ESIS Horror/Organización/06 Enfocar marco piso 3")]
    public static void Focus3() { Focus(3); }
    static void Focus(int floor)
    {
        string name = "P0" + floor + "_MarcoLockers_01";
        var go = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == name);
        if (go == null) throw new InvalidOperationException("No existe " + name);
        Selection.activeGameObject = go.gameObject;
        SceneView.lastActiveSceneView.FrameSelected();
        SceneView.lastActiveSceneView.Repaint();
        Debug.Log("MARCO_ENFOCADO " + name);
    }

    [MenuItem("ESIS Horror/Organización/07 Probar puerta e interruptor")]
    public static void BeginPlayCheck()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Sal de Play antes de iniciar la prueba.");
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.isPlaying = true;
    }
    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.delayCall += CheckInPlay;
    }
    static void CheckInPlay()
    {
        var lines = new List<string>();
        try
        {
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            ESISDoor door = roots.SelectMany(r => r.GetComponentsInChildren<ESISDoor>(true)).FirstOrDefault(d => !d.IsLocked && d.leaf != null);
            ESISLightSwitch wallSwitch = roots.SelectMany(r => r.GetComponentsInChildren<ESISLightSwitch>(true))
                .FirstOrDefault(s => s.fixtures != null && s.fixtures.Length > 0 && s.fixtures[0] != null);
            if (door == null || wallSwitch == null) throw new InvalidOperationException("Falta puerta accesible o interruptor con luminaria.");
            bool opened = door.TryToggle(door.transform.position - door.transform.forward, null);
            lines.Add("PUERTA " + door.name + " ABRIO " + (opened && door.IsOpen));
            if (!opened || !door.IsOpen) throw new InvalidOperationException("La puerta no abrió.");
            door.SetImmediate(false);
            lines.Add("PUERTA_CERRADA " + !door.IsOpen);
            bool before = wallSwitch.IsOn;
            wallSwitch.Toggle();
            bool changed = wallSwitch.IsOn != before;
            lines.Add("INTERRUPTOR " + wallSwitch.name + " CAMBIO " + changed);
            wallSwitch.Toggle();
            lines.Add("INTERRUPTOR_RESTAURADO " + (wallSwitch.IsOn == before));
            if (!changed || wallSwitch.IsOn != before) throw new InvalidOperationException("El interruptor no cambió y restauró su circuito.");
            lines.Add("RESULTADO OK");
        }
        catch (Exception e)
        {
            lines.Add("RESULTADO ERROR " + e.Message);
            Debug.LogException(e);
        }
        File.WriteAllLines(PlayReport, lines, Encoding.UTF8);
        Debug.Log("PRUEBA_JUEGO_FINALIZADA " + PlayReport);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
    }
}
