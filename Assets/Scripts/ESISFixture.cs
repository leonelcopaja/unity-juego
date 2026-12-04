using UnityEngine;

// Light and visible fluorescent surface always switch together.
public class ESISFixture : MonoBehaviour
{
    public Light source;
    public Renderer emitter;
    public bool flickers;
    public int seed;
    public float brightness=3.2f;
    public Color emission=new Color(.45f,.62f,.52f);
    MaterialPropertyBlock block;
    float nextEvent,burstEnd,nextPulse;
    System.Random random;
    bool lit=true;
    void OnEnable(){random=new System.Random(seed);nextEvent=Time.time+4+(float)random.NextDouble()*13;SetLit(true);}
    void Update()
    {
        if(!flickers)return;
        float t=Time.time;
        if(t>=nextEvent){burstEnd=t+.4f+(float)random.NextDouble()*.9f;nextEvent=t+8+(float)random.NextDouble()*18;nextPulse=t;}
        if(t<burstEnd&&t>=nextPulse){SetLit(!lit);nextPulse=t+.06f+(float)random.NextDouble()*.15f;}
        else if(t>=burstEnd&&!lit)SetLit(true);
    }
    public void SetLit(bool value)
    {
        lit=value;if(source!=null){source.enabled=value;source.intensity=brightness;}
        if(emitter!=null){if(block==null)block=new MaterialPropertyBlock();emitter.GetPropertyBlock(block);block.SetColor("_EmissionColor",value?emission:Color.black);emitter.SetPropertyBlock(block);}
    }
    void OnDisable(){SetLit(true);}
}
