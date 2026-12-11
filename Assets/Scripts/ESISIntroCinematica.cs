using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Introducción cinematográfica de terror (~48 s).
/// Se reproduce SOLO cuando se llega a SampleScene desde MenuPrincipal (botón "Nueva partida").
/// - No hay que añadirlo a ninguna escena: se crea solo (igual que ESISGameAtmosphere).
/// - No modifica el menú, ni SampleScene, ni los scripts del jugador.
/// - Si abres SampleScene directamente en el editor, o reintentas tras morir, NO se reproduce.
/// - ESPACIO salta la introducción.
/// </summary>
public class ESISIntroCinematica : MonoBehaviour
{
    // ───────────────────────── Integración con el menú ─────────────────────────
    const string EscenaMenu = "MenuPrincipal";
    const string EscenaJuego = "SampleScene";
    static bool venimosDelMenu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Registrar()
    {
        venimosDelMenu = false;
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (escena.name == EscenaMenu) { venimosDelMenu = true; return; }
        if (escena.name != EscenaJuego) return;

        bool reproducir = venimosDelMenu;
        venimosDelMenu = false;               // el "Reintentar" tras morir no vuelve a mostrarla
        if (!reproducir) return;

        new GameObject("ESIS · Introducción cinematográfica").AddComponent<ESISIntroCinematica>();
    }

    // ───────────────────────── Guion (tiempos en segundos) ─────────────────────
    const float Duracion = 48f;
    const float Bloqueo = 1.0f;               // ESPACIO se ignora el primer segundo (evita saltos accidentales)

    class Toma
    {
        public float inicio, fin;
        public Vector3 posA, posB, miraA, miraB;
        public float luzRango, luzIntensidad, niebla, parpadeo;
    }

    class Linea { public float ini, fin; public string texto; public bool centro; }

    static Toma T(float ini, float fin, Vector3 pA, Vector3 pB, Vector3 mA, Vector3 mB,
                  float rango, float intensidad, float niebla, float parpadeo)
    {
        return new Toma { inicio = ini, fin = fin, posA = pA, posB = pB, miraA = mA, miraB = mB,
                          luzRango = rango, luzIntensidad = intensidad, niebla = niebla, parpadeo = parpadeo };
    }

    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

    // Todas las posiciones son puntos reales del mapa (pasillos z=±6 y auditorio), validados con el NavMesh del proyecto.
    // Si una toma te queda mal, ajusta SOLO estos números.
    static readonly Toma[] Tomas =
    {
        // 1. Exterior: fachada del pabellón desde la explanada
        T( 7.2f, 13.2f, V(26f, 1.8f, -27f),  V(17f, 2.3f, -23f),  V(11f, 3.4f, -14f),  V(8f, 3.6f, -14f),   30f, 7.0f, 0.035f, 0f),
        // 2. Pasillo de planta baja hacia la Escalera 1
        T(13.2f, 18.7f, V(18.5f, 1.6f, -6f), V(9.5f, 1.6f, -6f),  V(8f, 1.5f, -6.2f),  V(-1f, 2.0f, -5.6f), 12f, 2.6f, 0.06f, 1f),
        // 3. Pasillo de aulas (planta baja)
        T(18.7f, 24.2f, V(6f, 1.6f, 6f),     V(-9f, 1.6f, 6.1f),  V(-3f, 1.5f, 6.7f),  V(-18f, 1.5f, 6.7f), 12f, 2.6f, 0.06f, 1.2f),
        // 4. Interior del Gran auditorio, hacia el escenario
        T(24.2f, 29.7f, V(13.1f, 2.2f, 0.4f), V(13.1f, 1.9f, 5.8f), V(13.1f, 1.4f, 12.8f), V(13.1f, 1.7f, 12.8f), 14f, 3.2f, 0.05f, 0.6f),
        // 5. Pasillo de laboratorios (planta baja)
        T(29.7f, 34.7f, V(-3.5f, 1.6f, -6f), V(-15.5f, 1.6f, -6f), V(-11f, 1.5f, -6.8f), V(-23f, 1.5f, -6.8f), 12f, 2.6f, 0.06f, 1f),
        // 6. Pasillo del segundo piso
        T(34.7f, 39.2f, V(18f, 5.45f, -6f),  V(9f, 5.45f, -6f),   V(6f, 5.3f, -6.2f),  V(-4f, 5.6f, -5.6f), 12f, 2.4f, 0.06f, 1.8f),
    };

