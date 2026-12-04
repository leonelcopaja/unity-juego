using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class ESISInteriorRevision
{
    const float ExpandX=1.38f,ExpandZ=1.20f;
    const string ExpansionMark="Ampliación y terror - diciembre 2026";
    const string HorrorOut=Out+"/Terror";
    struct DoorOpening {public Transform marker;public float width,height;public string label;}
    static readonly List<DoorOpening> openings=new List<DoorOpening>();
    static Vector3 Expanded(Vector3 p)=>V(p.x*ExpandX,p.y,p.z*ExpandZ);

    static void LoadExpansion()
    {
        if(SceneManager.GetActiveScene().path!=ScenePath)EditorSceneManager.OpenScene(ScenePath);
        root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("Pabellón ESIS")).transform;
        levels=root.Cast<Transform>().Where(t=>t.name.StartsWith("Nivel ")).OrderBy(t=>t.position.y).ToArray();
        mats.Clear();foreach(var dir in new[]{Base+"/Acabados",Out})foreach(var p in Directory.GetFiles(dir,"*.mat"))mats[Path.GetFileNameWithoutExtension(p)]=AssetDatabase.LoadAssetAtPath<Material>(p);
    }
    [MenuItem("ESIS Horror/Ampliar espacios y añadir terror")]
    public static void ExpandAndHaunt()
    {
        LoadExpansion();
        if(root.Find(ExpansionMark)!=null){CheckHorror();return;}
        string backup="Respaldo_antes_ampliacion_2026-12-04";Directory.CreateDirectory(backup);
        foreach(var p in new[]{ScenePath,Base+"/PabellonESIS.prefab"})if(!File.Exists(backup+"/"+Path.GetFileName(p)))File.Copy(p,backup+"/"+Path.GetFileName(p));
        if(SceneManager.GetActiveScene().isDirty)EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),backup+"/Ediciones_previas.unity",true);
        if(PrefabUtility.IsPartOfPrefabInstance(root))PrefabUtility.UnpackPrefabInstance(root.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        Directory.CreateDirectory(HorrorOut);openings.Clear();
        foreach(var lv in levels)
        {
            var joins=lv.Find("Uniones y detalles de fotografías");
            foreach(var t in joins.Cast<Transform>().Where(t=>t.name.StartsWith("Ventana alta de ")||t.name.StartsWith("Dintel continuo de ")||new[]{"Marco de sobreluz","Montante de sobreluz","Marco ocre del banco","Dintel ocre del banco","Asiento de banco"}.Contains(t.name)).ToArray())Drop(t);
            foreach(var t in joins.Cast<Transform>().Where(t=>t.name.StartsWith("Encuentro continuo entre"))) {var s=t.localScale;s.z=t.name.Contains("laboratorios")?7.42f:7.47f;t.localScale=s;}
            // Extend the actual office volume to the stair enclosure, removing the unused strip.
            var office=lv.Cast<Transform>().First(t=>t.name=="Oficinas junto al ingreso"||t.name=="Sala de lectura y oficinas"||t.name=="Sala de estudio");
            var left=office.Cast<Transform>().Where(t=>t.name=="Muro lateral").OrderBy(t=>t.localPosition.x).First();left.localPosition=V(3.25f,H/2,-10.35f);left.localScale=V(.15f,H,6.7f);
            var back=office.Find("Muro de fondo");back.localPosition=V(7.375f,H/2,-13.7f);back.localScale=V(8.25f,H,.15f);
            var cap=joins.Find("Unión oficinas con fachada");cap.localPosition=V(7.375f,H/2,-13.94f);cap.localScale=V(8.4f,H,.4f);
            RebuildFront(office,3.25f,11.5f,-7f,new[]{10.35f},1.35f,false,false);
            foreach(var room in lv.Cast<Transform>().Where(t=>t.name.StartsWith("Laboratorio")||t.name.StartsWith("Aula")).ToArray())
            {
                var sides=room.Cast<Transform>().Where(t=>t.name=="Muro lateral").OrderBy(t=>t.localPosition.x).ToArray();
                float lo=sides[0].localPosition.x,hi=sides[1].localPosition.x;
                bool classroom=room.name.StartsWith("Aula");float z=classroom?6.25f:-6.3f;
                RebuildFront(room,lo,hi,z,new[]{lo+1.05f,hi-1.05f},1.15f,true,classroom);
                if(room.name=="Aula con desnivel")foreach(var grade in room.Cast<Transform>().Where(t=>t.name=="Grada de aula"))
                {grade.localPosition=V(grade.localPosition.x,grade.localPosition.y,10.5f);grade.localScale=V(grade.localScale.x,grade.localScale.y,6.1f);}
                // Two evenly spaced fixtures for the expanded teaching space.
                Drop(room.Find("Luminaria"));foreach(var l in room.GetComponentsInChildren<Light>())Drop(l.transform);
                Lamp(room,V(Mathf.Lerp(lo,hi,.27f),3.5f,classroom?10:-10));Lamp(room,V(Mathf.Lerp(lo,hi,.73f),3.5f,classroom?10:-10));
            }
        }
        Drop(levels[0].Find("UPS grande"));
        var ups=Room(levels[0],"UPS grande",R(1.3f,6.4f,6.25f,13.8f),true);
        foreach(var t in ups.Cast<Transform>().Where(t=>t.name.StartsWith("Muro")))if(t.localScale.y>3){t.localScale=V(t.localScale.x,H,t.localScale.z);t.localPosition=V(t.localPosition.x,H/2,t.localPosition.z);}
        RebuildFront(ups,1.3f,6.4f,6.25f,new[]{3.85f},1.35f,false,true);
        for(int i=0;i<3;i++)Box(ups,"Gabinete UPS",V(2.3f+i*1.45f,.9f,12.5f),V(.9f,1.8f,.85f),"Negro");
        RecenterAuditorium();
        // Replace every remaining room's decorative open leaf with a real hinged door.
        foreach(var lv in levels)foreach(var room in lv.Cast<Transform>().Where(t=>t.Find("Hoja abierta")!=null).ToArray())
        {
            var lintel=room.Find("Dintel");float center=lintel.localPosition.x,z=lintel.localPosition.z;
            Drop(room.Find("Hoja abierta"));AddOpening(room,center,z,1.35f,2.3f,room.name);
        }
        var stairOffice=levels[0].GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.StartsWith("Oficina pequeña"));
        if(stairOffice!=null){Drop(stairOffice.Find("Puerta abierta"));AddOpening(stairOffice,1.02f,0,1.55f,2.04f,"oficina bajo escalera");}
        // Scale architecture and furniture positions; retain the human scale of chairs and tables.
        var pieces=levels.SelectMany(t=>t.GetComponentsInChildren<Transform>()).Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToArray();
        foreach(var t in root.Cast<Transform>().ToArray())
        {
            if(t.GetComponent<FirstPersonMapController>()!=null||t.GetComponentInChildren<FirstPersonMapController>()!=null||t.GetComponent<Light>()!=null)continue;
            t.localPosition=Expanded(t.localPosition);t.localScale=Vector3.Scale(t.localScale,V(ExpandX,1,ExpandZ));
        }
        foreach(var t in pieces){float yaw=Mathf.Abs(Mathf.Sin(t.eulerAngles.y*Mathf.Deg2Rad));t.localScale=Vector3.Scale(t.localScale,yaw>.5f?V(1/ExpandZ,1,1/ExpandX):V(1/ExpandX,1,1/ExpandZ));}
        var player=root.GetComponentInChildren<FirstPersonMapController>().transform;player.position=Expanded(player.position);
        var mark=Group(root,ExpansionMark);BuildInteractiveDoors(mark);BuildHorrorLighting(mark);BuildBlood(mark);
        SaveExpansion();CheckHorror();CaptureExpandedViews();
        Debug.Log("ESIS ampliación terminada: 3 niveles, dos accesos por aula/laboratorio, puertas y terror.");
    }
    static void RebuildFront(Transform room,float lo,float hi,float z,float[] centers,float width,bool transom,bool north)
    {
        foreach(var t in room.Cast<Transform>().Where(t=>new[]{"Muro de entrada","Jamba","Dintel","Hoja abierta"}.Contains(t.name)).ToArray())Drop(t);
        var facade=Group(room,"Frente continuo y accesos");float start=lo;
        foreach(float c in centers)
        {
            FrontSegment(facade,start,c-width/2,z,transom);start=c+width/2;
            Box(facade,"Dintel unido al techo",V(c,(2.35f+H)/2,z),V(width,H-2.35f,.18f),"Marfil");
            AddOpening(room,c,z,width,2.3f,room.name);
        }
        FrontSegment(facade,start,hi,z,transom);
        if(transom)
        {
            float center=(lo+hi)/2,bw=Mathf.Min(3.3f,hi-lo-3.6f),bz=z+(north?-.28f:.28f);
            var bench=Group(room,"Banco mural elevado");
            foreach(float dx in new[]{-bw/2,bw/2})Box(bench,"Marco ocre del banco",V(center+dx,.86f,bz),V(.12f,1.72f,.38f),"OcreClaro");
            Box(bench,"Dintel ocre del banco",V(center,1.72f,bz),V(bw+.12f,.12f,.38f),"OcreClaro");
            Box(bench,"Asiento a 47 cm",V(center,.47f,bz),V(bw,.09f,.43f),"Zocalo");
            foreach(float dx in new[]{-bw*.34f,bw*.34f}){Box(bench,"Ménsula del asiento",V(center+dx,.34f,bz),V(.08f,.18f,.34f),"Grafito");}
        }
    }
    static void FrontSegment(Transform p,float a,float b,float z,bool glass)
    {
        if(b-a<.01f)return;float x=(a+b)/2,w=b-a;
        if(!glass){Box(p,"Paño de muro continuo",V(x,H/2,z),V(w,H,.18f),"Marfil");return;}
        Box(p,"Antepecho continuo",V(x,1.075f,z),V(w,2.15f,.18f),"Marfil");
        Box(p,"Sobreluz",V(x,2.55f,z),V(w,.8f,.04f),"VidrioTransparente");
        Box(p,"Viga superior continua",V(x,(2.95f+H)/2,z),V(w,H-2.95f,.18f),"Marfil");
        foreach(float y in new[]{2.15f,2.95f})Box(p,"Marco horizontal",V(x,y,z),V(w,.04f,.07f),"Aluminio",false);
        int divisions=Mathf.Max(1,Mathf.CeilToInt(w/.8f));for(int i=0;i<=divisions;i++)Box(p,"Montante",V(Mathf.Lerp(a,b,(float)i/divisions),2.55f,z),V(.035f,.8f,.07f),"Aluminio",false);
    }
    static void AddOpening(Transform p,float x,float z,float width,float height,string label)
    {
        var marker=Group(p,"Referencia de acceso");marker.localPosition=V(x,0,z);
        openings.Add(new DoorOpening{marker=marker,width=width,height=height,label=label});
        foreach(float dx in new[]{-width/2,width/2})Box(p,"Marco vertical ajustado",V(x+dx,height/2,z),V(.045f,height,.22f),"Madera");
        Box(p,"Marco superior ajustado",V(x,height+.025f,z),V(width+.045f,.05f,.22f),"Madera");
    }
    static void RecenterAuditorium()
    {
        var room=levels[0].Find("Gran auditorio - teatro universitario");
        RebuildFront(room,6.4f,19.7f,-1.4f,new[]{13.05f},1.8f,false,true);
        foreach(var t in room.Cast<Transform>().Where(t=>new[]{"Grada de butacas","Butaca","Acceso escalonado","Descanso del acceso al auditorio","Pasillo lateral escalonado"}.Contains(t.name)).ToArray())Drop(t);
        Drop(root.Find("Correcciones de fotografías - doble altura/Marco superior del auditorio"));
        seat=AssetDatabase.LoadAssetAtPath<GameObject>(Out+"/SillaLaboratorio.prefab");
        for(int row=0;row<10;row++)
        {
            float z=.1f+row*1.05f,y=(9-row)*.13f;
            foreach(float x in new[]{9.3f,16.8f})Box(room,"Grada a los lados del pasillo central",V(x,y/2,z),V(5.4f,Mathf.Max(.02f,y),1.05f),"Escenario");
            foreach(float x in new[]{7.7f,8.55f,9.4f,10.25f,11.1f,14.95f,15.8f,16.65f,17.5f,18.35f})
            {var s=Place(room,seat,V(x,y,z));s.name="Butaca";foreach(var mr in s.GetComponentsInChildren<Renderer>())if(mr.sharedMaterial==mats["Tapiz"])mr.sharedMaterial=mats["Butaca"];}
        }
        for(int j=0;j<8;j++)Box(room,"Acceso escalonado central",V(13.05f,(j+1)*.14625f/2,-.95f+j*.26f),V(2f,(j+1)*.14625f,.28f),"Baldosa");
        Box(room,"Descanso central",V(13.05f,.585f,1.30f),V(2,1.17f,.65f),"Baldosa");
        for(int row=2;row<10;row++){float y=(9-row)*.13f;Box(room,"Pasillo central escalonado",V(13.05f,y/2,.1f+row*1.05f),V(2,Mathf.Max(.02f,y),1.05f),"Baldosa");}
        for(int j=0;j<3;j++)Box(room,"Acceso al escenario",V(13.05f,(j+1)*.2067f/2,10.15f+j*.3f),V(2,(j+1)*.2067f,.32f),"Roble");
        Lamp(room,V(9,3.5f,4));Lamp(room,V(17,3.5f,4));Lamp(room,V(13,3.5f,11));
    }
    static void BuildInteractiveDoors(Transform parent)
    {
        var container=Group(parent,"Puertas interactivas");int i=0;
        foreach(var o in openings)
        {
            var a=o.marker.TransformPoint(V(-o.width/2,0,0));var b=o.marker.TransformPoint(V(o.width/2,0,0));float w=Vector3.Distance(a,b)-.075f;
            var hinge=Group(container,"Puerta "+(++i).ToString("00")+" · "+o.label);hinge.position=a+(b-a).normalized*.0375f;hinge.rotation=o.marker.rotation;
            var leaf=Group(hinge,"Hoja móvil");var door=hinge.gameObject.AddComponent<ESISDoor>();door.leaf=leaf;door.width=w;door.height=o.height;door.roomName=o.label;
            Box(leaf,"Hoja de madera",V(w/2,o.height/2,0),V(w,o.height-.04f,.075f),"Madera");
            // Narrow inset glass and metal handle, visible from either side.
            foreach(float side in new[]{-1f,1f})
            {
                Box(leaf,"Marco de mirilla",V(w*.66f,1.55f,side*.043f),V(.19f,.65f,.018f),"Grafito",false);
                Box(leaf,"Mirilla",V(w*.66f,1.55f,side*.055f),V(.13f,.57f,.009f),"VidrioTransparente",false);
                Box(leaf,"Manija",V(w-.15f,.99f,side*.09f),V(.16f,.035f,.09f),"Aluminio",false);
            }
            Drop(o.marker);
        }
        openings.Clear();
    }
    static void BuildHorrorLighting(Transform parent)
    {
        var player=root.GetComponentInChildren<FirstPersonMapController>();
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(l.GetComponentInParent<FirstPersonMapController>()==null)Object.DestroyImmediate(l);
        NewMaterial("FluorescenteTerror",new Color(.8f,.88f,.83f),false);mats["FluorescenteTerror"].EnableKeyword("_EMISSION");mats["FluorescenteTerror"].SetColor("_EmissionColor",new Color(.65f,.95f,.77f)*1.5f);
        // Additional rear corridor lamps fill the formerly unlit route around the patio.
        foreach(var lv in levels)foreach(float x in new[]{-11f,-5f,1f})Box(lv,"Luminaria",V(x,3.55f,5.4f),V(.8f,.05f,.18f),"FluorescenteTerror",false);
        var fixtures=root.GetComponentsInChildren<Transform>().Where(t=>t.name=="Luminaria").ToArray();int n=0;
        foreach(var t in fixtures)
        {
            t.GetComponent<Renderer>().sharedMaterial=mats["FluorescenteTerror"];
            var s=Group(parent,"Emisión desde foco "+n);s.position=t.position-Vector3.up*.045f;s.rotation=Quaternion.Euler(90,0,0);
            var light=s.gameObject.AddComponent<Light>();light.type=LightType.Spot;light.spotAngle=118;light.innerSpotAngle=85;light.range=8.5f;light.intensity=4.2f;light.color=new Color(.72f,.85f,.78f);light.shadows=LightShadows.None;
            var f=t.gameObject.AddComponent<ESISFixture>();f.source=light;f.emitter=t.GetComponent<Renderer>();f.brightness=4.2f;f.flickers=n%3==1;f.seed=173+n*29;f.emission=new Color(.65f,.95f,.77f)*1.5f;f.SetLit(true);n++;
        }
        var moon=Group(parent,"Luz lunar").gameObject.AddComponent<Light>();moon.type=LightType.Directional;moon.intensity=.12f;moon.color=new Color(.40f,.53f,.77f);moon.shadows=LightShadows.Soft;moon.transform.rotation=Quaternion.Euler(38,-25,0);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.055f,.068f,.092f);RenderSettings.skybox=null;RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.012f,.022f,.035f);RenderSettings.fogDensity=.012f;
        foreach(var c in root.GetComponentsInChildren<Camera>()){c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.006f,.011f,.025f);}
        foreach(var f in player.GetComponentsInChildren<Light>()){f.enabled=true;f.intensity=4.6f;f.range=17;f.spotAngle=58;f.innerSpotAngle=25;f.color=new Color(1,.92f,.8f);f.shadows=LightShadows.Soft;}
    }
    static void BuildBlood(Transform parent)
    {
        NewMaterial("SangreSeca",new Color(.24f,.008f,.014f,.92f),true);var mat=mats["SangreSeca"];mat.SetFloat("_Smoothness",.48f);
        var blood=Group(parent,"Rastros de sangre");var random=new System.Random(540);
        var places=new[]{V(2,0,-4.2f),V(-12,0,-4.7f),V(3.8f,0,5.2f),V(13,0,-2.3f),V(-13,H,5.3f),V(-4,H,-4.7f),V(-17.7f,H,5.8f),V(-5,2*H,5.2f),V(1,2*H,-4.7f)};
        for(int i=0;i<places.Length;i++)
        {
            var center=Expanded(places[i])+Vector3.up*.016f;
            for(int j=0;j<9;j++)
            {
                float radius=j==0?.45f:.025f+(float)random.NextDouble()*.12f;
                var pos=center+V(((float)random.NextDouble()-.5f)*1.4f,j*.0003f,((float)random.NextDouble()-.5f)*1.1f);
                BloodPatch(blood,"Mancha "+i+"-"+j,pos,Quaternion.Euler(90,0,0),radius,radius*.65f,random);
            }
        }
        // Wall drips stay on solid corridor panels, never floating in doorway openings.
        for(int f=0;f<3;f++)for(int k=0;k<6;k++)BloodPatch(blood,"Goteo mural",Expanded(V(-4.37f+(k-3)*.08f,f*H+1.0f,-6.197f)),Quaternion.identity,.025f,.18f+(float)random.NextDouble()*.3f,random);
    }
    static void BloodPatch(Transform p,string name,Vector3 position,Quaternion rotation,float rx,float ry,System.Random random)
    {
        int n=20;var vertices=new Vector3[n+1];var tris=new int[n*3];
        for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n,r=.7f+(float)random.NextDouble()*.4f;vertices[i+1]=V(Mathf.Cos(a)*rx*r,Mathf.Sin(a)*ry*r,0);tris[i*3]=0;tris[i*3+1]=i+1;tris[i*3+2]=(i+1)%n+1;}
        var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.triangles=tris;mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(HorrorOut+"/Rastro.asset"));
        var t=Group(p,name);t.position=position;t.rotation=rotation;t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=t.gameObject.AddComponent<MeshRenderer>();mr.sharedMaterial=mats["SangreSeca"];mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=true;
    }
    static void SaveExpansion()
    {
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());PrefabUtility.SaveAsPrefabAsset(root.gameObject,Base+"/PabellonESIS.prefab");AssetDatabase.SaveAssets();
    }
    [MenuItem("ESIS Horror/Ajustar acabados de ampliacion")]
    public static void PolishExpansion()
    {
        LoadExpansion();var mark=root.Find(ExpansionMark);if(mark==null)return;
        if(mark.Find("Accesos despejados") == null)
        {
            foreach(var lv in levels)foreach(var room in lv.Cast<Transform>().Where(t=>t.name.StartsWith("Laboratorio")))
            {
                var furniture=room.Cast<Transform>().First(t=>t.name.StartsWith("26 "));
                foreach(var t in furniture.Cast<Transform>()){var p=t.localPosition;p.z=-10.05f+(p.z+10.05f)*.92f-.35f;t.localPosition=p;}
            }
            Group(mark,"Accesos despejados");
        }
        var blood=mats["SangreSeca"];blood.SetFloat("_Surface",0);blood.SetFloat("_ZWrite",1);blood.SetFloat("_SrcBlend",1);blood.SetFloat("_DstBlend",0);blood.renderQueue=2001;blood.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");blood.DisableKeyword("_ALPHAPREMULTIPLY_ON");blood.SetOverrideTag("RenderType","Opaque");blood.SetColor("_BaseColor",new Color(.21f,.003f,.009f,1));blood.SetFloat("_Smoothness",.12f);blood.SetFloat("_EnvironmentReflections",0);blood.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");blood.SetFloat("_SpecularHighlights",0);blood.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");EditorUtility.SetDirty(blood);
        foreach(var t in mark.Find("Rastros de sangre").Cast<Transform>())if(t.name.StartsWith("Mancha"))t.rotation=Quaternion.Euler(-90,0,0);
        RenderSettings.reflectionIntensity=.06f;
        var glass=mats["VidrioTransparente"];glass.SetFloat("_Smoothness",.25f);glass.SetFloat("_EnvironmentReflections",0);glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");EditorUtility.SetDirty(glass);
        // Emission is kept bright enough to identify the physical source in a dark corridor.
        var glow=mats["FluorescenteTerror"];glow.EnableKeyword("_EMISSION");glow.SetColor("_EmissionColor",new Color(1.8f,2.2f,1.9f));EditorUtility.SetDirty(glow);
        foreach(var f in root.GetComponentsInChildren<ESISFixture>()){f.emission=new Color(1.8f,2.2f,1.9f);f.brightness=4.2f;f.SetLit(true);}
        AssetDatabase.SaveAssets();Physics.SyncTransforms();CheckHorror();SaveExpansion();
        EditorApplication.delayCall+=CaptureExpandedViews;
    }
    [MenuItem("ESIS Horror/Comprobar ampliacion y puertas")]
    public static void CheckHorror()
    {
        LoadExpansion();var report=new List<string>();void Check(string name,bool pass){report.Add((pass?"OK ":"ERROR ")+name);}
        Check("Tres pisos conservados",levels.Length==3);Check("Ampliación aplicada",root.Find(ExpansionMark)!=null);
        foreach(var lv in levels)foreach(var room in lv.Cast<Transform>().Where(t=>t.name.StartsWith("Laboratorio")||t.name.StartsWith("Aula")))
        {
            var ds=root.GetComponentsInChildren<ESISDoor>().Where(d=>d.roomName==room.name&&Mathf.Abs(d.transform.position.y-lv.position.y)<.1f).ToArray();
            Check(lv.name+" / "+room.name+" tiene dos puertas",ds.Length==2);
            var bank=room.Find("Banco mural elevado/Asiento a 47 cm");Check(room.name+" asiento elevado",bank!=null&&Mathf.Abs(bank.position.y-lv.position.y-.47f)<.01f);
        }
        var auditorium=root.GetComponentsInChildren<ESISDoor>().First(d=>d.roomName.StartsWith("Gran auditorio"));Check("Puerta del auditorio centrada",Mathf.Abs(auditorium.transform.TransformPoint(V(auditorium.width/2,0,0)).x-13.05f*ExpandX)<.02f);
        foreach(var f in root.GetComponentsInChildren<ESISFixture>()){Check("Foco alineado "+f.seed,Vector3.Distance(f.transform.position,f.source.transform.position)<.1f&&Vector3.Dot(f.source.transform.forward,Vector3.down)>.99f);f.SetLit(false);Check("Apagado de luz "+f.seed,!f.source.enabled);f.SetLit(true);}
        var test=new GameObject("Prueba temporal de circulación");var cc=test.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.32f;cc.center=V(0,.9f,0);cc.stepOffset=.38f;cc.slopeLimit=42;cc.skinWidth=.06f;cc.minMoveDistance=0;
        bool Walk(string label,List<Vector3> path)
        {
            cc.enabled=false;test.transform.position=path[0]+Vector3.up*.08f;cc.enabled=true;Physics.SyncTransforms();
            for(int k=1;k<path.Count;k++)
            {
                int ticks=0;for(;ticks<1000;ticks++){var delta=path[k]-test.transform.position;delta.y=0;if(delta.magnitude<.08f)break;cc.Move(Vector3.ClampMagnitude(delta,.045f)+Vector3.down*.045f);}
                for(int j=0;j<6;j++)cc.Move(Vector3.down*.04f);
                if(ticks>=1000||Mathf.Abs(test.transform.position.y-path[k].y)>.3f){report.Add("ERROR "+label+" punto "+k+" destino="+path[k]+" real="+test.transform.position);return false;}
            }
            report.Add("OK "+label);return true;
        }
        try
        {
            var doors=root.GetComponentsInChildren<ESISDoor>();
            foreach(var d in doors)
            {
                d.SetImmediate(false);Physics.SyncTransforms();var center=d.transform.TransformPoint(V(d.width/2,1.2f,0));
                Check("Puerta cerrada bloquea: "+d.name,Physics.Raycast(center-d.transform.forward*.4f,d.transform.forward,out var hit,.8f)&&hit.collider.GetComponentInParent<ESISDoor>()==d);
                d.SetImmediate(true);
            }
            Physics.SyncTransforms();
            foreach(var d in doors.Where(d=>d.roomName.StartsWith("Aula")||d.roomName.StartsWith("Laboratorio")))
            {
                var a=d.transform.TransformPoint(V(d.width/2,0,-.75f));var b=d.transform.TransformPoint(V(d.width/2,0,.75f));
                Walk("Cruzar "+d.name+" piso "+(Mathf.RoundToInt(d.transform.position.y/H)+1),new List<Vector3>{a,b});
            }
            for(int j=0;j<2;j++)for(int f=0;f<2;f++)
            {
                var stair=levels[f].Find("Escalera "+(j+1)+" - interior junto al ventanal");float width=(j==0?StairA:StairB).width;var path=new List<Vector3>{V(-width/4,0,-.7f)};
                for(int k=0;k<12;k++)path.Add(V(-width/4,(k+1)*H/24,(k+.5f)*4.75f/12));path.Add(V(-width/4,H/2,5.55f));path.Add(V(width/4,H/2,5.55f));
                for(int k=0;k<12;k++)path.Add(V(width/4,H/2+(k+1)*H/24,4.75f-(k+.5f)*4.75f/12));path.Add(V(width/4,H,-.7f));path=path.Select(p=>stair.TransformPoint(p)).ToList();
                Walk("Subir escalera "+(j+1)+" desde piso "+(f+1),path);path.Reverse();Walk("Bajar escalera "+(j+1)+" al piso "+(f+1),path);
            }
            Walk("Entrada a escalera principal",new[]{V(16.9f,0,-12.2f),V(16.9f,0,-5.4f),V(2.24f,0,-5.4f),V(2.24f,0,-6.2f)}.Select(Expanded).ToList());
            Walk("Rodear patio",new[]{V(4.9f,0,-4.8f),V(-14.2f,0,-4.8f),V(-14.2f,0,5.3f),V(4.9f,0,5.3f),V(4.9f,0,-4.8f)}.Select(Expanded).ToList());
            Walk("Auditorio: puerta centrada y escenario",new[]{V(13.05f,0,-2.3f),V(13.05f,0,-1.3f),V(13.05f,.14625f,-.95f),V(13.05f,1.17f,1.3f),V(13.05f,.91f,2.2f),V(13.05f,0,9.55f),V(13.05f,.62f,11.3f)}.Select(Expanded).ToList());
            for(int f=0;f<2;f++)Walk("Rampa zigzag piso "+(f+1),new[]{V(21.45f,H*f,-6.25f),V(21.45f,H*f,-5.2f),V(21.45f,H*f+H/2,12.7f),V(24,H*f+H/2,12.7f),V(24,H*(f+1),-5.5f),V(23,H*(f+1),-6.25f)}.Select(Expanded).ToList());
            foreach(var d in doors)d.SetImmediate(false);
        }
        finally{Object.DestroyImmediate(test);}
        File.WriteAllLines("ESIS_comprobacion_ampliacion.txt",report);Debug.Log("ESIS ampliación: "+report.Count(x=>x.StartsWith("ERROR"))+" fallos en "+report.Count+" comprobaciones.");
    }
    static void CaptureExpandedViews()
    {
        Directory.CreateDirectory("Vistas_ampliacion");var g=new GameObject("Cámara temporal de revisión");var cam=g.AddComponent<Camera>();cam.fieldOfView=70;cam.nearClipPlane=.05f;cam.farClipPlane=200;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.006f,.011f,.025f);var rt=new RenderTexture(1600,1000,24);cam.targetTexture=rt;
        var flashlight=g.AddComponent<Light>();flashlight.type=LightType.Spot;flashlight.spotAngle=62;flashlight.innerSpotAngle=28;flashlight.range=18;flashlight.intensity=4.6f;flashlight.color=new Color(1,.92f,.8f);flashlight.shadows=LightShadows.Soft;
        var views=new[]{("Pasillo_nocturno",V(2.5f,1.65f,-4.5f),V(-10,1.5f,-5.4f)),("Oficina_sin_hueco",V(6,1.65f,-5.5f),V(3.3f,1.5f,-7.5f)),("UPS_ampliado",V(3.85f,1.65f,4.8f),V(3.85f,1.5f,7.2f)),("Auditorio_acceso_centrado",V(13.05f,1.65f,-4.5f),V(13.05f,1.5f,-1.4f)),("Laboratorio_ampliado",V(-14.1f,2f,-7.3f),V(-8.3f,1.3f,-10.5f)),("Banco_y_dos_puertas",V(-10.5f,1.6f,-3.1f),V(-11.4f,1.5f,-6.3f)),("Fachadas_nocturnas",V(32,18,-35),V(0,5,0))};
        foreach(var v in views)
        {
            g.transform.position=Expanded(v.Item2);g.transform.LookAt(Expanded(v.Item3));cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("Vistas_ampliacion/"+v.Item1+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);RenderTexture.active=old;
        }
        cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(g);
    }
}
