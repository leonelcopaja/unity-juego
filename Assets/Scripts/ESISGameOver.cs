using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

// Scene-local capture presentation; no new components need to be assigned.
public sealed class ESISGameOver : MonoBehaviour
{
    private static ESISGameOver active;
    private PlayableGraph attackGraph;
    private AnimationClipPlayable attackPlayable;
    private Animator attackAnimator;
    private AnimationClip attackClip;
    private Transform attackHead;
    private Vector3 attackHeadLocal;
    private float attackStart, attackSpeed;
    private bool attackReady;
    private RuntimeAnimatorController previousController;
    private Avatar previousAvatar;
    private bool previousRootMotion;
    private AnimatorCullingMode previousCulling;
    private bool previousAnimatorEnabled;
    private float previousAnimatorSpeed;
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

    private void Begin(FirstPersonMapController player, PatrullaNavMesh hunter)
    {
        enemy = hunter.transform;
        view = player.BeginCapture();
        foreach (var ai in FindObjectsByType<PatrullaNavMesh>())
            ai.FreezeForCapture();
        foreach (var ambience in FindObjectsByType<ESISGameAtmosphere>())
        {
            ambience.enabled = false;
            foreach (var source in ambience.GetComponents<AudioSource>()) source.Stop();
        }
        if (view != null)
        {
            SetupStage();
            PrepareAttack(hunter);
        }
        music = MakeAudio(0.18f);
        voice = MakeAudio(0.80f);
        StartCoroutine(Sequence());
    }

    // The original patrol AnimatorController is not edited. Only the captured enemy
    // receives an isolated animation graph; the other enemy remains frozen.
    private void PrepareAttack(PatrullaNavMesh hunter)
    {
        var assets = Resources.Load<ESISJumpscareAssets>("ESISJumpscare/AttackAssets");
        bool upper = hunter.territory == PatrullaNavMesh.Territory.UpperFloors;
        attackClip = assets == null ? null : (upper ? assets.upperClip : assets.groundClip);
        Avatar importedAvatar = assets == null ? null : (upper ? assets.upperAvatar : assets.groundAvatar);
        if (attackClip == null || !attackClip.humanMotion || attackClip.length <= .01f)
        {
            Debug.LogWarning("ESIS D: Free_Scream no disponible o no Humanoid; se conserva el jumpscare anterior.");
            return;
        }
        string expected = upper ? "Animatronic2Controller" : "Animatronic1Controller";
        var animators = enemy.GetComponentsInChildren<Animator>();
        foreach (var a in animators)
            if (a.runtimeAnimatorController != null && a.runtimeAnimatorController.name == expected)
            { attackAnimator = a; break; }
        if (attackAnimator == null)
            foreach (var a in animators)
                if (a.avatar != null && a.avatar.isValid && a.avatar.isHuman)
                { attackAnimator = a; break; }
        if (attackAnimator == null && animators.Length > 0) attackAnimator = animators[0];
        if (attackAnimator == null)
        {
            Debug.LogWarning("ESIS D: no se encontró Animator; se conserva el jumpscare anterior.");
            return;
        }
        previousAvatar = attackAnimator.avatar;
        previousController = attackAnimator.runtimeAnimatorController;
        previousRootMotion = attackAnimator.applyRootMotion;
        previousCulling = attackAnimator.cullingMode;
        previousAnimatorEnabled = attackAnimator.enabled;
        previousAnimatorSpeed = attackAnimator.speed;
        Avatar targetAvatar = previousAvatar != null && previousAvatar.isHuman && previousAvatar.isValid
            ? previousAvatar : importedAvatar;
        if (targetAvatar == null || !targetAvatar.isHuman || !targetAvatar.isValid)
        {
            Debug.LogWarning("ESIS D: Avatar humanoide no válido; se conserva el jumpscare anterior.");
            attackAnimator = null;
            return;
        }
        Vector3 pos = enemy.position;
        Quaternion rot = enemy.rotation;
        try
        {
            attackAnimator.avatar = targetAvatar;
            attackAnimator.runtimeAnimatorController = null;
            attackAnimator.applyRootMotion = false;
            attackAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            attackAnimator.enabled = true;
            attackAnimator.speed = 1f;
            attackGraph = PlayableGraph.Create("ESIS D - Free_Scream");
            attackGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            attackPlayable = AnimationClipPlayable.Create(attackGraph, attackClip);
            attackPlayable.SetApplyFootIK(false);
            attackPlayable.SetApplyPlayableIK(false);
            attackPlayable.SetSpeed(0d);
            var output = AnimationPlayableOutput.Create(attackGraph, "Attack", attackAnimator);
            output.SetSourcePlayable(attackPlayable);
            attackStart = Mathf.Clamp(assets.clipStartSeconds, 0f, Mathf.Max(0f, attackClip.length - .01f));
            attackSpeed = Mathf.Clamp(assets.clipSpeed, .25f, 5f);
            attackGraph.Play();
            attackPlayable.SetTime(attackStart);
            attackGraph.Evaluate(0f);
            enemy.SetPositionAndRotation(pos, rot);
            if (!attackAnimator.isHuman || !attackAnimator.isInitialized)
                throw new System.InvalidOperationException("Animator no inicializado como Humanoid.");
            attackHead = attackAnimator.GetBoneTransform(HumanBodyBones.Head);
            if (attackHead == null)
                throw new System.InvalidOperationException("No se encontró el hueso Head.");
            attackHeadLocal = enemy.InverseTransformPoint(attackHead.position);
            attackReady = true;
            Debug.Log("ESIS D: Free_Scream activo para " + enemy.name);
        }
        catch (System.Exception ex)
        {
            StopAttack(true);
            enemy.SetPositionAndRotation(pos, rot);
            Debug.LogWarning("ESIS D: no se pudo iniciar Free_Scream; se conserva el jumpscare anterior. " + ex.Message);
        }
    }

