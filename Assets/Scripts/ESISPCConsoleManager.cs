using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-90)]
public sealed class ESISPCConsoleManager : MonoBehaviour
{
    private const float ConsoleFontSize = 14f;
    private const float InputTextHorizontalInset = 12f;

    [Header("Panel de consola")]
    [SerializeField] private GameObject panelConsolaPC;
    [SerializeField] private TextMeshProUGUI historial;
    [SerializeField] private TMP_InputField campoComando;
    [SerializeField] private TMP_FontAsset fuenteMono;
    [SerializeField, Min(.5f)] private float distanciaInteraccion = 2.25f;

    [Header("Pruebas")]
    [SerializeField] private bool forzarDesbloqueoPrueba;

    private readonly List<Light> lucesPantalla = new List<Light>();
    private ESISWorksheetSession sesion;
    private FirstPersonMapController jugador;
    private LectorHojas lectorHojas;
    private ESISPCConsoleEndpoint consolaActual;
    private bool archivoEnviado;

    public bool IsOpen => panelConsolaPC != null && panelConsolaPC.activeSelf;
    public bool CanOpenConsoles =>
        sesion != null && (forzarDesbloqueoPrueba || sesion.CanUsePCConsoles);
    public ESISPCConsoleEndpoint ConsolaActual => consolaActual;

    private void Awake()
    {
        ResolverReferenciasUI();
        jugador = FindAnyObjectByType<FirstPersonMapController>();
        lectorHojas = FindAnyObjectByType<LectorHojas>();
        if (jugador != null)
            jugador.RegisterPCConsoleManager(this);
        else
            Debug.LogError("ESISPCConsoleManager no encontró FirstPersonMapController.", this);
    }

    private void OnEnable()
    {
        ESISRuntimeNoteSpawner.RunPrepared += OnPartidaPreparada;
    }

    private void Start()
    {
        if (sesion == null)
        {
            ESISWorksheetSession loadedSession = FindAnyObjectByType<ESISWorksheetSession>();
            if (loadedSession != null && loadedSession.IsInitialized)
                OnPartidaPreparada(loadedSession);
        }
    }

    private void OnDisable()
    {
        ESISRuntimeNoteSpawner.RunPrepared -= OnPartidaPreparada;
    }

    private void Update()
    {
        bool consolesUnlocked = CanOpenConsoles;
        foreach (Light light in lucesPantalla)
            if (light != null && light.enabled != consolesUnlocked)
                light.enabled = consolesUnlocked;
    }

    public ESISPCConsoleEndpoint FindFocusedConsole(Vector3 playerPosition)
    {
        if (sesion == null || !sesion.IsInitialized)
            return null;

        ESISPCConsoleEndpoint nearest = null;
        float nearestDistance = distanciaInteraccion;
        foreach (ESISPCConsoleEndpoint endpoint in sesion.ConsoleTargets)
        {
            if (endpoint == null || endpoint.Workstation == null)
                continue;

            Vector3 point = endpoint.Screen != null
                ? endpoint.Screen.position
                : endpoint.Workstation.position;
            float distance = Vector3.Distance(playerPosition, point);
            if (distance > nearestDistance)
                continue;
            nearest = endpoint;
            nearestDistance = distance;
        }
        return nearest;
    }

    public string GetPrompt(ESISPCConsoleEndpoint endpoint)
    {
        if (endpoint == null)
            return null;
        return CanOpenConsoles
            ? "E · Usar consola"
            : "Consola bloqueada · aprueba el examen y ambos mensajes";
    }

    public bool TryOpen(ESISPCConsoleEndpoint endpoint)
    {
        if (endpoint == null)
            return false;
        if (!CanOpenConsoles)
            return true;
        if (panelConsolaPC == null || campoComando == null)
        {
            Debug.LogError("La consola no puede abrirse: revisa PanelConsolaPC y su campo de comando.", this);
            return true;
        }
        if (jugador == null || !jugador.BeginPCConsole(this))
            return false;

        consolaActual = endpoint;
        panelConsolaPC.SetActive(true);
        if (lectorHojas == null)
            lectorHojas = FindAnyObjectByType<LectorHojas>();
        if (lectorHojas != null)
            lectorHojas.IniciarMinijuegoTemporizado(ESISMinigameKind.Console, endpoint.TargetIndex);
        else
            Debug.LogError("No se encontró LectorHojas para iniciar el temporizador de la consola.", this);
        AppendHistory($"\nConectado a {endpoint.CipherLocation} [{endpoint.ExpectedAddress}].");
        EnfocarCampoComando();
        return true;
    }

