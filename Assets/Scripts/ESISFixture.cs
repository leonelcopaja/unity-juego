using UnityEngine;

// A luminaire is controlled only by its wall switches.
public class ESISFixture : MonoBehaviour
{
    public Light source;
    public Renderer emitter;
    [HideInInspector] public bool flickers;
    [HideInInspector] public int seed;
    public float brightness=3.2f;
    public Color emission=new Color(.45f,.62f,.52f);
    MaterialPropertyBlock block;
    [SerializeField] bool lit=true;
    private ESISPowerCircuit powerOwner;
    private bool hasPower = true;
    public bool HasPower => hasPower;
    public bool IsLit=>lit && hasPower;
    internal bool CanClaimPower(ESISPowerCircuit owner) => powerOwner == null || powerOwner == owner;
    internal void ClaimPower(ESISPowerCircuit owner) { powerOwner = owner; }
    internal void SetCircuitPower(ESISPowerCircuit owner, bool available)
    {
        if (powerOwner != owner) return;
        hasPower = available;
        if (!available) SetLit(false);
    }
    internal void ReleasePower(ESISPowerCircuit owner)
    {
        if (powerOwner != owner) return;
        powerOwner = null; hasPower = true;
    }
    void OnEnable(){SetLit(lit);}
    public void SetLit(bool value)
    {
        value = value && hasPower;
        lit=value;if(source!=null){source.enabled=value;source.intensity=brightness;}
        if(emitter!=null){if(block==null)block=new MaterialPropertyBlock();emitter.GetPropertyBlock(block);block.SetColor("_EmissionColor",value?emission:Color.black);block.SetColor("_BaseColor",value?new Color(.92f,.97f,.94f):new Color(.035f,.04f,.04f));emitter.SetPropertyBlock(block);}
    }
}