    static readonly Linea[] Narracion =
    {
        new Linea { ini =  7.9f, fin = 12.7f, texto = "Se ha perdido toda comunicación con el edificio." },
        new Linea { ini = 13.7f, fin = 18.3f, texto = "Los últimos reportes indican que algo extraño ocurrió dentro de las instalaciones." },
        new Linea { ini = 19.2f, fin = 23.8f, texto = "Las luces dejaron de funcionar. Las aulas quedaron abandonadas\ny se escuchan sonidos provenientes de los pasillos." },
        new Linea { ini = 25.0f, fin = 29.0f, texto = "Nadie sabe exactamente qué ocurrió aquella noche." },
        new Linea { ini = 30.2f, fin = 34.2f, texto = "Eres la única persona que permanece en el interior." },
        // 34.7 – 39.2: silencio deliberado (solo ambiente)
        new Linea { ini = 39.4f, fin = 43.6f, texto = "Debes descubrir qué sucedió y encontrar la manera de sobrevivir.", centro = true },
    };

    // (segundo, clip en Resources/ESISAudio, volumen). Son sonidos que ya existen en el proyecto.
    static readonly (float t, string clip, float vol)[] Efectos =
    {
        ( 1.3f, "radio_sweep",       0.25f),
        ( 3.5f, "glitch",            0.35f),
        (12.8f, "door_creak",        0.22f),
        (18.7f, "static_burst",      0.12f),
        (24.1f, "glitch",            0.40f),
        (31.2f, "enemy_steps_heavy", 0.14f),   // lejano, sin revelar nada
        (38.9f, "static_burst",      0.55f),
    };

    // ───────────────────────── Estado ─────────────────────────
    float t;                       // tiempo propio de la intro (no depende de Time.timeScale)
    bool listo, terminando, restaurado, preparado;
    float vis;                     // 0 = pantalla de texto/negro, 1 = toma visible
    float negroExtra;              // fundido a negro de salida/entrada

    FirstPersonMapController jugador;
    Camera camJugador, camIntro;
    Light luz;
    AudioSource musica, ambiente, efectos, voz;
    bool[] efectoHecho;
    AudioClip[] clipsVoz;
    bool[] vozHecha;
    bool tituloSonado;
    AudioClip impactoTitulo;
    bool impactoGenerado;
    AudioClip musicaGenerada;
    float mezclaVoz = 1f;
    float nieblaOriginal;
    Texture2D vineta;
    GUIStyle estilo, estiloHint;

    // ───────────────────────── Ciclo de vida ─────────────────────────
    void Awake()
    {
        nieblaOriginal = RenderSettings.fogDensity;   // aún sin tocar
        vineta = CrearVineta();
        efectoHecho = new bool[Efectos.Length];

        // Congela el juego mientras dura la intro (enemigos, puertas, etc.). El tiempo de la intro es "unscaled".
        Time.timeScale = 0f;
        AudioListener.pause = true;                   // pausa el audio del juego; el de la intro lo ignora
        StartCoroutine(Preparar());
    }

