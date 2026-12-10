using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class PatrullaNavMesh : MonoBehaviour
{
    public enum Territory { GroundFloor, UpperFloors }
    public Territory territory;
    public Transform[] puntosPatrulla;
    public float distanciaLlegada = 0.8f;

    private NavMeshAgent agent;
    private int indiceActual = 0;
    private Transform player;
    private AudioSource movementAudio,threatAudio;
    private AudioClip scream,threat;
    private float lastSeen=-100f,nextSound;
    private float nextRouteCheck;
    private float nextPatrolAttempt;
    private NavMeshPath route;
    private bool IsAllowedHeight(float y)=>territory==Territory.GroundFloor?y<2.1f:y>2.8f;
    private bool TryGetAllowedDestination(Vector3 destination,out Vector3 safeDestination)
    {
        safeDestination=default;
        if(!IsAllowedHeight(destination.y)||!agent.isOnNavMesh)return false;
        if(!NavMesh.SamplePosition(destination,out var sampled,1.2f,agent.areaMask)||!IsAllowedHeight(sampled.position.y))return false;
        if(!agent.CalculatePath(sampled.position,route)||route.status!=NavMeshPathStatus.PathComplete)return false;
        foreach(var corner in route.corners)if(!IsAllowedHeight(corner.y))return false;
        safeDestination=sampled.position;
        return true;
    }

    void Start()
    {
        if(route==null)route=new NavMeshPath();
        agent = GetComponent<NavMeshAgent>();
        var controller=FindFirstObjectByType<FirstPersonMapController>();if(controller!=null)player=controller.transform;
        movementAudio=gameObject.AddComponent<AudioSource>();movementAudio.spatialBlend=1;movementAudio.minDistance=1;movementAudio.maxDistance=12;movementAudio.volume=.14f;movementAudio.loop=true;movementAudio.clip=Resources.Load<AudioClip>("ESISAudio/steps_run");
        threatAudio=gameObject.AddComponent<AudioSource>();threatAudio.spatialBlend=1;threatAudio.minDistance=1;threatAudio.maxDistance=16;threatAudio.volume=.45f;scream=Resources.Load<AudioClip>("ESISAudio/enemy_scream");threat=Resources.Load<AudioClip>("ESISAudio/enemy_threat");
        IrAlSiguientePunto();
    }

    void Update()
    {
        if(agent==null){Start();if(agent==null)return;}
        if(!agent.isOnNavMesh)return;
        if(movementAudio!=null){if(agent.velocity.sqrMagnitude>.08f){if(movementAudio.clip!=null&&!movementAudio.isPlaying)movementAudio.Play();}else if(movementAudio.isPlaying)movementAudio.Stop();}
        if(player!=null)
        {
            var delta=player.position-transform.position;
            RaycastHit hit=default;
            bool inTerritory=IsAllowedHeight(player.position.y);
            if(!inTerritory&&Time.time-lastSeen<3f){lastSeen=-100f;agent.ResetPath();}
            bool visible=inTerritory&&delta.sqrMagnitude<64f&&!Physics.Linecast(transform.position+Vector3.up,player.position+Vector3.up,out hit,~0,QueryTriggerInteraction.Ignore);
            if(!visible&&inTerritory&&delta.sqrMagnitude<64f&&hit.collider!=null)visible=hit.collider.GetComponentInParent<FirstPersonMapController>()!=null;
            if(visible){lastSeen=Time.time;if(Time.time>nextSound&&threat!=null){threatAudio.PlayOneShot(threat,.65f);nextSound=Time.time+Random.Range(8f,14f);}}
            if(inTerritory&&Time.time-lastSeen<3f){agent.speed=2.25f;if(Time.time>=nextRouteCheck){nextRouteCheck=Time.time+.35f;if(TryGetAllowedDestination(player.position,out var safe))agent.SetDestination(safe);else {lastSeen=-100f;agent.ResetPath();}}if(Time.time-lastSeen<3f){if(visible&&delta.sqrMagnitude<6.25f&&Time.time>nextSound&&scream!=null){threatAudio.PlayOneShot(scream,.7f);nextSound=Time.time+8f;}return;}}
        }
        agent.speed=.7f;
        if (puntosPatrulla == null || puntosPatrulla.Length == 0) return;

        if (Time.time>=nextPatrolAttempt&&!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= distanciaLlegada))
        {
            nextPatrolAttempt=Time.time+1f;
            indiceActual = (indiceActual + 1) % puntosPatrulla.Length;
            IrAlSiguientePunto();
        }
    }

    void IrAlSiguientePunto()
    {
        if(agent==null||!agent.isOnNavMesh||puntosPatrulla==null||puntosPatrulla.Length==0)return;
        for(int i=0;i<puntosPatrulla.Length;i++)
        {
            var point=puntosPatrulla[(indiceActual+i)%puntosPatrulla.Length];
            if(point==null||!TryGetAllowedDestination(point.position,out var safe))continue;
            indiceActual=(indiceActual+i)%puntosPatrulla.Length;
            agent.SetDestination(safe);return;
        }
        agent.ResetPath();
    }
}
