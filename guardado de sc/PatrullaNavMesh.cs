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
    private AudioSource movementAudio;
    private AudioClip walkSteps, runSteps;
    private float lastSeen=-100f;
    [SerializeField, Min(0.6f)] private float captureDistance = 1.15f;
    private bool captured;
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
        movementAudio=gameObject.AddComponent<AudioSource>();movementAudio.spatialBlend=1;movementAudio.minDistance=1;movementAudio.maxDistance=12;movementAudio.volume=.14f;movementAudio.loop=true;walkSteps=Resources.Load<AudioClip>("ESISAudio/steps_tile");runSteps=Resources.Load<AudioClip>("ESISAudio/steps_run");movementAudio.clip=walkSteps!=null?walkSteps:runSteps;
        IrAlSiguientePunto();
    }

    void Update()
    {
        if(captured || ESISGameOver.IsCaught)return;
        if(agent==null){Start();if(agent==null)return;}
        if(!agent.isOnNavMesh)return;
        if(movementAudio!=null)
        {
            AudioClip clip=agent.speed>1.5f && runSteps!=null ? runSteps : (walkSteps!=null?walkSteps:runSteps);
            if(agent.velocity.sqrMagnitude>.08f && clip!=null)
            {
                if(movementAudio.clip!=clip){movementAudio.Stop();movementAudio.clip=clip;}
                if(!movementAudio.isPlaying)movementAudio.Play();
            }
            else if(movementAudio.isPlaying)movementAudio.Stop();
        }
        if(player!=null)
        {
            var delta=player.position-transform.position;
            RaycastHit hit=default;
            bool inTerritory=IsAllowedHeight(player.position.y);
            if(!inTerritory&&Time.time-lastSeen<3f){lastSeen=-100f;agent.ResetPath();}
            bool visible=inTerritory&&delta.sqrMagnitude<64f&&!Physics.Linecast(transform.position+Vector3.up,player.position+Vector3.up,out hit,~0,QueryTriggerInteraction.Ignore);
            if(!visible&&inTerritory&&delta.sqrMagnitude<64f&&hit.collider!=null)visible=hit.collider.GetComponentInParent<FirstPersonMapController>()!=null;
            if(visible)lastSeen=Time.time;
            // Capture only on direct sight, in the correct territory and at the same level.
            if(visible && Mathf.Abs(delta.y)<0.9f && delta.sqrMagnitude<=captureDistance*captureDistance)
            {
                var controller=player.GetComponent<FirstPersonMapController>();
                if(controller!=null && ESISGameOver.TryCapture(controller,this))return;
            }
            if(inTerritory&&Time.time-lastSeen<3f){agent.speed=2.25f;if(Time.time>=nextRouteCheck){nextRouteCheck=Time.time+.35f;if(TryGetAllowedDestination(player.position,out var safe))agent.SetDestination(safe);else {lastSeen=-100f;agent.ResetPath();}}if(Time.time-lastSeen<3f)return;}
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

    public void FreezeForCapture()
    {
        captured=true;
        if(movementAudio!=null)movementAudio.Stop();
        if(agent!=null && agent.isOnNavMesh){agent.isStopped=true;agent.ResetPath();agent.updateRotation=false;}
        // Keep the current pose, without requiring a new attack animation.
        foreach(var animator in GetComponentsInChildren<Animator>())animator.speed=0f;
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