    private void SampleAttack(float elapsed)
    {
        if (!attackReady || !attackGraph.IsValid()) return;
        try
        {
            attackPlayable.SetTime(Mathf.Min(attackStart + elapsed * attackSpeed, Mathf.Max(0f, attackClip.length - .001f)));
            attackGraph.Evaluate(0f);
        }
        catch (System.Exception ex)
        {
            StopAttack(true);
            Debug.LogWarning("ESIS D: se interrumpió Free_Scream; se conserva el jumpscare anterior. " + ex.Message);
        }
    }

    private void StopAttack(bool restoreController)
    {
        attackReady = false;
        if (attackGraph.IsValid()) attackGraph.Destroy();
        if (attackAnimator != null)
        {
            attackAnimator.speed = 0f;
            if (restoreController)
            {
                attackAnimator.avatar = previousAvatar;
                attackAnimator.runtimeAnimatorController = previousController;
                attackAnimator.applyRootMotion = previousRootMotion;
                attackAnimator.cullingMode = previousCulling;
                attackAnimator.enabled = previousAnimatorEnabled;
                attackAnimator.speed = previousAnimatorSpeed;
            }
        }
        attackAnimator = null;
        attackHead = null;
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
        float twist = Mathf.Sin(elapsed * 21f) * (attackReady ? (1f + 3f * impact) : (2f + 7f * impact));
        Quaternion tilt = Quaternion.AngleAxis((attackReady ? 5f : 12f) * lunge, right) * Quaternion.AngleAxis(twist, Vector3.up);
        Vector3 advance = front * (travel * lunge) + Vector3.up * (Mathf.Sin(elapsed * 12f) * .008f * modelHeight);
        enemy.SetPositionAndRotation(face + tilt * (stageEnemyPosition - face) + advance,
            tilt * stageEnemyRotation);
        Vector3 target = face + advance;
        if (attackReady && attackHead != null)
        {
            // Follow only a limited amount of the animated head to avoid camera jumps.
            Vector3 offset = attackHead.position - enemy.TransformPoint(attackHeadLocal);
            target += Vector3.ClampMagnitude(offset, modelHeight * .14f) * .7f;
        }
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
            if (stageReady && view != null)
            {
                SampleAttack(elapsed);
                PoseCamera(elapsed);
            }
            fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(attackReady ? .93f : .73f, duration, elapsed));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        StopAttack(false);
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
        StopAttack(false);
        if (stageReady && SceneManager.GetActiveScene() == stageScene) RenderSettings.fog = previousFog;
        if (active == this) active = null;
    }
}
