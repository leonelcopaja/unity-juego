using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class ESISCurrentPolish
{
    static ESISCurrentPolish(){EditorApplication.delayCall+=Consume;}
    static void Consume()
    {
        if(!File.Exists("Temp/ESISCurrentPolish.request")||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)return;
        File.Delete("Temp/ESISCurrentPolish.request");Apply();
    }
    [MenuItem("ESIS Horror/Aplicar visibilidad y luces iniciales")]
    static void Apply()
    {
        var scene=SceneManager.GetActiveScene();if(scene.name!="SampleScene")throw new System.Exception("Abre SampleScene antes de aplicar cambios.");
        var roots=scene.GetRootGameObjects();var building=roots.FirstOrDefault(x=>x.name.StartsWith("Pabellón ESIS"));if(building==null)throw new System.Exception("No se encontró el pabellón.");
        int count=0;
        foreach(var f in building.GetComponentsInChildren<ESISFixture>(true))
        {
            var data=new SerializedObject(f);data.FindProperty("lit").boolValue=false;data.ApplyModifiedPropertiesWithoutUndo();f.SetLit(false);count++;
        }
        foreach(var s in building.GetComponentsInChildren<ESISLightSwitch>(true))
        {
            var c=s.GetComponent<BoxCollider>();if(c!=null){c.size=new Vector3(.30f,.36f,.14f);c.center=new Vector3(0,0,.055f);}
        }
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.055f,.060f,.075f);RenderSettings.ambientIntensity=1f;
        RenderSettings.skybox=null;RenderSettings.sun=null;RenderSettings.reflectionIntensity=.01f;
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.26f;RenderSettings.fogColor=new Color(.002f,.003f,.006f);
        LightmapSettings.lightmaps=new LightmapData[0];
        foreach(var renderer in building.GetComponentsInChildren<Renderer>(true))renderer.lightmapIndex=-1;
        foreach(var light in building.GetComponentsInChildren<Light>(true))if(light.type==LightType.Directional)light.enabled=false;
        var controller=building.GetComponentInChildren<FirstPersonMapController>(true);
        if(controller!=null){var settings=new SerializedObject(controller);settings.FindProperty("switchReach").floatValue=2.25f;settings.ApplyModifiedPropertiesWithoutUndo();}
        if(controller!=null)foreach(var light in controller.GetComponentsInChildren<Light>(true))
        {light.intensity=3.5f;light.range=13f;light.spotAngle=54f;light.innerSpotAngle=27f;light.shadows=LightShadows.Soft;}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        PrefabUtility.SaveAsPrefabAsset(building,"Assets/Map/Pabellon/PabellonESIS.prefab");AssetDatabase.SaveAssets();
        File.WriteAllText("ESIS_resultado_audio_visibilidad.txt","Escena: "+scene.name+"\nLuminarias inicialmente apagadas: "+count+"\nNiebla oscura exponencial: .26\nLuz ambiente: .055/.060/.075\n");
        Debug.Log("ESIS: luces iniciales apagadas y visibilidad nocturna guardadas. Focos="+count);
    }
}
