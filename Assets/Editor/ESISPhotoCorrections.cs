using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class ESISInteriorRevision
{
    static readonly Rect EntryVoid=Rect.MinMaxRect(11.6f,-13.95f,17.65f,-4.2f);
    const string PhotoOut=Out+"/Fotografias";

    [MenuItem("ESIS Horror/Aplicar fotos - doble altura y escaleras")]
    public static void ApplyPhotoCorrections()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Detén Play antes de modificar la escena.");
        var scene=SceneManager.GetActiveScene();if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
        Directory.CreateDirectory("Respaldo_antes_fotografias");
        foreach(var path in new[]{ScenePath,Base+"/PabellonESIS.prefab"})
            if(!File.Exists("Respaldo_antes_fotografias/"+Path.GetFileName(path)))File.Copy(path,"Respaldo_antes_fotografias/"+Path.GetFileName(path));
        if(scene.isDirty)EditorSceneManager.SaveScene(scene,"Respaldo_antes_fotografias/Ediciones_previas.unity",true);
        Directory.CreateDirectory(PhotoOut);AssetDatabase.Refresh();
        root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("Pabellón ESIS")).transform;
        levels=root.Cast<Transform>().Where(t=>t.name.StartsWith("Nivel ")).OrderBy(t=>t.position.y).ToArray();
        mats.Clear();foreach(var dir in new[]{Base+"/Acabados",Out})foreach(var p in Directory.GetFiles(dir,"*.mat"))mats[Path.GetFileNameWithoutExtension(p)]=AssetDatabase.LoadAssetAtPath<Material>(p);
        MakeTileMaterial();
        Drop(root.Find("Correcciones de fotografías - doble altura"));
        var revision=Group(root,"Correcciones de fotografías - doble altura");
        // The small UPS room needs no left jamb: it coincides with its side wall.
        foreach(var collider in root.GetComponentsInChildren<BoxCollider>().Where(c=>c.transform.localScale.x<=0||c.transform.localScale.y<=0||c.transform.localScale.z<=0).ToArray())Drop(collider.transform);

        // A void in the SECOND floor only: the third floor closes the double-height hall.
        var second=levels[1].Find("Estructura y corredores");
        foreach(var t in second.Cast<Transform>().Where(t=>t.name=="Losa").ToArray())Drop(t);
        RectFloor(second,0,new[]{Court,StairA,StairB,EntryVoid});
        BuildEntryBalcony(revision);
        FixRampHeadroom();
        // Ground level has no door to the external switchback ramp. The two upper doors remain.
        Box(revision,"Muro continuo - rampa sin acceso interior en piso 1",V(20,H/2,-6.25f),V(.24f,H,2.10f),"Marfil");
        for(int f=0;f<3;f++)
        {
            var lv=levels[f];
            Drop(lv.Find("Uniones y detalles de fotografías"));var joins=Group(lv,"Uniones y detalles de fotografías");
            SealWalls(lv,joins);
            for(int j=0;j<2;j++)ReworkStair(lv,j,f);
            CorridorDetails(lv,joins);
            TileFloor(lv,joins,f);
        }
        foreach(var light in root.GetComponentsInChildren<Light>().Where(l=>l.type==LightType.Point))
        {light.type=LightType.Spot;light.spotAngle=130;light.innerSpotAngle=85;light.intensity=2.4f;light.color=new Color(1,.96f,.89f);light.transform.rotation=Quaternion.Euler(90,0,0);}
        foreach(var renderer in root.Find("Envolvente · Informática y Sistemas").GetComponentsInChildren<MeshRenderer>())
        {var materials=renderer.sharedMaterials;for(int i=0;i<materials.Length;i++)if(materials[i]==mats["Vidrio"])materials[i]=mats["VidrioTransparente"];renderer.sharedMaterials=materials;}
        Physics.SyncTransforms();ValidateMap();ValidateMovement();ValidatePhotographs();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene,ScenePath);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,Base+"/PabellonESIS.prefab");AssetDatabase.SaveAssets();
        CaptureViews();CapturePhotoViews();
        // CaptureViews temporarily hides upper levels; persist their restored active state.
        EditorSceneManager.SaveScene(scene,ScenePath);
        var view=SceneView.lastActiveSceneView;if(view!=null){view.LookAt(V(15,3.5f,-5.7f),Quaternion.Euler(6,5,0),8);view.Repaint();}
        Debug.Log("ESIS: doble altura, muros unidos, escaleras interiores según fotos y accesos de rampa guardados.");
    }

    static void FixRampHeadroom()
    {
        var frame=root.Find("Rampa exterior · galería de Sistemas/Pórticos de hormigón");
        Mesh Raised(Mesh source,string key)
        {
            string path=PhotoOut+"/Porticos_altura_libre_"+key+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing!=null)return existing;
            var mesh=Object.Instantiate(source);mesh.name="Pórticos con altura libre para el tercer piso";
            var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)if(vertices[i].y>9.3f)vertices[i].y+=.85f;
            mesh.vertices=vertices;mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        var mf=frame.GetComponent<MeshFilter>();mf.sharedMesh=Raised(mf.sharedMesh,"visual");
        var mc=frame.GetComponent<MeshCollider>();mc.sharedMesh=Raised(mc.sharedMesh,"colision");
    }

    static void BuildEntryBalcony(Transform parent)
    {
        var g=Group(parent,"Balcón del segundo piso sobre ingreso");
        foreach(var edge in new[]{(V(EntryVoid.xMin,H,EntryVoid.yMax),V(EntryVoid.xMax,H,EntryVoid.yMax)),(V(EntryVoid.xMax,H,EntryVoid.yMax),V(EntryVoid.xMax,H,EntryVoid.yMin)),(V(EntryVoid.xMin,H,EntryVoid.yMax),V(EntryVoid.xMin,H,-7f))})
        {
            Rail(g,edge.Item1,edge.Item2);
            var a=edge.Item1;var b=edge.Item2;
            Box(g,"Frente blanco de balcón",(a+b)/2-Vector3.up*.21f,V(Mathf.Max(.18f,Mathf.Abs(a.x-b.x)),.50f,Mathf.Max(.18f,Mathf.Abs(a.z-b.z))),"Blanco");
        }
        // Transverse beams define the opening while keeping it visually and physically open.
        Box(g,"Viga sobre balcón",V(14.65f,2*H-.20f,-4.2f),V(6.4f,.40f,.35f),"Crema");
        foreach(float x in new[]{11.55f,17.80f})Box(g,"Columna del ingreso",V(x,H,-4.2f),V(.28f,2*H,.28f),"Crema");
        var auditorium=levels[0].Find("Gran auditorio - teatro universitario");
        // A quiet white portal frames the auditorium access visible from the entry hall.
        if(auditorium!=null){Box(g,"Marco superior del auditorio",V(18.55f,2.55f,-1.51f),V(2.1f,.18f,.16f),"Blanco");}
    }

    static void SealWalls(Transform lv,Transform joins)
    {
        foreach(var t in lv.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Muro")||t.name=="Jamba").ToArray())
        {
            if(t.GetComponent<BoxCollider>()==null||t.parent.name.StartsWith("Oficina pequeña")||t.localScale.y<3)continue;
            var s=t.localScale;s.y=H;t.localScale=s;var p=t.localPosition;p.y=H/2;t.localPosition=p;
        }
        foreach(var t in lv.GetComponentsInChildren<Transform>().Where(t=>t.name=="Dintel"&&t.localScale.y>1).ToArray())
        {var s=t.localScale;s.y=H-2.35f;t.localScale=s;var p=t.localPosition;p.y=(H+2.35f)/2;t.localPosition=p;}
        Box(joins,"Encuentro continuo entre laboratorios",V(-7.9f,H/2,-10.05f),V(.22f,H,7.65f),"Marfil");
        Box(joins,"Encuentro continuo entre aulas",V(-6.9f,H/2,10.025f),V(.22f,H,7.7f),"Marfil");
        // Narrow construction seams against the exterior; no circulation opening is filled.
        Box(joins,"Unión laboratorios con fachada",V(-7.94f,H/2,-13.94f),V(14.15f,H,.28f),"Marfil");
        Box(joins,"Unión oficinas con fachada",V(7.75f,H/2,-13.94f),V(7.65f,H,.40f),"Marfil");
        Box(joins,"Unión aulas con cerramiento posterior",V(-6.9f,H/2,13.94f),V(16.6f,H,.28f),"Marfil");
        Box(joins,"Unión de baños con fachada",V(-17.95f,H/2,-13.94f),V(3.85f,H,.28f),"Marfil");
        Box(joins,"Junta lateral de servicios",V(-19.91f,H/2,-5.1f),V(.25f,H,17.8f),"Marfil");
    }

    static void ReworkStair(Transform lv,int index,int floor)
    {
        var r=index==0?StairA:StairB;var g=lv.Find("Escalera "+(index+1)+" - interior junto al ventanal");
        Drop(g.Find("Muros y pasamanos según fotografía"));var detail=Group(g,"Muros y pasamanos según fotografía");
        foreach(var t in g.Cast<Transform>().Where(t=>t.name=="Pasamanos"||t.name=="Poste").ToArray())Drop(t);
        float width=r.width,run=4.75f,end=r.height;
        Box(detail,"Muro central continuo",V(0,H/2,run/2),V(.22f,H,run+.05f),"Marfil");
        foreach(float x in new[]{-width/2,width/2})Box(detail,"Muro lateral cerrado",V(x,H/2,end/2),V(.20f,H,end+.10f),"Marfil");
        if(floor<2)
        {
            var landing=g.Find("Descanso frente al vidrio");landing.localPosition=V(0,H/2-.12f,(run+end)/2);landing.localScale=V(width,.24f,end-run);
            foreach(float x in new[]{-width/2+.13f,-.23f})WallHandrail(detail,V(x,.90f,0),V(x,H/2+.90f,run));
            foreach(float x in new[]{.23f,width/2-.13f})WallHandrail(detail,V(x,H/2+.90f,run),V(x,H+.90f,0));
            Tube(detail,"Pasamanos del descanso",V(-width/2+.13f,H/2+.90f,end-.15f),V(width/2-.13f,H/2+.90f,end-.15f),.055f);
            foreach(var step in g.Cast<Transform>().Where(t=>t.name.StartsWith("Peldaño")).ToArray())
            {
                float sign=step.name.Contains("subida")?-1:1;
                Box(detail,"Banda antideslizante",step.localPosition+V(0,.102f,sign*(step.localScale.z/2-.035f)),V(step.localScale.x-.04f,.008f,.035f),"Grafito",false);
            }
        }
        else Box(detail,"Antepecho del hueco de escalera",V(-width/4,.53f,-.02f),V(width/2,1.06f,.18f),"Marfil");
        // The window stays visible from the stair and its landing at every storey.
        var plate=Box(detail,"Placa de piso",V(-width/2+.115f,1.9f,.75f),V(.025f,.36f,.25f),"Apoyo",false);
    }
    static void Tube(Transform p,string n,Vector3 a,Vector3 b,float diameter)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=n;go.transform.SetParent(p,false);go.transform.localPosition=(a+b)/2;go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);go.transform.localScale=V(diameter,(b-a).magnitude/2,diameter);go.GetComponent<Renderer>().sharedMaterial=mats["Aluminio"];Object.DestroyImmediate(go.GetComponent<Collider>());
    }
    static void WallHandrail(Transform p,Vector3 a,Vector3 b)
    {
        Tube(p,"Pasamanos tubular mural",a,b,.055f);
        for(int k=0;k<5;k++){var v=Vector3.Lerp(a,b,k/4f);Tube(p,"Soporte mural",v,v+V(a.x<0?.09f:-.09f,-.08f,0),.025f);}
    }

    static void CorridorDetails(Transform lv,Transform parent)
    {
        foreach(var room in lv.Cast<Transform>().Where(t=>t.name.StartsWith("Laboratorio")||t.name.StartsWith("Aula")))
        {
            var wall=room.Find("Muro de entrada");if(wall==null)continue;
            float x=wall.localPosition.x,z=wall.localPosition.z,w=wall.localScale.x;
            bool north=room.name.StartsWith("Aula");float outward=north?-1:1;
            wall.localPosition=V(x,1.075f,z);wall.localScale=V(w,2.15f,.15f);
            // Glass transom above the solid lower partition, as in the photographs.
            Box(parent,"Ventana alta de "+room.name,V(x,2.55f,z),V(w-.08f,.80f,.04f),"VidrioTransparente");
            Box(parent,"Dintel continuo de "+room.name,V(x,(2.95f+H)/2,z),V(w,H-2.95f,.15f),"Marfil");
            foreach(float y in new[]{2.15f,2.95f})Box(parent,"Marco de sobreluz",V(x,y,z+outward*.05f),V(w,.04f,.04f),"Aluminio",false);
            for(float offset=-w/2;offset<=w/2+.01f;offset+=w/5)Box(parent,"Montante de sobreluz",V(x+offset,2.55f,z),V(.035f,.8f,.06f),"Aluminio",false);
            float bw=Mathf.Min(3.1f,w-.4f),benchZ=z+outward*.27f;
            foreach(float dx in new[]{-bw/2,bw/2})Box(parent,"Marco ocre del banco",V(x+dx,.87f,benchZ),V(.12f,1.74f,.38f),"OcreClaro");
            Box(parent,"Dintel ocre del banco",V(x,1.72f,benchZ),V(bw+.12f,.12f,.38f),"OcreClaro");
            Box(parent,"Asiento de banco",V(x,.23f,benchZ),V(bw,.09f,.40f),"Zocalo");
        }
        // Repeated beams and columns around the open court, matching the three-floor gallery rhythm.
        foreach(float z in new[]{Court.yMin-.15f,Court.yMax+.15f})
        {
            Box(parent,"Viga longitudinal de galería",V(Court.center.x,H-.20f,z),V(Court.width+.5f,.40f,.32f),"Crema");
            foreach(float x in new[]{Court.xMin+4f,Court.xMin+8f,Court.xMin+12f})
                Box(parent,"Columna de galería",V(x,H/2,z),V(.30f,H,.32f),"Crema");
        }
        if(lv==levels[2])
        {
            var roof=Group(parent,"Cubierta de circulación del tercer piso");
            Box(roof,"Techo sobre pasillo posterior",V(Court.center.x,H-.10f,5.5f),V(Court.width+.8f,.20f,2f),"Blanco");
        }
    }

    static void MakeTileMaterial()
    {
        string path=PhotoOut+"/Loseta.asset";var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(tex==null)
        {
            tex=new Texture2D(128,128,TextureFormat.RGB24,true);tex.name="Loseta gris de 70 cm";var colors=new Color[128*128];
            for(int y=0;y<128;y++)for(int x=0;x<128;x++){float n=Mathf.PerlinNoise(x*.11f,y*.11f)*.025f;bool edge=x<1||y<1;colors[y*128+x]=edge?new Color(.40f,.42f,.42f):new Color(.69f+n,.695f+n,.68f+n);}
            tex.SetPixels(colors);tex.Apply();tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;AssetDatabase.CreateAsset(tex,path);
        }
        path=PhotoOut+"/Loseta.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
        mat.color=Color.white;mat.mainTexture=tex;mat.SetFloat("_Smoothness",.25f);mats["LosetaFotos"]=mat;EditorUtility.SetDirty(mat);
    }
    static void TileFloor(Transform lv,Transform parent,int floor)
    {
        int i=0;
        foreach(var slab in lv.Find("Estructura y corredores").Cast<Transform>().Where(t=>t.name=="Losa"))
        {
            float x=slab.localPosition.x,z=slab.localPosition.z,w=slab.localScale.x,d=slab.localScale.z;
            var vertices=new[]{V(x-w/2,.004f,z-d/2),V(x-w/2,.004f,z+d/2),V(x+w/2,.004f,z+d/2),V(x+w/2,.004f,z-d/2)};
            var mesh=new Mesh{name="Loseta " +floor+"-"+i};mesh.vertices=vertices;mesh.uv=vertices.Select(v=>new Vector2(v.x/.70f,v.z/.70f)).ToArray();mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
            string path=PhotoOut+"/Suelo_"+floor+"_"+(i++)+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old!=null){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;EditorUtility.SetDirty(old);}else AssetDatabase.CreateAsset(mesh,path);
            var g=Group(parent,"Acabado de loseta continua");g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;g.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mats["LosetaFotos"];
        }
    }

    static void ValidatePhotographs()
    {
        var lines=new List<string>();void Check(bool ok,string label)=>lines.Add((ok?"OK ":"ERROR ")+label);
        Physics.SyncTransforms();
        Check(Physics.Raycast(V(14.6f,.3f,-8f),Vector3.up,out var hit,10)&&hit.point.y>7.3f,"Ingreso de doble altura: el techo está sobre el segundo piso");
        Check(!Physics.Raycast(V(14.6f,H+.1f,-8f),Vector3.down,.5f),"Vacío del balcón: no hay losa intermedia");
        Check(Physics.Raycast(V(19,.9f,-6.25f),Vector3.right,2),"Rampa sin acceso interior en primer piso");
        for(int f=1;f<3;f++)Check(!Physics.Raycast(V(19,H*f+.9f,-6.25f),Vector3.right,1.8f),"Acceso desde rampa abierto en piso "+(f+1));
        for(int f=0;f<3;f++)
        {
            Check(Physics.Raycast(V(-7.9f,H*f+1.4f,-5.9f),Vector3.back,1),"Unión entre laboratorios piso "+(f+1));
            Check(Physics.Raycast(V(-6.9f,H*f+1.4f,5.9f),Vector3.forward,1),"Unión entre aulas piso "+(f+1));
        }
        Check(!Physics.Raycast(V(Court.center.x,.25f,Court.center.y),Vector3.up,30),"El patio conserva su apertura al cielo");
        Check(root.GetComponentsInChildren<BoxCollider>().All(c=>c.transform.lossyScale.x>0&&c.transform.lossyScale.y>0&&c.transform.lossyScale.z>0),"Colisiones con dimensiones positivas");
        File.WriteAllLines("ESIS_validacion_fotografias.txt",lines);Debug.Log("ESIS fotografías: "+lines.Count(l=>l.StartsWith("ERROR"))+" comprobaciones pendientes.");
    }
    static void CapturePhotoViews()
    {
        var g=new GameObject("Documentación temporal de fotografías");var cam=g.AddComponent<Camera>();cam.fieldOfView=65;cam.nearClipPlane=.05f;cam.farClipPlane=150;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.6f,.72f,.82f);var rt=new RenderTexture(1400,1000,24);cam.targetTexture=rt;
        var views=new[]{("Entrada_doble_altura",V(15.6f,1.65f,-12.6f),V(15.2f,3.6f,-3.3f)),("Balcon_vista_al_ingreso",V(18.5f,5.5f,-6.3f),V(14.5f,.8f,-9f)),("Escalera_secundaria_piso_3",V(-16.7f,9.3f,6.55f),V(-17f,7.6f,13.6f)),("Pasillo_tercer_piso",V(2.2f,9.3f,-4.6f),V(-12.6f,9.2f,-4.6f)),("Escalera_principal",V(2.24f,1.7f,-6.3f),V(2.24f,3.1f,-12.4f))};
        foreach(var v in views){g.transform.position=v.Item2;g.transform.LookAt(v.Item3);cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("Vistas_revision/"+v.Item1+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);RenderTexture.active=old;}
        cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(g);
    }
}
