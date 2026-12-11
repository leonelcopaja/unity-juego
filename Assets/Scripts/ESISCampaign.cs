using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// One scene, one night. Does not regenerate geometry or change the existing AI.
[DisallowMultipleComponent, DefaultExecutionOrder(1000)]
public sealed class ESISCampaign : MonoBehaviour
{
    public ESISMissionSystem mission;
    public FirstPersonMapController player;
    public PatrullaNavMesh groundEnemy, upperEnemy;
    public ESISComputerMinigame practiceReceiver, practiceSender, examReceiver, examSender;
    public ESISLightSwitch[] initialLights;
    public ESISLightSwitch exteriorLight;
    public ESISPickup spareFuse;
    private bool initialized, groundStarted, upperStarted, won, leaving;
    private int previous = -1;
    private AudioSource cue;
    private float oldTimeScale;
    private bool oldAudioPause;
    private EnemyHold ground, upper;
    private sealed class EnemyHold
    {
        public PatrullaNavMesh enemy;
        public NavMeshAgent agent;
        public Animator[] animators;
        public float[] speeds;
        public bool agentWasEnabled;
        public EnemyHold(PatrullaNavMesh e)
        {
            enemy = e;
            if (e == null) return;
            e.enabled = false;
            agent = e.GetComponent<NavMeshAgent>();
            if (agent != null) { agentWasEnabled = agent.enabled; agent.enabled = false; }
            animators = e.GetComponentsInChildren<Animator>(true);
            speeds = new float[animators.Length];
            for (int i=0;i<animators.Length;i++) { speeds[i]=animators[i].speed; animators[i].speed=0f; }
        }
        public void Hide() { if (enemy != null) enemy.gameObject.SetActive(false); }
        public void Release(bool moveToPatrol)
        {
            if (enemy == null) return;
            if (moveToPatrol && agent != null && enemy.puntosPatrulla != null && enemy.puntosPatrulla.Length > 1 && enemy.puntosPatrulla[1] != null)
            {
                Vector3 target = enemy.puntosPatrulla[1].position;
                if (NavMesh.SamplePosition(target, out var hit, 1.2f, agent.areaMask) && hit.position.y < 2.1f)
                    enemy.transform.position = hit.position;
            }
            enemy.gameObject.SetActive(true);
            if (agent != null) agent.enabled = agentWasEnabled;
            for (int i=0;i<animators.Length;i++) if (animators[i] != null) animators[i].speed = speeds[i];
            enemy.enabled = true;
        }
    }
    void Awake()
    {
        if (mission == null || player == null || groundEnemy == null || upperEnemy == null || practiceReceiver == null || practiceSender == null || examReceiver == null || examSender == null)
        { Debug.LogError("PASS: configuración incompleta.", this); enabled=false; return; }
        // Preserve the enemy models during the existing cinematic, but not their gameplay AI.
        ground = new EnemyHold(groundEnemy); upper = new EnemyHold(upperEnemy);
        SetComputers(false,false);
        if(spareFuse != null) spareFuse.gameObject.SetActive(false);
        cue=gameObject.AddComponent<AudioSource>(); cue.playOnAwake=false; cue.spatialBlend=0f;
    }
    private void SetComputers(bool practice, bool exam)
    {
        practiceReceiver.enabled=practice; practiceSender.enabled=practice;
        examReceiver.enabled=exam; examSender.enabled=exam;
    }
    private static void LightOn(ESISLightSwitch sw)
    {
        if (sw == null || !sw.HasPower || sw.fixtures == null) return;
        foreach (var fixture in sw.fixtures) if(fixture != null) fixture.SetLit(true);
    }
    private void PlayCue(string clip)
    {
        var sound=Resources.Load<AudioClip>("ESISAudio/"+clip);
        if(sound != null) cue.PlayOneShot(sound,.25f);
    }
    void LateUpdate()
    {
        if(won || leaving || ESISGameOver.IsCaught || Time.timeScale <= 0f || !player.isActiveAndEnabled) return;
        if(!initialized)
        {
            if (FindAnyObjectByType<ESISIntroCinematica>() != null) return;
            if (!mission.IsReady) return;
            initialized=true;
            ground.Hide(); upper.Hide();
            if(initialLights!=null) foreach(var sw in initialLights) LightOn(sw);
        }
        int progress=mission.CompletedCount;
        if(progress==previous) return;
        previous=progress;
        mission.SetCampaignTitle(progress<3?"01 · La convocatoria":progress<5?"02 · Restablecer el sistema":progress<10?"03 · La señal perdida":progress<13?"04 · La última evaluación":"05 · Aprobar o desaparecer");
        if(progress>=1 && !groundStarted) { groundStarted=true; ground.Release(true); PlayCue("door_creak"); }
        if(progress==4) PlayCue("radio_sweep");
        if(progress>=5 && !upperStarted) { upperStarted=true; upper.Release(false); if(spareFuse != null) spareFuse.gameObject.SetActive(true); PlayCue("static_burst"); }
        SetComputers(progress>=9,progress>=12);
        if(progress==10) PlayCue("glitch");
        if(progress==13) { LightOn(exteriorLight); PlayCue("radio_sweep"); }
        if(mission.IsComplete)
        {
            if(!examSender.IsComplete || !examReceiver.FileReceived) { Debug.LogError("PASS: victoria sin entrega confirmada.",this); return; }
            Victory();
        }
    }
    private void Victory()
    {
        won=true;
        if(groundEnemy!=null && groundEnemy.isActiveAndEnabled) groundEnemy.FreezeForCapture();
        if(upperEnemy!=null && upperEnemy.isActiveAndEnabled) upperEnemy.FreezeForCapture();
        player.enabled=false;
        oldTimeScale=Time.timeScale; oldAudioPause=AudioListener.pause;
        Time.timeScale=0f; AudioListener.pause=true;
        Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
    }
    private void RestoreTime()
    { if(won) { Time.timeScale=oldTimeScale; AudioListener.pause=oldAudioPause; } }
    private void OnDestroy() { RestoreTime(); }
    private void Menu()
    {
        if(leaving) return;
        if(!Application.CanStreamedLevelBeLoaded("MenuPrincipal")) { Debug.LogError("Añade MenuPrincipal a Build Profiles.",this); return; }
        leaving=true; RestoreTime(); SceneManager.LoadScene("MenuPrincipal");
    }
    void OnGUI()
    {
        if(!won || leaving) return;
        int depth=GUI.depth; Color color=GUI.color;
        GUI.depth=-500;
        GUI.color=new Color(.015f,.022f,.018f,1f);
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture); GUI.color=Color.white;
        float w=Mathf.Min(650f,Screen.width-32f), x=(Screen.width-w)/2f, y=Screen.height*.5f-140f;
        var label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true,fontSize=Mathf.Clamp(Screen.height/40,16,28)};
        label.normal.textColor=new Color(.67f,.81f,.70f);
        GUI.Label(new Rect(x,y,w,45),"PASS · EVALUACIÓN FINALIZADA",label);
        GUI.Label(new Rect(x,y+50,w,55),"RESULTADO: APROBADO · SESIÓN CERRADA",label);
        label.fontSize=Mathf.Clamp(Screen.height/22,24,48); label.fontStyle=FontStyle.Bold;
        GUI.Label(new Rect(x,y+115,w,60),"HAS SOBREVIVIDO",label);
        label.fontSize=14; label.fontStyle=FontStyle.Normal; label.normal.textColor=new Color(.72f,.42f,.38f);
        GUI.Label(new Rect(x,y+188,w,32),"Preparando la siguiente evaluación...",label);
        if(GUI.Button(new Rect(x+w*.2f,y+242,w*.6f,38),"Volver al menú principal")) Menu();
        GUI.depth=depth; GUI.color=color;
    }
}
