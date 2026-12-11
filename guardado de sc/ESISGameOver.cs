using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Scene-local capture sequence. Created automatically by PatrullaNavMesh.
public sealed class ESISGameOver : MonoBehaviour
{
    private static ESISGameOver active;
    public static bool IsCaught => active != null;
    private Camera view;
    private Transform enemy;
    private Vector3 face;
    private bool showGameOver, loading;
    private float fade;
    private AudioSource music, voice;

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
        foreach (var ai in FindObjectsByType<PatrullaNavMesh>(FindObjectsSortMode.None))
            ai.FreezeForCapture();
        foreach (var ambience in FindObjectsByType<ESISGameAtmosphere>(FindObjectsSortMode.None))
        {
            ambience.enabled = false;
            foreach (var source in ambience.GetComponents<AudioSource>()) source.Stop();
        }
        // Face the player; NavMesh agent no longer drives rotation.
        Vector3 toward = player.transform.position - enemy.position;
        toward.y = 0f;
        if (toward.sqrMagnitude > 0.001f) enemy.rotation = Quaternion.LookRotation(toward);
        face = FacePoint(enemy);
        music = MakeAudio(0.65f);
        voice = MakeAudio(0.80f);
        StartCoroutine(Sequence());
    }

    private static Vector3 FacePoint(Transform root)
    {
        bool found = false;
        Bounds bounds = default;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !(renderer is SkinnedMeshRenderer || renderer is MeshRenderer)) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found || bounds.size.y < 0.2f) return root.position + Vector3.up * 1.55f;
        return new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.79f, bounds.center.z);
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
        var sting = Resources.Load<AudioClip>("ESISAudio/jumpscare_music");
        var scream = Resources.Load<AudioClip>("ESISAudio/jumpscare_scream");
        if (scream == null) scream = Resources.Load<AudioClip>("ESISAudio/enemy_scream");
        if (sting != null) music.PlayOneShot(sting);
        if (scream != null) voice.PlayOneShot(scream);

        Quaternion initial = view != null ? view.transform.rotation : Quaternion.identity;
        float initialFov = view != null ? view.fieldOfView : 76f;
        const float duration = 1.45f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (view != null)
            {
                Vector3 direction = face - view.transform.position;
                if (direction.sqrMagnitude > 0.001f)
                {
                    Quaternion target = Quaternion.LookRotation(direction);
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.18f));
                    float shake = Mathf.Clamp01(1f - elapsed / 0.7f) * 2.4f * t;
                    view.transform.rotation = Quaternion.Slerp(initial, target, t) * Quaternion.Euler(
                        Mathf.Sin(elapsed * 53f) * shake, Mathf.Sin(elapsed * 41f) * shake, 0f);
                    if (!view.orthographic) view.fieldOfView = Mathf.Lerp(initialFov, 55f, t);
                }
            }
            fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, duration, elapsed));
            yield return null;
        }
        fade = 1f;
        showGameOver = true;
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
        if (active == this) active = null;
    }
}
