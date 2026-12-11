using System;
using UnityEngine;
using UnityEngine.Events;

// Scene-local objective sequence with temporary HUD and read-only pause summary.
[DisallowMultipleComponent]
public sealed class ESISMissionSystem : MonoBehaviour
{
    public enum ObjectiveKind { ReadNote, CollectKey, UnlockDoor, ReachPoint, TurnOnLight, CompleteComputer, SolveCipher, RestorePower }

    [Serializable]
    public sealed class Objective
    {
        public string description;
        public ObjectiveKind kind;
        public ESISPickup pickup;
        public ESISDoor door;
        public Transform point;
        [Min(.25f)] public float radius = 1.5f;
        public ESISLightSwitch lightSwitch;
        public ESISComputerMinigame computer;
        public ESISElectricalPanel powerPanel;
        [Min(0)] public int powerCircuitIndex;

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(description)) return "Falta la descripción.";
            switch (kind)
            {
                case ObjectiveKind.ReadNote:
                case ObjectiveKind.SolveCipher:
                case ObjectiveKind.CollectKey:
                    if (pickup == null) return "Falta el objeto recogible.";
                    var expected = kind == ObjectiveKind.CollectKey ? ESISPickup.Kind.Key : ESISPickup.Kind.Note;
                    if (kind == ObjectiveKind.SolveCipher && (pickup.GetComponent<ESISCipherNote>() == null || !pickup.GetComponent<ESISCipherNote>().enabled || string.IsNullOrWhiteSpace(pickup.GetComponent<ESISCipherNote>().Solution))) return "Falta un cifrado válido.";
                    if (pickup.ItemKind != expected) return "Tipo de objeto incorrecto.";
                    return string.IsNullOrWhiteSpace(pickup.ItemId) ? "El objeto necesita un Item Id." : null;
                case ObjectiveKind.UnlockDoor: return door == null ? "Falta la puerta." : null;
                case ObjectiveKind.ReachPoint: return point == null || radius <= 0 ? "Falta el punto o el radio es inválido." : null;
                case ObjectiveKind.TurnOnLight: return lightSwitch == null ? "Falta el interruptor." : null;
                case ObjectiveKind.CompleteComputer: return computer == null ? "Falta la computadora." : null;
                case ObjectiveKind.RestorePower:
                    return powerPanel == null || !powerPanel.HasConfiguredCircuit(powerCircuitIndex) ? "Asigna un tablero y un índice de circuito válidos." : null;
                default: return "Tipo de objetivo desconocido.";
            }
        }

        public bool Met(FirstPersonMapController player)
        {
            switch (kind)
            {
                case ObjectiveKind.SolveCipher:
                    return pickup != null && player.Journal.HasSolved(pickup.ItemId);
                case ObjectiveKind.ReadNote:
                    return pickup != null && player.Journal.HasRead(pickup.ItemId);
                case ObjectiveKind.CollectKey:
                    return pickup != null && player.Inventory != null && player.Inventory.HasKey(pickup.ItemId);
                case ObjectiveKind.UnlockDoor:
                    return door != null && !door.IsLocked;
                case ObjectiveKind.ReachPoint:
                    if (point == null) return false;
                    // Use the player's feet, and reject positions on a different floor.
                    var controller = player.GetComponent<CharacterController>();
                    Vector3 feet = controller != null ? new Vector3(controller.bounds.center.x, controller.bounds.min.y, controller.bounds.center.z) : player.transform.position;
                    Vector3 offset = feet - point.position;
                    return Mathf.Abs(offset.y) <= 1.2f && new Vector2(offset.x, offset.z).sqrMagnitude <= radius * radius;
                case ObjectiveKind.TurnOnLight:
                    return lightSwitch != null && lightSwitch.IsOn;
                case ObjectiveKind.CompleteComputer: return computer != null && computer.IsComplete;
                case ObjectiveKind.RestorePower: return powerPanel != null && powerPanel.HasPower(powerCircuitIndex);
                default: return false;
            }
        }
    }

    [SerializeField] private string missionName = "El encierro";
    [SerializeField] private FirstPersonMapController player;
    [SerializeField] private Objective[] objectives = Array.Empty<Objective>();
    [SerializeField] private UnityEvent onMissionCompleted = new UnityEvent();
    [Header("Aviso de objetivo")]
    [SerializeField, Min(0.5f)] private float hudVisibleSeconds = 5f;
    [SerializeField, Min(0.1f)] private float hudFadeSeconds = 1.25f;
    private int current;
    private string setupError;
    private string notification;
    private float noticeRemaining;
    private bool ready;
    public int CompletedCount => current;
    public int TotalCount => objectives == null ? 0 : objectives.Length;
    public bool IsComplete => ready && current == TotalCount;
    public UnityEvent OnMissionCompleted => onMissionCompleted;
    public string MissionName => missionName;
    public bool IsReady => ready;
    public string SetupError => setupError;
    public string CurrentDescription => !ready ? (setupError ?? "Misión no iniciada.") :
        IsComplete ? "Misión completada" : objectives[current].description;
    public string GetCompletedDescription(int index)
    {
        return index >= 0 && index < current && index < TotalCount ? objectives[index].description : string.Empty;
    }
    private float NoticeDuration => Mathf.Max(0.5f, hudVisibleSeconds) + Mathf.Max(0.1f, hudFadeSeconds);

    // Editor helper. Assigns only this component's configuration.
    public void Configure(string title, FirstPersonMapController actor, Objective[] steps)
    {
        missionName = title;
        player = actor;
        objectives = steps;
    }

    // Campaign changes only the title; progress and references remain intact.
    public void SetCampaignTitle(string title) { missionName = title; }

    private void Start()
    {
        if (player == null)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var candidate = root.GetComponentInChildren<FirstPersonMapController>();
                if (candidate == null) continue;
                if (player != null) { Fail("Hay más de un jugador. Asigna Player en Inspector."); return; }
                player = candidate;
            }
        }
        if (player == null) { Fail("Asigna Player en Inspector."); return; }
        if (TotalCount == 0) { Fail("No hay objetivos configurados."); return; }
        for (int i = 0; i < TotalCount; i++)
        {
            string error = objectives[i] == null ? "Objetivo vacío." : objectives[i].Validate();
            if (error != null) { Fail("Objetivo " + (i + 1) + ": " + error); return; }
            if (objectives[i].kind == ObjectiveKind.UnlockDoor && !objectives[i].door.IsLocked)
            { Fail("Objetivo " + (i + 1) + ": activa Starts Locked en la puerta."); return; }
        }
        ready = true;
        notification = "Nueva misión";
        noticeRemaining = NoticeDuration;
    }

    private void Fail(string message)
    {
        setupError = message;
        Debug.LogError("ESIS objetivos: " + message, this);
    }

    private void LateUpdate()
    {
        if (!ready || player == null || !player.isActiveAndEnabled || ESISGameOver.IsCaught || Time.timeScale <= 0f) return;
        // Let the player read the note before advancing the HUD. Existing gameplay continues.
        if (player.IsUsingComputer || player.IsUsingElectricalPanel || player.Journal.IsOpen || (player.Inventory != null && player.Inventory.IsOpen)) return;
        noticeRemaining = Mathf.Max(0f, noticeRemaining - Time.deltaTime);
        if (IsComplete || !objectives[current].Met(player)) return;
        current++;
        notification = IsComplete ? "Misión completada" : "Objetivo completado · Nuevo objetivo";
        noticeRemaining = NoticeDuration;
        if (IsComplete) onMissionCompleted?.Invoke();
    }

    private static void Fill(Rect r, Color color)
    {
        Color before = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = before;
    }
    private static GUIStyle Label(int size, Color color, bool bold = false)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = true,
            alignment = TextAnchor.UpperLeft, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
        style.normal.textColor = color;
        return style;
    }
    private void OnGUI()
    {
        if (ESISGameOver.IsCaught || Time.timeScale <= 0f) return;
        if (player != null && (!player.isActiveAndEnabled || player.IsUsingComputer || player.IsUsingElectricalPanel || player.Journal.IsOpen || (player.Inventory != null && player.Inventory.IsOpen))) return;
        if (!ready && setupError == null) return;
        if (setupError == null && noticeRemaining <= 0f) return;
        float opacity = setupError != null ? 1f : Mathf.Clamp01(noticeRemaining / Mathf.Max(0.1f, hudFadeSeconds));
        float w = Mathf.Min(370f, Screen.width - 36f);
        if (w < 100f) return;
        const float x = 18f, y = 65f;
        int previousDepth = GUI.depth;
        Color previousColor = GUI.color;
        GUI.depth = 5;
        try
        {
            var ivory = new Color(.91f,.89f,.83f);
            var gold = new Color(.79f,.70f,.51f);
            var heading = Label(12,gold,true);
            var body = Label(16,ivory,true);
            var small = Label(12,ivory);
            string caption = setupError != null ? "CONFIGURACIÓN DE MISIÓN" : "MISIÓN · " + missionName;
            string text = setupError ?? (IsComplete ? "Misión completada" : objectives[current].description);
            string progress = setupError != null ? "Revisa el Inspector." : "Objetivos: " + current + " / " + TotalCount;
            float titleH = Mathf.Max(18f,heading.CalcHeight(new GUIContent(caption),w-24));
            float textH = Mathf.Max(24f,body.CalcHeight(new GUIContent(text),w-24));
            float h = 12 + titleH + 4 + textH + 6 + 18 + 12;
            if (setupError == null && !IsComplete) h += 20;
            Fill(new Rect(x,y,w,h), new Color(.045f,.05f,.05f,.86f * opacity));
            Fill(new Rect(x,y,2,h),new Color(gold.r,gold.g,gold.b,opacity));
            GUI.color = new Color(1f,1f,1f,opacity);
            float yy = y+10;
            GUI.Label(new Rect(x+12,yy,w-24,titleH),caption,heading); yy += titleH+4;
            GUI.Label(new Rect(x+12,yy,w-24,textH),text,body); yy += textH+6;
            GUI.Label(new Rect(x+12,yy,w-24,18),progress,small); yy += 20;
            if (setupError == null && !IsComplete)
                GUI.Label(new Rect(x+12,yy,w-24,18),notification,heading);
        }
        finally { GUI.depth = previousDepth; GUI.color = previousColor; }
    }
    private void OnDrawGizmosSelected()
    {
        if (objectives == null) return;
        Gizmos.color = new Color(.8f,.7f,.3f,.85f);
        foreach (var step in objectives)
            if (step != null && step.kind == ObjectiveKind.ReachPoint && step.point != null)
                Gizmos.DrawWireSphere(step.point.position, step.radius);
    }
}