    IEnumerator Preparar()
    {
        yield return null;                            // deja que terminen los Start() de SampleScene

        jugador = Object.FindFirstObjectByType<FirstPersonMapController>();
        if (jugador == null)                          // algo no cuadra: no estorbar al juego
        {
            Restaurar();
            Destroy(gameObject);
            yield break;
        }

        // Congela al jugador (no se mueve ni se toca su script) y oculta su cámara.
        jugador.enabled = false;
        camJugador = jugador.GetComponentInChildren<Camera>(true);
        if (camJugador != null) camJugador.enabled = false;

        // Cámara cinematográfica propia (sin AudioListener, para no chocar con el del jugador).
        var goCam = new GameObject("ESIS_IntroCamara");
        camIntro = goCam.AddComponent<Camera>();
        if (camJugador != null) camIntro.CopyFrom(camJugador);
        camIntro.depth = 100;
        camIntro.fieldOfView = 62f;
        camIntro.enabled = true;
        var datos = camIntro.GetUniversalAdditionalCameraData();
        if (camJugador != null) datos.renderPostProcessing = camJugador.GetUniversalAdditionalCameraData().renderPostProcessing;

        // Luz fría que acompaña a la cámara (y parpadea).
        var goLuz = new GameObject("Luz fría");
        goLuz.transform.SetParent(goCam.transform, false);
        luz = goLuz.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = new Color(0.55f, 0.72f, 1f);
        luz.shadows = LightShadows.None;

        // Audio.
        musica   = NuevaFuente();
        ambiente = NuevaFuente(); ambiente.loop = true;
        efectos  = NuevaFuente();
        voz      = NuevaFuente();

        musica.clip = Resources.Load<AudioClip>("ESISIntro/musica");          // opcional: tu propia música
        if (musica.clip == null) musica.clip = musicaGenerada = SintetizarTension(46f);        // si no, una generada por código
        ambiente.clip = Resources.Load<AudioClip>("ESISAudio/ambience");
        musica.volume = 0f; ambiente.volume = 0f;
        musica.Play();
        if (ambiente.clip != null) ambiente.Play();

        // Cada frase tiene su propio clip opcional. No usar automáticamente la voz antigua.
        clipsVoz = new AudioClip[Narracion.Length];
        vozHecha = new bool[Narracion.Length];
        for (int i = 0; i < Narracion.Length; i++)
            clipsVoz[i] = Resources.Load<AudioClip>("ESISIntro/voz_" + (i + 1).ToString("00"));
        voz.volume = 0.88f;
        impactoTitulo = Resources.Load<AudioClip>("ESISIntro/title_impact");
        if (impactoTitulo == null) { impactoTitulo = CrearImpactoTitulo(); impactoGenerado = true; }
        preparado = true;
        listo = true;
    }

    void OnDestroy()
    {
        Restaurar();
        if (vineta != null) Destroy(vineta);
        if (musicaGenerada != null) Destroy(musicaGenerada);
        if (impactoGenerado && impactoTitulo != null) Destroy(impactoTitulo);
    }

    AudioSource NuevaFuente()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    // ───────────────────────── Bucle principal ─────────────────────────
    void Update()
    {
        if (!listo || terminando) return;

        t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        Keyboard kb = Keyboard.current;
        if (t > Bloqueo && kb != null && kb.spaceKey.wasPressedThisFrame)
        {
            Terminar(true);
            return;
        }

        ActualizarCamara();
        ActualizarAudio();

        if (t >= Duracion) Terminar(false);
    }

    void ActualizarCamara()
    {
        Toma toma = null;
        for (int i = 0; i < Tomas.Length; i++)
            if (t >= Tomas[i].inicio && t < Tomas[i].fin) { toma = Tomas[i]; break; }

        if (toma == null) { vis = 0f; luz.intensity = 0f; return; }

        float u = Mathf.InverseLerp(toma.inicio, toma.fin, t);
        float e = Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.5f);

        Vector3 pos = Vector3.Lerp(toma.posA, toma.posB, e);
        Vector3 mira = Vector3.Lerp(toma.miraA, toma.miraB, e);

        // Cámara "en mano": balanceo muy leve.
        float k = t * 0.8f;
        pos += new Vector3(Mathf.PerlinNoise(k, 1.3f) - 0.5f,
                           (Mathf.PerlinNoise(k * 1.3f, 7.1f) - 0.5f) * 0.6f,
                           Mathf.PerlinNoise(2.2f, k) - 0.5f) * 0.06f;
        Quaternion rot = Quaternion.LookRotation(mira - pos, Vector3.up);
        rot *= Quaternion.Euler((Mathf.PerlinNoise(k * 0.9f, 3.3f) - 0.5f) * 1.2f,
                                (Mathf.PerlinNoise(5.5f, k * 0.9f) - 0.5f) * 1.6f,
                                (Mathf.PerlinNoise(k, 9.9f) - 0.5f) * 1.0f);
        camIntro.transform.SetPositionAndRotation(pos, rot);

        // Luz con parpadeos.
        float f = 1f;
        if (toma.parpadeo > 0f)
        {
            float n = Mathf.PerlinNoise(t * 14f, 0.5f);
            if (n < 0.25f * toma.parpadeo) f = 0.04f;
            else if (n < 0.38f * toma.parpadeo) f = 0.5f;
        }
        luz.range = toma.luzRango;
        luz.intensity = toma.luzIntensidad * f;
        RenderSettings.fogDensity = toma.niebla;

