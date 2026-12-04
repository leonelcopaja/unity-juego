using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Targeted revision of the existing pavilion. Facades, ramp and menu are retained.
[InitializeOnLoad]
public static partial class ESISInteriorRevision
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string Base = "Assets/Map/Pabellon";
    const string Out = Base + "/RevisionInterior";
    const float H = 3.85f;
    static readonly Rect Court = Rect.MinMaxRect(-12.7f,-1.9f,3.1f,4.5f);
    static readonly Rect StairA = Rect.MinMaxRect(-.79f,-14f,3.25f,-6.65f);
    static readonly Rect StairB = Rect.MinMaxRect(-20f,6.65f,-15.6f,14f);
    static Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static GameObject desk, pc, seat;
    static Transform root;
    static Transform[] levels;

    static ESISInteriorRevision() { EditorApplication.delayCall += ConsumeRequest; }
    static void ConsumeRequest()
    {
        if (!File.Exists("Temp/ESISInterior.request")) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) { EditorApplication.delayCall += ConsumeRequest; return; }
        string operation=File.ReadAllText("Temp/ESISInterior.request").Trim();
        File.Delete("Temp/ESISInterior.request");
        try { if(operation=="night") RefineNight(); else if(operation=="check_night") ValidateNight(); else if(operation=="horror") ExpandAndHaunt(); else if(operation=="finish_horror") PolishExpansion(); else if(operation=="check_horror") CheckHorror(); else if(operation=="photos") ApplyPhotoCorrections(); else if(operation=="polish") Polish(); else Apply(); } catch (Exception ex) { File.WriteAllText("ESIS_revision_error.txt",ex.ToString()); Debug.LogException(ex); }
    }

    [MenuItem("ESIS Horror/Aplicar correccion de interiores y ventanales")]
    public static void Apply()
    {
        Directory.CreateDirectory(Out);
        AssetDatabase.Refresh();
        Directory.CreateDirectory("Respaldo_antes_interiores");
        foreach (var p in new[]{ScenePath,Base+"/PabellonESIS.prefab"})
        {
            string backup="Respaldo_antes_interiores/"+Path.GetFileName(p);
            if (!File.Exists(backup)) File.Copy(p,backup);
        }
        var scene=SceneManager.GetActiveScene();
        if(scene.path != ScenePath) scene=EditorSceneManager.OpenScene(ScenePath);
        // Save user scene edits in a separate recovery copy before touching geometry.
        if(scene.isDirty) EditorSceneManager.SaveScene(scene,"Respaldo_antes_interiores/Escena_con_ediciones.unity",true);
        root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("Pabellón ESIS")).transform;
        if(PrefabUtility.IsPartOfPrefabInstance(root)) PrefabUtility.UnpackPrefabInstance(root.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        if(root.Find("Revision interior 2026-12-03") != null) throw new InvalidOperationException("La revisión ya fue aplicada. Usa el respaldo para repetirla.");
        mats.Clear();
        foreach(var p in Directory.GetFiles(Base+"/Acabados","*.mat")) mats[Path.GetFileNameWithoutExtension(p)]=AssetDatabase.LoadAssetAtPath<Material>(p);
        NewMaterial("VidrioTransparente",new Color(.34f,.63f,.73f,.22f),true);
        NewMaterial("Cortina",new Color(.29f,.025f,.055f),false);
        NewMaterial("MaderaClara",new Color(.66f,.46f,.25f),false);
        levels=root.Cast<Transform>().Where(t=>t.name.StartsWith("Nivel ")).OrderBy(t=>t.position.y).ToArray();
        if(levels.Length!=3) throw new InvalidOperationException("Se esperaban tres niveles.");
        var enclosure=root.Find("Envolvente · Informática y Sistemas");
        Drop(enclosure.Find("Paño vertical intermedio"));
        Drop(root.Find("Cubiertas · terraza y foro a cielo abierto"));
        Drop(root.Find("Foro central · testero de tres paños"));
        foreach(var lv in levels)
        {
            foreach(var child in lv.Cast<Transform>().ToArray())
            {
                // Keep the detailed outside boundary mesh; replace the interior parts that conflict with the supplied plan.
                if(child.name.StartsWith("Cerramientos laterales")) { CutRearWindow(child); continue; }
                Drop(child);
            }
        }
        FurniturePrefabs();
        for(int i=0;i<3;i++)
        {
            var lv=levels[i];
            var structure=Group(lv,"Estructura y corredores");
            Floor(structure,i);
            if(i>0) RingRails(structure);
            for(int j=0;j<2;j++) Stairs(lv,j,i);
            foreach(float x in new[]{Court.xMin-.18f,Court.xMax+.18f})
                foreach(float z in new[]{Court.yMin-.18f,Court.yMax+.18f}) Box(structure,"Pilar de patio",V(x,H/2,z),V(.35f,H,.35f),"Crema");
            for(int j=0;j<4;j++) Lamp(structure,V(-10+j*7,3.25f,-4.8f));
            Lamp(structure,V(5,3.25f,2)); Lamp(structure,V(-14.3f,3.25f,2));
            if(i==0) FirstFloor(lv); else UpperFloor(lv,i);
        }
        GlassWall(enclosure,"Ventanales de escalera A - sin letras",-.79f,3.25f,-14.24f,12.42f);
        GlassWall(enclosure,"Ventanales de escalera B - sin letras",-20f,-15.6f,14.10f,11.96f);
        Box(enclosure,"Remate junto a ventanal posterior",V(-15.30f,5.775f,14.05f),V(.60f,11.55f,.23f),"Marfil");
        var roof=Group(root,"Cubiertas corregidas - patio abierto");
        RectFloor(roof,3*H,new[]{Court,R(6.4f,19.7f,-1.4f,13.7f)},"Blanco");
        var player=root.Find("Jugador - Primera persona");
        player.position=V(16.9f,.04f,-12.2f); player.rotation=Quaternion.Euler(0,-70,0);
        Group(root,"Revision interior 2026-12-03");
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene,ScenePath);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,Base+"/PabellonESIS.prefab");
        AssetDatabase.SaveAssets();
        ValidateMap();
        CaptureViews();
        var view=SceneView.lastActiveSceneView;
        if(view!=null){view.LookAt(V(1.2f,4,-10),Quaternion.Euler(18,145,0),12);view.Repaint();}
        Debug.Log("ESIS: interiores guardados, dos escaleras junto a ventanales, primer piso corregido. Ver ESIS_revision_validacion.txt.");
    }

    static void NewMaterial(string name,Color color,bool transparent)
    {
        string path=Out+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
        m.color=color;
        if(transparent)
        {
            m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite",0);m.SetInt("_Cull",0);m.SetFloat("_Smoothness",.74f);m.renderQueue=3000;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");
        }
        mats[name]=m;EditorUtility.SetDirty(m);
    }
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Transform Group(Transform p,string n){var g=new GameObject(n);g.transform.SetParent(p,false);return g.transform;}
    static void Drop(Transform t){if(t!=null)Object.DestroyImmediate(t.gameObject);}
    static GameObject Box(Transform p,string n,Vector3 at,Vector3 size,string mat,bool solid=true)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=at;g.transform.localScale=size;
        g.GetComponent<Renderer>().sharedMaterial=mats[mat];if(!solid)Object.DestroyImmediate(g.GetComponent<Collider>());return g;
    }
    static void Beam(Transform p,string n,Vector3 a,Vector3 b,float t,string mat="Aluminio",bool solid=false)
    {var g=Box(p,n,(a+b)/2,V(t,(b-a).magnitude,t),mat,solid);g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);}
    static void Rail(Transform p,Vector3 a,Vector3 b)
    {
        foreach(float h in new[]{.52f,.77f,1.05f}) Beam(p,"Pasamanos",a+Vector3.up*h,b+Vector3.up*h,.055f,"Aluminio",true);
        int count=Mathf.CeilToInt(Vector3.Distance(a,b)/1.25f);
        for(int j=0;j<=count;j++){var v=Vector3.Lerp(a,b,j/(float)count);Beam(p,"Poste",v,v+Vector3.up*1.05f,.055f);}
    }
    static void RectFloor(Transform p,float y,Rect[] holes,string mat="Baldosa")
    {
        var xs=new SortedSet<float>{-20,20};var zs=new SortedSet<float>{-14,14};
        foreach(var r in holes){xs.Add(r.xMin);xs.Add(r.xMax);zs.Add(r.yMin);zs.Add(r.yMax);}
        var xx=xs.ToArray();var zz=zs.ToArray();
        for(int x=0;x<xx.Length-1;x++)for(int z=0;z<zz.Length-1;z++)
        {
            float cx=(xx[x]+xx[x+1])/2,cz=(zz[z]+zz[z+1])/2;
            if(holes.Any(r=>r.Contains(new Vector2(cx,cz))))continue;
            Box(p,"Losa",V(cx,y-.12f,cz),V(xx[x+1]-xx[x],.24f,zz[z+1]-zz[z]),mat);
        }
    }
    static void Floor(Transform p,int level)
    {RectFloor(p,0,level==0?new Rect[0]:new[]{Court,StairA,StairB});if(level==0)Box(p,"Patio central sin techo",V(Court.center.x,.012f,Court.center.y),V(Court.width,.024f,Court.height),"Pavimento");}
    static void RingRails(Transform p)
    {
        var r=Court;Vector3[] corners={V(r.xMin,0,r.yMin),V(r.xMax,0,r.yMin),V(r.xMax,0,r.yMax),V(r.xMin,0,r.yMax)};
        for(int j=0;j<4;j++){
            Rail(p,corners[j],corners[(j+1)%4]);
            var a=corners[j];var b=corners[(j+1)%4];var c=(a+b)/2-Vector3.up*.15f;
            Box(p,"Franja ocre de galería",c,V(Mathf.Max(.12f,Mathf.Abs(a.x-b.x)),.42f,Mathf.Max(.12f,Mathf.Abs(a.z-b.z))),"Ocre");
        }
    }
    static void GlassWall(Transform p,string name,float a,float b,float z,float height)
    {
        var g=Group(p,name);float outward=z<0?-.05f:.05f;
        Box(g,"Vidrio transparente visible desde el interior",V((a+b)/2,height/2,z),V(b-a,height,.045f),"VidrioTransparente");
        for(float x=a;x<=b+.01f;x+=(b-a)/3)Box(g,"Montante",V(x,height/2,z+outward),V(.055f,height,.07f),"Aluminio",false);
        for(float y=0;y<height;y+=H/2)Box(g,"Travesaño",V((a+b)/2,y,z),V(b-a,.045f,.07f),"Aluminio",false);
        foreach(float x in new[]{a,b})Box(g,"Marco ocre",V(x,height/2,z),V(.12f,height,.22f),"Ocre");
        Box(g,"Coronación sin letrero",V((a+b)/2,height-.14f,z),V(b-a,.28f,.22f),"Ocre");
    }
    static void CutRearWindow(Transform boundary)
    {
        // Existing geometry is combined: remove only rear-wall triangles inside the new stair glazing.
        foreach(var mf in boundary.GetComponentsInChildren<MeshFilter>())mf.sharedMesh=CutMesh(mf.sharedMesh,boundary.name+"-"+boundary.parent.name+"-visual");
        foreach(var mc in boundary.GetComponentsInChildren<MeshCollider>())mc.sharedMesh=CutMesh(mc.sharedMesh,boundary.name+"-"+boundary.parent.name+"-colision");
    }
    static Mesh CutMesh(Mesh original,string name)
    {
        var m=Object.Instantiate(original);var v=m.vertices;
        for(int s=0;s<m.subMeshCount;s++)
        {
            var input=m.GetTriangles(s);var kept=new List<int>();
            for(int j=0;j<input.Length;j+=3)
            {
                var a=v[input[j]];var b=v[input[j+1]];var c=v[input[j+2]];
                if(Mathf.Min(a.z,b.z,c.z)>13.75f && (a.x+b.x+c.x)/3 < -15.1f)continue;
                kept.Add(input[j]);kept.Add(input[j+1]);kept.Add(input[j+2]);
            }
            m.SetTriangles(kept,s);
        }
        string path=Out+"/"+name+".asset";AssetDatabase.CreateAsset(m,path);return m;
    }
    static void Stairs(Transform lv,int index,int level)
    {
        var r=index==0?StairA:StairB;var g=Group(lv,"Escalera "+(index+1)+" - interior junto al ventanal");
        // Local +Z points toward the glass landing for both stairwells.
        g.localPosition=V(r.center.x,0,index==0?r.yMax:r.yMin);g.localRotation=Quaternion.Euler(0,index==0?180:0,0);
        float width=r.width,run=4.75f,landing=1.65f,w=(width-.28f)/2;
        if(level<2)
        {
            for(int j=0;j<12;j++)
            {
                float rise=H/24,depth=run/12;
                Box(g,"Peldaño de subida",V(-width/4,(j+1)*rise-.10f,(j+.5f)*depth),V(w,.20f,depth+.008f),"Baldosa");
                Box(g,"Peldaño de retorno",V(width/4,H/2+(j+1)*rise-.10f,run-(j+.5f)*depth),V(w,.20f,depth+.008f),"Baldosa");
            }
            Box(g,"Descanso frente al vidrio",V(0,H/2-.12f,run+landing/2),V(width,.24f,landing),"Baldosa");
            foreach(float x in new[]{-width/2+.08f,-.10f})Rail(g,V(x,0,0),V(x,H/2,run));
            foreach(float x in new[]{.10f,width/2-.08f})Rail(g,V(x,H/2,run),V(x,H,0));
            Rail(g,V(-width/2,H/2,run+landing),V(width/2,H/2,run+landing));
        }
        foreach(float x in new[]{-width/2,width/2})Rail(g,V(x,0,0),V(x,0,run+landing));
        if(level==2)Rail(g,V(-width/2,0,0),V(-.1f,0,0));
        // Full-width arrival apron belongs to the surrounding floor outside the shaft.
        if(index==0 && level==0) UnderStairOffice(g,width,run);
        Lamp(g,V(0,3.3f,3.2f));
    }
    static void UnderStairOffice(Transform g,float width,float run)
    {
        var o=Group(g,"Oficina pequeña bajo el retorno - solo primer piso");
        float x=width/4;
        Box(o,"Muro posterior",V(x,1.12f,3.0f),V(width/2-.2f,2.24f,.12f),"Marfil");
        foreach(float sx in new[]{.12f,width/2-.08f})Box(o,"Muro lateral",V(sx,1.12f,1.45f),V(.12f,2.24f,3.05f),"Marfil");
        // Door faces the corridor, with a passable aperture.
        Box(o,"Dintel",V(x,2.15f,-.03f),V(width/2-.2f,.22f,.14f),"Marfil");
        Box(o,"Puerta abierta",V(.25f,1.02f,.45f),V(.07f,2.04f,.92f),"Madera");
        Box(o,"Escritorio",V(x,.73f,2.25f),V(1.15f,.08f,.55f),"Roble");
    }
    static void Lamp(Transform p,Vector3 at)
    {
        Box(p,"Luminaria",at,V(.8f,.05f,.18f),"Luz",false);
        var t=Group(p,"Luz de ambiente");t.localPosition=at-Vector3.up*.12f;t.localRotation=Quaternion.Euler(90,0,0);var l=t.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.spotAngle=125;l.innerSpotAngle=75;l.intensity=2.4f;l.range=9;l.color=new Color(1,.96f,.89f);
    }

    static void FurniturePrefabs()
    {
        var d=Group(null,"Carpeta individual - asiento y mesa unidos");
        Box(d,"Tablero de madera",V(0,.76f,.30f),V(.66f,.055f,.46f),"MaderaClara");
        Box(d,"Asiento de madera",V(0,.45f,-.27f),V(.44f,.045f,.43f),"MaderaClara");
        Box(d,"Respaldo de madera",V(0,.71f,-.49f),V(.45f,.37f,.045f),"MaderaClara");
        foreach(float x in new[]{-.24f,.24f})
        {
            Beam(d,"Unión inferior de fierro",V(x,.13f,-.46f),V(x,.13f,.45f),.035f,"Marco");
            Beam(d,"Pata frontal",V(x,0,.43f),V(x,.73f,.43f),.035f,"Marco");
            Beam(d,"Pata y respaldo",V(x,0,-.47f),V(x,.9f,-.47f),.035f,"Marco");
            Beam(d,"Soporte del asiento",V(x,.13f,-.17f),V(x,.45f,-.17f),.035f,"Marco");
        }
        // Compact single desks still have independent side access and do not overlap the following row.
        d.localScale=V(1,1,.85f);
        desk=SavePrefab(d,"CarpetaIndividual");
        var s=Group(null,"Silla de laboratorio");
        Box(s,"Asiento",V(0,.45f,0),V(.43f,.07f,.42f),"Tapiz");Box(s,"Respaldo",V(0,.73f,-.20f),V(.43f,.43f,.06f),"Tapiz");
        foreach(float x in new[]{-.17f,.17f})foreach(float z in new[]{-.16f,.16f})Beam(s,"Pata",V(x,0,z),V(x,.45f,z),.03f,"Marco");
        seat=SavePrefab(s,"SillaLaboratorio");
        var c=Group(null,"Puesto PC - mesa independiente con bandejas");
        Box(c,"Mesa",V(0,.76f,0),V(.72f,.055f,.59f),"Roble");
        foreach(float x in new[]{-.32f,.32f})foreach(float z in new[]{-.23f,.23f})Beam(c,"Pata de mesa",V(x,0,z),V(x,.73f,z),.035f,"Marco");
        Box(c,"Bandeja deslizante de teclado",V(-.07f,.64f,-.27f),V(.51f,.035f,.28f),"Roble");
        Box(c,"Teclado",V(-.07f,.67f,-.28f),V(.43f,.022f,.14f),"Negro",false);
        Box(c,"Porta CPU",V(.24f,.18f,.04f),V(.23f,.04f,.44f),"Roble");
        Box(c,"CPU",V(.24f,.39f,.04f),V(.19f,.38f,.36f),"Negro");
        Box(c,"Base monitor",V(0,.81f,.11f),V(.26f,.035f,.16f),"Negro",false);
        Box(c,"Soporte monitor",V(0,.9f,.13f),V(.05f,.20f,.05f),"Aluminio",false);
        Box(c,"Monitor",V(0,1.10f,.14f),V(.55f,.32f,.055f),"Negro");
        Box(c,"Pantalla",V(0,1.10f,.109f),V(.50f,.27f,.012f),"LCD",false);
        Box(c,"Mouse",V(.28f,.81f,-.17f),V(.05f,.025f,.08f),"Negro",false);
        pc=SavePrefab(c,"PuestoComputadora");
    }
    static GameObject SavePrefab(Transform t,string n){var p=PrefabUtility.SaveAsPrefabAsset(t.gameObject,Out+"/"+n+".prefab");Drop(t);return p;}
    static Transform Place(Transform p,GameObject prefab,Vector3 at,float yaw=0)
    {var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,p);go.transform.localPosition=at;go.transform.localRotation=Quaternion.Euler(0,yaw,0);return go.transform;}
    static Transform Room(Transform lv,string name,Rect r,bool doorNorth)
    {
        var g=Group(lv,name);float h=3.55f;
        float doorZ=doorNorth?r.yMin:r.yMax,otherZ=doorNorth?r.yMax:r.yMin;
        float gap=r.xMax-1.15f,gw=1.35f;
        Box(g,"Muro de fondo",V(r.center.x,h/2,otherZ),V(r.width,h,.15f),"Marfil");
        foreach(float x in new[]{r.xMin,r.xMax})Box(g,"Muro lateral",V(x,h/2,r.center.y),V(.15f,h,r.height),"Marfil");
        float end=gap-gw/2;
        if(end>r.xMin)Box(g,"Muro de entrada",V((r.xMin+end)/2,h/2,doorZ),V(end-r.xMin,h,.15f),"Marfil");
        float start=gap+gw/2;
        Box(g,"Jamba",V((start+r.xMax)/2,h/2,doorZ),V(r.xMax-start,h,.15f),"Marfil");
        Box(g,"Dintel",V(gap,2.95f,doorZ),V(gw,1.2f,.15f),"Marfil");
        // The open door rests against the wall, leaving the teacher's circulation space free.
        Box(g,"Hoja abierta",V(gap-gw/2-.56f,1.13f,doorZ+(doorNorth?.12f:-.12f)),V(1.12f,2.26f,.07f),"Madera");
        Lamp(g,V(r.center.x,3.25f,r.center.y));return g;
    }
    static void Teaching(Transform lv,string name,Rect r,bool lab,bool north,bool tiered=false)
    {
        var room=Room(lv,name,r,north);
        // Paint arrows point left: with the main facade mapped to the top, left is world +X.
        Box(room,"Pizarra orientada según el croquis",V(r.xMax-.13f,1.85f,r.center.y),V(.06f,1.2f,Mathf.Min(3.8f,r.height-1)),"Pizarra");
        var f=Group(room,lab?"26 puestos - bloques 2 + 3 + 2":"26 carpetas individuales");
        float[] lateral=lab?new[]{-3f,-2.24f,-.76f,0,.76f,2.24f,3f}:new[]{-2.05f,-.69f,.69f,2.05f};
        int rows=lab?4:7,count=0;
        for(int row=0;row<rows;row++)
        {
            float x=r.xMax-(lab?1.75f:1.35f)-row*(lab?1.25f:.95f);float y=tiered?row*.12f:0;
            if(tiered)Box(room,"Grada de aula",V(x,y/2,r.center.y),V(.95f,Mathf.Max(.02f,y),r.height-.22f),"Baldosa");
            for(int col=0;col<lateral.Length;col++)
            {
                if(!lab && row==6 && (col==0||col==3))continue;
                if(lab && row==3 && (col==1||col==5))continue;
                float z=r.center.y-lateral[col];var at=V(x,y,z);
                Place(f,lab?pc:desk,at,90).name=(lab?"Puesto ":"Carpeta ")+(++count).ToString("00");
                if(lab)Place(f,seat,at+Vector3.left*.58f,90);
            }
        }
        Box(room,"Mesa docente",V(r.xMax-.45f,.76f,r.center.y+(north?2.65f:-2.65f)),V(.40f,.06f,1.0f),"Roble");
    }
    static Rect R(float a,float b,float c,float d)=>Rect.MinMaxRect(a,c,b,d);
    static void FirstFloor(Transform lv)
    {
        Teaching(lv,"Laboratorio A",R(-7.8f,-.95f,-13.8f,-6.3f),true,false);
        Teaching(lv,"Laboratorio B",R(-14.85f,-8.0f,-13.8f,-6.3f),true,false);
        Teaching(lv,"Aula con desnivel",R(-6.8f,1.3f,6.25f,13.8f),false,true,true);
        Teaching(lv,"Aula normal",R(-15.1f,-7.0f,6.25f,13.8f),false,true);
        var offices=Room(lv,"Oficinas junto al ingreso",R(4.0f,11.5f,-13.7f,-7.0f),false);
        Box(offices,"División de oficina",V(7.7f,1.7f,-11.3f),V(.15f,3.4f,4.8f),"Marfil");
        foreach(float x in new[]{5.8f,9.6f})Box(offices,"Mesa",V(x,.74f,-11.8f),V(1.4f,.08f,.7f),"Roble");
        Services(lv);
        var store=Room(lv,"Almacén",R(-19.8f,-16.1f,-.8f,4.8f),true);
        for(int j=0;j<4;j++)Box(store,"Estante",V(-19.3f,.35f+j*.5f,2),V(.7f,.06f,3.2f),"Roble");
        var ups=Room(lv,"UPS grande",R(3.55f,5.35f,8.0f,13.8f),true);Box(ups,"Gabinete UPS",V(4.45f,.9f,12),V(1.0f,1.8f,.9f),"Negro");
        Auditorium(lv);
    }
    static void Services(Transform lv)
    {
        var s=Room(lv,"Baños",R(-19.8f,-16.1f,-13.8f,-2.1f),false);
        for(int j=0;j<4;j++)
        {
            float z=-12.5f+j*2.4f;Box(s,"Lavabo",V(-16.6f,.8f,z),V(.6f,.16f,.5f),"Blanco");
            Box(s,"Cabina",V(-18.5f,1.0f,z-.8f),V(2.0f,2f,.07f),"Crema");
            Box(s,"Sanitario",V(-19.0f,.4f,z),V(.48f,.7f,.65f),"Blanco");
        }
    }
    static void Auditorium(Transform lv)
    {
        var g=Room(lv,"Gran auditorio - teatro universitario",R(6.4f,19.7f,-1.4f,13.7f),true);
        // Seats look toward +Z (downward in the supplied plan).
        for(int row=0;row<10;row++)
        {
            float z=.1f+row*1.05f,y=(9-row)*.13f;
            // Leave an independent side aisle for the gradual entrance stair.
            Box(g,"Grada de butacas",V(12.40f,y/2,z),V(11.7f,Mathf.Max(.02f,y),1.05f),"Escenario");
            foreach(float x in new[]{7.7f,8.5f,9.3f,10.1f,10.9f,13.0f,13.8f,14.6f,15.4f,16.2f,17.0f})
            {
                var s=Place(g,seat,V(x,y,z));s.name="Butaca";
                foreach(var mr in s.GetComponentsInChildren<Renderer>())if(mr.sharedMaterial==mats["Tapiz"])mr.sharedMaterial=mats["Butaca"];
            }
        }
        Box(g,"Escenario",V(13.05f,.31f,12.1f),V(12.7f,.62f,2.7f),"Roble");
        foreach(float x in new[]{8.1f,18.0f})Box(g,"Cortina lateral",V(x,2.1f,13.3f),V(2.8f,3f,.18f),"Cortina",false);
        Box(g,"Pantalla",V(13.05f,2.45f,13.4f),V(5.6f,2.1f,.08f),"Pizarra",false);
        Box(g,"Atril",V(17.2f,1.1f,11.6f),V(.65f,1f,.55f),"Madera");
        // Short entrance stair joins the raised back row, leaving two side aisles.
        for(int j=0;j<8;j++)Box(g,"Acceso escalonado",V(18.85f,(j+1)*.14625f/2,-.95f+j*.26f),V(1.20f,(j+1)*.14625f,.27f),"Baldosa");
        Box(g,"Descanso del acceso al auditorio",V(18.85f,.585f,1.30f),V(1.20f,1.17f,.60f),"Baldosa");
        // Continuing side aisle descends by the same 13 cm as the seating rows.
        for(int row=2;row<10;row++){float y=(9-row)*.13f;Box(g,"Pasillo lateral escalonado",V(18.85f,y/2,.1f+row*1.05f),V(1.20f,Mathf.Max(.02f,y),1.05f),"Baldosa");}
    }
    static void UpperFloor(Transform lv,int i)
    {
        Teaching(lv,"Laboratorio A",R(-7.8f,-.95f,-13.8f,-6.3f),true,false);
        Teaching(lv,"Laboratorio B",R(-14.85f,-8.0f,-13.8f,-6.3f),true,false);
        Teaching(lv,"Aula de teoría",R(-6.8f,1.3f,6.25f,13.8f),false,true);
        Teaching(lv,"Aula de trabajo",R(-15.1f,-7.0f,6.25f,13.8f),false,true);
        Services(lv);
        Room(lv,i==1?"Sala de lectura y oficinas":"Sala de estudio",R(4,11.5f,-13.7f,-7),false);
        Room(lv,"Sala de reuniones",R(-19.8f,-16.1f,-.8f,4.8f),true);
        if(i==1)Room(lv,"Oficinas académicas",R(6.4f,19.7f,-1.4f,13.7f),true);
        else {var t=Group(lv,"Terraza abierta");Rail(t,V(19.7f,0,-1.4f),V(19.7f,0,13.7f));}
    }
    [MenuItem("ESIS Horror/Revisar acabados y recorridos del interior")]
    public static void Polish()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
        root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("Pabellón ESIS")).transform;
        levels=root.Cast<Transform>().Where(t=>t.name.StartsWith("Nivel ")).OrderBy(t=>t.position.y).ToArray();
        mats.Clear();
        foreach(var dir in new[]{Base+"/Acabados",Out})foreach(var path in Directory.GetFiles(dir,"*.mat"))mats[Path.GetFileNameWithoutExtension(path)]=AssetDatabase.LoadAssetAtPath<Material>(path);
        FurniturePrefabs();
        for(int i=0;i<3;i++)
        {
            foreach(var t in levels[i].Cast<Transform>().Where(t=>t.name.StartsWith("Aula")||t.name.StartsWith("Laboratorio")).ToArray())Drop(t);
            Teaching(levels[i],"Laboratorio A",R(-7.8f,-.95f,-13.8f,-6.3f),true,false);
            Teaching(levels[i],"Laboratorio B",R(-14.85f,-8f,-13.8f,-6.3f),true,false);
            Teaching(levels[i],i==0?"Aula con desnivel":"Aula de teoría",R(-6.8f,1.3f,6.25f,13.8f),false,true,i==0);
            Teaching(levels[i],i==0?"Aula normal":"Aula de trabajo",R(-15.1f,-7f,6.25f,13.8f),false,true);
            var rails=levels[i].Find("Franjas ocres del patio");Drop(rails);
            if(i>0){rails=Group(levels[i],"Franjas ocres del patio");RingRails(rails);foreach(var t in rails.Cast<Transform>().Where(t=>t.name!="Franja ocre de galería").ToArray())Drop(t);}
        }
        Drop(levels[2].Find("Cierre lateral superior de escalera B"));
        Box(levels[2],"Cierre lateral superior de escalera B",V(-20,H/2,10.325f),V(.24f,H,7.35f),"Marfil");
        foreach(var light in root.GetComponentsInChildren<Light>().Where(l=>l.name=="Luz de ambiente"))
        {light.type=LightType.Spot;light.spotAngle=125;light.innerSpotAngle=75;light.intensity=2.4f;light.range=9;light.color=new Color(1,.96f,.89f);light.transform.localRotation=Quaternion.Euler(90,0,0);}
        Physics.SyncTransforms();
        ValidateMap();ValidateMovement();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene,ScenePath);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,Base+"/PabellonESIS.prefab");AssetDatabase.SaveAssets();
        CaptureViews();
        Debug.Log("ESIS: revisión de mobiliario y recorridos terminada.");
    }
    static void ValidateMovement()
    {
        var report=new List<string>();
        var test=new GameObject("Comprobación temporal de circulación");
        var cc=test.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.32f;cc.center=V(0,.9f,0);cc.stepOffset=.38f;cc.slopeLimit=42;cc.skinWidth=.06f;cc.minMoveDistance=0;
        bool Walk(string label,List<Vector3> route)
        {
            cc.enabled=false;test.transform.position=route[0]+Vector3.up*.08f;cc.enabled=true;Physics.SyncTransforms();
            bool passed=true;string reason="";
            for(int k=1;k<route.Count;k++)
            {
                var goal=route[k];int ticks=0;
                while(ticks++<600)
                {
                    var delta=goal-test.transform.position;delta.y=0;
                    if(delta.magnitude<.08f)break;
                    cc.Move(Vector3.ClampMagnitude(delta,.045f)+Vector3.down*.045f);
                }
                for(int settle=0;settle<6;settle++)cc.Move(Vector3.down*.04f);
                if(ticks>=600||Mathf.Abs(test.transform.position.y-goal.y)>.28f){passed=false;reason=" punto "+k+" destino="+goal+" real="+test.transform.position;break;}
            }
            report.Add((passed?"OK ":"ERROR ")+label+reason);return passed;
        }
        try
        {
            for(int j=0;j<2;j++)for(int f=0;f<2;f++)
            {
                var stair=levels[f].Find("Escalera "+(j+1)+" - interior junto al ventanal");float width=(j==0?StairA:StairB).width;
                var path=new List<Vector3>{V(-width/4,0,-.7f)};
                for(int k=0;k<12;k++)path.Add(V(-width/4,(k+1)*H/24,(k+.5f)*4.75f/12));
                path.Add(V(-width/4,H/2,5.55f));path.Add(V(width/4,H/2,5.55f));
                for(int k=0;k<12;k++)path.Add(V(width/4,H/2+(k+1)*H/24,4.75f-(k+.5f)*4.75f/12));
                path.Add(V(width/4,H,-.7f));path=path.Select(p=>stair.TransformPoint(p)).ToList();
                Walk("Personaje sube escalera "+(j+1)+", pisos "+(f+1)+" a "+(f+2),path);
                path.Reverse();Walk("Personaje baja escalera "+(j+1)+", pisos "+(f+2)+" a "+(f+1),path);
            }
            Walk("Entrada principal a escalera A",new List<Vector3>{V(16.9f,0,-12.2f),V(16.9f,0,-5.4f),V(2.24f,0,-5.4f),V(2.24f,0,-6.2f)});
            Walk("Corredores alrededor del patio",new List<Vector3>{V(4.9f,0,-4.8f),V(-14.2f,0,-4.8f),V(-14.2f,0,5.3f),V(4.9f,0,5.3f),V(4.9f,0,-4.8f)});
            foreach(float max in new[]{-.95f,-8f})foreach(float aisle in new[]{-1.5f,1.5f})
                Walk("Laboratorio "+max+": puerta y pasillo "+aisle,new List<Vector3>{V(max-1.15f,0,-5.6f),V(max-1.15f,0,-7.1f),V(max-.9f,0,-7.1f),V(max-.9f,0,-10.05f+aisle),V(max-5.8f,0,-10.05f+aisle)});
            Walk("Aula normal: entrada y pasillo entre carpetas",new List<Vector3>{V(-8.15f,0,5.6f),V(-8.15f,0,7f),V(-7.6f,0,7f),V(-7.6f,0,10.025f),V(-14f,0,10.025f)});
            Walk("Aula con desnivel: entrada y gradas",new List<Vector3>{V(.15f,0,5.6f),V(.15f,0,7f),V(.7f,0,7f),V(.7f,0,10.025f),V(-.05f,0,10.025f),V(-1f,.12f,10.025f),V(-1.95f,.24f,10.025f),V(-2.9f,.36f,10.025f),V(-3.85f,.48f,10.025f),V(-4.8f,.60f,10.025f),V(-5.75f,.72f,10.025f)});
            Walk("Auditorio: acceso y pasillo lateral",new List<Vector3>{V(18.55f,0,-2.2f),V(18.55f,0,-1.3f),V(18.85f,.14625f,-.95f),V(18.85f,1.17f,1.3f),V(18.85f,.91f,2.2f),V(18.85f,0,9.55f),V(13,0,10.3f)});
            Walk("Oficina bajo la escalera: puerta",new List<Vector3>{V(.22f,0,-5.9f),V(.22f,0,-7.4f)});
            if(root.Find("Correcciones de fotografías - doble altura")!=null)
            {
                for(int f=1;f<3;f++)
                    Walk("Rampa: conexión al piso "+(f+1),new List<Vector3>{V(23,H*f,-6.25f),V(18.7f,H*f,-6.25f),V(18.7f,H*f,-3.1f),V(10,H*f,-3.1f)});
                for(int f=0;f<2;f++)
                    Walk("Rampa exterior: subida del piso "+(f+1)+" al "+(f+2),new List<Vector3>{V(21.45f,H*f,-6.25f),V(21.45f,H*f,-5.2f),V(21.45f,H*f+H/2,12.7f),V(24,H*f+H/2,12.7f),V(24,H*(f+1),-5.5f),V(23,H*(f+1),-6.25f)});
            }
        }
        finally {Object.DestroyImmediate(test);}
        File.WriteAllLines("ESIS_recorridos_personaje.txt",report);Debug.Log("ESIS circulación: "+report.Count(l=>l.StartsWith("ERROR"))+" recorridos pendientes.");
    }
    static void ValidateMap()
    {
        var report=new List<string>();int failures=0;
        Action<bool,string> check=(ok,label)=>{report.Add((ok?"OK ":"ERROR ")+label);if(!ok)failures++;};
        Physics.SyncTransforms();
        foreach(var r in new[]{StairA,StairB})for(int level=0;level<2;level++)
        {
            var stair=levels[level].Find("Escalera "+(r==StairA?1:2)+" - interior junto al ventanal");
            var points=new List<Vector3>();float width=r.width;
            points.Add(V(-width/4,0,-.5f));
            for(int j=0;j<12;j++)points.Add(V(-width/4,(j+1)*H/24,(j+.5f)*4.75f/12));
            points.Add(V(-width/4,H/2,5.55f));points.Add(V(width/4,H/2,5.55f));
            for(int j=0;j<12;j++)points.Add(V(width/4,H/2+(j+1)*H/24,4.75f-(j+.5f)*4.75f/12));
            points.Add(V(width/4,H,-.5f));
            bool path=true;
            foreach(var pt in points)
            {
                var w=stair.TransformPoint(pt);
                if(!Physics.Raycast(w+Vector3.up*.30f,Vector3.down,out var hit,.62f)||Mathf.Abs(hit.point.y-w.y)>.20f)path=false;
                if(Physics.Raycast(w+Vector3.up*.25f,Vector3.up,1.53f))path=false;
            }
            check(path,"Escalera "+(r==StairA?1:2)+" piso "+(level+1)+": peldaños, conexión y altura libre");
        }
        check(!Physics.Raycast(V(Court.center.x,.2f,Court.center.y),Vector3.up,30),"Patio abierto hasta el cielo");
        foreach(var room in levels[0].Cast<Transform>().Where(t=>t.name.StartsWith("Laboratorio")||t.name.StartsWith("Aula")))
        {
            var furniture=room.Cast<Transform>().First(t=>t.name.StartsWith("26 "));
            check(furniture.Cast<Transform>().Count(t=>t.name.StartsWith("Puesto ")||t.name.StartsWith("Carpeta "))==26,room.name+": 26 puestos orientados a +X");
        }
        check(root.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("Oficina pequeña bajo"))==1,"Una sola oficina bajo escalera A en primer piso");
        File.WriteAllLines("ESIS_revision_validacion.txt",report);Debug.Log("ESIS revisión: "+failures+" fallos de geometría.");
    }
    static void CaptureViews()
    {
        Directory.CreateDirectory("Vistas_revision");
        var g=new GameObject("Camara temporal de documentacion");var cam=g.AddComponent<Camera>();cam.fieldOfView=65;cam.nearClipPlane=.06f;cam.farClipPlane=150;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.6f,.72f,.82f);
        var rt=new RenderTexture(1400,900,24);cam.targetTexture=rt;
        var views=new[]{( "Escalera_ventanal_A",V(1.5f,3.3f,-7.2f),V(.8f,3.6f,-14)),("Escalera_ventanal_B",V(-17.9f,3.3f,7.2f),V(-17.8f,3.6f,14)),("Aula",V(-13.5f,2.2f,6.7f),V(-7.6f,1.2f,10)),("Laboratorio",V(-14.2f,2,-6.7f),V(-8.2f,1.2f,-10)),("Auditorio",V(12,2.6f,1.8f),V(13,1.8f,12)),("Patio",V(4.8f,5.5f,-3.6f),V(-5,2.5f,2)),("Fachada_conservada",V(31,17,-34),V(0,5,0)),("Ventanal_posterior",V(-30,12,26),V(-16,5,11))};
        foreach(var v in views)
        {
            g.transform.position=v.Item2;g.transform.LookAt(v.Item3);cam.Render();
            var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("Vistas_revision/"+v.Item1+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);RenderTexture.active=old;
        }
        var hidden=new[]{levels[1],levels[2],root.Find("Cubiertas corregidas - patio abierto"),root.Find("Envolvente · Informática y Sistemas")};
        foreach(var t in hidden)t.gameObject.SetActive(false);
        cam.orthographic=true;cam.orthographicSize=16.5f;g.transform.position=V(0,40,0);g.transform.rotation=Quaternion.Euler(90,180,0);cam.Render();
        var active=RenderTexture.active;RenderTexture.active=rt;var plan=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);plan.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);plan.Apply();File.WriteAllBytes("Vistas_revision/Planta_primer_piso.png",plan.EncodeToPNG());Object.DestroyImmediate(plan);RenderTexture.active=active;
        foreach(var t in hidden)t.gameObject.SetActive(true);
        cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(g);
    }
}
