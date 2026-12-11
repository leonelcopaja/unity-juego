using UnityEngine;

[DisallowMultipleComponent]
public sealed class ESISInventory : MonoBehaviour
{
    private const int Capacity = 5;
    private const int BatteryStack = 3;
    [SerializeField, Range(.01f, 1f)] private float batteryRecharge = .25f;
    private sealed class Slot
    {
        public ESISPickup.Kind kind;
        public string id, label, description;
        public int count;
    }
    private readonly Slot[] slots = new Slot[Capacity];
    private int selected;
    private float noticeUntil;
    private string notice;
    private AudioSource audioSource;
    private AudioClip pickupClip;
    public bool IsOpen { get; private set; }
    public int BatteryCount
    {
        get { int n = 0; foreach (var slot in slots) if (slot != null && slot.kind == ESISPickup.Kind.Battery) n += slot.count; return n; }
    }
    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        pickupClip = Resources.Load<AudioClip>("ESISAudio/inventory_pickup");
    }
    public void SetOpen(bool value) { IsOpen = value; }
    private void Notify(string message) { notice = message; noticeUntil = Time.unscaledTime + 2.3f; }
    private void Sound(float volume = .30f)
    { if (audioSource != null && pickupClip != null) audioSource.PlayOneShot(pickupClip, volume); }

    public bool TryAdd(ESISPickup pickup)
    {
        if (pickup == null || !pickup.Available || pickup.ItemKind == ESISPickup.Kind.Note) return false;
        if (pickup.ItemKind == ESISPickup.Kind.Key && HasKey(pickup.ItemId))
        { Notify("Ya tienes esta llave"); return false; }
        if (pickup.ItemKind == ESISPickup.Kind.Note && HasNote(pickup.ItemId))
        { Notify("Ya tienes esta hoja"); return false; }
        int free = -1;
        for (int i = 0; i < Capacity; i++)
        {
            var slot = slots[i];
            if (slot == null) { if (free < 0) free = i; continue; }
            if (pickup.ItemKind == ESISPickup.Kind.Battery && slot.kind == pickup.ItemKind && slot.count < BatteryStack)
            { slot.count++; Notify("Pila recogida"); Sound(); return true; }
        }
        if (free < 0) { Notify("Inventario lleno"); return false; }
        slots[free] = new Slot { kind = pickup.ItemKind, id = pickup.ItemId, label = pickup.DisplayName,
            description = pickup.Description, count = 1 };
        Notify("Recogido: " + pickup.DisplayName); Sound(); return true;
    }

    public bool TryAddNote(string id, string label, string description)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        if (HasNote(id)) { Notify("Ya tienes esta hoja"); return false; }

        for (int i = 0; i < Capacity; i++)
        {
            if (slots[i] != null) continue;
            slots[i] = new Slot
            {
                kind = ESISPickup.Kind.Note,
                id = id,
                label = label,
                description = description,
                count = 1
            };
            Notify("Hoja añadida: " + label);
            Sound();
            return true;
        }

        Notify("Inventario lleno");
        return false;
    }

    public bool HasNote(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (var slot in slots)
            if (slot != null && slot.kind == ESISPickup.Kind.Note && slot.id == id) return true;
        return false;
    }

    public bool HasKey(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (var slot in slots)
            if (slot != null && slot.kind == ESISPickup.Kind.Key && slot.id == id) return true;
        return false;
    }

    public bool UseBattery(FirstPersonMapController player)
    {
        if (player == null || ESISGameOver.IsCaught) return false;
        int index = -1;
        if (slots[selected] != null && slots[selected].kind == ESISPickup.Kind.Battery) index = selected;
        else for (int i = 0; i < Capacity; i++)
            if (slots[i] != null && slots[i].kind == ESISPickup.Kind.Battery) { index = i; break; }
        if (index < 0) { Notify("No tienes pilas"); return false; }
        if (player.FlashlightBattery01 >= .9999f) { Notify("Bateria completa"); return false; }
        if (!player.RechargeFlashlight(batteryRecharge)) return false;
        if (--slots[index].count == 0) slots[index] = null;
        Notify("Bateria recargada: " + Mathf.CeilToInt(player.FlashlightBattery01 * 100f) + "%");
        Sound(.25f); return true;
    }

    private static void Fill(Rect r, Color c)
    {
        Color old = GUI.color; GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
    }
    private static GUIStyle Label(int size, TextAnchor anchor, Color color)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = true };
        s.normal.textColor = color; return s;
    }
    public void DrawNotice()
    {
        if (Time.unscaledTime >= noticeUntil || string.IsNullOrEmpty(notice)) return;
        float w = Mathf.Min(300f, Screen.width - 20f);
        float y = IsOpen ? Screen.height * .5f + Mathf.Min(145f, Screen.height * .28f) + 8f : Screen.height - 145f;
        var r = new Rect((Screen.width-w)*.5f, y, w, 28f);
        Fill(r, new Color(.04f,.04f,.04f,.86f));
        GUI.Label(r, notice, Label(13, TextAnchor.MiddleCenter, new Color(.92f,.90f,.84f)));
    }
    public void Draw(FirstPersonMapController player, LectorHojas lectorHojas)
    {
        if (!IsOpen) return;
        Color ink = new Color(.88f,.86f,.81f);
        Fill(new Rect(0,0,Screen.width,Screen.height), new Color(0,0,0,.64f));
        float w = Mathf.Min(560f, Screen.width - 24f), h = Mathf.Min(284f, Screen.height - 32f);
        float x = (Screen.width-w)*.5f, y = (Screen.height-h)*.5f;
        Fill(new Rect(x,y,w,h), new Color(.075f,.078f,.079f,.98f));
        Fill(new Rect(x,y,w,2), new Color(.58f,.58f,.54f));
        GUI.Label(new Rect(x+16,y+10,w-32,26), "INVENTARIO", Label(19,TextAnchor.MiddleLeft,ink));
        GUI.Label(new Rect(x+16,y+39,w-32,23), "TAB / ESC  ·  Cerrar     |     El juego sigue activo", Label(12,TextAnchor.MiddleLeft,ink));
        float gap = 7f, cell = (w-32f-gap*4f)/5f, cellH = Mathf.Min(73f,h*.27f);
        for (int i=0;i<Capacity;i++)
        {
            Rect r = new Rect(x+16+i*(cell+gap), y+68, cell, cellH);
            Fill(r, i==selected ? new Color(.68f,.67f,.60f) : new Color(.25f,.25f,.24f));
            Fill(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),new Color(.13f,.135f,.136f));
            Slot slot = slots[i];
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                selected=i;
                if (slot != null && slot.kind == ESISPickup.Kind.Note && lectorHojas != null)
                    lectorHojas.AbrirHojaGuardada(slot.id);
            }
            if (slot != null && slot.kind == ESISPickup.Kind.Battery)
            {
                float bw = Mathf.Min(30f,cell*.48f), bx = r.center.x-bw*.5f, by = r.y+12;
                Fill(new Rect(bx,by,bw,15),ink); Fill(new Rect(bx+2,by+2,bw-4,11),new Color(.16f,.16f,.15f));
                Fill(new Rect(bx+bw,by+4,3,7),ink); Fill(new Rect(bx+4,by+4,bw-8,7),new Color(.65f,.60f,.43f));
                GUI.Label(new Rect(r.x,r.y+30,r.width,r.height-30),"Pila x"+slot.count,Label(12,TextAnchor.MiddleCenter,ink));
            }
            else if (slot != null && slot.kind == ESISPickup.Kind.Key)
            {
                float cx = r.center.x, cy = r.y + 17f;
                Color gold = new Color(.76f,.68f,.44f);
                Fill(new Rect(cx-15,cy-6,12,12),gold);
                Fill(new Rect(cx-12,cy-3,6,6),new Color(.13f,.135f,.136f));
                Fill(new Rect(cx-4,cy-2,20,4),gold);
                Fill(new Rect(cx+7,cy+1,3,5),gold);
                Fill(new Rect(cx+13,cy+1,3,7),gold);
                GUI.Label(new Rect(r.x+2,r.y+29,r.width-4,r.height-29),slot.label,Label(11,TextAnchor.MiddleCenter,ink));
            }
            else GUI.Label(r, slot == null ? "—" : slot.label,Label(12,TextAnchor.MiddleCenter,ink));
        }
        Slot current = slots[selected];
        float detailsY = y+68+cellH+9;
        GUI.Label(new Rect(x+16,detailsY,w-32,24), current == null ? "Espacio vacio" : current.label,Label(15,TextAnchor.MiddleLeft,ink));
        string detail = current == null ? "Recoge objetos con clic izquierdo." : current.kind == ESISPickup.Kind.Battery
            ? "Recupera " + Mathf.RoundToInt(batteryRecharge*100f) + "% de la linterna. R para usar una pila."
            : current.kind == ESISPickup.Kind.Note ? "Clic para leer esta hoja." : current.description;
        float buttonY = y+h-43;
        GUI.Label(new Rect(x+16,detailsY+24,w-32,Mathf.Max(22,buttonY-detailsY-28)),detail,Label(12,TextAnchor.UpperLeft,ink));
        if (current != null && current.kind == ESISPickup.Kind.Battery)
        {
            bool old = GUI.enabled;
            GUI.enabled = old && player.FlashlightBattery01 < .9999f;
            if (GUI.Button(new Rect(x+16,buttonY,Mathf.Min(160,w-32),29),"Usar pila")) UseBattery(player);
            GUI.enabled=old;
        }
        GUI.Label(new Rect(x+16,buttonY,w-32,29),"Pilas: "+BatteryCount,Label(12,TextAnchor.MiddleRight,ink));
    }
}
