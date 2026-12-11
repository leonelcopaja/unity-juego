using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class LectorHojas : MonoBehaviour
{
    private const string IdPistaRed = "HojaPistaRed";
    private const string IdPistas = "HojaPistas";
    private const string IdHojaIPs = "HojaIPs";
    private const float SupportSurfacePassThroughDistance = .2f;
    private const float SupportSurfaceProbeRadius = .08f;

    private readonly struct MinigameKey : IEquatable<MinigameKey>
    {
        public readonly ESISMinigameKind Kind;
        public readonly int Instance;

        public MinigameKey(ESISMinigameKind kind, int instance)
        {
            Kind = kind;
            Instance = instance;
        }

        public bool Equals(MinigameKey other) => Kind == other.Kind && Instance == other.Instance;
        public override bool Equals(object obj) => obj is MinigameKey other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ Instance;
    }

    private sealed class MinigameProgress
    {
        public float RemainingSeconds;
        public int Errors;
        public bool Completed;
        public bool Failed;
    }

    [Header("Temporizadores de minijuegos")]
    [SerializeField, Min(1f)] private float tiempoExamenSegundos = 30f;
    [SerializeField, Min(0f)] private float penalizacionExamenError1 = 5f;
    [SerializeField, Min(0f)] private float penalizacionExamenError2 = 15f;
    [SerializeField, Min(1f)] private float tiempoCifradoSegundos = 30f;
    [SerializeField, Min(0f)] private float penalizacionCifradoError1 = 5f;
    [SerializeField, Min(0f)] private float penalizacionCifradoError2 = 15f;
    [SerializeField, Min(1f)] private float tiempoConsolaSegundos = 30f;
    [SerializeField, Min(0f)] private float penalizacionConsolaError1 = 5f;
    [SerializeField, Min(0f)] private float penalizacionConsolaError2 = 15f;

    [Header("Deteccion con E")]
    public Camera camaraJugador;
    public float distanciaMaxima = 3.5f;

    [Header("UI en Canvas")]
    public GameObject panelLeerHoja;
    public RectTransform contenedorHoja;   // Opcional: si quieres animar subida/escala
    public GameObject imagenPistaRedUI;   // Hijo PistaRed dentro de PanelLeerHoja
    public GameObject imagenPistasUI;     // Hijo Pistas dentro de PanelLeerHoja
    public TextMeshProUGUI avisoTexto;    // [E] Leer
    public Button botonCerrar;

    [Header("Cifrado y conexiones")]
    [SerializeField] private TMP_FontAsset fuenteCifradoMasonico;
    [SerializeField] private ESISTimedEventRequested onTimedEventTriggered = new ESISTimedEventRequested();
    [SerializeField] private ESISKeyRewardRequested onKeyRewardRequested = new ESISKeyRewardRequested();

    [Header("Diagnostico")]
    [SerializeField] private bool diagnosticarRaycast;

    [Header("Efecto levantar hoja")]
    public float duracionSubida = 0.18f;
    public float offsetYInicial = -120f;
    public float escalaInicial = 0.75f;

    private string hojaActualNombre = "";
    private GameObject hojaActual;
    private ESISWorldSheet hojaActualDatos;
    private FirstPersonMapController controladorJugador;
    private ESISWorksheetSession sesionHojas;
    private ESISWorksheetUI interfazHojas;
    private bool interfazHojasInicializada;
    private float timerAnim = 0f;
    private bool animando = false;
    private Vector2 posFinal;
    private Vector3 escalaFinal;
    private Collider ultimoColliderRaycast;
    private readonly Collider[] collidersCercaSuperficie = new Collider[32];
    private readonly Dictionary<MinigameKey, MinigameProgress> progresoMinijuegos =
        new Dictionary<MinigameKey, MinigameProgress>();
    private Canvas canvasTemporizador;
    private GameObject panelTemporizador;
    private TextMeshProUGUI textoTemporizador;
    private MinigameKey minijuegoActivo;
    private bool temporizadorActivo;

    private void OnEnable()
    {
        ESISRuntimeNoteSpawner.RunPrepared += OnPartidaPreparada;
    }

    private void OnDisable()
    {
        ESISRuntimeNoteSpawner.RunPrepared -= OnPartidaPreparada;
        temporizadorActivo = false;
        if (panelTemporizador != null)
            panelTemporizador.SetActive(false);
    }

    private void OnDestroy()
    {
        if (canvasTemporizador != null)
            Destroy(canvasTemporizador.gameObject);
    }

    void Start()
    {
        CrearUItemporizador();
        if (camaraJugador == null) camaraJugador = Camera.main;
        if (camaraJugador != null)
            controladorJugador = camaraJugador.GetComponentInParent<FirstPersonMapController>();
        if (controladorJugador == null)
            Debug.LogError("LectorHojas necesita una cámara hija del jugador con FirstPersonMapController.", this);
        else controladorJugador.RegisterNoteReader(this);

        if (panelLeerHoja != null) panelLeerHoja.SetActive(false);
        if (avisoTexto != null) avisoTexto.gameObject.SetActive(false);
        if (botonCerrar != null) botonCerrar.onClick.AddListener(CerrarHoja);

        if (panelLeerHoja == null)
            Debug.LogError("LectorHojas necesita PanelLeerHoja para mostrar las hojas interactivas.", this);

        if (contenedorHoja != null)
        {
            posFinal = contenedorHoja.anchoredPosition;
            escalaFinal = contenedorHoja.localScale;
        }

        TryInitializeWorksheetUI();
    }

    void Update()
    {
        ActualizarTemporizador();
        if (!interfazHojasInicializada)
            TryInitializeWorksheetUI();

        var teclado = Keyboard.current;
        if (teclado == null) return;

        if (panelLeerHoja != null && panelLeerHoja.activeSelf)
        {
            AnimarApertura();
            return;
        }

        if (controladorJugador != null && controladorJugador.BlocksWorldSheetInteraction)
        {
            hojaActualNombre = "";
            hojaActual = null;
            hojaActualDatos = null;
            if (avisoTexto != null) avisoTexto.gameObject.SetActive(false);
            return;
        }

        hojaActualNombre = "";
        hojaActual = null;
        hojaActualDatos = null;
        if (camaraJugador != null)
        {
            Ray rayo = new Ray(camaraJugador.transform.position, camaraJugador.transform.forward);
            if (TryRaycastIgnorandoJugador(
                    rayo, out Collider collider, out ESISWorldSheet datos, out float distancia))
            {
                RegistrarRaycast(collider, distancia, datos);
                GameObject objeto = datos != null ? datos.gameObject : collider.gameObject;
                string nombreObj = objeto.name;
                if (datos != null || EsHojaValida(nombreObj))
                {
                    hojaActualNombre = nombreObj;
                    hojaActual = objeto;
                    hojaActualDatos = datos;
                }
            }
            else
            {
                RegistrarSinImpacto();
            }
        }

        if (avisoTexto != null)
            avisoTexto.gameObject.SetActive(hojaActualNombre != "");

        if (hojaActualNombre != "" && teclado.eKey.wasPressedThisFrame)
        {
            GameObject objetoLeido = hojaActual;
            ESISWorldSheet datosLeidos = hojaActualDatos;
            bool abierta = datosLeidos != null
                ? AbrirHojaMundo(datosLeidos)
                : AbrirHojaLegada(hojaActualNombre);
            if (abierta && datosLeidos != null &&
                datosLeidos.Kind == ESISWorldSheetKind.IpPair && objetoLeido != null)
            {
                objetoLeido.SetActive(false);
                hojaActual = null;
                hojaActualNombre = "";
                hojaActualDatos = null;
            }
        }
    }

    public bool IniciarMinijuegoTemporizado(ESISMinigameKind kind, int instance)
    {
        if (instance < 0)
        {
            Debug.LogError($"ESIS: índice de minijuego inválido para {kind}: {instance}.", this);
            return false;
        }

        CrearUItemporizador();
        var key = new MinigameKey(kind, instance);
        if (!progresoMinijuegos.TryGetValue(key, out MinigameProgress progress))
        {
            progress = new MinigameProgress { RemainingSeconds = GetInitialTime(kind) };
            progresoMinijuegos.Add(key, progress);
        }

        if (progress.Completed || progress.Failed)
            return false;

        minijuegoActivo = key;
        temporizadorActivo = true;
        if (panelTemporizador != null)
            panelTemporizador.SetActive(true);
        ActualizarTextoTemporizador(progress);
        return true;
    }

    public void PausarMinijuegoTemporizado(ESISMinigameKind kind, int instance)
    {
        var key = new MinigameKey(kind, instance);
        if (!temporizadorActivo || !minijuegoActivo.Equals(key))
            return;

        temporizadorActivo = false;
        if (panelTemporizador != null)
            panelTemporizador.SetActive(false);
    }

    public void RegistrarErrorMinijuego(ESISMinigameKind kind, int instance)
    {
        var key = new MinigameKey(kind, instance);
        if (!temporizadorActivo || !minijuegoActivo.Equals(key) ||
            !progresoMinijuegos.TryGetValue(key, out MinigameProgress progress))
        {
            Debug.LogError($"ESIS: no se pudo registrar un error en el minijuego activo {kind}[{instance}].", this);
            return;
        }
        if (progress.Completed || progress.Failed)
            return;

        progress.Errors++;
        if (progress.Errors >= 3)
        {
            FallarMinijuego(key, progress, "tercer error");
            return;
        }

        progress.RemainingSeconds = Mathf.Max(
            0f, progress.RemainingSeconds - GetErrorPenalty(kind, progress.Errors));
        if (progress.RemainingSeconds <= 0f)
        {
            FallarMinijuego(key, progress, "tiempo agotado");
            return;
        }

        ActualizarTextoTemporizador(progress);
    }

    public void CompletarMinijuegoTemporizado(ESISMinigameKind kind, int instance)
    {
        var key = new MinigameKey(kind, instance);
        if (!progresoMinijuegos.TryGetValue(key, out MinigameProgress progress))
            return;

        progress.Completed = true;
        if (temporizadorActivo && minijuegoActivo.Equals(key))
        {
            temporizadorActivo = false;
            if (panelTemporizador != null)
                panelTemporizador.SetActive(false);
        }
    }

    private void ActualizarTemporizador()
    {
        if (!temporizadorActivo)
            return;
        if (!progresoMinijuegos.TryGetValue(minijuegoActivo, out MinigameProgress progress))
        {
            temporizadorActivo = false;
            if (panelTemporizador != null)
                panelTemporizador.SetActive(false);
            Debug.LogError("ESIS: se perdió el estado del minijuego que tenía el temporizador activo.", this);
            return;
        }

        progress.RemainingSeconds = Mathf.Max(0f, progress.RemainingSeconds - Time.unscaledDeltaTime);
        if (progress.RemainingSeconds <= 0f)
        {
            FallarMinijuego(minijuegoActivo, progress, "tiempo agotado");
            return;
        }

        ActualizarTextoTemporizador(progress);
    }

    private void FallarMinijuego(MinigameKey key, MinigameProgress progress, string reason)
    {
        if (progress.Failed || progress.Completed)
            return;

        progress.Failed = true;
        progress.RemainingSeconds = 0f;
        if (temporizadorActivo && minijuegoActivo.Equals(key))
        {
            temporizadorActivo = false;
            if (panelTemporizador != null)
                panelTemporizador.SetActive(false);
        }

        Debug.LogWarning($"ESIS: {key.Kind}[{key.Instance}] falló por {reason}; se activa el jumpscare.", this);
        if (controladorJugador == null)
            controladorJugador = FindAnyObjectByType<FirstPersonMapController>();
        ESISGameOver.TryCaptureFromMinigame(controladorJugador);
    }

    private float GetInitialTime(ESISMinigameKind kind)
    {
        switch (kind)
        {
            case ESISMinigameKind.Exam: return Mathf.Max(1f, tiempoExamenSegundos);
            case ESISMinigameKind.Cipher: return Mathf.Max(1f, tiempoCifradoSegundos);
            case ESISMinigameKind.Console: return Mathf.Max(1f, tiempoConsolaSegundos);
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    private float GetErrorPenalty(ESISMinigameKind kind, int errorNumber)
    {
        bool firstError = errorNumber == 1;
        switch (kind)
        {
            case ESISMinigameKind.Exam:
                return firstError ? penalizacionExamenError1 : penalizacionExamenError2;
            case ESISMinigameKind.Cipher:
                return firstError ? penalizacionCifradoError1 : penalizacionCifradoError2;
            case ESISMinigameKind.Console:
                return firstError ? penalizacionConsolaError1 : penalizacionConsolaError2;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    private void ActualizarTextoTemporizador(MinigameProgress progress)
    {
        if (textoTemporizador == null)
            return;

        int seconds = Mathf.CeilToInt(Mathf.Max(0f, progress.RemainingSeconds));
        textoTemporizador.text = $"TIEMPO {seconds / 60:00}:{seconds % 60:00}";
        textoTemporizador.color = seconds <= 10
            ? new Color(1f, .35f, .3f)
            : Color.white;
    }

    private void CrearUItemporizador()
    {
        if (canvasTemporizador != null)
            return;

        var canvasObject = new GameObject(
            "ESIS - Temporizador de minijuegos",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));
        canvasTemporizador = canvasObject.GetComponent<Canvas>();
        canvasTemporizador.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasTemporizador.overrideSorting = true;
        canvasTemporizador.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;

        var panelObject = new GameObject(
            "PanelTemporizadorMinijuego",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        panelObject.transform.SetParent(canvasObject.transform, false);
        panelTemporizador = panelObject;
        Image background = panelObject.GetComponent<Image>();
        background.color = new Color(.015f, .02f, .025f, .88f);
        background.raycastTarget = false;

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.one;
        panelRect.anchorMax = Vector2.one;
        panelRect.pivot = Vector2.one;
        panelRect.anchoredPosition = new Vector2(-30f, -24f);
        panelRect.sizeDelta = new Vector2(250f, 58f);

        var textObject = new GameObject(
            "TiempoRestante",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.transform.SetParent(panelObject.transform, false);
        textoTemporizador = textObject.GetComponent<TextMeshProUGUI>();
        textoTemporizador.font = TMP_Settings.defaultFontAsset;
        textoTemporizador.fontSize = 22f;
        textoTemporizador.enableAutoSizing = false;
        textoTemporizador.alignment = TextAlignmentOptions.MidlineRight;
        textoTemporizador.textWrappingMode = TextWrappingModes.NoWrap;
        textoTemporizador.overflowMode = TextOverflowModes.Truncate;
        textoTemporizador.raycastTarget = false;
        RectTransform textRect = textoTemporizador.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12f, 4f);
        textRect.offsetMax = new Vector2(-12f, -4f);
        panelTemporizador.SetActive(false);
    }

    private void RestablecerTemporizadores()
    {
        progresoMinijuegos.Clear();
        temporizadorActivo = false;
        if (panelTemporizador != null)
            panelTemporizador.SetActive(false);
    }

    private bool TryRaycastIgnorandoJugador(
        Ray ray, out Collider targetCollider, out ESISWorldSheet targetSheet, out float targetDistance)
    {
        targetCollider = null;
        targetSheet = null;
        targetDistance = 0f;

        RaycastHit[] hits = Physics.RaycastAll(ray, distanciaMaxima);
        Array.Sort(hits, CompareRaycastHitsByDistance);
        Transform playerRoot = controladorJugador != null
            ? controladorJugador.transform
            : camaraJugador != null ? camaraJugador.transform.root : null;

        RaycastHit firstHit = default;
        RaycastHit firstSheetHit = default;
        ESISWorldSheet firstSheet = null;
        foreach (RaycastHit hit in hits)
        {
            Collider collider = hit.collider;
            if (collider == null || IsPlayerCollider(collider, playerRoot))
                continue;

            if (firstHit.collider == null)
                firstHit = hit;

            ESISWorldSheet sheet = GetWorldSheet(collider);
            if (sheet == null)
                continue;

            firstSheetHit = hit;
            firstSheet = sheet;
            break;
        }

        if (firstHit.collider == null)
            return false;

        if (firstSheetHit.collider != null &&
            (firstHit.collider == firstSheetHit.collider ||
             (IsSheetSupportCollider(firstHit.collider) &&
              firstSheetHit.distance - firstHit.distance <= SupportSurfacePassThroughDistance)))
        {
            targetCollider = firstSheetHit.collider;
            targetSheet = firstSheet;
            targetDistance = firstSheetHit.distance;
            return true;
        }

        if (IsSheetSupportCollider(firstHit.collider) &&
            TryFindSheetNearSupport(ray, firstHit.point, playerRoot,
                out targetCollider, out targetSheet, out targetDistance))
            return true;

        targetCollider = firstHit.collider;
        targetSheet = GetWorldSheet(firstHit.collider);
        targetDistance = firstHit.distance;
        return true;
    }

    private bool TryFindSheetNearSupport(
        Ray ray,
        Vector3 supportPoint,
        Transform playerRoot,
        out Collider targetCollider,
        out ESISWorldSheet targetSheet,
        out float targetDistance)
    {
        targetCollider = null;
        targetSheet = null;
        targetDistance = 0f;

        int count = Physics.OverlapSphereNonAlloc(
            supportPoint,
            SupportSurfaceProbeRadius,
            collidersCercaSuperficie,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.UseGlobal);
        Collider[] candidates = collidersCercaSuperficie;
        if (count == collidersCercaSuperficie.Length)
        {
            candidates = Physics.OverlapSphere(
                supportPoint,
                SupportSurfaceProbeRadius,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.UseGlobal);
            count = candidates.Length;
        }

        float nearestLateralDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider candidate = candidates[i];
            if (candidate == null || IsPlayerCollider(candidate, playerRoot))
                continue;

            ESISWorldSheet sheet = GetWorldSheet(candidate);
            if (sheet == null)
                continue;

            Vector3 closestPoint = candidate.ClosestPoint(supportPoint);
            float distance = Vector3.Dot(closestPoint - ray.origin, ray.direction);
            if (distance < 0f || distance > distanciaMaxima)
                continue;

            float lateralDistance = Vector3.Distance(closestPoint, ray.GetPoint(distance));
            if (lateralDistance >= nearestLateralDistance)
                continue;

            nearestLateralDistance = lateralDistance;
            targetCollider = candidate;
            targetSheet = sheet;
            targetDistance = distance;
        }
        return targetCollider != null;
    }

    private static bool IsSheetSupportCollider(Collider collider)
    {
        return collider.name == "Mesa" || collider.name == "Tablero de madera";
    }

    private static bool IsPlayerCollider(Collider collider, Transform playerRoot)
    {
        return playerRoot != null &&
               (collider.transform == playerRoot || collider.transform.IsChildOf(playerRoot));
    }

    private static ESISWorldSheet GetWorldSheet(Collider collider)
    {
        ESISWorldSheet sheet = collider.GetComponentInParent<ESISWorldSheet>();
        return sheet != null ? sheet : collider.GetComponentInChildren<ESISWorldSheet>();
    }

    private static int CompareRaycastHitsByDistance(RaycastHit left, RaycastHit right)
    {
        return left.distance.CompareTo(right.distance);
    }

    private void RegistrarRaycast(Collider collider, float distance, ESISWorldSheet sheet)
    {
        if (!diagnosticarRaycast)
        {
            ultimoColliderRaycast = null;
            return;
        }

        if (collider == ultimoColliderRaycast) return;
        ultimoColliderRaycast = collider;

        string target = sheet == null
            ? "no contiene ESISWorldSheet"
            : $"hoja {sheet.Kind}, nombre '{sheet.gameObject.name}'";
        int layer = collider.gameObject.layer;
        string layerName = LayerMask.LayerToName(layer);
        Debug.Log(
            $"LectorHojas: raycast detectó '{collider.name}' | layer {layer} ('{layerName}') | " +
            $"distancia {distance:F2} m | {target}.",
            collider);
    }

    private void RegistrarSinImpacto()
    {
        if (diagnosticarRaycast && ultimoColliderRaycast != null)
            Debug.Log($"LectorHojas: el raycast no encontró collider en {distanciaMaxima:F2} m.", this);
        ultimoColliderRaycast = null;
    }

    private void OnPartidaPreparada(ESISWorksheetSession session)
    {
        if (controladorJugador != null && controladorJugador.IsReadingNote)
            CerrarHoja();
        RestablecerTemporizadores();
        InitializeWorksheetUI(session);
    }

    private void TryInitializeWorksheetUI()
    {
        if (interfazHojasInicializada || panelLeerHoja == null) return;

        ESISWorksheetSession session = sesionHojas;
        if (session == null || !session.IsInitialized)
            session = FindAnyObjectByType<ESISWorksheetSession>();
        InitializeWorksheetUI(session);
    }

    private void InitializeWorksheetUI(ESISWorksheetSession session)
    {
        if (session == null || !session.IsInitialized || panelLeerHoja == null)
            return;

        RectTransform parent = panelLeerHoja.GetComponent<RectTransform>();
        if (parent == null)
        {
            Debug.LogError("PanelLeerHoja necesita un RectTransform para crear la UI de las hojas.", this);
            return;
        }

        sesionHojas = session;
        interfazHojas = GetComponent<ESISWorksheetUI>();
        if (interfazHojas == null) interfazHojas = gameObject.AddComponent<ESISWorksheetUI>();
        interfazHojas.Initialize(
            parent,
            avisoTexto != null ? avisoTexto.font : TMP_Settings.defaultFontAsset,
            fuenteCifradoMasonico,
            sesionHojas,
            CerrarHoja,
            OnKeyRewardRequested,
            RegistrarErrorMinijuego,
            CompletarMinijuegoTemporizado);
        interfazHojasInicializada = true;
    }

    public void AbrirHoja(string nombreHoja)
    {
        if (nombreHoja == IdHojaIPs)
        {
            AbrirHojaGuardada(nombreHoja);
            return;
        }
        AbrirHojaLegada(nombreHoja);
    }

    public void AbrirHojaGuardada(string idHoja)
    {
        if (panelLeerHoja == null || controladorJugador == null ||
            !controladorJugador.Inventory.HasNote(idHoja))
            return;

        if (idHoja == IdHojaIPs)
        {
            if (sesionHojas == null || !sesionHojas.IsInitialized ||
                interfazHojas == null || !IniciarLectura()) return;
            MostrarHojaInteractiva(ESISWorldSheetKind.IpPair, -1);
            return;
        }

        if (EsHojaValida(idHoja) && IniciarLectura())
            MostrarHojaLegada(idHoja);
    }

    public void OnTimedEventTriggered(ESISWorldSheetKind kind, int sequence)
    {
        onTimedEventTriggered?.Invoke(kind, sequence);
    }

    public void OnKeyRewardRequested(ESISKeyReward reward)
    {
        if (sesionHojas == null || !sesionHojas.TryRequestReward(reward))
            return;
        onKeyRewardRequested?.Invoke(reward);
    }

    public void CerrarHoja()
    {
        animando = false;
        if (temporizadorActivo && minijuegoActivo.Kind != ESISMinigameKind.Console)
            PausarMinijuegoTemporizado(minijuegoActivo.Kind, minijuegoActivo.Instance);
        if (interfazHojas != null) interfazHojas.Hide();
        if (panelLeerHoja != null) panelLeerHoja.SetActive(false);
        if (imagenPistaRedUI != null) imagenPistaRedUI.SetActive(false);
        if (imagenPistasUI != null) imagenPistasUI.SetActive(false);
        if (controladorJugador != null) controladorJugador.EndNoteReading(this);
    }

    private bool AbrirHojaMundo(ESISWorldSheet datos)
    {
        if (datos == null) return false;
        if (datos.Kind != ESISWorldSheetKind.RedClue &&
            (sesionHojas == null || !sesionHojas.IsInitialized || interfazHojas == null))
        {
            Debug.LogError("La hoja interactiva no puede abrirse porque su sesión o UI no está lista.", this);
            return false;
        }
        if (!IniciarLectura()) return false;

        switch (datos.Kind)
        {
            case ESISWorldSheetKind.RedClue:
                MostrarHojaLegada(IdPistaRed);
                return true;
            case ESISWorldSheetKind.IpPair:
                ESISInventory inventory = controladorJugador.Inventory;
                bool added = inventory.TryAddNote(IdHojaIPs, "Dos direcciones IP", "Completa ambos últimos octetos.");
                if (!added && !inventory.HasNote(IdHojaIPs))
                {
                    CerrarHoja();
                    return false;
                }
                MostrarHojaInteractiva(ESISWorldSheetKind.IpPair, -1);
                return true;
            case ESISWorldSheetKind.Exam:
                MostrarHojaInteractiva(datos.Kind, -1);
                TriggerTimedEventOnce(datos.Kind, -1);
                return true;
            case ESISWorldSheetKind.CipherMessage:
                MostrarHojaInteractiva(datos.Kind, datos.CipherIndex);
                TriggerTimedEventOnce(datos.Kind, datos.CipherIndex);
                return true;
            default:
                CerrarHoja();
                return false;
        }
    }

    private bool AbrirHojaLegada(string nombreHoja)
    {
        if (!EsHojaValida(nombreHoja) || !IniciarLectura()) return false;
        MostrarHojaLegada(nombreHoja);
        return true;
    }

    private bool IniciarLectura()
    {
        if (panelLeerHoja == null || controladorJugador == null)
            return false;
        if (!controladorJugador.BeginNoteReading(this))
            return false;

        panelLeerHoja.SetActive(true);
        if (avisoTexto != null) avisoTexto.gameObject.SetActive(false);
        if (contenedorHoja != null)
        {
            timerAnim = 0f;
            animando = true;
            contenedorHoja.anchoredPosition = posFinal + new Vector2(0f, offsetYInicial);
            contenedorHoja.localScale = escalaFinal * escalaInicial;
        }
        return true;
    }

    private void MostrarHojaLegada(string nombreHoja)
    {
        if (interfazHojas != null) interfazHojas.Hide();
        if (imagenPistaRedUI != null) imagenPistaRedUI.SetActive(nombreHoja == IdPistaRed);
        if (imagenPistasUI != null) imagenPistasUI.SetActive(nombreHoja == IdPistas);
    }

    private void MostrarHojaInteractiva(ESISWorldSheetKind kind, int sequence)
    {
        if (interfazHojas == null) return;
        if (imagenPistaRedUI != null) imagenPistaRedUI.SetActive(false);
        if (imagenPistasUI != null) imagenPistasUI.SetActive(false);

        switch (kind)
        {
            case ESISWorldSheetKind.IpPair:
                interfazHojas.ShowIpPair();
                break;
            case ESISWorldSheetKind.Exam:
                interfazHojas.ShowExam();
                IniciarMinijuegoTemporizado(ESISMinigameKind.Exam, 0);
                break;
            case ESISWorldSheetKind.CipherMessage:
                interfazHojas.ShowCipher(sequence);
                if (!sesionHojas.IsCipherSolved(sequence))
                    IniciarMinijuegoTemporizado(ESISMinigameKind.Cipher, sequence);
                break;
        }
    }

    private void TriggerTimedEventOnce(ESISWorldSheetKind kind, int sequence)
    {
        if (sesionHojas != null && sesionHojas.TryMarkTimedEventTriggered(kind, sequence))
            OnTimedEventTriggered(kind, sequence);
    }

    private void AnimarApertura()
    {
        if (!animando || contenedorHoja == null) return;

        timerAnim += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(timerAnim / duracionSubida);
        float suave = Mathf.SmoothStep(0f, 1f, t);
        Vector2 posInicio = posFinal + new Vector2(0f, offsetYInicial);
        contenedorHoja.anchoredPosition = Vector2.Lerp(posInicio, posFinal, suave);
        contenedorHoja.localScale = Vector3.Lerp(escalaFinal * escalaInicial, escalaFinal, suave);
        if (t >= 1f) animando = false;
    }

    private static bool EsHojaValida(string nombreHoja)
    { return nombreHoja == IdPistaRed || nombreHoja == IdPistas; }
}