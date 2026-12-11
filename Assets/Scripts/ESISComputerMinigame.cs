using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Adaptation of the teammate's console endpoint and question bank, without his scene/session dependencies.
[DisallowMultipleComponent]
public sealed class ESISComputerMinigame : MonoBehaviour
{
    // Keep original serialized values 0 and 1.
    public enum Mode { NetworkTerminal = 0, Exam = 1, ExamAndNetwork = 2, Receiver = 3 }
    [SerializeField] private Mode mode;
    [SerializeField] private string computerName = "Terminal";
    [Header("Red simulada (no utiliza la red real)")]
    [SerializeField, Range(1,254)] private int lastOctet = 10;
    [SerializeField] private ESISComputerMinigame remoteComputer;
    [Header("Examen")]
    [SerializeField] private ESISQuestionBank questionBank;
    [SerializeField, Range(1,8)] private int passingScore = 6;
    [Header("Temporizadores opcionales - Integracion B")]
    [SerializeField] private ESISTimerSettings examTimerSettings = new ESISTimerSettings { enabled = false };
    [SerializeField] private ESISTimerSettings consoleTimerSettings = new ESISTimerSettings { enabled = false };
    private ESISMinigameTimer examTimer, consoleTimer;
    [Header("Electricidad opcional - V12.1")]
    [SerializeField] private ESISElectricalPanel powerPanel;
    [SerializeField, Min(0)] private int powerCircuitIndex;
    public bool HasPower => powerPanel == null || (powerPanel.isActiveAndEnabled && powerPanel.HasPower(powerCircuitIndex));
    [Header("Evento opcional")]
    [SerializeField] private UnityEvent onCompleted = new UnityEvent();
    private ESISPCConsoleEndpoint endpoint;
    private readonly List<string> history = new List<string>();
    private List<ESISExamQuestion> questions;
    private ESISAnswerOption[] answers;
    private Vector2 scroll;
    private string command = "", feedback = "";
    private bool focusInput;
    private bool examPassed, showTerminal, fileReceived, connectionChecked;
    private int examScore;
    public bool ExamPassed => examPassed;
    public bool FileReceived => fileReceived;
    private bool HasNetwork => mode != Mode.Exam;
    public bool IsComplete { get; private set; }
    public string DisplayName => string.IsNullOrWhiteSpace(computerName) ? gameObject.name : computerName;
    public Mode GameMode => mode;
    public string ExpectedAddress => "192.168.0." + Mathf.Clamp(lastOctet,1,254);
    public void Configure(Mode value, string title) { mode = value; computerName = title; }

    private ESISPCConsoleEndpoint Endpoint()
    {
        if (endpoint == null)
        {
            endpoint = new ESISPCConsoleEndpoint(transform, transform, 1, 1, 0, 0);
            endpoint.BeginRun(0, Mathf.Clamp(lastOctet, 1, 254));
        }
        return endpoint;
    }

    private void EnsureTimers()
    {
        if (examTimer == null) examTimer = new ESISMinigameTimer(examTimerSettings);
        if (consoleTimer == null) consoleTimer = new ESISMinigameTimer(consoleTimerSettings);
    }
    private bool ShowingConsole => mode == Mode.NetworkTerminal || mode == Mode.Receiver || (mode == Mode.ExamAndNetwork && showTerminal);
    public bool Tick(float dt, FirstPersonMapController player)
    {
        if (!HasPower) { connectionChecked = false; return false; }
        if (remoteComputer != null && !remoteComputer.HasPower) connectionChecked = false;
        EnsureTimers();
        if (examTimer.ProcessFailure(player) || consoleTimer.ProcessFailure(player)) return true;
        if (IsComplete) return false;
        if (ShowingConsole)
        {
            if (mode != Mode.Receiver || !Endpoint().IsConfigured) consoleTimer.Tick(dt);
            return consoleTimer.ProcessFailure(player);
        }
        if (!examPassed && questions != null) examTimer.Tick(dt);
        return examTimer.ProcessFailure(player);
    }
    private void ConsoleError(string message) { Log(message); if (!IsComplete) consoleTimer.Error(); }
    private void SelectAnswer(int index, ESISAnswerOption option)
    {
        if (answers[index] == option || examPassed || IsComplete || examTimer.Failed) return;
        answers[index] = option;
        if (option != questions[index].correctAnswer) examTimer.Error();
    }
    public void Open()
    {
        EnsureTimers();
        scroll = Vector2.zero; command = ""; focusInput = true;
        if (HasNetwork) InitializeTerminal();
        if (mode == Mode.ExamAndNetwork) showTerminal = examPassed;
        if ((mode == Mode.Exam || mode == Mode.ExamAndNetwork) && questions == null) PrepareExam();
    }