        // Fundidos suaves entre tomas.
        vis = Suave((t - toma.inicio) / 0.6f) * Suave((toma.fin - t) / 0.6f);
    }

    void ActualizarAudio()
    {
        // Música: crece con la tensión; silencios estratégicos antes del auditorio y antes de la última frase.
        float baseM = Suave((t - 0.8f) / 6f) * Mathf.Lerp(0.45f, 0.9f, Mathf.InverseLerp(8f, 38f, t));
        float silencioA = Hueco(t, 22.4f, 24.2f, 0.25f);
        float silencioB = Hueco(t, 35.6f, 38.4f, 0.5f);
        float corte = 1f - Suave((t - 39f) / 0.15f);
        musica.volume = 0.6f * baseM * silencioA * silencioB * corte;

        ambiente.volume = 0.14f * Suave((t - 0.5f) / 4f) * silencioA * (1f - 0.65f * Suave((t - 39f) / 0.5f));

        for (int i = 0; i < Efectos.Length; i++)
        {
            if (efectoHecho[i] || t < Efectos[i].t) continue;
            efectoHecho[i] = true;
            var clip = Resources.Load<AudioClip>("ESISAudio/" + Efectos[i].clip);
            if (clip != null) efectos.PlayOneShot(clip, Efectos[i].vol);
        }

        // Voz opcional sincronizada con el comienzo de cada subtítulo.
        for (int i = 0; i < Narracion.Length; i++)
        {
            if (vozHecha[i] || t < Narracion[i].ini) continue;
            vozHecha[i] = true;
            if (clipsVoz[i] == null || t >= Narracion[i].fin) continue;
            voz.Stop();
            voz.clip = clipsVoz[i];
            voz.Play();
        }
        // Un clip demasiado largo no debe invadir el título ni otra frase.
        if (t >= 44f && voz.isPlaying) voz.Stop();
        mezclaVoz = Mathf.MoveTowards(mezclaVoz, voz.isPlaying ? 0.42f : 1f,
                                     Time.unscaledDeltaTime * 3f);
        musica.volume *= mezclaVoz;
        ambiente.volume *= Mathf.Lerp(0.65f, 1f, mezclaVoz);
        if (!tituloSonado && t >= 44f)
        {
            tituloSonado = true;
            if (impactoTitulo != null) efectos.PlayOneShot(impactoTitulo, 0.46f);
        }
    }

    // ───────────────────────── Salida ─────────────────────────
    void Terminar(bool saltada)
    {
        if (terminando) return;
        terminando = true;
        StartCoroutine(Salida(saltada));
    }

    IEnumerator Salida(bool saltada)
    {
        float d = saltada ? 0.35f : 0.1f;
        float m0 = musica.volume, a0 = ambiente.volume;
        for (float x = 0f; x < d; x += Mathf.Min(Time.unscaledDeltaTime, 0.1f))
        {
            negroExtra = Mathf.Clamp01(x / d);
            musica.volume = Mathf.Lerp(m0, 0f, negroExtra);
            ambiente.volume = Mathf.Lerp(a0, 0f, negroExtra);
            yield return null;
        }
        negroExtra = 1f;
        vis = 0f;

        Restaurar();                                  // devuelve el juego tal como estaba
        yield return null;
        yield return null;

        for (float x = 0f; x < 0.9f; x += Mathf.Min(Time.unscaledDeltaTime, 0.1f))
        {
            negroExtra = 1f - x / 0.9f;
            yield return null;
        }
        negroExtra = 0f;
        Destroy(gameObject);
    }

    void Restaurar()
    {
        if (restaurado) return;
        restaurado = true;

        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (preparado) RenderSettings.fogDensity = nieblaOriginal;

        if (camJugador != null) camJugador.enabled = true;
        if (jugador != null) jugador.enabled = true;
        if (camIntro != null) Destroy(camIntro.gameObject);

        if (musica != null) musica.Stop();
        if (ambiente != null) ambiente.Stop();
        if (efectos != null) efectos.Stop();
        if (voz != null) voz.Stop();
    }

    // ───────────────────────── Interfaz (IMGUI, igual que el resto del juego: sin Canvas ni EventSystem) ─────────────────────────
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -1000;                            // por encima de cualquier otra interfaz

        float w = Screen.width, h = Screen.height;
        PrepararEstilos(h);

        if (vis > 0.001f)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.9f * vis);
            GUI.DrawTexture(new Rect(0, 0, w, h), vineta, ScaleMode.StretchToFill, true);
            GUI.color = new Color(0f, 0f, 0f, vis);
            float barra = h * 0.10f;
            GUI.DrawTexture(new Rect(0, 0, w, barra), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, h - barra, w, barra), Texture2D.whiteTexture);
        }

        float negro = restaurado ? negroExtra : Mathf.Max(1f - vis, negroExtra);
        GUI.color = new Color(0f, 0f, 0f, negro);
        GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (!listo || restaurado || (negroExtra >= 1f)) return;

        // Tarjeta inicial.
        if (t > 1f && t < 7.2f)
        {
            float salida = Suave((6.6f - t) / 0.8f);
            float aTitulo = Suave((t - 1.2f) / 1.2f) * salida;
            Texto(new Rect(w * 0.05f, h * 0.34f, w * 0.90f, h * 0.07f), "REGISTRO DE INCIDENTE",
                  Mathf.RoundToInt(h * 0.036f), new Color(0.82f, 0.86f, 0.92f), aTitulo);
            Texto(new Rect(w * 0.05f, h * 0.42f, w * 0.90f, h * 0.07f), "ÚLTIMA COMUNICACIÓN RECIBIDA",
                  Mathf.RoundToInt(h * 0.026f), new Color(0.65f, 0.70f, 0.78f), aTitulo);

            float aHora = Suave((t - 3.4f) / 0.3f) * salida;
            if (t < 4.4f && Mathf.PerlinNoise(t * 30f, 2f) < 0.35f) aHora *= 0.15f;   // parpadeo al aparecer
            Texto(new Rect(w * 0.05f, h * 0.55f, w * 0.90f, h * 0.12f), "01:59 A. M.",
                  Mathf.RoundToInt(h * 0.075f), new Color(0.78f, 0.07f, 0.07f), aHora);
        }

        // Narración (subtítulos).
        for (int i = 0; i < Narracion.Length; i++)
        {
            Linea l = Narracion[i];
            if (t < l.ini || t > l.fin) continue;
            float a = Suave((t - l.ini) / 0.7f) * Suave((l.fin - t) / 0.7f);
            Rect r = l.centro ? new Rect(w * 0.10f, h * 0.40f, w * 0.80f, h * 0.16f)
                              : new Rect(w * 0.10f, h * 0.77f, w * 0.80f, h * 0.12f);
            Texto(r, l.texto, Mathf.RoundToInt(h * 0.032f), new Color(0.92f, 0.93f, 0.96f), a);
        }

        // Título final. Se conserva la última frase y no se añade una escena de despertar.
        if (t >= 44f && t < Duracion)
        {
            float alfa = Suave((t - 44f) / 0.65f) * Suave((Duracion - t) / 0.8f);
            float escala = Mathf.Min(h, w * 0.65f);
            Texto(new Rect(w * 0.06f, h * 0.34f, w * 0.88f, h * 0.14f), "FIVE NIGHTS",
                  Mathf.RoundToInt(escala * 0.082f), new Color(0.87f, 0.86f, 0.83f), alfa);
            Texto(new Rect(w * 0.06f, h * 0.47f, w * 0.88f, h * 0.17f), "TO PASS",
                  Mathf.RoundToInt(escala * 0.12f), new Color(0.72f, 0.09f, 0.09f), alfa);
        }

        // Aviso para saltar.
        if (!terminando && t > Bloqueo + 0.5f)
        {
            estiloHint.fontSize = Mathf.RoundToInt(h * 0.02f);
            estiloHint.normal.textColor = new Color(1f, 1f, 1f, 0.45f * Suave((t - Bloqueo - 0.5f) / 0.8f));
            GUI.Label(new Rect(w * 0.60f, h * 0.93f, w * 0.38f, h * 0.05f), "ESPACIO · saltar", estiloHint);
        }
    }

    void PrepararEstilos(float h)
    {
        if (estilo != null) return;
        var fuente = Resources.Load<Font>("ESISIntro/InkFree");   // opcional
        estilo = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        estiloHint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight };
        if (fuente != null) { estilo.font = fuente; estiloHint.font = fuente; }
    }

    void Texto(Rect r, string s, int tam, Color c, float alfa)
    {
        if (alfa <= 0.002f) return;
        estilo.fontSize = tam;
        estilo.normal.textColor = new Color(0f, 0f, 0f, alfa * 0.9f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), s, estilo);
        estilo.normal.textColor = new Color(c.r, c.g, c.b, alfa);
        GUI.Label(r, s, estilo);
    }

    // ───────────────────────── Utilidades ─────────────────────────
    static float Suave(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // 1 fuera del intervalo [a,b], 0 dentro (con transición de r segundos).
    static float Hueco(float t, float a, float b, float r)
    {
        return 1f - Suave((t - a) / r) * (1f - Suave((t - b) / r));
    }

    static Texture2D CrearVineta()
    {
        const int n = 128;
        var tx = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x / (n - 1f) - 0.5f) * 2f, dy = (y / (n - 1f) - 0.5f) * 2f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                tx.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.SmoothStep(0.55f, 1.35f, d)));
            }
        tx.Apply();
        return tx;
    }

    // Impacto breve original, generado localmente sin archivos adicionales.
    static AudioClip CrearImpactoTitulo()
    {
        const int sr = 22050;
        int n = sr * 2;
        float[] datos = new float[n];
        float fase = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / sr;
            fase += 2f * Mathf.PI * (42f + 38f * Mathf.Exp(-x * 6f)) / sr;
            float envolvente = Mathf.Clamp01(x / 0.018f) * Mathf.Exp(-x * 2.6f) * Mathf.Clamp01((2f - x) / 0.15f);
            datos[i] = (Mathf.Sin(fase) * 0.75f + Mathf.Sin(fase * 2.01f) * 0.18f) * envolvente;
        }
        var clip = AudioClip.Create("ESIS_impacto_titulo", n, 1, sr, false);
        clip.SetData(datos, 0);
        return clip;
    }

    // Música de tensión generada por código: zumbido grave disonante + tono ascendente + latido que se acelera.
    static AudioClip SintetizarTension(float segundos)
    {
        const int sr = 22050;
        const float dosPi = 6.2831853f;
        int n = (int)(segundos * sr);
        var datos = new float[n];
        var rnd = new System.Random(217);
        float f1 = 0f, f2 = 0f, f3 = 0f, r1 = 0f, r2 = 0f, latido = 0f, ruido = 0f;

        for (int i = 0; i < n; i++)
        {
            float tt = (float)i / sr;
            float p = tt / segundos;

            f1 = (f1 + dosPi * 55f / sr) % dosPi;
            f2 = (f2 + dosPi * 58.3f / sr) % dosPi;
            f3 = (f3 + dosPi * 82.4f / sr) % dosPi;
            float s = 0.45f * Mathf.Sin(f1) + 0.35f * Mathf.Sin(f2) + 0.18f * Mathf.Sin(f3);
            s *= (0.35f + 0.65f * p) * (0.8f + 0.2f * Mathf.Sin(dosPi * 0.11f * tt));

            float fr = 300f + 260f * p;
            r1 = (r1 + dosPi * fr / sr) % dosPi;
            r2 = (r2 + dosPi * fr * 1.414f / sr) % dosPi;
            s += 0.05f * p * p * (Mathf.Sin(r1) + Mathf.Sin(r2)) * (0.6f + 0.4f * Mathf.Sin(dosPi * 5f * tt));

            ruido += ((float)(rnd.NextDouble() * 2.0 - 1.0) - ruido) * 0.02f;
            s += ruido * 0.9f * p;

            if (p > 0.45f)
            {
                float periodo = Mathf.Lerp(1.15f, 0.62f, (p - 0.45f) / 0.55f);
                latido += 1f / (periodo * sr);
                if (latido >= 1f) latido -= 1f;
                float seg = latido * periodo;
                float g = Mathf.Sin(dosPi * 46f * seg) * Mathf.Exp(-seg * 9f);
                float seg2 = seg - 0.26f;
                if (seg2 > 0f) g += 0.7f * Mathf.Sin(dosPi * 46f * seg2) * Mathf.Exp(-seg2 * 9f);
                s += 0.5f * g * Suave((p - 0.45f) / 0.1f);
            }

            float fundido = Mathf.Min(Mathf.Clamp01(tt / 0.5f), Mathf.Clamp01((segundos - tt) / 1.5f));
            datos[i] = (float)System.Math.Tanh(s * 1.3f) * fundido;
        }

        var clip = AudioClip.Create("ESIS_tension", n, 1, sr, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
