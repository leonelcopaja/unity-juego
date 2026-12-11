using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class PatrullaNavMesh : MonoBehaviour
{
    public enum Territory { GroundFloor, UpperFloors }
    public Territory territory;
    public Transform[] puntosPatrulla;
    public float distanciaLlegada = 0.8f;

    [Header("Velocidad de enemigos - V15")]
    [SerializeField, Min(0.1f)] private float patrolSpeed = 1.2f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 3.9f;

    private NavMeshAgent agent;
    private int indiceActual = 0;
    private Transform player;
    private FirstPersonMapController playerController;
    [Header("Sigilo y deteccion sonora - V11")]
    [SerializeField] private bool hearingEnabled = true;
    [SerializeField, Range(0f, 1f)] private float wallHearingFactor = .35f;
    [SerializeField, Min(.1f)] private float hearingVerticalLimit = 1.6f;
    [SerializeField, Min(.5f)] private float investigateDuration = 5f;
    private int lastNoiseSequence;
    private Vector3 lastSeenPosition;
    private float investigateUntil = -100f;
    private bool tracking, investigateArrived;
    private readonly RaycastHit[] perceptionHits = new RaycastHit[24];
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
        var controller=FindAnyObjectByType<FirstPersonMapController>();
        playerController = controller;
        if(controller!=null)player=controller.transform;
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
        if (player != null && playerController != null)
        {
            Vector3 delta = player.position - transform.position;
            bool inTerritory = IsAllowedHeight(player.position.y);
            bool visible = inTerritory && delta.sqrMagnitude < 64f &&
                !HasOcclusion(transform.position + Vector3.up, playerController.VisionTarget);
            if (visible)
            {
                lastSeen = Time.time;
                lastSeenPosition = player.position;
                investigateUntil = -100f;
            }
            // Direct visual contact is still required for capture, regardless of posture.
            if (visible && Mathf.Abs(delta.y) < .9f && delta.sqrMagnitude <= captureDistance * captureDistance)
            {
                if (ESISGameOver.TryCapture(playerController, this)) return;
            }
            bool heard = TryHear(out Vector3 heardPosition);
            // Pursue the last visible position, not the current hidden player position.
            if (inTerritory && Time.time - lastSeen < 3f)
            {
                agent.speed = chaseSpeed;
                if (!tracking || Time.time >= nextRouteCheck)
                {
                    nextRouteCheck = Time.time + .35f;
                    if (TryGetAllowedDestination(lastSeenPosition, out var safe) && agent.SetDestination(safe))
                        tracking = true;
                    else { lastSeen = -100f; agent.ResetPath(); tracking = false; }
                }
                if (Time.time - lastSeen < 3f) return;
            }
            else lastSeen = -100f;

            // A sound has its own position and expiry; it cannot teleport the enemy
            // through walls, between forbidden territories or to unreachable points.
            if (heard && TryGetAllowedDestination(heardPosition, out var soundDestination))
            {
                if (agent.SetDestination(soundDestination))
                {
                    // Give the agent time to travel before starting its search wait.
                    float pathLength = 0f;
                    Vector3 previous = transform.position;
                    foreach (Vector3 corner in route.corners)
                    {
                        pathLength += Vector3.Distance(previous, corner);
                        previous = corner;
                    }
                    investigateUntil = Time.time + Mathf.Clamp(pathLength / Mathf.Max(.1f, patrolSpeed) + investigateDuration + 1f,
                        investigateDuration, 30f);
                    investigateArrived = false;
                    tracking = true;
                }
            }
            if (Time.time < investigateUntil)
            {
                agent.speed = patrolSpeed; // Investigation uses patrol speed.
                if (agent.pathPending || (agent.hasPath && agent.remainingDistance > distanciaLlegada)) return;
                // Wait briefly at the sound's location before resuming the patrol.
                if (!investigateArrived)
                {
                    investigateArrived = true;
                    investigateUntil = Mathf.Min(investigateUntil, Time.time + investigateDuration);
                    if (agent.hasPath) agent.ResetPath();
                }
                return;
            }
        }
        if (tracking)
        {
            tracking = false;
            investigateUntil = -100f;
            agent.ResetPath();
            agent.speed = patrolSpeed;
            IrAlSiguientePunto();
            nextPatrolAttempt = Time.time + 1f;
            return;
        }
        agent.speed=patrolSpeed;
        if (puntosPatrulla == null || puntosPatrulla.Length == 0) return;

        if (Time.time>=nextPatrolAttempt&&!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= distanciaLlegada))
        {
            nextPatrolAttempt=Time.time+1f;
            indiceActual = (indiceActual + 1) % puntosPatrulla.Length;
            IrAlSiguientePunto();
        }
    }

    private bool HasOcclusion(Vector3 origin, Vector3 target)
    {
        Vector3 ray = target - origin;
        float length = ray.magnitude;
        if (length <= .001f) return false;
        int count = Physics.RaycastNonAlloc(origin, ray / length, perceptionHits, length, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit[] hits = perceptionHits;
        if (count == perceptionHits.Length)
        {
            hits = Physics.RaycastAll(origin, ray / length, length, ~0, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null) continue;
            Transform t = collider.transform;
            if (t == transform || t.IsChildOf(transform)) continue;
            if (player != null && (t == player || t.IsChildOf(player))) continue;
            return true;
        }
        return false;
    }

    private bool TryHear(out Vector3 position)
    {
        position = default;
        if (!hearingEnabled || playerController == null ||
            !playerController.TryGetFootstepNoise(out int sequence, out Vector3 source, out float radius) ||
            sequence == lastNoiseSequence) return false;
        lastNoiseSequence = sequence;
        if (!IsAllowedHeight(source.y) || Mathf.Abs(source.y - transform.position.y) > hearingVerticalLimit)
            return false;
        float distance = Vector3.Distance(source, transform.position);
        if (distance > radius) return false;
        if (HasOcclusion(transform.position + Vector3.up * .8f, source + Vector3.up * .6f))
            radius *= wallHearingFactor;
        if (distance > radius) return false;
        position = source;
        return true;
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
        bool chasing=agent.velocity.magnitude > (patrolSpeed + chaseSpeed) * .5f;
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
