using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

// Scene-local night state and restrained ambience. Existing architecture is untouched.
public class ESISGameAtmosphere : MonoBehaviour
{
    AudioSource bed,sporadic;
    AudioClip[] stings;
    float nextCue,nextBedChange;
    bool bedAudible=true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register(){SceneManager.sceneLoaded+=SceneReady;}
    static void SceneReady(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!="SampleScene")return;
        foreach(var fixture in Object.FindObjectsByType<ESISFixture>(FindObjectsSortMode.None))fixture.SetLit(false);
        var go=new GameObject("Ambiente nocturno y sonidos discretos");go.AddComponent<ESISGameAtmosphere>();
    }
    void Awake()
    {
        bed=gameObject.AddComponent<AudioSource>();bed.spatialBlend=0;bed.loop=true;bed.volume=0;bed.clip=Resources.Load<AudioClip>("ESISAudio/ambience");if(bed.clip!=null)bed.Play();nextBedChange=Time.time+Random.Range(16f,28f);
        sporadic=gameObject.AddComponent<AudioSource>();sporadic.spatialBlend=.65f;sporadic.minDistance=2;sporadic.maxDistance=18;sporadic.volume=.18f;
        stings=new[]{Resources.Load<AudioClip>("ESISAudio/radio_sweep"),Resources.Load<AudioClip>("ESISAudio/static_burst"),Resources.Load<AudioClip>("ESISAudio/glitch")}.Where(x=>x!=null).ToArray();
        nextCue=Time.time+Random.Range(22f,42f);
    }
    void Update()
    {
        if(Time.time>=nextBedChange){bedAudible=!bedAudible;nextBedChange=Time.time+(bedAudible?Random.Range(14f,25f):Random.Range(16f,32f));}
        bed.volume=Mathf.MoveTowards(bed.volume,bedAudible?.065f:0,Time.deltaTime*.014f);
        if(Time.time<nextCue||stings.Length==0)return;
        var player=Object.FindFirstObjectByType<FirstPersonMapController>();
        if(player!=null)transform.position=player.transform.position+Random.insideUnitSphere*Random.Range(7f,14f);
        sporadic.PlayOneShot(stings[Random.Range(0,stings.Length)]);
        nextCue=Time.time+Random.Range(27f,55f);
    }
}
