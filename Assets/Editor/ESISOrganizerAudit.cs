using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ESISOrganizerAudit
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string Output = @"C:\Users\ID\Documents\Codex\2026-11-26\nes\unity_organizer_audit.txt";

    [MenuItem("ESIS Horror/Organización/Auditoría de escena")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var lines = new List<string>();
        var objects = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        lines.Add("OBJECTS " + objects.Length);
        foreach (var t in objects.Where(t => t.name == "Banco mural elevado"))
            lines.Add("BANK " + PathOf(t) + " CHILDREN " + string.Join(" | ", t.Cast<Transform>().Select(x => x.name)));
        foreach (var t in objects.Where(t => t.name == "Placa del ambiente"))
            lines.Add("SIGN " + PathOf(t) + " MAT " + (t.GetComponent<Renderer>()?.sharedMaterial?.name ?? "none"));
        foreach (var d in roots.SelectMany(r => r.GetComponentsInChildren<ESISDoor>(true)))
            lines.Add("DOOR " + PathOf(d.transform) + " ROOM " + d.roomName + " Y " + d.transform.position.y + " KEY " + d.RequiredKeyId);
        foreach (var s in roots.SelectMany(r => r.GetComponentsInChildren<ESISLightSwitch>(true)))
            lines.Add("SWITCH " + PathOf(s.transform) + " CIRCUIT " + s.circuitName + " Y " + s.transform.position.y);
        foreach (var p in roots.SelectMany(r => r.GetComponentsInChildren<ESISPickup>(true)))
            lines.Add("PICKUP " + PathOf(p.transform) + " KIND " + p.ItemKind + " ID " + p.ItemId + " Y " + p.transform.position.y);
        foreach (var f in roots.SelectMany(r => r.GetComponentsInChildren<ESISFixture>(true)))
            lines.Add("FIXTURE " + PathOf(f.transform) + " Y " + f.transform.position.y);
        foreach (var t in objects.Where(t => t.name.StartsWith("Carpeta ") || t.name.StartsWith("Puesto ") || t.name.Contains("Computadora")))
            lines.Add("FURNITURE " + PathOf(t));
        File.WriteAllLines(Output, lines);
        Debug.Log("ESIS_ORGANIZER_AUDIT " + lines.Count + " lines at " + Output);
    }

    static string PathOf(Transform t)
    {
        var names = new List<string>();
        while (t != null) { names.Add(t.name); t = t.parent; }
        names.Reverse();
        return string.Join("/", names);
    }
}
