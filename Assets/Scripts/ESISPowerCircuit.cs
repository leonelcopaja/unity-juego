using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A panel circuit owns a group of luminaires, not an individual switch.
[Serializable]
public sealed class ESISPowerCircuit
{
    public string circuitName = "Circuito";
    public bool startsFaulted;
    public ESISLightSwitch[] switches = Array.Empty<ESISLightSwitch>();
    [NonSerialized] private HashSet<ESISFixture> fixtures;
    [NonSerialized] private bool initialized, faulted;
    public bool IsConfigured
    {
        get
        {
            if (fixtures == null || fixtures.Count == 0) return false;
            foreach (var f in fixtures) if (f == null) return false;
            return true;
        }
    }
    public bool IsPowered => IsConfigured && !faulted;
    public string DisplayName => string.IsNullOrWhiteSpace(circuitName) ? "Circuito" : circuitName;

    internal bool Bind(Scene scene, out string error)
    {
        error = null;
        if (!initialized) { faulted = startsFaulted; initialized = true; }
        var found = new HashSet<ESISFixture>();
        if (switches != null)
            foreach (var sw in switches)
            {
                if (sw == null || sw.gameObject.scene != scene || sw.fixtures == null || sw.fixtures.Length == 0)
                { error = "Hay un interruptor sin referencia válida."; return false; }
                foreach (var f in sw.fixtures)
                {
                    if (f == null || f.gameObject.scene != scene)
                    { error = "Hay una luminaria sin referencia válida."; return false; }
                    found.Add(f);
                }
            }
        if (found.Count == 0) { error = "Asigna al menos un interruptor."; return false; }
        foreach (var f in found)
            if (!f.CanClaimPower(this))
            { error = "Las luminarias ya pertenecen a otro circuito. Agrupa los interruptores compartidos."; return false; }
        fixtures = found;
        foreach (var f in fixtures) { f.ClaimPower(this); f.SetCircuitPower(this, !faulted); }
        return true;
    }
    internal void Unbind()
    {
        if (fixtures == null) return;
        foreach (var f in fixtures) if (f != null) f.ReleasePower(this);
        fixtures = null;
    }
    public bool TryRepair(ESISInventory inventory)
    {
        if (!IsConfigured || !faulted || inventory == null || ESISGameOver.IsCaught || Time.timeScale <= 0f) return false;
        if (!inventory.TryConsumeFuse()) return false;
        SetFaulted(false);
        return true;
    }
    internal void SetFaulted(bool value)
    {
        faulted = value;
        if (fixtures == null) return;
        foreach (var f in fixtures) if (f != null) f.SetCircuitPower(this, !faulted);
    }
}