    private void InitializeTerminal()
    {
        Endpoint();
        if (history.Count != 0) return;
        Log(mode == Mode.Receiver ? "Terminal receptora · espera el archivo de la PC 02." : "Terminal local · red de simulación.");
        Log("Escribe help para consultar los comandos.");
        if (!ValidRemote) Log("Terminal sin pareja válida. Configura el enlace fuera de Play.");
    }

    private void PrepareExam()
    {
        var bank = questionBank != null ? questionBank : Resources.Load<ESISQuestionBank>("ESIS/ESISQuestionBank");
        var backup = BackupQuestions();
        var selected = new List<ESISExamQuestion>();
        foreach (ESISQuestionSubject subject in Enum.GetValues(typeof(ESISQuestionSubject)))
        {
            var pool = bank != null ? bank.GetApproved(subject) : new List<ESISExamQuestion>();
            pool.RemoveAll(q => q == null || string.IsNullOrWhiteSpace(q.prompt) || q.correctAnswer == ESISAnswerOption.None);
            // Fall back per subject even if the asset exists but is incomplete.
            if (pool.Count < 2) pool = backup.FindAll(q => q.subject == subject);
            if (pool.Count < 2) { feedback = "Se requieren dos preguntas aprobadas por materia: " + subject; return; }
            Shuffle(pool); selected.Add(pool[0]); selected.Add(pool[1]);
        }
        Shuffle(selected); questions = selected;
        answers = new ESISAnswerOption[questions.Count];
        feedback = "";
    }

    // Original eight approved questions, used if the bank is unavailable or incomplete.
    private static List<ESISExamQuestion> BackupQuestions()
    {
        return new List<ESISExamQuestion>
        {
            new ESISExamQuestion { id = "DB_01", subject = ESISQuestionSubject.Database, prompt = "¿Qué identifica de forma única cada fila de una tabla?", optionA = "La clave primaria", optionB = "La clave foránea", optionC = "La vista", correctAnswer = ESISAnswerOption.A, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "DB_02", subject = ESISQuestionSubject.Database, prompt = "¿Qué instrucción SQL consulta filas de una tabla?", optionA = "DROP", optionB = "SELECT", optionC = "UPDATE", correctAnswer = ESISAnswerOption.B, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "FP_01", subject = ESISQuestionSubject.Programming, prompt = "¿Qué estructura repite instrucciones mientras una condición sea verdadera?", optionA = "if", optionB = "while", optionC = "switch", correctAnswer = ESISAnswerOption.B, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "FP_02", subject = ESISQuestionSubject.Programming, prompt = "¿Qué palabra devuelve un resultado desde una función?", optionA = "return", optionB = "class", optionC = "using", correctAnswer = ESISAnswerOption.A, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "NET_01", subject = ESISQuestionSubject.Networks, prompt = "¿Qué dispositivo encamina paquetes entre redes distintas?", optionA = "Repetidor", optionB = "Router", optionC = "Hub", correctAnswer = ESISAnswerOption.B, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "NET_02", subject = ESISQuestionSubject.Networks, prompt = "¿Qué servicio asigna automáticamente una configuración IP a un cliente?", optionA = "DHCP", optionB = "DNS", optionC = "FTP", correctAnswer = ESISAnswerOption.A, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "SE_01", subject = ESISQuestionSubject.SoftwareEngineering, prompt = "¿Qué describe principalmente un requisito funcional?", optionA = "Un comportamiento o servicio que ofrece el sistema", optionB = "El color del editor de código", optionC = "La marca del servidor", correctAnswer = ESISAnswerOption.A, approval = ESISQuestionApproval.Approved },
            new ESISExamQuestion { id = "SE_02", subject = ESISQuestionSubject.SoftwareEngineering, prompt = "¿Qué comprueba una prueba unitaria?", optionA = "El sistema completo en producción", optionB = "Un componente pequeño de forma aislada", optionC = "La instalación física del equipo", correctAnswer = ESISAnswerOption.B, approval = ESISQuestionApproval.Approved },
        };
    }

