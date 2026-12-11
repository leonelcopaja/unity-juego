using UnityEngine;

[DisallowMultipleComponent]
public sealed class ESISElectricalPanel : MonoBehaviour
{
    public string panelName = "Tablero eléctrico";
    public ESISPowerCircuit[] circuits = { new ESISPowerCircuit() };
    private Vector2 scroll;
    private string message;
    private AudioSource clickSource;
    private AudioClip clickClip;
    public string PanelName => string.IsNullOrWhiteSpace(panelName) ? "Tablero eléctrico" : panelName;

    private void Awake()
    {
        clickSource = gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 1f;
        clickSource.minDistance = .5f;
        clickSource.maxDistance = 6f;
        clickClip = Resources.Load<AudioClip>("ESISAudio/switch_click");
    }
    private void OnEnable()
    {
        if (circuits == null) return;
        foreach (var c in circuits)
            if (c != null && !c.Bind(gameObject.scene, out string error))
                Debug.LogWarning(PanelName + " / " + c.DisplayName + ": " + error, this);
    }
    private void OnDisable()
    {
        if (circuits == null) return;
        foreach (var c in circuits) if (c != null) c.Unbind();
    }
    public bool HasConfiguredCircuit(int index)
    { return isActiveAndEnabled && circuits != null && index >= 0 && index < circuits.Length && circuits[index] != null && circuits[index].IsConfigured; }
    public bool HasPower(int index)
    { return HasConfiguredCircuit(index) && circuits[index].IsPowered; }
    // API for future events. Restoring power never forces a light on.
    public bool SetCircuitFaulted(int index, bool faulted)
    {
        if (!isActiveAndEnabled || circuits == null || index < 0 || index >= circuits.Length || circuits[index] == null || !circuits[index].IsConfigured) return false;
        circuits[index].SetFaulted(faulted); return true;
    }
    public void ResetView() { scroll = Vector2.zero; message = ""; }
    private static void Fill(Rect r, Color c)
    { Color old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
    private static GUIStyle Text(int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = true };
        style.normal.textColor = color; return style;
    }
    // Returns true when the player closes the interface. World time stays active.
    public bool Draw(ESISInventory inventory)
    {
        if (!isActiveAndEnabled || ESISGameOver.IsCaught) return true;
        Color ink = new Color(.91f,.89f,.83f);
        Color green = new Color(.53f,.79f,.60f), red = new Color(.92f,.47f,.41f);
        float w = Mathf.Min(620f, Screen.width-24f), h = Mathf.Min(430f, Screen.height-24f);
        float x = (Screen.width-w)*.5f, y = (Screen.height-h)*.5f;
        Fill(new Rect(0,0,Screen.width,Screen.height),new Color(0,0,0,.67f));
        Fill(new Rect(x,y,w,h),new Color(.07f,.08f,.08f,.98f));
        Fill(new Rect(x,y,w,2),new Color(.60f,.55f,.40f));
        GUI.Label(new Rect(x+16,y+10,w-32,32),PanelName,Text(21,ink));
        GUI.Label(new Rect(x+16,y+43,w-32,25),"Fusibles disponibles: " + (inventory == null ? 0 : inventory.FuseCount) + "  |  El juego sigue activo",Text(13,ink));
        int n = circuits == null ? 0 : circuits.Length;
        Rect viewport = new Rect(x+16,y+78,w-32,h-155);
        float innerW = Mathf.Max(20,viewport.width-20);
        scroll = GUI.BeginScrollView(viewport,scroll,new Rect(0,0,innerW,Mathf.Max(viewport.height,n*60f)));
        for (int i=0;i<n;i++)
        {
            var c = circuits[i];
            Rect row = new Rect(0,i*60f,innerW,54f);
            Fill(row,new Color(.13f,.145f,.145f));
            bool valid = c != null && c.IsConfigured, powered = valid && c.IsPowered;
            float buttonW = Mathf.Min(116f,innerW*.32f);
            Fill(new Rect(7,row.y+11,5,32),valid ? powered ? green : red : Color.gray);
            GUI.Label(new Rect(20,row.y+3,innerW-buttonW-35,25),c == null ? "Sin configurar" : c.DisplayName,Text(14,ink));
            GUI.Label(new Rect(20,row.y+27,innerW-buttonW-35,23),!valid ? "Sin configurar" : powered ? "Operativo" : "Fusible ausente",Text(12,valid && powered ? green : red));
            bool old = GUI.enabled;
            GUI.enabled = old && valid && !powered && inventory != null && inventory.FuseCount > 0 && Time.timeScale > 0f;
            if (GUI.Button(new Rect(innerW-buttonW-6,row.y+12,buttonW,30),powered ? "Operativo" : "Instalar"))
            {
                if (c.TryRepair(inventory))
                {
                    message = "Circuito reparado. Ya puedes encender sus luces.";
                    if (clickClip != null && clickSource != null) clickSource.PlayOneShot(clickClip,.45f);
                }
            }
            GUI.enabled = old;
        }
        if (n == 0) GUI.Label(new Rect(4,4,innerW-8,40),"Este tablero no tiene circuitos asignados.",Text(13,red));
        GUI.EndScrollView();
        GUI.Label(new Rect(x+16,y+h-72,w-32,30),string.IsNullOrEmpty(message) ? "Cada reparación consume un fusible." : message,Text(12,ink));
        return GUI.Button(new Rect(x+16,y+h-37,w-32,28),"Cerrar  ·  ESC");
    }
}
