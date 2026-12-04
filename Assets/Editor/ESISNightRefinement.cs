using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static partial class ESISInteriorRevision
{
    const string NightMark="Acabados nocturnos e interruptores";
    const float BalconyFront=-6.833f;
    const string NightAssets=Out+"/Noche";

    [MenuItem("ESIS Horror/Perfeccionar noche balcon e interruptores")]
    public static void RefineNight()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Detén Play para guardar los cambios.");
        LoadExpansion();Directory.CreateDirectory(NightAssets);string backup="Respaldo_antes_noche_manual";Directory.CreateDirectory(backup);
        if(!File.Exists(backup+"/SampleScene.unity"))EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),backup+"/SampleScene.unity",true);
        if(!File.Exists(backup+"/PabellonESIS.prefab"))File.Copy(Base+"/PabellonESIS.prefab",backup+"/PabellonESIS.prefab");
        var revision=root.Find(NightMark);if(revision==null)revision=Group(root,NightMark);
        MakeNightMaterials();
        if(revision.Find("Balcón y mobiliario completados")==null)
        {
            ExtendBalcony();
            foreach(var lv in levels)foreach(var room in lv.Cast<Transform>().Where(t=>t.name.StartsWith("Aula")||t.name.StartsWith("Laboratorio")))DetailRoom(room,revision);
            Group(revision,"Balcón y mobiliario completados");
        }
        ConfigureManualLights(revision);ConfigureNightAppearance();
        Physics.SyncTransforms();CheckHorror();ValidateNight();SaveExpansion();
        EditorApplication.delayCall+=CaptureNightViews;
        Debug.Log("ESIS: noche sin sol, interruptores manuales, balcón extendido y proyectores guardados.");
    }
    static void MakeNightMaterials()
    {
        NewMaterial("EnlucidoNoche",new Color(.76f,.74f,.67f),false);
        NewMaterial("RobleConVeta",new Color(.50f,.28f,.12f),false);
        NewMaterial("CristalExteriorNoche",new Color(.055f,.10f,.125f),false);
        NewMaterial("CarcasaProyector",new Color(.48f,.49f,.46f),false);
        NewMaterial("LenteProyector",new Color(.065f,.12f,.16f),false);
        NewMaterial("InterruptorPlastico",new Color(.68f,.66f,.58f),false);
        NewMaterial("DifusorNoche",Color.white,false);
        mats["DifusorNoche"].shader=Shader.Find("Universal Render Pipeline/Unlit");mats["DifusorNoche"].SetColor("_BaseColor",new Color(.92f,.97f,.94f));
        mats["CristalExteriorNoche"].SetFloat("_Smoothness",.3f);mats["CristalExteriorNoche"].SetFloat("_Metallic",.12f);
        foreach(string key in new[]{"EnlucidoNoche","RobleConVeta"})
        {
            string path=NightAssets+"/"+key+".asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(texture==null)
            {
                texture=new Texture2D(128,128,TextureFormat.RGB24,true){name=key,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};var random=new System.Random(179);
                for(int y=0;y<128;y++)for(int x=0;x<128;x++)
                {float v=key=="EnlucidoNoche"?.92f+(float)random.NextDouble()*.08f:.65f+.25f*Mathf.PerlinNoise(x*.035f,y*.52f)+.08f*Mathf.Sin(y*.7f+x*.08f);texture.SetPixel(x,y,new Color(v,v,v));}
                texture.Apply();AssetDatabase.CreateAsset(texture,path);
            }
            mats[key].SetTexture("_BaseMap",texture);mats[key].SetFloat("_Smoothness",.12f);EditorUtility.SetDirty(mats[key]);
        }
        MakeTileMaterial();mats["LosetaFotos"].SetFloat("_Smoothness",.16f);
        foreach(var mat in mats.Values)if(mat!=null&&mat.name.Contains("Noche"))EditorUtility.SetDirty(mat);
    }
    static void ExtendBalcony()
    {
        var balcony=root.Find("Correcciones de fotografías - doble altura/Balcón del segundo piso sobre ingreso");
        foreach(var t in balcony.Cast<Transform>().Where(t=>t.name=="Frente blanco de balcón"||t.name=="Pasamanos"||t.name=="Poste").ToArray())Drop(t);
        var edges=new[]{(V(EntryVoid.xMin,H,BalconyFront),V(EntryVoid.xMax,H,BalconyFront)),(V(EntryVoid.xMax,H,BalconyFront),V(EntryVoid.xMax,H,EntryVoid.yMin)),(V(EntryVoid.xMin,H,BalconyFront),V(EntryVoid.xMin,H,-7))};
        foreach(var edge in edges)
        {
            Rail(balcony,edge.Item1,edge.Item2);var a=edge.Item1;var b=edge.Item2;
            Box(balcony,"Frente blanco de balcón",(a+b)/2-Vector3.up*.21f,V(Mathf.Max(.18f,Mathf.Abs(a.x-b.x)),.5f,Mathf.Max(.18f,Mathf.Abs(a.z-b.z))),"Blanco");
        }
        var g=Group(levels[1],"Extensión de losa hasta Z -6.833");
        var r=Rect.MinMaxRect(EntryVoid.xMin,BalconyFront,EntryVoid.xMax,EntryVoid.yMax+.02f);
        Box(g,"Losa continua del balcón",V(r.center.x,-.12f,r.center.y),V(r.width,.24f,r.height),"Baldosa");
        TiledSurface(g,r,.012f,"Loseta nueva del balcón");
        // The fascia, slab and railing now share the same perimeter.
    }
    static void TiledSurface(Transform p,Rect rect,float y,string name)
    {
        var mesh=new Mesh{name=name};mesh.vertices=new[]{V(rect.xMin,y,rect.yMin),V(rect.xMin,y,rect.yMax),V(rect.xMax,y,rect.yMax),V(rect.xMax,y,rect.yMin)};
        mesh.uv=mesh.vertices.Select(v=>{var w=p.TransformPoint(v);return new Vector2(w.x/.65f,w.z/.65f);}).ToArray();mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(NightAssets+"/Losetas.asset"));
        var go=Group(p,name);go.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=mats["LosetaFotos"];renderer.shadowCastingMode=ShadowCastingMode.Off;
    }
    static void DetailRoom(Transform room,Transform revision)
    {
        var sides=room.Cast<Transform>().Where(t=>t.name=="Muro lateral").OrderBy(t=>t.localPosition.x).ToArray();float lo=sides[0].localPosition.x,hi=sides[1].localPosition.x;
        bool lab=room.name.StartsWith("Laboratorio");float zmin=lab?-13.8f:6.25f,zmax=13.8f;if(lab)zmax=-6.3f;
        var details=Group(room,"Acabados y losetas");var r=Rect.MinMaxRect(lo+.09f,zmin+.10f,hi-.09f,zmax-.1f);TiledSurface(details,r,.014f,"Losetas cerámicas de aula");
        foreach(var grade in room.Cast<Transform>().Where(t=>t.name=="Grada de aula"))
        {var p=grade.localPosition;var s=grade.localScale;TiledSurface(details,Rect.MinMaxRect(p.x-s.x/2,p.z-s.z/2,p.x+s.x/2,p.z+s.z/2),p.y+s.y/2+.012f,"Loseta de grada");}
        foreach(float x in new[]{lo+.085f,hi-.085f})Box(details,"Zócalo perimetral",V(x,.055f,(zmin+zmax)/2),V(.025f,.11f,zmax-zmin-.1f),"Zocalo",false);
        Box(details,"Zócalo de fondo",V((lo+hi)/2,.055f,lab?zmin+.09f:zmax-.09f),V(hi-lo-.1f,.11f,.025f),"Zocalo",false);
        var board=room.Find("Pizarra orientada según el croquis");
        if(board!=null)
        {
            float z=board.localPosition.z,w=board.localScale.z;
            foreach(float dy in new[]{-.6f,.6f})Box(details,"Borde de pizarra",V(hi-.16f,1.85f+dy,z),V(.08f,.035f,w+.08f),"Aluminio",false);
            Box(details,"Bandeja de plumones",V(hi-.24f,1.22f,z),V(.25f,.025f,w),"Aluminio",false);
            for(int i=0;i<3;i++)Box(details,"Plumón",V(hi-.28f,1.25f,z-.5f+i*.16f),V(.025f,.025f,.13f),i==1?"Cortina":"Grafito",false);
            Box(details,"Borrador",V(hi-.26f,1.27f,z+.65f),V(.08f,.06f,.16f),"Negro",false);
        }
        // Real-scale ceiling-mounted projector, facing the teaching wall (+X).
        var projector=Group(revision,"Proyector · "+room.name+" · "+room.parent.name);
        projector.position=room.TransformPoint(V(Mathf.Lerp(lo,hi,.60f),3.17f,(zmin+zmax)/2));
        Box(projector,"Base atornillada al techo",V(0,.63f,0),V(.20f,.05f,.20f),"Aluminio",false);
        Box(projector,"Soporte del proyector",V(0,.35f,0),V(.05f,.55f,.05f),"Grafito",false);
        Box(projector,"Carcasa",Vector3.zero,V(.40f,.17f,.34f),"CarcasaProyector",false);
        Box(projector,"Panel frontal",V(.205f,0,0),V(.018f,.13f,.31f),"Grafito",false);
        var lens=GameObject.CreatePrimitive(PrimitiveType.Cylinder);lens.name="Lente óptica";lens.transform.SetParent(projector,false);lens.transform.localPosition=V(.225f,0,-.075f);lens.transform.localRotation=Quaternion.Euler(0,0,90);lens.transform.localScale=V(.095f,.03f,.095f);lens.GetComponent<Renderer>().sharedMaterial=mats["LenteProyector"];Object.DestroyImmediate(lens.GetComponent<Collider>());
        for(int i=0;i<6;i++)Box(projector,"Rejilla de ventilación",V(-.13f+i*.045f,0,.174f),V(.018f,.09f,.008f),"Grafito",false);
        Box(projector,"Canaleta del cable",V(-.10f,.34f,.02f),V(.025f,.65f,.025f),"Negro",false);
        // Small classroom props add scale without obstructing the new circulation aisles.
        var table=room.Find("Mesa docente");if(table!=null)
        {
            foreach(float dx in new[]{-.13f,.13f})foreach(float dz in new[]{-.40f,.40f})Box(details,"Pata de mesa docente",table.localPosition+V(dx,-.39f,dz),V(.035f,.72f,.035f),"Marco");
            for(int j=0;j<3;j++)Box(details,"Cuaderno docente",table.localPosition+V(0,.055f+j*.018f,.1f),V(.28f,.015f,.23f),j==1?"Cortina":"Blanco",false);
        }
        var bin=GameObject.CreatePrimitive(PrimitiveType.Cylinder);bin.name="Papelera";bin.transform.SetParent(details,false);bin.transform.localPosition=V(hi-.4f,.22f,lab?zmin+.5f:zmax-.5f);bin.transform.localScale=V(.27f,.22f,.27f);bin.GetComponent<Renderer>().sharedMaterial=mats["Grafito"];
        foreach(var door in root.GetComponentsInChildren<ESISDoor>().Where(d=>d.roomName==room.name&&Mathf.Abs(d.transform.position.y-room.position.y)<.1f))
        {float x=room.InverseTransformPoint(door.transform.TransformPoint(V(door.width/2,0,0))).x;Box(details,"Placa del ambiente",V(x,2.60f,lab?zmax+.105f:zmin-.105f),V(1.0f,.20f,.016f),lab?"PlacaLABORATORIO":"PlacaAULA",false);}
    }
    static void ConfigureManualLights(Transform revision)
    {
        var fixtures=root.GetComponentsInChildren<ESISFixture>(true);
        var keep=new HashSet<Light>(fixtures.Select(f=>f.source).Where(l=>l!=null));
        foreach(var sceneRoot in SceneManager.GetActiveScene().GetRootGameObjects())foreach(var l in sceneRoot.GetComponentsInChildren<Light>(true))
        {
            if(keep.Contains(l)||l.GetComponentInParent<FirstPersonMapController>()!=null)continue;
            var extra=l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            if(extra!=null)Object.DestroyImmediate(extra);
            Object.DestroyImmediate(l);
        }
        RenderSettings.sun=null;LightmapSettings.lightmaps=Array.Empty<LightmapData>();
        foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))renderer.lightmapIndex=-1;
        foreach(var f in fixtures)
        {
            f.flickers=false;f.emitter.sharedMaterial=mats["DifusorNoche"];f.brightness=5.8f;
            f.source.color=new Color(.77f,.86f,.81f);f.source.type=LightType.Spot;f.source.transform.rotation=Quaternion.Euler(90,0,0);f.source.range=7.5f;f.source.spotAngle=115;f.source.innerSpotAngle=80;f.source.shadows=LightShadows.Soft;f.source.shadowCustomResolution=256;f.source.shadowBias=.035f;f.source.shadowNormalBias=.12f;f.source.shadowNearPlane=.12f;f.SetLit(true);
        }
        Drop(revision.Find("Interruptores"));var switches=Group(revision,"Interruptores");var assigned=new HashSet<ESISFixture>();
        foreach(var lv in levels)
        {
            foreach(var room in lv.Cast<Transform>())
            {
                var circuit=room.GetComponentsInChildren<ESISFixture>(true);if(circuit.Length==0)continue;
                var doors=root.GetComponentsInChildren<ESISDoor>().Where(d=>d.roomName==room.name&&Mathf.Abs(d.transform.position.y-lv.position.y)<.1f).ToArray();
                if(doors.Length==0)continue;
                foreach(var f in circuit)assigned.Add(f);
                foreach(var d in doors)
                {
                    bool south=room.name.StartsWith("Laboratorio")||room.name=="Oficinas junto al ingreso"||room.name=="Sala de lectura y oficinas"||room.name=="Sala de estudio"||room.name=="Baños";
                    // Exterior-facing switch sits on the solid jamb beside the handle side.
                    var pos=d.transform.TransformPoint(V(d.width+.19f,1.30f,south?.17f:-.17f));
                    AddSwitch(switches,pos,Quaternion.Euler(0,south?0:180,0),circuit,"luces de "+room.name);
                }
            }
            var gallery=lv.GetComponentsInChildren<ESISFixture>(true).Where(f=>!assigned.Contains(f)).ToArray();foreach(var f in gallery)assigned.Add(f);
            if(gallery.Length>0)AddSwitch(switches,lv.TransformPoint(V(11.3f,1.3f,-6.83f)),Quaternion.identity,gallery,"pasillos · piso "+(Array.IndexOf(levels,lv)+1));
        }
        // Outside lamps use actual posts, directed at the walkway; no sun substitute.
        Drop(revision.Find("Alumbrado exterior"));var outside=Group(revision,"Alumbrado exterior");var outdoorFixtures=new List<ESISFixture>();
        foreach(var p in new[]{V(-12,0,-17),V(4,0,-17),V(18,0,-17),V(27,0,5)})
        {
            var pole=Group(outside,"Farola de acceso");pole.position=Expanded(p);
            Box(pole,"Poste",V(0,2.15f,0),V(.09f,4.3f,.09f),"Grafito");Box(pole,"Base",V(0,.12f,0),V(.35f,.24f,.35f),"Hormigon");Box(pole,"Carcasa de farola",V(0,4.25f,0),V(.6f,.12f,.35f),"Grafito",false);
            var diffuser=Box(pole,"Difusor",V(0,4.18f,0),V(.52f,.025f,.29f),"DifusorNoche",false);var f=diffuser.AddComponent<ESISFixture>();f.emitter=diffuser.GetComponent<Renderer>();
            var l=Group(outside,"Luz de farola").gameObject.AddComponent<Light>();l.transform.position=pole.position+V(0,4.12f,0);l.transform.rotation=Quaternion.Euler(90,0,0);l.type=LightType.Spot;l.range=11;l.spotAngle=115;l.innerSpotAngle=85;l.color=new Color(.83f,.83f,.70f);l.shadows=LightShadows.Soft;l.shadowCustomResolution=256;f.source=l;f.brightness=6;f.SetLit(true);outdoorFixtures.Add(f);
        }
        AddSwitch(switches,Expanded(V(17.8f,1.3f,-6.98f)),Quaternion.Euler(0,180,0),outdoorFixtures.ToArray(),"alumbrado exterior");
        foreach(var flashlight in root.GetComponentInChildren<FirstPersonMapController>().GetComponentsInChildren<Light>()){flashlight.enabled=true;flashlight.intensity=3.6f;flashlight.range=15;flashlight.spotAngle=64;flashlight.innerSpotAngle=30;flashlight.shadowBias=.03f;flashlight.shadowNormalBias=.1f;}
        foreach(var light in root.GetComponentsInChildren<Light>(true))
        {
            var data=light.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();if(data==null)data=light.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            var serialized=new SerializedObject(data);serialized.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=light.GetComponentInParent<FirstPersonMapController>()!=null?2:0;serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        string rp="Assets/Settings/PC_RPAsset.asset";if(!File.Exists("Respaldo_antes_noche_manual/PC_RPAsset.asset"))File.Copy(rp,"Respaldo_antes_noche_manual/PC_RPAsset.asset");
        var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(rp);var settings=new SerializedObject(pipeline);settings.FindProperty("m_AdditionalLightsShadowmapResolution").intValue=4096;settings.FindProperty("m_ShadowDistance").floatValue=35;settings.ApplyModifiedPropertiesWithoutUndo();
    }
    static void AddSwitch(Transform p,Vector3 position,Quaternion rotation,ESISFixture[] fixtures,string label)
    {
        var t=Group(p,"Interruptor · "+label);t.position=position;t.rotation=rotation;
        var s=t.gameObject.AddComponent<ESISLightSwitch>();s.circuitName=label;s.fixtures=fixtures;
        Box(t,"Placa del interruptor",Vector3.zero,V(.16f,.23f,.045f),"InterruptorPlastico");
        var rocker=Group(t,"Tecla");rocker.localPosition=V(0,0,.035f);Box(rocker,"Pulsador",Vector3.zero,V(.085f,.14f,.035f),"Blanco");s.rocker=rocker;
        // Larger invisible hit surface makes it easy to aim without changing its visible size.
        var c=t.gameObject.AddComponent<BoxCollider>();c.center=V(0,0,.02f);c.size=V(.25f,.30f,.10f);
    }
    static void ConfigureNightAppearance()
    {
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.27f,.29f,.33f);RenderSettings.ambientIntensity=1;RenderSettings.skybox=null;RenderSettings.sun=null;RenderSettings.reflectionIntensity=.025f;RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.009f;RenderSettings.fogColor=new Color(.009f,.016f,.028f);
        foreach(var c in root.GetComponentsInChildren<Camera>()){c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.004f,.008f,.018f);}
        foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            var list=renderer.sharedMaterials;bool changed=false;
            for(int i=0;i<list.Length;i++)
            {
                if(list[i]==mats["Espejo"]){list[i]=mats["CristalExteriorNoche"];changed=true;}
                else if(list[i]==mats["Marfil"]){list[i]=mats["EnlucidoNoche"];changed=true;}
                else if(list[i]==mats["Roble"]){list[i]=mats["RobleConVeta"];changed=true;}
            }
            if(changed)renderer.sharedMaterials=list;
            if(list.Contains(mats["VidrioTransparente"]))renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
    [MenuItem("ESIS Horror/Verificar noche manual")]
    public static void ValidateNight()
    {
        LoadExpansion();var report=new List<string>();void Check(string text,bool pass){report.Add((pass?"OK ":"ERROR ")+text);}
        Check("Sin luces direccionales de sol",root.GetComponentsInChildren<Light>(true).All(l=>l.type!=LightType.Directional));
        Check("Suelo extendido hasta el frente del balcón",Physics.Raycast(Expanded(V(14.5f,H+.5f,-6.65f)),Vector3.down,out var floor,.8f)&&Mathf.Abs(floor.point.y-H)<.06f);
        Check("Doble altura conservada delante del balcón",!Physics.Raycast(Expanded(V(14.5f,H+.1f,-9f)),Vector3.down,.5f));
        Check("Doce proyectores en aulas y laboratorios",root.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("Proyector ·"))==12);
        var fixtures=root.GetComponentsInChildren<ESISFixture>(true);var switches=root.GetComponentsInChildren<ESISLightSwitch>(true);
        Check("Todos los focos tienen interruptor",fixtures.All(f=>switches.Any(s=>s.fixtures.Contains(f))));
        Check("Sin parpadeos automáticos",fixtures.All(f=>!f.flickers));
        foreach(var s in switches)
        {foreach(var f in s.fixtures)f.SetLit(true);s.Toggle();Check(s.name+": apagar",s.fixtures.All(f=>!f.IsLit&&!f.source.enabled));s.Toggle();Check(s.name+": encender",s.fixtures.All(f=>f.IsLit&&f.source.enabled));}
        File.WriteAllLines("ESIS_validacion_noche.txt",report);Debug.Log("ESIS noche manual: "+report.Count(x=>x.StartsWith("ERROR"))+" errores.");
    }
    static void CaptureNightViews()
    {
        LoadExpansion();Directory.CreateDirectory("Vistas_noche");var g=new GameObject("Cámara temporal nocturna");var cam=g.AddComponent<Camera>();cam.fieldOfView=68;cam.nearClipPlane=.05f;cam.farClipPlane=200;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.004f,.008f,.018f);var rt=new RenderTexture(1600,1000,24);cam.targetTexture=rt;
        var views=new[]{("Balcon_y_losa",V(18.6f,6.9f,-9.8f),V(13.8f,3.5f,-5.8f)),("Entrada_sin_sol",V(16.2f,1.65f,-12.5f),V(13,2.5f,-4)),("Aula_con_proyector",V(-14.1f,1.8f,7.2f),V(-7.5f,2,10)),("Laboratorio_equipado",V(-14.1f,1.8f,-7.2f),V(-8.3f,2,-10.5f)),("Pasillo_noche",V(2.5f,1.65f,-4.5f),V(-10,1.5f,-5.4f)),("Fachada_noche",V(30,15,-31),V(2,4,0))};
        foreach(var v in views)
        {g.transform.position=Expanded(v.Item2);g.transform.LookAt(Expanded(v.Item3));cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("Vistas_noche/"+v.Item1+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);RenderTexture.active=old;}
        cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(g);
    }
}
