using System;
using UnityEngine;

// Independent clock per puzzle/phase. The player ticks only the currently open UI.
[Serializable]
public sealed class ESISTimerSettings
{
    public bool enabled = true;
    [Min(1f)] public float seconds = 30f;
    [Min(0f)] public float firstErrorPenalty = 5f;
    [Min(0f)] public float secondErrorPenalty = 15f;
    public bool jumpscareOnFailure = true;
}

public sealed class ESISMinigameTimer
{
    private readonly ESISTimerSettings settings;
    private bool pendingFailure;
    public float Remaining { get; private set; }
    public int Errors { get; private set; }
    public bool Failed { get; private set; }
    public bool Completed { get; private set; }
    public bool Enabled => settings != null && settings.enabled;
    public ESISMinigameTimer(ESISTimerSettings value) { settings = value; Reset(); }
    public void Reset() { Remaining = Mathf.Max(1f, settings != null ? settings.seconds : 30f); Errors = 0; Failed = Completed = pendingFailure = false; }
    public void Complete() { Completed = true; pendingFailure = false; }
    public void Tick(float dt)
    {
        if (!Enabled || Failed || Completed) return;
        Remaining = Mathf.Max(0f, Remaining - Mathf.Max(0f, dt));
        if (Remaining <= 0f) Fail();
    }
    public void Error()
    {
        if (!Enabled || Failed || Completed) return;
        Errors++;
        Remaining = Mathf.Max(0f, Remaining - Mathf.Max(0f, Errors == 1 ? settings.firstErrorPenalty : settings.secondErrorPenalty));
        if (Errors >= 3 || Remaining <= 0f) Fail();
    }
    private void Fail() { Failed = true; Remaining = 0f; pendingFailure = settings.jumpscareOnFailure; }
    // Run capture only from Update, never from IMGUI. No enemy relocation until actual defeat.
    public bool ProcessFailure(FirstPersonMapController player)
    {
        if (!pendingFailure) return false;
        pendingFailure = false;
        if (player == null || ESISGameOver.IsCaught) return false;
        PatrullaNavMesh closest = null;
        float distance = float.PositiveInfinity;
        foreach (var hunter in UnityEngine.Object.FindObjectsByType<PatrullaNavMesh>())
        {
            if (hunter == null || !hunter.isActiveAndEnabled || hunter.gameObject.scene != player.gameObject.scene) continue;
            float d = (hunter.transform.position - player.transform.position).sqrMagnitude;
            if (d < distance) { distance = d; closest = hunter; }
        }
        return closest != null && ESISGameOver.TryCapture(player, closest);
    }
    public string Status => Failed ? "TIEMPO AGOTADO / INTENTOS AGOTADOS" : Completed ? "COMPLETADO" :
        $"TIEMPO {Mathf.CeilToInt(Remaining) / 60:00}:{Mathf.CeilToInt(Remaining) % 60:00}   ·   Errores: {Errors}/3";
}
