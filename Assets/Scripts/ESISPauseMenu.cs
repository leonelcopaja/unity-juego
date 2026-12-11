using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Scene-local pause state. Rendered by the existing first-person controller.
public sealed class ESISPauseMenu
{
    public enum Action { None, Resume, Restart, MainMenu }
    private enum Page { Main, Options, Mission, ConfirmRestart, ConfirmMenu }
    private Page page;
    private float previousTimeScale;
    private bool previousAudioPause;
    private string error;
    private Scene currentScene;
    private ESISMissionSystem mission;
    private Vector2 missionScroll;
    private readonly List<KeyValuePair<NavMeshAgent, bool>> agents = new List<KeyValuePair<NavMeshAgent, bool>>();
    private readonly List<KeyValuePair<Animator, float>> animators = new List<KeyValuePair<Animator, float>>();
    public bool IsOpen { get; private set; }

    public void Open(Scene scene)
    {
        if (IsOpen || ESISGameOver.IsCaught) return;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        IsOpen = true;
        page = Page.Main;
        error = null;
        currentScene = scene;
        mission = null;
        missionScroll = Vector2.zero;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        // Explicitly hold enemy agents and animation even if an animator uses unscaled time.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (PatrullaNavMesh enemy in root.GetComponentsInChildren<PatrullaNavMesh>())
            {
                NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
                if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
                {
                    agents.Add(new KeyValuePair<NavMeshAgent, bool>(agent, agent.isStopped));
                    agent.isStopped = true;
                }
                foreach (Animator animator in enemy.GetComponentsInChildren<Animator>())
                {
                    if (animator == null || animators.Exists(item => item.Key == animator)) continue;
                    animators.Add(new KeyValuePair<Animator, float>(animator, animator.speed));
                    animator.speed = 0f;
                }
            }
        }
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        foreach (var item in agents)
            if (item.Key != null && item.Key.isActiveAndEnabled && item.Key.isOnNavMesh)
                item.Key.isStopped = item.Value;
        foreach (var item in animators)
            if (item.Key != null) item.Key.speed = item.Value;
        agents.Clear();
        animators.Clear();
        mission = null;
        currentScene = default;
        PlayerPrefs.Save();
    }

    public bool EscapeRequestsResume()
    {
        if (page == Page.Main) return true;
        page = Page.Main;
        error = null;
        return false;
    }

    public void ShowError(string text) { error = text; page = Page.Main; }

    private static void Fill(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static GUIStyle Label(int size, Color color, bool bold = false)
    {
        var style = new GUIStyle(GUI.skin.label) {
            fontSize = size, alignment = TextAnchor.MiddleCenter, wordWrap = true,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
        };
        style.normal.textColor = color;
        return style;
    }

    private void OpenMissionPage()
    {
        mission = null;
        ESISMissionSystem completed = null, notReady = null;
        if (currentScene.IsValid() && currentScene.isLoaded)
        {
            foreach (GameObject root in currentScene.GetRootGameObjects())
            {
                foreach (ESISMissionSystem candidate in root.GetComponentsInChildren<ESISMissionSystem>())
                {
                    if (!candidate.isActiveAndEnabled) continue;
                    if (candidate.IsReady && !candidate.IsComplete) { mission = candidate; break; }
                    if (candidate.IsReady && completed == null) completed = candidate;
                    if (!candidate.IsReady && notReady == null) notReady = candidate;
                }
                if (mission != null) break;
            }
        }
        if (mission == null) mission = completed != null ? completed : notReady;
        missionScroll = Vector2.zero;
        page = Page.Mission;
        error = null;
    }

    private void DrawMission(Color ivory, Color muted, GUIStyle button)
    {
        Color gold = new Color(.79f,.70f,.51f);
        var title = Label(19,ivory,true);
        title.alignment = TextAnchor.UpperLeft;
        var body = Label(16,ivory);
        body.alignment = TextAnchor.UpperLeft;
        var small = Label(13,muted);
        small.alignment = TextAnchor.UpperLeft;
        var section = Label(13,gold,true);
        section.alignment = TextAnchor.UpperLeft;
        if (mission == null)
        {
            GUI.Label(new Rect(35,132,330,70),"No hay una misión activa.",Label(17,ivory));
        }
        else
        {
            const float textWidth = 318f;
            var lines = new List<KeyValuePair<string, GUIStyle>>();
            lines.Add(new KeyValuePair<string, GUIStyle>(mission.MissionName, title));
            if (mission.IsReady)
            {
                lines.Add(new KeyValuePair<string, GUIStyle>("Objetivos: " + mission.CompletedCount + " / " + mission.TotalCount, small));
                lines.Add(new KeyValuePair<string, GUIStyle>(mission.IsComplete ? "ESTADO" : "OBJETIVO ACTUAL", section));
                lines.Add(new KeyValuePair<string, GUIStyle>(mission.CurrentDescription, body));
                if (mission.CompletedCount > 0)
                {
                    lines.Add(new KeyValuePair<string, GUIStyle>("OBJETIVOS COMPLETADOS", section));
                    for (int i = 0; i < mission.CompletedCount; i++)
                        lines.Add(new KeyValuePair<string, GUIStyle>((i+1) + ". " + mission.GetCompletedDescription(i), small));
                }
            }
            else
            {
                lines.Add(new KeyValuePair<string, GUIStyle>("MISIÓN NO DISPONIBLE", section));
                lines.Add(new KeyValuePair<string, GUIStyle>(mission.CurrentDescription, body));
            }
            float contentHeight = 4f;
            foreach (var line in lines)
                contentHeight += Mathf.Max(20f, line.Value.CalcHeight(new GUIContent(line.Key),textWidth)) + 8f;
            missionScroll = GUI.BeginScrollView(new Rect(30,112,340,200),missionScroll,new Rect(0,0,322,Mathf.Max(200f,contentHeight)),false,false);
            float y = 4f;
            foreach (var line in lines)
            {
                float height = Mathf.Max(20f,line.Value.CalcHeight(new GUIContent(line.Key),textWidth));
                GUI.Label(new Rect(2,y,textWidth,height),line.Key,line.Value);
                y += height + 8f;
            }
            GUI.EndScrollView();
        }
        if (GUI.Button(new Rect(45,322,310,37),"Volver",button)) page = Page.Main;
        GUI.Label(new Rect(20,365,360,23),"ESC · Volver",Label(12,muted));
    }

    public Action Draw()
    {
        if (!IsOpen) return Action.None;
        int oldDepth = GUI.depth;
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        try
        {
            GUI.depth = -50;
            GUI.color = Color.white;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f,0f,0f,.78f));
            float scale = Mathf.Min(1.25f, Mathf.Min(Screen.width / 450f, Screen.height / 450f));
            if (scale <= 0f) return Action.None;
            const float w = 400f, h = 400f;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-w*scale)/2f,(Screen.height-h*scale)/2f,0f), Quaternion.identity, new Vector3(scale,scale,1f));
            Color ivory = new Color(.91f,.89f,.84f);
            Color muted = new Color(.64f,.62f,.57f);
            Fill(new Rect(0,0,w,h),new Color(.06f,.065f,.065f,.99f));
            Fill(new Rect(0,0,w,2),new Color(.53f,.46f,.34f));
            GUI.Label(new Rect(20,15,360,24),"FIVE NIGHTS TO PASS",Label(13,muted,true));
            GUI.Label(new Rect(20,43,360,50),page == Page.Options ? "OPCIONES" : page == Page.Mission ? "MISIÓN ACTUAL" : "PAUSA",Label(32,ivory,true));
            Fill(new Rect(60,99,280,1),new Color(.36f,.33f,.27f));
            var button = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            button.normal.textColor = ivory;
            if (page == Page.Main)
            {
                if (GUI.Button(new Rect(45,112,310,37),"Continuar",button)) return Action.Resume;
                if (GUI.Button(new Rect(45,154,310,37),"Misión actual",button)) OpenMissionPage();
                if (GUI.Button(new Rect(45,196,310,37),"Opciones",button)) { page = Page.Options; error = null; }
                if (GUI.Button(new Rect(45,238,310,37),"Reiniciar partida",button)) { page = Page.ConfirmRestart; error = null; }
                if (GUI.Button(new Rect(45,280,310,37),"Volver al menú principal",button)) { page = Page.ConfirmMenu; error = null; }
                GUI.Label(new Rect(18,323,364,37),error ?? "El juego está detenido.",Label(12,muted));
                GUI.Label(new Rect(20,365,360,23),"ESC · Continuar",Label(12,muted));
            }
            else if (page == Page.Mission)
            {
                DrawMission(ivory,muted,button);
            }
            else if (page == Page.Options)
            {
                float volume = AudioListener.volume;
                GUI.Label(new Rect(40,120,320,32),"Volumen general: " + Mathf.RoundToInt(volume*100f) + "%",Label(16,ivory));
                float changed = GUI.HorizontalSlider(new Rect(55,162,290,22),volume,0f,1f);
                if (!Mathf.Approximately(changed,volume))
                {
                    AudioListener.volume = changed;
                    PlayerPrefs.SetFloat("MenuVolume",changed);
                }
                bool fullscreen = Screen.fullScreen;
                bool next = GUI.Toggle(new Rect(55,210,290,30),fullscreen," Pantalla completa");
                if (next != fullscreen)
                {
                    Screen.fullScreen = next;
                    PlayerPrefs.SetInt("MenuFullscreen",next ? 1 : 0);
                }
                if (GUI.Button(new Rect(45,288,310,43),"Volver",button)) page = Page.Main;
                GUI.Label(new Rect(20,365,360,23),"ESC · Volver",Label(12,muted));
            }
            else
            {
                bool restart = page == Page.ConfirmRestart;
                GUI.Label(new Rect(35,119,330,40),restart ? "¿Reiniciar la partida?" : "¿Volver al menú principal?",Label(19,ivory,true));
                GUI.Label(new Rect(35,165,330,74),"Se perderán los objetos y documentos de esta partida.",Label(15,muted));
                if (GUI.Button(new Rect(45,249,310,43),restart ? "Sí, reiniciar" : "Sí, salir al menú",button)) return restart ? Action.Restart : Action.MainMenu;
                if (GUI.Button(new Rect(45,302,310,43),"Cancelar",button)) page = Page.Main;
                GUI.Label(new Rect(20,365,360,23),"ESC · Cancelar",Label(12,muted));
            }
            return Action.None;
        }
        finally { GUI.depth = oldDepth; GUI.matrix = oldMatrix; GUI.color = oldColor; }
    }
}
