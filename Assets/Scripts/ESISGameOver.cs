using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Scene-local capture presentation; no new components need to be assigned.
public sealed class ESISGameOver : MonoBehaviour
{
    private static ESISGameOver active;
    private static readonly int JumpscareTrigger = Animator.StringToHash("Jumpscare");
    public static bool IsCaught => active != null;
    private Camera view;
    private Transform enemy;
    private Vector3 face, front;
    private Vector3 stageEnemyPosition;
    private Quaternion stageEnemyRotation;
    private float modelHeight;
    private float travel;
    private float faceLightIntensity;
    private float startDistance, endDistance;
    private bool showGameOver, loading;
    private float fade;
    private AudioSource music, voice;
    private Light key, fill, rim;
    private bool stageReady;
    private bool previousFog;
    private Scene stageScene;
    // If a particular imported FBX faces backwards, change only its value to 180f.
    private const float HFrontYaw = 0f;
    private const float FFrontYaw = 0f;
    private const float FaceHeightFraction = 0.76f;

    public static bool TryCapture(FirstPersonMapController player, PatrullaNavMesh hunter)
    {
        if (active != null || player == null || hunter == null) return false;
        var go = new GameObject("ESIS - Captura y Game Over");
        active = go.AddComponent<ESISGameOver>();
        active.Begin(player, hunter);
        return true;
    }

    public static bool TryCaptureFromMinigame(FirstPersonMapController player)
    {
        if (active != null)
            return false;
        if (player == null)
        {
            Debug.LogError("ESIS: no se encontró al jugador para iniciar el jumpscare por fallo de minijuego.");
            return false;
        }

        PatrullaNavMesh[] patrols = FindObjectsByType<PatrullaNavMesh>();
        PatrullaNavMesh selected = null;
        PatrullaNavMesh nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (PatrullaNavMesh patrol in patrols)
        {
            if (patrol == null)
                continue;

            if (IsHTuTerror(patrol))
            {
                selected = patrol;
                break;
            }

            float distance = (patrol.transform.position - player.transform.position).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = patrol;
            }
        }

        if (selected == null)
        {
            selected = nearest;
            if (selected != null)
                Debug.LogWarning("ESIS: no se encontró h_tu_terror; se usará la patrulla más cercana para el jumpscare.");
        }
        if (selected == null)
        {
            Debug.LogError("ESIS: no hay ningún PatrullaNavMesh activo para reproducir el jumpscare del minijuego.");
            return false;
        }

