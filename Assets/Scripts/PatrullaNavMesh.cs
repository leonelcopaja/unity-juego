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
    [SerializeField, Range(2.5f, 3f)] private float footstepRange = 3f;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = .27f;
    [SerializeField, Min(.2f)] private float patrolStepDistance = .80f;
    [SerializeField, Min(.2f)] private float chaseStepDistance = 1.0f;
    private Vector3 previousStepPosition;
    private float stepTravel, nextStepTime;
    private Transform listenerPosition;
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
        movementAudio=gameObject.AddComponent<AudioSource>();
        movementAudio.playOnAwake=false;
        movementAudio.spatialBlend=1f;
        movementAudio.minDistance=.55f;
        movementAudio.maxDistance=footstepRange;
        movementAudio.volume=footstepVolume;
        movementAudio.dopplerLevel=0f;
        movementAudio.rolloffMode=AudioRolloffMode.Linear;
        movementAudio.loop=false;
        walkSteps=Resources.Load<AudioClip>("ESISAudio/enemy_step_single");
        runSteps=Resources.Load<AudioClip>("ESISAudio/enemy_step_single_run");
        if(runSteps==null)runSteps=walkSteps;
        if(walkSteps==null)walkSteps=runSteps;
        if(controller!=null)
        {
            var camera=controller.GetComponentInChildren<Camera>();
            listenerPosition=camera!=null?camera.transform:controller.transform;
        }
        previousStepPosition=transform.position;
        IrAlSiguientePunto();
    }

    void Update()
    {
        if(Time.timeScale <= 0f || captured || ESISGameOver.IsCaught)return;
        if(agent==null){Start();if(agent==null)return;}
        if(!agent.isOnNavMesh)return;
        UpdateFootsteps();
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

    private void UpdateFootsteps()
    {
        Vector3 current=transform.position;
        Vector3 delta=current-previousStepPosition;
        previousStepPosition=current;
        float distance=Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
        if(movementAudio==null)return;
        movementAudio.maxDistance=footstepRange;
        movementAudio.volume=footstepVolume;
        bool audible=listenerPosition!=null &&
            (listenerPosition.position-movementAudio.transform.position).sqrMagnitude < footstepRange*footstepRange;
        // Enforce a hard hearing limit even during a previously started footfall.
        if(!audible && movementAudio.isPlaying)movementAudio.Stop();
        if(agent.velocity.sqrMagnitude<.0225f || distance<.0001f || distance>1.5f)
        {
            stepTravel=0f;
            return;
        }
        bool chasing=agent.velocity.magnitude>1.15f;
        float stride=chasing?chaseStepDistance:patrolStepDistance;
        stepTravel+=distance;
        if(stepTravel<stride || Time.time<nextStepTime)return;
        stepTravel=0f;
        nextStepTime=Time.time+(chasing?.44f:.82f);
        if(!audible)return;
        var clip=chasing?runSteps:walkSteps;
        if(clip==null)return;
        movementAudio.pitch=Random.Range(.94f,1.04f);
        movementAudio.PlayOneShot(clip);
    }

    public void FreezeForCapture(bool freezeAnimator = true)
    {
        captured=true;
        if(movementAudio!=null)movementAudio.Stop();
        if(agent!=null && agent.isOnNavMesh){agent.isStopped=true;agent.ResetPath();agent.updateRotation=false;}
        // Other enemies keep their pose; the captured enemy can play its capture animation.
        if(freezeAnimator)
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