    private static void Shuffle<T>(IList<T> list)
    {
        for (int i=list.Count-1;i>0;i--) { int j=UnityEngine.Random.Range(0,i+1); T v=list[i]; list[i]=list[j]; list[j]=v; }
    }
    private void Log(string line)
    {
        history.Add(line);
        if (history.Count > 100) history.RemoveAt(0);
        scroll.y = 100000f;
    }
    private void Complete()
    {
        if (IsComplete) return;
        IsComplete = true;
        EnsureTimers(); examTimer.Complete(); consoleTimer.Complete();
        onCompleted?.Invoke();
    }
    private bool ValidRemote => remoteComputer != null && remoteComputer != this &&
        remoteComputer.isActiveAndEnabled && remoteComputer.remoteComputer == this &&
        remoteComputer.ExpectedAddress != ExpectedAddress &&
        ((mode == Mode.Receiver && remoteComputer.mode == Mode.ExamAndNetwork) ||
         (mode == Mode.ExamAndNetwork && remoteComputer.mode == Mode.Receiver) ||
         (mode == Mode.NetworkTerminal && remoteComputer.mode == Mode.NetworkTerminal));

    private void ReceiveExam(ESISComputerMinigame sender)
    {
        if (!HasPower || sender == null || !sender.HasPower || mode != Mode.Receiver || !ValidRemote || sender != remoteComputer || !sender.examPassed || fileReceived) return;
        fileReceived = true;
        examScore = sender.examScore;
        Log("RECIBIDO: examen.txt desde " + sender.ExpectedAddress + " · Nota: " + examScore + " / 8.");
        if (computerName.StartsWith("PASS PC 01", StringComparison.Ordinal)) Log("PASS: EVALUACIÓN APROBADA. SESIÓN CERRADA. EVACUACIÓN AUTORIZADA.");
    }

    private void Execute()
    {
        string raw = command.Trim(); command = ""; focusInput = true;
        if (!HasPower || raw.Length == 0 || consoleTimer.Failed) return;
        Log("> " + raw);
        string[] p = raw.Split(new[] {' ', '\t'}, StringSplitOptions.RemoveEmptyEntries);
        string verb = p[0].ToLowerInvariant();
        var local = Endpoint();
        switch (verb)
        {
            case "help":
                Log("ip <192.168.0.X>  |  setip <192.168.0.X>\nping <IP-remota>\nstatus  |  clear" + (mode == Mode.Receiver ? "" : "\nsend <IP-remota> examen.txt"));
                break;
            case "clear": history.Clear(); break;
            case "status":
                Log(local.IsConfigured ? "IP local: " + local.ConfiguredAddress : "IP local sin configurar.");
                Log(ValidRemote ? "Terminal remota: " + remoteComputer.DisplayName + (!remoteComputer.HasPower ? " · sin electricidad" : remoteComputer.Endpoint().IsConfigured ? " · configurada" : " · sin configurar") : "Terminal remota: sin enlace válido.");
                if (mode == Mode.ExamAndNetwork) Log(IsComplete ? "Archivo entregado." : examPassed ? "examen.txt disponible para enviar." : "Examen pendiente.");
                if (mode == Mode.Receiver) Log(fileReceived ? "Archivo recibido: examen.txt · Nota: " + examScore + " / 8." : "Aún no se ha recibido el examen.");
                break;
            case "ip": case "setip":
                if (p.Length != 2) ConsoleError("Uso: ip 192.168.0.X");
                else if (local.TryConfigureAddress(p[1]))
                {
                    Log("IP configurada: " + local.ConfiguredAddress);
                    if (mode == Mode.Receiver) consoleTimer.Complete();
                }
                else ConsoleError("IP incorrecta. Consulta la pista de red.");
                break;
            case "ping": case "send":
                bool send = verb == "send";
                if (p.Length != (send ? 3 : 2) || (send && !string.Equals(p[2],"examen.txt",StringComparison.OrdinalIgnoreCase)))
                { ConsoleError(send ? "Uso: send <IP-remota> examen.txt" : "Uso: ping <IP-remota>"); break; }
                if (!ValidRemote) { Log("No hay una terminal remota válida. Revisa su configuración."); break; }
                if (!remoteComputer.HasPower) { Log("La terminal remota no tiene electricidad."); connectionChecked = false; break; }
                var remote = remoteComputer.Endpoint();
                if (!string.Equals(p[1],remote.ExpectedAddress,StringComparison.OrdinalIgnoreCase)) { ConsoleError("Destino desconocido."); break; }
                if (!local.IsConfigured || !remote.IsConfigured) { Log("Configura correctamente la IP de ambas terminales."); break; }
                if (send)
                {
                    if (mode == Mode.Receiver) { Log("Esta PC solo recibe el examen. Envíalo desde la PC 02."); break; }
                    if (IsComplete) { Log("examen.txt ya enviado."); break; }
                    if (mode == Mode.NetworkTerminal && computerName.StartsWith("PASS PR-B", StringComparison.Ordinal) && !connectionChecked)
                    { ConsoleError("Comprueba primero la conexión con ping."); break; }
                    if (mode == Mode.ExamAndNetwork)
                    {
                        if (!examPassed) { Log("Debes aprobar el examen antes de enviarlo."); break; }
                        if (!connectionChecked) { ConsoleError("Comprueba primero la conexión con ping."); break; }
                        remoteComputer.ReceiveExam(this);
                        if (!remoteComputer.fileReceived) { Log("No se pudo confirmar la recepción."); break; }
                    }
                    Log("examen.txt enviado correctamente a " + remote.ExpectedAddress + ".");
                    // Both endpoints reflect the delivery, but approval alone is not completion.
                    Complete();
                    if (mode == Mode.ExamAndNetwork && remoteComputer != null) remoteComputer.Complete();
                }
                else
                {
                    connectionChecked = true;
                    Log("Respuesta desde " + remote.ExpectedAddress + ": conexión estable.");
                }
                break;
            default: ConsoleError("Comando no reconocido. Escribe help."); break;
        }
    }
    private void SubmitExam()
    {
        if (!HasPower || examTimer.Failed) return;
        int score=0;
        for(int i=0;i<questions.Count;i++)
        {
            if(answers[i]==ESISAnswerOption.None) { feedback="Responde todas las preguntas antes de enviar."; return; }
            if(answers[i]==questions[i].correctAnswer) score++;
        }
        bool passed=score>=Mathf.Clamp(passingScore,1,questions.Count);
        feedback="Resultado: " + score + " / " + questions.Count + (passed ? " · Aprobado" : " · No aprobado. Puedes volver a intentarlo.");
        if (passed)
        {
            examPassed = true; examScore = score; examTimer.Complete();
            if (mode == Mode.Exam) Complete();
            else feedback += " · examen.txt generado. Abre la terminal para enviarlo.";
        }
    }

