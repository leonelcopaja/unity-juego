using UnityEngine;

// Hinged door with a solid leaf. The sweep stops if it would trap the player.
public class ESISDoor : MonoBehaviour
{
    public string roomName;
    public Transform leaf;
    public float width = 1.5f;
    public float height = 2.3f;
    public float speed = 100f;
    [Header("Cerradura (opcional)")]
    [SerializeField] private bool startsLocked = false;
    [SerializeField] private string requiredKeyId = "laboratorio_a";
    [SerializeField] private string requiredKeyName = "Llave del Laboratorio A";
    private bool unlocked;
    private float lockedNoticeUntil;
    private AudioClip unlockClip;
    public bool IsLocked => startsLocked && !unlocked;
    public string RequiredKeyId => requiredKeyId;
    public bool IsOpen { get; private set; }
    public bool IsBlocked { get; private set; }
    float angle, target;
    AudioSource audioSource;
    AudioClip creak,closing;
    void Awake(){audioSource=gameObject.AddComponent<AudioSource>();audioSource.spatialBlend=1;audioSource.minDistance=1;audioSource.maxDistance=13;audioSource.rolloffMode=AudioRolloffMode.Linear;audioSource.volume=.48f;creak=Resources.Load<AudioClip>("ESISAudio/door_creak");closing=Resources.Load<AudioClip>("ESISAudio/door_close");unlockClip=Resources.Load<AudioClip>("ESISAudio/switch_click");}
    public string Prompt => GetPrompt(null);

    public string GetPrompt(ESISInventory inventory)
    {
        if (IsBlocked) return "Paso ocupado — aléjate de la puerta";
        if (IsOpen) return "E · Cerrar " + roomName;
        if (!IsLocked) return "E · Abrir " + roomName;
        if (inventory != null && inventory.HasKey(requiredKeyId)) return "E · Desbloquear " + roomName;
        string keyName = string.IsNullOrWhiteSpace(requiredKeyName) ? requiredKeyId : requiredKeyName;
        return (Time.unscaledTime < lockedNoticeUntil ? "Necesitas: " : "Cerrada · Necesitas: ") + keyName;
    }

    // Keep the original signature for existing editor tools and other callers.
    public void Toggle(Vector3 playerPosition) { TryToggle(playerPosition, null); }

    public bool TryToggle(Vector3 playerPosition, ESISInventory inventory)
    {
        if (IsLocked && !IsOpen)
        {
            if (inventory == null || !inventory.HasKey(requiredKeyId))
            {
                lockedNoticeUntil = Time.unscaledTime + 1.6f;
                // Short mechanical click; the leaf never moves while locked.
                if (unlockClip != null && audioSource != null) audioSource.PlayOneShot(unlockClip, .16f);
                return false;
            }
            unlocked = true;
            if (unlockClip != null && audioSource != null) audioSource.PlayOneShot(unlockClip, .55f);
        }
        IsBlocked=false;
        if(IsOpen){IsOpen=false;target=0;if(closing!=null && audioSource!=null)audioSource.PlayOneShot(closing,.38f);}
        else {IsOpen=true;target=transform.InverseTransformPoint(playerPosition).z<0 ? -105f : 105f;if(creak!=null && audioSource!=null)audioSource.PlayOneShot(creak,.38f);}
        return true;
    }
    void Update(){Advance(Time.deltaTime);}
    public void Advance(float seconds)
    {
        if(leaf==null||Mathf.Approximately(angle,target))return;
        float next=Mathf.MoveTowards(angle,target,speed*seconds);
        Quaternion rotation=transform.rotation*Quaternion.Euler(0,next,0);
        Vector3 center=transform.position+rotation*new Vector3(width/2,height/2,0);
        // Opening swings away from the user. A blocked close reverses to avoid trapping them.
        if(!IsOpen)foreach(var c in Physics.OverlapBox(center,new Vector3(width/2,height/2,.055f),rotation,~0,QueryTriggerInteraction.Ignore))
        {
            if(c.GetComponent<CharacterController>()==null)continue;
            IsBlocked=true;IsOpen=true;target=angle<0?-105:105;return;
        }
        IsBlocked=false;angle=next;leaf.localRotation=Quaternion.Euler(0,angle,0);
    }
    public void SetImmediate(bool open)
    {
        IsOpen=open;IsBlocked=false;angle=target=open?-105:0;
        if(leaf!=null)leaf.localRotation=Quaternion.Euler(0,angle,0);
    }
}
