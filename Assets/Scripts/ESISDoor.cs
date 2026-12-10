using UnityEngine;

// Hinged door with a solid leaf. The sweep stops if it would trap the player.
public class ESISDoor : MonoBehaviour
{
    public string roomName;
    public Transform leaf;
    public float width = 1.5f;
    public float height = 2.3f;
    public float speed = 100f;
    public bool IsOpen { get; private set; }
    public bool IsBlocked { get; private set; }
    float angle, target;
    AudioSource audioSource;
    AudioClip creak,closing;
    void Awake(){audioSource=gameObject.AddComponent<AudioSource>();audioSource.spatialBlend=1;audioSource.minDistance=1;audioSource.maxDistance=13;audioSource.rolloffMode=AudioRolloffMode.Linear;audioSource.volume=.48f;creak=Resources.Load<AudioClip>("ESISAudio/door_creak");closing=Resources.Load<AudioClip>("ESISAudio/door_close");}
    public string Prompt => IsBlocked ? "Paso ocupado — aléjate de la puerta" : "E · " + (IsOpen ? "Cerrar " : "Abrir ") + roomName;

    public void Toggle(Vector3 playerPosition)
    {
        IsBlocked=false;
        if(IsOpen){IsOpen=false;target=0;if(closing!=null)audioSource.PlayOneShot(closing,.38f);}
        else {IsOpen=true;target=transform.InverseTransformPoint(playerPosition).z<0 ? -105f : 105f;if(creak!=null)audioSource.PlayOneShot(creak,.38f);}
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
