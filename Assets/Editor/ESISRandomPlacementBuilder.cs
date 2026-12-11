using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Generates candidate positions only; no map edits and no automatic pickups.
public sealed class ESISRandomPlacementBuilder : EditorWindow
{
    private ESISPickup pickup;
    private Transform scope;
    private Transform manualAnchor;
    private int floor;
    private string roomFilter="";
    private Vector2 scroll;
    private string message="Selecciona un recogible y una habitación o piso autorizado.";
    private sealed class Option
    {
        public ESISRandomPlacement.Spot spot;
        public string label;
        public bool selected=true;
    }
    private readonly List<Option> options=new List<Option>();
    [MenuItem("GameObject/ESIS/Ubicaciones aleatorias C",false,24)]
    private static void Open()
    {
        var window=GetWindow<ESISRandomPlacementBuilder>("Objetos aleatorios C");
        GameObject go=Selection.activeGameObject;
        if(go!=null) window.pickup=go.GetComponentInParent<ESISPickup>();
        window.minSize=new Vector2(420,420);
        window.LoadExisting();
        window.Show();
    }
    private void LoadExisting()
    {
        options.Clear();
        if(pickup==null) return;
        var randomizer=pickup.GetComponent<ESISRandomPlacement>();
        if(randomizer==null || randomizer.allowedSpots==null) return;
        foreach(var spot in randomizer.allowedSpots)
            if(spot!=null && spot.anchor!=null) options.Add(new Option { spot=spot,label=PathOf(spot.anchor) });
    }
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Solo se mueve el recogible seleccionado al comenzar Play. Aprueba los lugares accesibles; no incluyas la habitación que su propia llave abre. Sin puntos válidos se conserva el lugar original.",MessageType.Info);
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorGUILayout.HelpBox("Sal de Play para configurar.",MessageType.Warning); return; }
        EditorGUI.BeginChangeCheck();
        pickup=(ESISPickup)EditorGUILayout.ObjectField("Recogible",pickup,typeof(ESISPickup),true);
        if(EditorGUI.EndChangeCheck()) LoadExisting();
        if(pickup==null || !pickup.gameObject.scene.IsValid() || !pickup.gameObject.scene.isLoaded) return;
        EditorGUILayout.LabelField("Búsqueda automática",EditorStyles.boldLabel);
        scope=(Transform)EditorGUILayout.ObjectField("Limitar a jerarquía",scope,typeof(Transform),true);
        floor=EditorGUILayout.Popup("Piso",floor,new[]{"Todos","Piso 1","Piso 2","Piso 3"});
        roomFilter=EditorGUILayout.TextField("Nombre de ambiente",roomFilter);
        EditorGUILayout.HelpBox("El filtro busca en los nombres de los padres. Ejemplo: P01_Laboratorio01. Vacío = sin filtro. Busca escritorios, mesas y tableros de carpeta.",MessageType.None);
        if(GUILayout.Button("Buscar superficies autorizadas")) Scan();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Punto manual (opcional)",EditorStyles.boldLabel);
        manualAnchor=(Transform)EditorGUILayout.ObjectField("Empty sobre superficie",manualAnchor,typeof(Transform),true);
        if(GUILayout.Button("Añadir punto manual")) AddManual();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Candidatos: "+options.Count,EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("Marcar todos")) foreach(var o in options)o.selected=true;
        if(GUILayout.Button("Desmarcar todos")) foreach(var o in options)o.selected=false;
        if(GUILayout.Button("Vaciar lista"))options.Clear();
        EditorGUILayout.EndHorizontal();
        scroll=EditorGUILayout.BeginScrollView(scroll,GUILayout.MinHeight(110));
        for(int i=0;i<options.Count;i++)
        {
            var o=options[i];
            EditorGUILayout.BeginHorizontal();
            o.selected=EditorGUILayout.ToggleLeft(new GUIContent(o.label,o.label),o.selected);
            if(GUILayout.Button("Ver",GUILayout.Width(45)) && o.spot.anchor!=null)
            {
                var view=SceneView.lastActiveSceneView;
                if(view!=null){view.pivot=o.spot.WorldPoint;view.size=1.8f;view.Repaint();}
                EditorGUIUtility.PingObject(o.spot.anchor);
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.HelpBox(message,MessageType.Info);
        if(GUILayout.Button("Guardar ubicaciones en el objeto")) Apply();
        if(GUILayout.Button("Quitar aleatoriedad (ubicación fija)"))
        {
            var c=pickup.GetComponent<ESISRandomPlacement>();
            if(c!=null) { Undo.DestroyObjectImmediate(c); EditorSceneManager.MarkSceneDirty(pickup.gameObject.scene); }
            options.Clear(); message="El recogible vuelve a su ubicación fija.";
        }
    }
    private void Scan()
    {
        if(scope!=null && scope.gameObject.scene!=pickup.gameObject.scene)
        {message="El ámbito debe pertenecer a la misma escena.";return;}
        if(scope==null && floor==0 && string.IsNullOrWhiteSpace(roomFilter) && !EditorUtility.DisplayDialog("Buscar en todo el edificio","¿Seguro? No incluyas zonas cerradas que impedirían obtener la llave.","Buscar","Cancelar"))return;
        if(!ESISRandomPlacement.TryBounds(pickup,out Bounds model)) {message="El recogible no tiene un modelo o collider activo.";return;}
        options.Clear();
        Physics.SyncTransforms();
        var renderers=new List<Renderer>();
        if(scope!=null)renderers.AddRange(scope.GetComponentsInChildren<Renderer>());
        else foreach(GameObject root in pickup.gameObject.scene.GetRootGameObjects())renderers.AddRange(root.GetComponentsInChildren<Renderer>());
        foreach(Renderer r in renderers)
        {
            if(!r.enabled || r.GetComponentInParent<ESISPickup>()!=null || !IsSurface(r.name))continue;
            Bounds b=r.bounds;
            if(b.size.x<model.size.x+.06f || b.size.z<model.size.z+.06f || b.size.y>.22f)continue;
            int actualFloor=b.center.y<2.8f?1:b.center.y<6.65f?2:3;
            if(floor!=0 && actualFloor!=floor)continue;
            string path=PathOf(r.transform);
            if(!string.IsNullOrWhiteSpace(roomFilter) && path.IndexOf(roomFilter.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
            // Several candidate positions per tabletop, keep only those inside its bounds.
            float dx=Mathf.Max(0f,b.extents.x-model.extents.x-.035f);
            float dz=Mathf.Max(0f,b.extents.z-model.extents.z-.035f);
            Vector2[] offsets={Vector2.zero,new Vector2(-dx,-dz),new Vector2(dx,-dz),new Vector2(-dx,dz),new Vector2(dx,dz)};
            foreach(Vector2 o in offsets)
            {
                Vector3 point=new Vector3(b.center.x+o.x,b.max.y,b.center.z+o.y);
                // Confirm actual supporting collider on this renderer (reject AABB corners of rotated surfaces).
                if(!Physics.Raycast(point+Vector3.up*.08f,Vector3.down,out RaycastHit hit,.16f,~0,QueryTriggerInteraction.Ignore))continue;
                if(hit.collider.transform!=r.transform || Vector3.Dot(hit.normal,Vector3.up)<.85f)continue;
                point=hit.point;
                Bounds candidate=ESISRandomPlacement.CandidateBounds(model,point,.025f);
                if(!ESISRandomPlacement.ClearOfGeometry(candidate,pickup,.015f))continue;
                // Avoid unsupported overhang at four corners of the model footprint.
                bool supported=true;
                foreach(float sx in new[]{-1f,1f})foreach(float sz in new[]{-1f,1f})
                {
                    Vector3 corner=point+new Vector3(sx*model.extents.x, .07f, sz*model.extents.z);
                    if(!Physics.Raycast(corner,Vector3.down,out RaycastHit h,.14f,~0,QueryTriggerInteraction.Ignore)||h.collider.transform!=r.transform||Mathf.Abs(h.point.y-point.y)>.025f) supported=false;
                }
                if(!supported)continue;
                bool duplicate=options.Exists(x=>(x.spot.WorldPoint-point).sqrMagnitude<.004f);
                if(duplicate)continue;
                options.Add(new Option{spot=new ESISRandomPlacement.Spot{anchor=r.transform,localSurfacePoint=r.transform.InverseTransformPoint(point)},label=path+" · "+point.ToString("F2")});
                // One valid point per desk is enough, avoids clutter in the preview.
                break;
            }
        }
        message=options.Count==0?"No se detectaron superficies libres. Prueba otro filtro o añade puntos manuales.":"Revisa y desmarca las ubicaciones no accesibles antes de guardar.";
    }
    private void AddManual()
    {
        if(manualAnchor==null || manualAnchor.gameObject.scene!=pickup.gameObject.scene || manualAnchor.GetComponentInParent<ESISPickup>()!=null)
        {message="Selecciona un Empty independiente en la misma escena.";return;}
        if(options.Exists(x=>x.spot.anchor==manualAnchor && x.spot.localSurfacePoint==Vector3.zero))return;
        options.Add(new Option{spot=new ESISRandomPlacement.Spot{anchor=manualAnchor,localSurfacePoint=Vector3.zero},label=PathOf(manualAnchor)+" [manual]"});
        message="Punto añadido. Debe estar sobre una superficie accesible y libre.";
    }
    private void Apply()
    {
        if(pickup==null || EditorApplication.isPlayingOrWillChangePlaymode)return;
        var selected=new List<ESISRandomPlacement.Spot>();
        foreach(var option in options)if(option.selected && option.spot.anchor!=null)selected.Add(option.spot);
        if(selected.Count==0){message="Selecciona al menos un punto. Para desactivar, usa ubicación fija.";return;}
        var c=pickup.GetComponent<ESISRandomPlacement>();
        if(c==null)c=Undo.AddComponent<ESISRandomPlacement>(pickup.gameObject);
        Undo.RecordObject(c,"Configurar ubicaciones ESIS");
        c.allowedSpots=selected; c.enabled=true;
        PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        EditorUtility.SetDirty(c);
        EditorSceneManager.MarkSceneDirty(pickup.gameObject.scene);
        message="Guardados "+selected.Count+" puntos. Guarda la escena con Ctrl+S y prueba Play.";
        SceneView.RepaintAll();
    }
    private static string PathOf(Transform t)
    {
        string p=t.name;
        for(Transform parent=t.parent;parent!=null;parent=parent.parent)p=parent.name+"/"+p;
        return p;
    }
    private static bool IsSurface(string n)
    {
        return n.Equals("Mesa",StringComparison.OrdinalIgnoreCase)||n.Equals("Tablero de madera",StringComparison.OrdinalIgnoreCase)||n.Equals("Escritorio",StringComparison.OrdinalIgnoreCase)||n.Equals("Mesa docente",StringComparison.OrdinalIgnoreCase)||n.IndexOf("_EscritorioDocente_",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("_Escritorio_",StringComparison.OrdinalIgnoreCase)>=0;
    }
}
