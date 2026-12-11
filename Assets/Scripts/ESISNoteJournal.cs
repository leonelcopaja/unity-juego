using System.Collections.Generic;
using UnityEngine;

// Per-player, per-attempt journal. No scene objects, no Time.timeScale changes.
public sealed class ESISNoteJournal
{
    private sealed class Entry
    {
        public string id, title, body;
        public string solution, hint, answer = "", feedback = "";
        public bool showKey, solved;
        public ESISMinigameTimer timer;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private int selected = -1;
    private Vector2 listScroll, bodyScroll;
    public bool IsOpen { get; private set; }
    public int Count => entries.Count;

    public bool HasRead(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        foreach (Entry entry in entries)
            if (entry.id == id) return true;
        return false;
    }

    public bool HasSolved(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && entries.Exists(e => e.id == id && e.solved);
    }

    public bool Tick(float dt, FirstPersonMapController player)
    {
        if (!IsOpen || selected < 0 || selected >= entries.Count) return false;
        var entry = entries[selected];
        if (entry.timer == null || entry.solved) return false;
        entry.timer.Tick(dt);
        return entry.timer.ProcessFailure(player);
    }

    public void Read(ESISPickup note)
    {
        if (note == null || note.ItemKind != ESISPickup.Kind.Note || !note.Available) return;
        string id = note.ItemId;
        if (string.IsNullOrWhiteSpace(id)) id = "instance:" + note.GetEntityId().ToString();
        int index = entries.FindIndex(entry => entry.id == id);
        if (index < 0)
        {
            var entry = new Entry { id = id, title = note.DisplayName, body = note.Description };
            var cipher = note.GetComponent<ESISCipherNote>();
            if (cipher != null && cipher.enabled && !string.IsNullOrWhiteSpace(cipher.Solution))
            {
                entry.solution = cipher.Solution; entry.hint = cipher.Hint;
                entry.showKey = cipher.ShowKey; entry.timer = new ESISMinigameTimer(cipher.Timer);
            }
            entries.Add(entry);
            index = entries.Count - 1;
        }
        Select(index);
        IsOpen = true;
        // The journal owns a copy of the ID, title and body.
        // Disable the physical note only after it has been registered.
        note.gameObject.SetActive(false);
    }

    public void Open()
    {
        if (selected < 0 && entries.Count > 0) Select(0);
        IsOpen = true;
    }

    public void Close() { IsOpen = false; }

    private void Select(int index)
    {
        selected = index;
        bodyScroll = Vector2.zero;
    }

    private static void Fill(Rect r, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static GUIStyle Label(int size, Color color, TextAnchor anchor, bool bold = false)
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = size, alignment = anchor, wordWrap = true,
            richText = false, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
        };
        style.normal.textColor = color;
        return style;
    }