    // Drawn by the existing first-person controller, not a second independent input owner.
    public bool Draw()
    {
        float scale=Mathf.Min(Screen.width/900f,Screen.height/660f,1.25f);
        if(scale<=0f) return false;
        Matrix4x4 oldMatrix=GUI.matrix; Color oldColor=GUI.color; int oldDepth=GUI.depth;
        bool close=false;
        try
        {
            GUI.depth=-20;
            GUI.color=new Color(0,0,0,.65f); GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-860f*scale)/2,(Screen.height-620f*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
            GUI.color=new Color(.055f,.075f,.065f,.98f); GUI.DrawTexture(new Rect(0,0,860,620),Texture2D.whiteTexture); GUI.color=Color.white;
            GUILayout.BeginArea(new Rect(22,16,816,588));
            var title=new GUIStyle(GUI.skin.label){fontSize=24,fontStyle=FontStyle.Bold}; title.normal.textColor=new Color(.75f,.88f,.76f);
            var body=new GUIStyle(GUI.skin.label){fontSize=15,wordWrap=true}; body.normal.textColor=new Color(.82f,.88f,.83f);
            GUILayout.BeginHorizontal(); GUILayout.Label(DisplayName,title); GUILayout.FlexibleSpace(); if(GUILayout.Button("Cerrar · Esc",GUILayout.Width(130),GUILayout.Height(32))) close=true; GUILayout.EndHorizontal();
            GUILayout.Label("El mundo sigue activo mientras utilizas este equipo.",body);
            if (!HasPower)
            {
                GUILayout.Space(65);
                var warning = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter };
                warning.normal.textColor = new Color(.90f,.40f,.34f);
                GUILayout.Label("SIN ELECTRICIDAD",warning);
                GUILayout.Label("Restablece la alimentación del circuito asignado.",body);
                GUILayout.EndArea();
                return close;
            }
            EnsureTimers();
            bool drawTerminal = ShowingConsole;
            if (mode == Mode.ExamAndNetwork)
            {
                GUILayout.Label("PC EMISORA · " + (IsComplete ? "EXAMEN ENTREGADO" : examPassed ? "examen.txt DISPONIBLE" : "EXAMEN PENDIENTE"), body);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Examen", GUILayout.Height(28))) { showTerminal = false; if (drawTerminal) { scroll = Vector2.zero; GUI.FocusControl(null); } }
                bool enabledBefore = GUI.enabled; GUI.enabled = enabledBefore && examPassed;
                if (GUILayout.Button("Terminal de envío", GUILayout.Height(28))) { showTerminal = true; if (!drawTerminal) { scroll = Vector2.zero; focusInput = true; } }
                GUI.enabled = enabledBefore;
                GUILayout.EndHorizontal();
            }
            var currentTimer = drawTerminal ? consoleTimer : examTimer;
            if (currentTimer.Enabled)
            {
                var timerStyle = new GUIStyle(body) { fontStyle = FontStyle.Bold };
                if (currentTimer.Remaining <= 10f && !currentTimer.Completed) timerStyle.normal.textColor = new Color(1f,.4f,.35f);
                GUILayout.Label(currentTimer.Status,timerStyle);
            }
            if (currentTimer.Failed)
            {
                GUILayout.Label("Intento fallido. Puedes reiniciar si no se produjo la captura.",body);
                if (GUILayout.Button("Reintentar",GUILayout.Height(32)))
                {
                    currentTimer.Reset();
                    if (!drawTerminal) PrepareExam();
                    else { command = ""; connectionChecked = false; focusInput = true; }
                }
            }
            else if(drawTerminal)
            {
                GUILayout.Label("CONSOLA DE RED SIMULADA"+(IsComplete?" · COMPLETADA":""),body);
                if (mode == Mode.Receiver) GUILayout.Label(fileReceived ? "RECIBIDO: examen.txt · Nota: " + examScore + " / 8" : "RECEPTORA · Esperando examen.txt",body);
                if (mode == Mode.Receiver && fileReceived && computerName.StartsWith("PASS PC 01", StringComparison.Ordinal)) GUILayout.Label("PASS: SESIÓN CERRADA · EVACUACIÓN AUTORIZADA",body);
                if (mode == Mode.ExamAndNetwork) GUILayout.Label(IsComplete ? "Archivo entregado correctamente." : "Archivo listo: examen.txt · Nota: " + examScore + " / 8",body);
                scroll=GUILayout.BeginScrollView(scroll,GUILayout.ExpandHeight(true));
                foreach(string line in history) GUILayout.Label(line,body);
                GUILayout.EndScrollView();
                GUILayout.BeginHorizontal(); GUILayout.Label(">",body,GUILayout.Width(20));
                bool enter=Event.current.type==EventType.KeyDown && (Event.current.keyCode==KeyCode.Return || Event.current.keyCode==KeyCode.KeypadEnter);
                if(enter) Event.current.Use();
                GUI.SetNextControlName("ESISComputerCommand"); command=GUILayout.TextField(command,128,GUILayout.Height(34));
                if(GUILayout.Button("Enviar",GUILayout.Width(100),GUILayout.Height(34)) || enter) Execute();
                GUILayout.EndHorizontal();
                if(focusInput && Event.current.type==EventType.Repaint) { GUI.FocusControl("ESISComputerCommand"); focusInput=false; }
            }
            else
            {
                GUILayout.Label("EXAMEN · 8 preguntas · mínimo: " + passingScore + " / 8",body);
                bool lockedExam = examPassed || IsComplete;
                if(questions!=null)
                {
                    scroll=GUILayout.BeginScrollView(scroll,GUILayout.ExpandHeight(true));
                    for(int i=0;i<questions.Count;i++)
                    {
                        var q=questions[i]; GUILayout.Label((i+1)+". "+q.prompt,body);
                        bool previous=GUI.enabled; GUI.enabled=previous && !lockedExam;
                        if(GUILayout.Toggle(answers[i]==ESISAnswerOption.A,"A. "+q.optionA)) SelectAnswer(i,ESISAnswerOption.A);
                        if(GUILayout.Toggle(answers[i]==ESISAnswerOption.B,"B. "+q.optionB)) SelectAnswer(i,ESISAnswerOption.B);
                        if(GUILayout.Toggle(answers[i]==ESISAnswerOption.C,"C. "+q.optionC)) SelectAnswer(i,ESISAnswerOption.C);
                        GUI.enabled=previous; GUILayout.Space(12);
                    }
                    GUILayout.EndScrollView();
                    if(!lockedExam && GUILayout.Button("Entregar examen",GUILayout.Height(34))) SubmitExam();
                }
                GUILayout.Label(feedback,body);
            }
            GUILayout.EndArea();
        }
        finally { GUI.matrix=oldMatrix; GUI.color=oldColor; GUI.depth=oldDepth; }
        return close;
    }
}