    public void CloseConsole()
    {
        if (consolaActual != null)
        {
            if (lectorHojas == null)
                lectorHojas = FindAnyObjectByType<LectorHojas>();
            if (lectorHojas != null)
                lectorHojas.PausarMinijuegoTemporizado(
                    ESISMinigameKind.Console, consolaActual.TargetIndex);
        }
        if (panelConsolaPC != null)
            panelConsolaPC.SetActive(false);
        if (campoComando != null)
            campoComando.DeactivateInputField();
        if (EventSystem.current != null &&
            campoComando != null &&
            EventSystem.current.currentSelectedGameObject == campoComando.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        consolaActual = null;
        if (jugador != null)
            jugador.EndPCConsole(this);
    }

    private void OnPartidaPreparada(ESISWorksheetSession worksheetSession)
    {
        CloseConsole();
        sesion = worksheetSession;
        archivoEnviado = false;
        if (forzarDesbloqueoPrueba)
            Debug.LogWarning("ESIS: modo de prueba activo; las consolas están desbloqueadas desde el inicio.", this);

        foreach (Light oldLight in lucesPantalla)
            if (oldLight != null)
                oldLight.enabled = false;
        lucesPantalla.Clear();

        int targetCount = sesion.ConsoleTargets.Count;
        if (targetCount != 2)
            Debug.LogWarning($"ESIS: OnPartidaPreparada recibió {targetCount} PCs objetivo; se esperaban 2.", this);

        for (int i = 0; i < targetCount; i++)
        {
            ESISPCConsoleEndpoint endpoint = sesion.ConsoleTargets[i];
            if (endpoint == null || endpoint.Workstation == null)
            {
                Debug.LogError($"ESIS: no se pudo registrar la PC objetivo {i + 1}; falta el puesto.", this);
                continue;
            }

            string labName = endpoint.LabNumber switch
            {
                1 => "Laboratorio A",
                2 => "Laboratorio B",
                _ => $"Laboratorio {endpoint.LabNumber}"
            };
            Vector3 position = endpoint.Workstation.position;
            string logPrefix = forzarDesbloqueoPrueba ? "ESIS [PRUEBA]" : "ESIS";
            Debug.Log(
                $"{logPrefix} PC objetivo {i + 1}/{targetCount} (índice objetivo {endpoint.TargetIndex + 1}): " +
                $"puesto '{endpoint.Workstation.name}' | piso {endpoint.FloorNumber} | {labName} | " +
                $"ubicación {endpoint.CipherLocation} | posición mundo " +
                $"({position.x.ToString("F2", CultureInfo.InvariantCulture)}, " +
                $"{position.y.ToString("F2", CultureInfo.InvariantCulture)}, " +
                $"{position.z.ToString("F2", CultureInfo.InvariantCulture)}) | IP {endpoint.ExpectedAddress}.",
                endpoint.Workstation);

            Light glow = CreateScreenGlow(endpoint);
            if (glow != null)
                lucesPantalla.Add(glow);
        }

        if (historial != null)
            historial.text =
                "ESIS LAB CONSOLE v1.0\nTerminales enlazadas. Escribe help para consultar los comandos.";
    }

    private Light CreateScreenGlow(ESISPCConsoleEndpoint endpoint)
    {
        if (endpoint == null || endpoint.Screen == null)
            return null;

        Transform existing = endpoint.Screen.Find("ESIS - brillo de consola");
        GameObject glowObject = existing != null
            ? existing.gameObject
            : new GameObject("ESIS - brillo de consola");
        if (existing == null)
        {
            glowObject.transform.SetParent(endpoint.Screen, false);
            glowObject.transform.localPosition = new Vector3(0f, 0f, -.06f);
        }

        Light glow = glowObject.GetComponent<Light>();
        if (glow == null)
            glow = glowObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(.55f, .82f, 1f);
        glow.intensity = .45f;
        glow.range = 1.1f;
        glow.shadows = LightShadows.None;
        glow.enabled = CanOpenConsoles;
        return glow;
    }

    private void ResolverReferenciasUI()
    {
        if (panelConsolaPC == null)
            panelConsolaPC = GameObject.Find("PanelConsolaPC");
        if (panelConsolaPC == null)
        {
            Debug.LogError("No se encontró PanelConsolaPC en el Canvas.", this);
            return;
        }

        Transform panelTransform = panelConsolaPC.transform;
        Transform fondo = panelTransform.Find("FondoConsola");
        RectTransform inputParent = fondo != null
            ? fondo.GetComponent<RectTransform>()
            : panelConsolaPC.GetComponent<RectTransform>();
        if (inputParent == null)
        {
            Debug.LogError("PanelConsolaPC necesita un RectTransform para contener su UI.", panelConsolaPC);
            return;
        }

        if (historial == null)
            historial = panelConsolaPC.GetComponentsInChildren<TextMeshProUGUI>(true)
                .FirstOrDefault(text => text.name == "Text (TMP)" || text.name.Contains("Historial"));

        if (historial == null)
            Debug.LogError("PanelConsolaPC necesita un TextMeshProUGUI para el historial.", panelConsolaPC);

        if (fuenteMono == null)
            fuenteMono = historial != null ? historial.font : TMP_Settings.defaultFontAsset;

        if (historial != null)
            ConfigurarHistorial();

        if (campoComando == null)
            campoComando = panelConsolaPC.GetComponentInChildren<TMP_InputField>(true);

        if (campoComando == null && inputParent != null)
            campoComando = CrearCampoComando(inputParent);

        if (campoComando == null)
        {
            Debug.LogError("No se pudo crear el TMP_InputField dentro de PanelConsolaPC.", panelConsolaPC);
            return;
        }

        if (campoComando.transform.parent != inputParent)
            campoComando.transform.SetParent(inputParent, false);
        ConfigurarCampoComando(inputParent);

        if (panelConsolaPC.activeSelf)
            panelConsolaPC.SetActive(false);
    }

    private void ConfigurarHistorial()
    {
        historial.fontSize = 3f;
        historial.enableAutoSizing = false;
        historial.textWrappingMode = TextWrappingModes.Normal;
        historial.overflowMode = TextOverflowModes.Truncate;
        historial.margin = new Vector4(2f, 2f, 2f, 2f);
    }

    private void ConfigurarCampoComando(RectTransform parent)
    {
        RectTransform fieldRect = campoComando.GetComponent<RectTransform>();
        Vector3 parentScale = parent.localScale;
        float scaleX = Mathf.Abs(parentScale.x);
        float scaleY = Mathf.Abs(parentScale.y);
        if (scaleX < .001f || scaleY < .001f)
        {
            Debug.LogError("FondoConsola tiene una escala inválida para el campo de comando.", parent);
            return;
        }

        float areaWidth = parent.rect.width * scaleX;
        float areaHeight = parent.rect.height * scaleY;
        const float sideMargin = 36f;
        const float bottomMargin = 36f;
        const float fieldHeight = 72f;
        fieldRect.anchorMin = new Vector2(.5f, .5f);
        fieldRect.anchorMax = new Vector2(.5f, .5f);
        fieldRect.pivot = new Vector2(.5f, .5f);
        fieldRect.sizeDelta = new Vector2(Mathf.Max(0f, areaWidth - 2f * sideMargin), fieldHeight);
        Vector2 fieldPosition = fieldRect.anchoredPosition;
        fieldPosition.y = (bottomMargin + fieldHeight * .5f - areaHeight * .5f) / parentScale.y;
        fieldRect.anchoredPosition = fieldPosition;
        fieldRect.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f);

        Image background = campoComando.GetComponent<Image>();
        if (background == null)
            background = campoComando.gameObject.AddComponent<Image>();
        background.color = new Color(.015f, .035f, .025f, .96f);
        campoComando.targetGraphic = background;

        RectTransform viewport = campoComando.textViewport;
        if (viewport == null)
        {
            Transform existingViewport = campoComando.transform.Find("Viewport");
            viewport = existingViewport != null
                ? existingViewport.GetComponent<RectTransform>()
                : CrearRectTransform(campoComando.transform, "Viewport");
        }

        if (viewport.parent != campoComando.transform)
            viewport.SetParent(campoComando.transform, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 10f);
        viewport.offsetMax = new Vector2(-12f, -10f);
        viewport.localScale = Vector3.one;
        if (viewport.GetComponent<RectMask2D>() == null)
            viewport.gameObject.AddComponent<RectMask2D>();

        TMP_Text commandText = campoComando.textComponent;
        if (commandText == null)
            commandText = viewport.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(text => !text.name.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
        if (commandText == null)
            commandText = CrearTextoTMP(viewport, "TextoComando", "");
        else if (commandText.transform.parent != viewport)
            commandText.transform.SetParent(viewport, false);

        Graphic previousPlaceholder = campoComando.placeholder;
        TMP_Text placeholder = previousPlaceholder as TMP_Text;
        if (placeholder == null)
        {
            if (previousPlaceholder != null)
                previousPlaceholder.gameObject.SetActive(false);
            placeholder = viewport.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(text => text != commandText &&
                    text.name.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
        }
        if (placeholder == null || placeholder == commandText)
            placeholder = CrearTextoTMP(viewport, "PlaceholderComando", "Escribe un comando...");
        else if (placeholder.transform.parent != viewport)
            placeholder.transform.SetParent(viewport, false);

        placeholder.text = "Escribe un comando...";
        ConfigurarTextoEntrada(commandText, false);
        ConfigurarTextoEntrada(placeholder, true);
        placeholder.transform.SetAsFirstSibling();
        commandText.transform.SetAsLastSibling();

        campoComando.textViewport = viewport;
        campoComando.textComponent = commandText;
        campoComando.placeholder = placeholder;
        campoComando.lineType = TMP_InputField.LineType.SingleLine;
        campoComando.characterLimit = 160;
        campoComando.contentType = TMP_InputField.ContentType.Standard;
        campoComando.caretWidth = 2;
        campoComando.caretColor = new Color(.72f, 1f, .8f);
        campoComando.selectionColor = new Color(.3f, .55f, .36f, .55f);
        campoComando.readOnly = false;
        campoComando.interactable = true;
        campoComando.onSubmit.RemoveListener(OnCommandSubmitted);
        campoComando.onSubmit.AddListener(OnCommandSubmitted);
        campoComando.ForceLabelUpdate();
    }

    private void ConfigurarTextoEntrada(TMP_Text text, bool isPlaceholder)
    {
        text.font = fuenteMono;
        text.fontSize = ConsoleFontSize;
        text.enableAutoSizing = false;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.margin = new Vector4(4f, 1f, 4f, 1f);
        text.color = isPlaceholder
            ? new Color(.48f, .64f, .52f)
            : new Color(.72f, 1f, .8f);
        text.fontStyle = FontStyles.Normal;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.anchoredPosition = Vector2.zero;
        rect.offsetMin = new Vector2(InputTextHorizontalInset, 0f);
        rect.offsetMax = new Vector2(-InputTextHorizontalInset, 0f);
        rect.localScale = Vector3.one;
    }

    private TMP_InputField CrearCampoComando(RectTransform parent)
    {
        GameObject fieldObject = new GameObject(
            "EntradaConsolaPC",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(TMP_InputField));
        fieldObject.transform.SetParent(parent, false);
        RectTransform fieldRect = fieldObject.GetComponent<RectTransform>();
        fieldRect.anchoredPosition = new Vector2(5.2f, fieldRect.anchoredPosition.y);
        return fieldObject.GetComponent<TMP_InputField>();
    }

    private TextMeshProUGUI CrearTextoTMP(Transform parent, string objectName, string initialText)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = fuenteMono != null ? fuenteMono : TMP_Settings.defaultFontAsset;
        text.text = initialText;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private void EnfocarCampoComando()
    {
        if (campoComando == null)
            return;

        Canvas.ForceUpdateCanvases();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(campoComando.gameObject);
        campoComando.Select();
        campoComando.ActivateInputField();
    }

    private static RectTransform CrearRectTransform(Transform parent, string objectName)
    {
        GameObject rectObject = new GameObject(objectName, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        return rectObject.GetComponent<RectTransform>();
    }

    private void OnCommandSubmitted(string command)
    {
        if (consolaActual == null || string.IsNullOrWhiteSpace(command))
            return;

        AppendHistory($"\n> {command}");
        ExecuteCommand(command);
        if (consolaActual == null || !IsOpen)
            return;
        campoComando.text = string.Empty;
        EnfocarCampoComando();
    }

    private void ExecuteCommand(string command)
    {
        string[] parts = command.Trim().Split(
            new[] { ' ', '\t' },
            StringSplitOptions.RemoveEmptyEntries);
        string verb = parts[0].ToLowerInvariant();

        switch (verb)
        {
            case "help":
                AppendHistory("ip <192.168.0.X> | setip <192.168.0.X>\nping <IP-remota>\nsend <IP-remota> examen.txt");
                return;
            case "ip":
            case "setip":
                ConfigureLocalAddress(parts);
                return;
            case "ping":
                PingRemoteAddress(parts);
                return;
            case "send":
                SendExamFile(parts);
                return;
            default:
                AppendHistory("Comando no reconocido. Escribe help.");
                RegistrarErrorConsola();
                return;
        }
    }

    private void ConfigureLocalAddress(string[] parts)
    {
        if (parts.Length != 2)
        {
            AppendHistory("Uso: ip 192.168.0.X");
            RegistrarErrorConsola();
            return;
        }

        if (consolaActual.TryConfigureAddress(parts[1]))
            AppendHistory($"IP configurada: {consolaActual.ExpectedAddress}");
        else
        {
            AppendHistory($"IP incorrecta para esta PC. Revisa la pista de red.");
            RegistrarErrorConsola();
        }
    }

    private void PingRemoteAddress(string[] parts)
    {
        if (parts.Length != 2)
        {
            AppendHistory("Uso: ping 192.168.0.Y");
            RegistrarErrorConsola();
            return;
        }
        if (!TryGetRemoteEndpoint(parts[1], out ESISPCConsoleEndpoint remote))
        {
            AppendHistory("Destino desconocido. Usa la IP de la otra PC.");
            RegistrarErrorConsola();
            return;
        }
        if (!consolaActual.IsConfigured)
        {
            AppendHistory("Configura primero la IP correcta de esta PC.");
            RegistrarErrorConsola();
            return;
        }
        if (!AllEndpointsConfigured())
        {
            AppendHistory("Tiempo de espera agotado: configura la IP correcta en ambas PCs.");
            return;
        }

        AppendHistory($"Respuesta desde {remote.ExpectedAddress}: conexión estable.");
    }

    private void SendExamFile(string[] parts)
    {
        if (parts.Length != 3 || !string.Equals(parts[2], "examen.txt", StringComparison.OrdinalIgnoreCase))
        {
            AppendHistory("Uso: send 192.168.0.Y examen.txt");
            RegistrarErrorConsola();
            return;
        }
        if (!TryGetRemoteEndpoint(parts[1], out ESISPCConsoleEndpoint remote))
        {
            AppendHistory("Destino desconocido. Usa la IP de la otra PC.");
            RegistrarErrorConsola();
            return;
        }
        if (!consolaActual.IsConfigured)
        {
            AppendHistory("Configura primero la IP correcta de esta PC.");
            RegistrarErrorConsola();
            return;
        }
        if (!AllEndpointsConfigured())
        {
            AppendHistory("Envío cancelado: configura la IP correcta en ambas PCs.");
            return;
        }
        if (archivoEnviado)
        {
            AppendHistory("examen.txt ya fue enviado durante esta partida.");
            return;
        }

        archivoEnviado = true;
        AppendHistory($"examen.txt enviado correctamente a {remote.ExpectedAddress}.");
        if (lectorHojas == null)
            lectorHojas = FindAnyObjectByType<LectorHojas>();
        foreach (ESISPCConsoleEndpoint endpoint in sesion.ConsoleTargets)
            lectorHojas?.CompletarMinijuegoTemporizado(
                ESISMinigameKind.Console, endpoint.TargetIndex);
        if (lectorHojas != null)
            lectorHojas.OnKeyRewardRequested(ESISKeyReward.Third);
        else
            Debug.LogError("El archivo se envió, pero no se encontró LectorHojas para solicitar la tercera llave.", this);
    }

    private void RegistrarErrorConsola()
    {
        if (consolaActual == null)
            return;
        if (lectorHojas == null)
            lectorHojas = FindAnyObjectByType<LectorHojas>();
        if (lectorHojas != null)
            lectorHojas.RegistrarErrorMinijuego(
                ESISMinigameKind.Console, consolaActual.TargetIndex);
        else
            Debug.LogError("No se encontró LectorHojas para registrar el error de consola.", this);
    }

    private bool TryGetRemoteEndpoint(string address, out ESISPCConsoleEndpoint remote)
    {
        remote = null;
        if (sesion == null)
            return false;
        foreach (ESISPCConsoleEndpoint endpoint in sesion.ConsoleTargets)
        {
            if (endpoint == consolaActual)
                continue;
            if (!string.Equals(endpoint.ExpectedAddress, address, StringComparison.OrdinalIgnoreCase))
                continue;
            remote = endpoint;
            return true;
        }
        return false;
    }

    private bool AllEndpointsConfigured()
    {
        return sesion != null &&
               sesion.ConsoleTargets.Count == 2 &&
               sesion.ConsoleTargets.All(endpoint => endpoint.IsConfigured);
    }

    private void AppendHistory(string line)
    {
        if (historial == null)
            return;
        string combined = historial.text + "\n" + line;
        string[] lines = combined.Split('\n');
        int firstLine = Mathf.Max(0, lines.Length - 16);
        historial.text = string.Join("\n", lines.Skip(firstLine));
    }
}