    // Returns true only when the close button is clicked. The player owns the cursor.
    public bool Draw()
    {
        if (!IsOpen) return false;
        Color light = new Color(.87f,.84f,.77f);
        Color ink = new Color(.20f,.16f,.12f);
        float w = Mathf.Min(850f, Screen.width - 24f);
        float h = Mathf.Min(560f, Screen.height - 24f);
        if (w < 300f || h < 220f)
        {
            GUI.Label(new Rect(8,8,Screen.width-16,40), "J / ESC · Cerrar diario");
            return false;
        }
        float x = (Screen.width-w)*.5f, y = (Screen.height-h)*.5f;
        Fill(new Rect(0,0,Screen.width,Screen.height), new Color(0,0,0,.68f));
        Fill(new Rect(x,y,w,h), new Color(.065f,.067f,.067f,.98f));
        Fill(new Rect(x,y,w,2), new Color(.57f,.51f,.39f));
        GUI.Label(new Rect(x+16,y+9,w-130,29),"DIARIO DE DOCUMENTOS",Label(19,light,TextAnchor.MiddleLeft,true));
        bool close = GUI.Button(new Rect(x+w-100,y+10,84,27),"Cerrar");
        GUI.Label(new Rect(x+16,y+40,w-32,23),"J / ESC · Cerrar    |    El juego sigue activo    |    Encontrados: "+Count,
            Label(12,light,TextAnchor.MiddleLeft));
        float sidebar = Mathf.Min(220f,w*.31f);
        Rect list = new Rect(x+14,y+72,sidebar,h-86);
        Rect paper = new Rect(list.xMax+12,list.y,x+w-14-list.xMax-12,list.height);
        Fill(list,new Color(.12f,.12f,.12f));
        Fill(paper,new Color(.84f,.79f,.67f));
        if (entries.Count == 0)
        {
            GUI.Label(new Rect(list.x+8,list.y+10,list.width-16,60),"Sin documentos",Label(13,light,TextAnchor.UpperLeft));
            GUI.Label(new Rect(paper.x+16,paper.y+20,paper.width-32,paper.height-40),
                "Aún no has encontrado notas.\n\nExplora las aulas, oficinas y laboratorios del pabellón.",
                Label(16,ink,TextAnchor.UpperLeft));
            return close;
        }
        float rowWidth = Mathf.Max(10,list.width-22);
        var rowStyle = Label(13,light,TextAnchor.MiddleLeft);
        rowStyle.padding = new RectOffset(7,7,4,4);
        rowStyle.hover.textColor = Color.white;
        var heights = new float[entries.Count];
        float total = 0;
        for (int i=0;i<entries.Count;i++)
        {
            heights[i] = Mathf.Max(43f,rowStyle.CalcHeight(new GUIContent(entries[i].title),rowWidth)+6f);
            total += heights[i]+4f;
        }
        listScroll = GUI.BeginScrollView(list,listScroll,new Rect(0,0,list.width-18,Mathf.Max(list.height-2,total)));
        float ry = 0;
        for (int i=0;i<entries.Count;i++)
        {
            Rect row = new Rect(2,ry,rowWidth,heights[i]);
            if (selected==i) Fill(row,new Color(.28f,.26f,.22f));
            if (GUI.Button(row,entries[i].title + (entries[i].timer != null ? (entries[i].solved ? " · OK" : " · ?") : ""),rowStyle)) Select(i);
            ry += heights[i]+4f;
        }
        GUI.EndScrollView();

        if (selected < 0 || selected >= entries.Count) return close;
        Entry current = entries[selected];
        if (current.timer != null)
        {
            DrawCipher(current, new Rect(paper.x+12,paper.y+12,paper.width-24,paper.height-24), ink);
            return close;
        }
        Rect viewport = new Rect(paper.x+12,paper.y+12,paper.width-24,paper.height-24);
        float textWidth = Mathf.Max(10f,viewport.width-22);
        var heading = Label(21,ink,TextAnchor.UpperLeft,true);
        var body = Label(16,ink,TextAnchor.UpperLeft);
        string text = string.IsNullOrWhiteSpace(current.body) ? "(Documento sin contenido)" : current.body;
        float titleH = Mathf.Max(30f,heading.CalcHeight(new GUIContent(current.title),textWidth));
        float bodyH = Mathf.Max(45f,body.CalcHeight(new GUIContent(text),textWidth));
        float contentH = 30+titleH+16+bodyH+12;
        bodyScroll = GUI.BeginScrollView(viewport,bodyScroll,new Rect(0,0,viewport.width-18,Mathf.Max(contentH,viewport.height-2)));
        GUI.Label(new Rect(0,0,textWidth,24),"PABELLÓN ESIS",Label(12,ink,TextAnchor.MiddleLeft,true));
        GUI.Label(new Rect(0,30,textWidth,titleH),current.title,heading);
        Fill(new Rect(0,30+titleH+5,textWidth,1),new Color(.54f,.48f,.38f));
        GUI.Label(new Rect(0,30+titleH+16,textWidth,bodyH),text,body);
        GUI.EndScrollView();
        return close;
    }
    private void DrawCipher(Entry entry, Rect viewport, Color ink)
    {
        var title = Label(19,ink,TextAnchor.UpperLeft,true);
        var body = Label(14,ink,TextAnchor.UpperLeft);
        var center = Label(14,ink,TextAnchor.MiddleCenter,true);
        var digit = Label(20,ink,TextAnchor.MiddleCenter,true);
        GUILayout.BeginArea(viewport);
        bodyScroll = GUILayout.BeginScrollView(bodyScroll);
        GUILayout.Label("DOCUMENTO CIFRADO · PIGPEN",body);
        GUILayout.Label(entry.title,title);
        if (entry.solved)
        {
            GUILayout.Label("MENSAJE DESCIFRADO",title);
            GUILayout.Label(entry.solution,title);
            GUILayout.Label("Documento validado y guardado en el diario.",body);
        }
        else
        {
            if(entry.timer.Enabled)
                GUILayout.Label(entry.timer.Status,Label(14, entry.timer.Remaining <= 10f ? new Color(.63f,.09f,.08f) : ink,TextAnchor.UpperLeft,true));
            float usable = Mathf.Max(70f,viewport.width-30f);
            int cols = Mathf.Max(2,Mathf.FloorToInt(usable/27f));
            int rows = Mathf.CeilToInt((float)entry.solution.Length/cols);
            Rect code=GUILayoutUtility.GetRect(usable,Mathf.Max(38f,rows*34f+8f));
            for(int i=0;i<entry.solution.Length;i++)
                ESISPigpen.DrawGlyph(new Rect(code.x+3+(i%cols)*27f,code.y+3+(i/cols)*34f,25,28),entry.solution[i],ink,digit);
            if (!string.IsNullOrWhiteSpace(entry.hint)) GUILayout.Label("Pista: " + entry.hint,body);
            if(entry.showKey)
            {
                GUILayout.Label("CLAVE DE SÍMBOLOS",title);
                int keyCols = Mathf.Max(2,Mathf.FloorToInt(usable/34f));
                Rect key=GUILayoutUtility.GetRect(usable,Mathf.CeilToInt(26f/keyCols)*43f);
                for(int i=0;i<26;i++)
                {
                    float x=key.x+(i%keyCols)*34f, y=key.y+(i/keyCols)*43f;
                    ESISPigpen.DrawGlyph(new Rect(x+4,y,26,26),(char)('A'+i),ink,digit);
                    GUI.Label(new Rect(x,y+26,34,17),((char)('A'+i)).ToString(),center);
                }
            }
            if(entry.timer.Failed)
            {
                GUILayout.Label("Intento fallido.",body);
                if(GUILayout.Button("Reintentar cifrado",GUILayout.Height(32)))
                { entry.timer.Reset(); entry.answer=""; entry.feedback=""; }
            }
            else
            {
                GUILayout.Label("Escribe el mensaje descifrado:",body);
                entry.answer=GUILayout.TextField(entry.answer,160,GUILayout.Height(30));
                if(GUILayout.Button("Validar mensaje",GUILayout.Height(32)))
                {
                    string answer=ESISCipherNote.Normalize(entry.answer);
                    if(answer.Length==0) entry.feedback="Escribe una respuesta.";
                    else if(answer==entry.solution)
                    { entry.solved=true; entry.timer.Complete(); entry.feedback="Mensaje validado."; }
                    else { entry.timer.Error(); entry.feedback="Mensaje incorrecto. Revisa los símbolos."; }
                }
                GUILayout.Label(entry.feedback,body);
            }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
