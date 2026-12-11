using UnityEngine;

public class ESISLightSwitch : MonoBehaviour
{
    public string circuitName="Luces";
    public ESISFixture[] fixtures;
    public Transform rocker;
    public bool IsOn=>fixtures!=null&&fixtures.Length>0&&fixtures[0]!=null&&fixtures[0].IsLit;
    public bool HasPower
    {
        get
        {
            if (fixtures == null) return true;
            foreach (var f in fixtures) if (f != null && !f.HasPower) return false;
            return true;
        }
    }
    public string Prompt=>HasPower ? "Clic · "+(IsOn?"Apagar ":"Encender ")+circuitName : "Sin electricidad · "+circuitName;
    bool lastVisual;
    AudioSource clickSource;AudioClip clickClip;
    void Awake(){clickSource=gameObject.AddComponent<AudioSource>();clickSource.spatialBlend=1;clickSource.minDistance=.5f;clickSource.maxDistance=6;clickSource.volume=.46f;clickClip=Resources.Load<AudioClip>("ESISAudio/switch_click");}
    public void Toggle(){if(!HasPower)return;bool value=!IsOn;if(fixtures!=null)foreach(var f in fixtures)if(f!=null)f.SetLit(value);UpdateVisual();if(clickClip!=null)clickSource.PlayOneShot(clickClip);}
    void Start(){UpdateVisual();}
    void LateUpdate(){if(lastVisual!=IsOn)UpdateVisual();}
    void UpdateVisual(){lastVisual=IsOn;if(rocker!=null)rocker.localRotation=Quaternion.Euler(lastVisual?-12:12,0,0);}
}
