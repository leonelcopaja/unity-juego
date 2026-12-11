using UnityEditor;
using UnityEngine;
using System.Linq;

public static class ESISJumpscareDSetup
{
    private const string ConfigPath = "Assets/Resources/ESISJumpscare/AttackAssets.asset";
    [MenuItem("GameObject/ESIS/Verificar animaciones jumpscare D", false, 80)]
    private static void Verify()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var data = AssetDatabase.LoadAssetAtPath<ESISJumpscareAssets>(ConfigPath);
        if (data == null)
        {
            Debug.LogError("ESIS D: no se encontró AttackAssets.asset. Comprueba la instalación del ZIP.");
            return;
        }
        var ground = Clip(1);
        var upper = Clip(2);
        var groundAvatar = ModelAvatar("9858c689b5411c548b70d4c0e9967f13");
        var upperAvatar = ModelAvatar("2f9357bd530df51458ab9d7fafdaf242");
        if (ground == null || upper == null || groundAvatar == null || upperAvatar == null)
        {
            Debug.LogWarning("ESIS D: faltan clips Humanoid o avatares válidos. No se cambió el recurso. El jumpscare procedural sigue disponible.");
            return;
        }
        if (data.groundClip != ground || data.upperClip != upper || data.groundAvatar != groundAvatar || data.upperAvatar != upperAvatar)
        {
            Undo.RecordObject(data, "Reparar referencias jumpscare D");
            data.groundClip = ground; data.upperClip = upper;
            data.groundAvatar = groundAvatar; data.upperAvatar = upperAvatar;
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
        }
        Debug.Log($"ESIS D: ambos clips y avatares válidos. H: {ground.length:F2}s; F: {upper.length:F2}s. No se modificó la escena.");
        EditorUtility.DisplayDialog("ESIS D", "Ambos clips y avatares Humanoid están disponibles. Prueba la captura con cada enemigo.", "Aceptar");
    }
    private static AnimationClip Clip(int n) => AssetDatabase.LoadAllAssetsAtPath($"Assets/ESISJumpscareD/Animatronic{n}/Free_Scream.fbx")
        .OfType<AnimationClip>().FirstOrDefault(c => c.name == "Free_Scream" && c.humanMotion && c.length > .01f);
    private static Avatar ModelAvatar(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault(a => a.isHuman && a.isValid);
    }
}