        return TryCapture(player, selected);
    }

    private static bool IsHTuTerror(PatrullaNavMesh patrol)
    {
        for (Transform current = patrol.transform; current != null; current = current.parent)
            if (current.name.IndexOf("h_tu_terror", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

        Animator animator = patrol.GetComponentInChildren<Animator>(true);
        return animator != null &&
               animator.runtimeAnimatorController != null &&
               animator.runtimeAnimatorController.name == "Animatronic1Controller";
    }

    private void Begin(FirstPersonMapController player, PatrullaNavMesh hunter)
    {
        enemy = hunter.transform;
        view = player.BeginCapture();
        foreach (var ai in FindObjectsByType<PatrullaNavMesh>(FindObjectsSortMode.None))
            ai.FreezeForCapture(ai != hunter);
        foreach (var ambience in FindObjectsByType<ESISGameAtmosphere>(FindObjectsSortMode.None))
        {
            ambience.enabled = false;
            foreach (var source in ambience.GetComponents<AudioSource>()) source.Stop();
        }
        TriggerCaptureAnimation();
        if (view != null) SetupStage();
        music = MakeAudio(0.18f);
        voice = MakeAudio(0.80f);
        StartCoroutine(Sequence());
    }

    private void TriggerCaptureAnimation()
    {
        var animator = enemy.GetComponentInChildren<Animator>();
        if (animator == null) return;

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != JumpscareTrigger ||
                parameter.type != AnimatorControllerParameterType.Trigger) continue;

            animator.ResetTrigger(JumpscareTrigger);
            animator.SetTrigger(JumpscareTrigger);
            return;
        }

        if (animator.runtimeAnimatorController != null &&
            animator.runtimeAnimatorController.name == "Animatronic2Controller")
            Debug.LogWarning("Animatronic2Controller necesita un Trigger llamado 'Jumpscare' para reproducir Free_Scream.");
    }

    private static bool MeshBounds(Transform root, out Bounds bounds)
    {
        bool found = false;
        bounds = default;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !(renderer is SkinnedMeshRenderer || renderer is MeshRenderer)) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found && bounds.size.y > 0.2f;
    }

    private void SetupStage()
    {
        // Use the captured enemy itself (not a duplicate that could run AI).
        // After defeat the map is no longer playable; Retry reloads the original scene.
        var agent = enemy.GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        var animator = enemy.GetComponentInChildren<Animator>();
        Transform head = null;
        if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (head == null)
        {
            foreach (Transform bone in enemy.GetComponentsInChildren<Transform>())
            {
                string n = bone.name.ToLowerInvariant();
                if ((n == "head" || n.EndsWith(":head") || n.EndsWith("_head") || n.EndsWith(" head")) && bone != enemy)
                { head = bone; break; }
            }
        }
        if (!MeshBounds(enemy, out var b)) b = new Bounds(enemy.position + Vector3.up, new Vector3(1f, 2f, 1f));
        Vector3 estimated = new Vector3(b.center.x, b.min.y + b.size.y * FaceHeightFraction, b.center.z);
        // A head bone often lies at the neck; use it for horizontal placement only,
        // retaining a stable face-height estimate for Generic rigs and FBX without avatar.
        if (head != null && b.Contains(head.position) && head.position.y > b.min.y + b.size.y * .55f)
            estimated = new Vector3(head.position.x, estimated.y, head.position.z);
        Vector3 horizontal = Vector3.ProjectOnPlane(enemy.forward, Vector3.up);
        if (horizontal.sqrMagnitude < .001f) horizontal = Vector3.forward;
        float yaw = enemy.name.ToLowerInvariant().StartsWith("f_") ? FFrontYaw : HFrontYaw;
        front = Quaternion.AngleAxis(yaw, Vector3.up) * horizontal.normalized;
        // A stage well above the building prevents walls and doors from hiding the face.
        Vector3 shift = new Vector3(0f, 500f, 0f) - enemy.position;
        enemy.position += shift;
        face = estimated + shift;
        stageEnemyPosition = enemy.position;
        stageEnemyRotation = enemy.rotation;
        modelHeight = b.size.y;
        float frontExtent = Mathf.Abs(front.x) * b.extents.x + Mathf.Abs(front.z) * b.extents.z;
        float offset = Vector3.Dot(b.center - estimated, front);
        endDistance = Mathf.Max(frontExtent + offset + .23f, b.size.y * .53f, .65f);
        startDistance = endDistance + Mathf.Max(.32f, b.size.y * .26f);
        // The model lunges, while the camera retains a safe clearance from its mesh.
        travel = Mathf.Min(b.size.y * .19f, (startDistance - endDistance) * .72f);
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Color.black;
        view.nearClipPlane = .035f;
        view.farClipPlane = Mathf.Max(30f, startDistance + b.size.y * 3f);
        view.orthographic = false;
        view.fieldOfView = 50f;
        // Fog applies even to lit surfaces in URP, so suspend it for the shot only.
        stageScene = SceneManager.GetActiveScene();
        previousFog = RenderSettings.fog;
        RenderSettings.fog = false;
        foreach (var light in view.GetComponentsInChildren<Light>()) light.enabled = false;
        Vector3 right = Vector3.Cross(Vector3.up, front).normalized;
        key = MakeLight("Jumpscare - luz facial", face + front * (endDistance + .35f) + right * .30f + Vector3.up * .22f,
            face, new Color(1f, .86f, .72f), 6f, endDistance + b.size.y + 2f, 90f);
        fill = MakeLight("Jumpscare - relleno", face + front * (endDistance + .15f) - right * .55f - Vector3.up * .12f,
            face, new Color(.65f, .75f, 1f), 2.3f, endDistance + b.size.y + 2f, 100f);
        rim = MakeLight("Jumpscare - contraluz", face - front * .55f + Vector3.up * .65f,
            face, new Color(.85f, .22f, .14f), 3f, b.size.y + 3f, 110f);
        faceLightIntensity = key.intensity;
        stageReady = true;
        PoseCamera(0f);
    }

    private Light MakeLight(string label, Vector3 position, Vector3 target, Color color, float intensity, float range, float angle)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform);
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(target - position);
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle;
        light.shadows = LightShadows.None;
        return light;
    }

    private static float Pulse(float time, float start, float peak, float end)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, peak, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(peak, end, time)));
    }

    private void PoseCamera(float elapsed)
    {
        // Immediate lunge: the face moves toward the camera instead of the camera following it.
        float lunge = Pulse(elapsed, 0f, .105f, .57f);
        float impact = Mathf.Exp(-Mathf.Max(0f, elapsed - .09f) * 7f) * Mathf.Clamp01(elapsed / .06f);
        Vector3 right = Vector3.Cross(Vector3.up, front).normalized;
        float twist = Mathf.Sin(elapsed * 21f) * (2f + 7f * impact);
        Quaternion tilt = Quaternion.AngleAxis(12f * lunge, right) * Quaternion.AngleAxis(twist, Vector3.up);
        Vector3 advance = front * (travel * lunge) + Vector3.up * (Mathf.Sin(elapsed * 12f) * .008f * modelHeight);
        enemy.SetPositionAndRotation(face + tilt * (stageEnemyPosition - face) + advance,
            tilt * stageEnemyRotation);
        Vector3 target = face + advance;
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .12f, elapsed));
        float d = Mathf.Lerp(startDistance, endDistance + travel, push);
        // Keep safe model clearance while adding a quick optical punch and camera recoil.
        float recoil = Pulse(elapsed, .10f, .19f, .44f);
        Vector3 jitter = right * (Mathf.Sin(elapsed * 56f) * .025f * modelHeight * impact)
            + Vector3.up * (Mathf.Sin(elapsed * 46f) * .016f * modelHeight * impact);
        view.transform.position = face + front * (d + recoil * travel * .45f) + jitter;
        view.transform.rotation = Quaternion.LookRotation(target - view.transform.position, Vector3.up)
            * Quaternion.Euler(Mathf.Sin(elapsed * 44f) * impact * 3.2f,
                Mathf.Sin(elapsed * 37f) * impact * 2.5f, Mathf.Sin(elapsed * 29f) * impact * 1.6f);
        view.fieldOfView = Mathf.Lerp(50f, 38f, push) + recoil * 3f;
        // No flashing: keep the face visible with a single smooth intensity accent.
        if (key != null) key.intensity = faceLightIntensity * (1f + .30f * lunge);
    }

    private AudioSource MakeAudio(float volume)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.volume = volume;
        return source;
    }

    private IEnumerator Sequence()
    {
        var scream = Resources.Load<AudioClip>("ESISAudio/jumpscare_user_impact");
        // The supplied sound already has a strong attack. Do not stack the old synthetic scream/music.
        if (scream != null) voice.PlayOneShot(scream);
        else
        {
            var fallback = Resources.Load<AudioClip>("ESISAudio/jumpscare_scream");
            if (fallback != null) voice.PlayOneShot(fallback);
            var sting = Resources.Load<AudioClip>("ESISAudio/jumpscare_music");
            if (sting != null) music.PlayOneShot(sting);
        }
        const float duration = 1.25f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (stageReady && view != null) PoseCamera(elapsed);
            fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.73f, duration, elapsed));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        voice.Stop();
        music.Stop();
        fade = 1f;
        showGameOver = true;
        if (key != null) key.enabled = false;
        if (fill != null) fill.enabled = false;
        if (rim != null) rim.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnGUI()
    {
        GUI.depth = -100;
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
        if (!showGameOver) return;
        float width = Mathf.Min(Screen.width * 0.78f, 440f);
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height * 0.29f;
        var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold, fontSize = Mathf.Clamp(Screen.height / 11, 28, 72) };
        title.normal.textColor = new Color(0.72f, 0.13f, 0.13f);
        GUI.Label(new Rect(0, y, Screen.width, 90), "GAME OVER", title);
        var subtitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
        subtitle.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
        GUI.Label(new Rect(0, y + 86, Screen.width, 34), "Te han atrapado", subtitle);
        var button = new GUIStyle(GUI.skin.button) { fontSize = 18 };
        GUI.enabled = !loading;
        if (GUI.Button(new Rect(x, y + 132, width, 46), "Reintentar", button)) Load(SceneManager.GetActiveScene().name);
        if (GUI.Button(new Rect(x, y + 187, width, 46), "Volver al menú", button)) Load("MenuPrincipal");
        GUI.enabled = true;
    }

    private void Load(string scene)
    {
        if (loading) return;
        loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    private void OnDestroy()
    {
        if (stageReady && SceneManager.GetActiveScene() == stageScene) RenderSettings.fog = previousFog;
        if (active == this) active = null;
    }
}
