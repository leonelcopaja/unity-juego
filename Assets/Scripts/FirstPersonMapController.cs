using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonMapController : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private Light flashlight;
    [SerializeField] private float walkSpeed = 3.6f;
    [SerializeField] private float runSpeed = 5.4f;
    [SerializeField] private float mouseSensitivity = 0.075f;

    [Header("Agacharse y sigilo - V11")]
    [SerializeField, Min(.1f)] private float crouchSpeed = 1.8f;
    [SerializeField, Min(.65f)] private float crouchHeight = 1.1f;
    [SerializeField, Min(1f)] private float crouchCameraSpeed = 9f;
    [SerializeField, Min(0f)] private float crouchNoiseRadius = 1.2f;
    [SerializeField, Min(0f)] private float walkNoiseRadius = 3.5f;
    [SerializeField, Min(0f)] private float runNoiseRadius = 7f;
    [SerializeField, Min(.1f)] private float crouchNoiseStride = .55f;
    [SerializeField, Min(.1f)] private float walkNoiseStride = .75f;
    [SerializeField, Min(.1f)] private float runNoiseStride = 1f;
    private float standingHeight, standingStepOffset;
    private Vector3 standingCenter, standingCameraLocal;
    private bool crouching;
    private float noiseTravel;
    private int noiseSequence;
    private float noiseAt = -100f, noiseRadius;
    private Vector3 noisePosition;
    public bool IsCrouching => crouching;
    public Vector3 VisionTarget => characterController != null
        ? transform.TransformPoint(characterController.center + Vector3.up * .10f)
        : transform.position + Vector3.up;

    // A short-lived footfall stimulus. Each enemy tracks its own last processed sequence.
    public bool TryGetFootstepNoise(out int sequence, out Vector3 position, out float radius)
    {
        sequence = noiseSequence;
        position = noisePosition;
        radius = noiseRadius;
        return isActiveAndEnabled && Time.timeScale > 0f && !ESISGameOver.IsCaught &&
            sequence != 0 && radius > 0f && Time.time - noiseAt <= .6f;
    }

    private CharacterController characterController;
    private float verticalSpeed;
    private float pitch;
    private bool cursorCaptured = true;
    private ESISDoor focusedDoor;
    private ESISLightSwitch focusedSwitch;
    private ESISPickup focusedPickup;
    private ESISComputerMinigame focusedComputer, activeComputer;
    public bool IsUsingComputer => activeComputer != null;
    public bool IsUsingElectricalPanel => panelOpen;
    private bool cursorBeforeComputer;
    private void OpenComputer(ESISComputerMinigame computer)
    {
        if (computer == null || !computer.isActiveAndEnabled || panelOpen || pauseMenu.IsOpen || journal.IsOpen || inventory.IsOpen || ESISGameOver.IsCaught || Time.timeScale <= 0f) return;
        activeComputer = computer;
        cursorBeforeComputer = cursorCaptured;
        focusedComputer = null; focusedDoor = null; focusedSwitch = null; focusedPickup = null; focusedPanel = null;
        sprinting = false; noiseTravel = 0f; noiseAt = -100f;
        if (footAudio != null) footAudio.Stop();
        computer.Open();
        SetCursorCaptured(false);
    }
    private void CloseComputer()
    {
        activeComputer = null; focusedComputer = null;
        if (!ESISGameOver.IsCaught) SetCursorCaptured(cursorBeforeComputer);
        resumeFrame = Time.frameCount;
        interactHeld = Keyboard.current != null && Keyboard.current.eKey.isPressed;
    }
    private ESISElectricalPanel focusedPanel, openPanel;
    private bool cursorBeforePanel, panelOpen;
    private ESISInventory inventory;
    private readonly ESISNoteJournal journal = new ESISNoteJournal();
    private bool cursorBeforeJournal;
    private readonly ESISPauseMenu pauseMenu = new ESISPauseMenu();
    private int resumeFrame = -1;
    public ESISNoteJournal Journal => journal;
    [Header("Inventario")]
    [SerializeField, Min(.1f)] private float pickupReach = 2.25f;
    private bool cursorBeforeInventory;
    public ESISInventory Inventory => inventory;
    [SerializeField] private float switchReach = 2.25f;
    [SerializeField, Range(0f, 0.1f)] private float switchAimTolerance = 0.055f;
    private readonly RaycastHit[] interactionHits = new RaycastHit[32];
    private static readonly Vector2[] switchAimOffsets = {
        Vector2.right, Vector2.left, Vector2.up, Vector2.down,
        new Vector2(.7071f,.7071f), new Vector2(-.7071f,.7071f),
        new Vector2(.7071f,-.7071f), new Vector2(-.7071f,-.7071f)
    };
    private bool interactHeld;
    private AudioSource personalAudio;
    private AudioSource footAudio;
    private AudioClip footWalk,footRun,flashClick;
    private AudioClip flashlightOnClip, flashlightOffClip;

    [Header("Linterna y bateria")]
    [SerializeField, Min(1f)] private float flashlightBatterySeconds = 120f;
    [SerializeField, Min(0f)] private float flashlightIntensity = 6.5f;
    [SerializeField, Min(.1f)] private float flashlightRange = 18f;
    [SerializeField, Range(1f, 179f)] private float flashlightSpotAngle = 62f;
    [SerializeField, Range(.01f, 1f)] private float flashlightLowThreshold = .15f;
    [SerializeField, Range(0f, 1f)] private float flashlightLowIntensityFactor = .55f;
    [SerializeField] private bool extendVisibilityWithFlashlight = true;
    [SerializeField, Min(0f)] private float flashlightOnFogDensity = .20f;
    [SerializeField, Range(0f, 1f)] private float flashlightClickVolume = .38f;
    private float flashlightCharge = 1f;
    private float normalFogDensity;
    private bool flashlightFogApplied;
    public float FlashlightBattery01 => flashlightCharge;
    public bool IsFlashlightOn => flashlight != null && flashlight.enabled;

    // Future battery pickups: .25f restores 25%, 1f restores the entire battery.
    // Returns false if no charge was added. Never turns the flashlight on automatically.
    public bool RechargeFlashlight(float amount01)
    {
        if (amount01 <= 0f || flashlightCharge >= 1f) return false;
        flashlightCharge = Mathf.Clamp01(flashlightCharge + amount01);
        if (IsFlashlightOn) ApplyFlashlightPower();
        return true;
    }
    private Texture2D handIcon;

    [Header("Resistencia")]
    [SerializeField, Min(.1f)] private float sprintDuration = 8f;
    [SerializeField, Min(.1f)] private float recoveryDuration = 12f;
    [SerializeField, Min(0f)] private float recoveryDelay = 2f;
    [SerializeField, Range(.05f, 1f)] private float restartThreshold = .25f;
    [SerializeField, Range(0f, 1f)] private float breathingVolume = .15f;
    private float stamina = 1f;
    private float recoveryWait;
    private bool sprinting, exhausted;
    private AudioSource breathingAudio;
    public float Stamina01 => stamina;
    public bool IsSprinting => sprinting;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        standingHeight = characterController.height;
        standingCenter = characterController.center;
        standingStepOffset = characterController.stepOffset;
        if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
        if (viewCamera != null) standingCameraLocal = viewCamera.transform.localPosition;
        inventory = GetComponent<ESISInventory>();
        if (inventory == null) inventory = gameObject.AddComponent<ESISInventory>();
        personalAudio=gameObject.AddComponent<AudioSource>();personalAudio.spatialBlend=0;
        footAudio=gameObject.AddComponent<AudioSource>();footAudio.spatialBlend=0;footAudio.loop=true;footAudio.volume=.22f;
        footWalk=Resources.Load<AudioClip>("ESISAudio/steps_tile");footRun=Resources.Load<AudioClip>("ESISAudio/steps_run");flashClick=Resources.Load<AudioClip>("ESISAudio/switch_click");
        flashlightOnClip = Resources.Load<AudioClip>("ESISAudio/flashlight_on");
        flashlightOffClip = Resources.Load<AudioClip>("ESISAudio/flashlight_off");
        if (flashlight != null) flashlight.enabled = false;
        breathingAudio = gameObject.AddComponent<AudioSource>();
        breathingAudio.playOnAwake = false;
        breathingAudio.spatialBlend = 0f;
        breathingAudio.loop = true;
        breathingAudio.volume = 0f;
        breathingAudio.clip = Resources.Load<AudioClip>("ESISAudio/player_breath_tired");
        handIcon=new Texture2D(9,11,TextureFormat.RGBA32,false);handIcon.filterMode=FilterMode.Point;
        string[] pixels={"...WW....","...WW....","...WW....","...WW.W..","...WWWWW.",".WWWWWWW.","WWWWWWWW.",".WWWWWWW.","..WWWWWW.","...WWWW..","....WW..."};
        for(int y=0;y<11;y++)for(int x=0;x<9;x++)handIcon.SetPixel(x,10-y,pixels[y][x]=='W'?new Color(.86f,.86f,.82f):Color.clear);handIcon.Apply();
    }

    // Called once when the player is caught. Preserve the working interaction code.
    public Camera BeginCapture()
    {
        pauseMenu.Close();
        activeComputer = null; focusedComputer = null;
        CloseElectricalPanel(false);
        if (footAudio != null) footAudio.Stop();
        if (personalAudio != null) personalAudio.Stop();
        if (breathingAudio != null) breathingAudio.Stop();
        if (inventory != null) inventory.SetOpen(false);
        journal.Close();
        focusedPickup = null;
        focusedPanel = null;
        sprinting = false;
        focusedDoor = null;
        focusedSwitch = null;
        SetCursorCaptured(true);
        RestoreFlashlightFog();
        // Preserve the V4 capture fallback. ESISGameOver uses its own stage lights.
        if (flashlight != null)
        {
            flashlight.intensity = flashlightIntensity;
            flashlight.enabled = true;
        }
        enabled = false;
        return viewCamera != null ? viewCamera : GetComponentInChildren<Camera>();
    }

    private void Start()
    {
        normalFogDensity = RenderSettings.fogDensity;
        if (flashlight != null)
        {
            flashlight.range = flashlightRange;
            if (flashlight.type == LightType.Spot) flashlight.spotAngle = flashlightSpotAngle;
            SetFlashlight(false, false);
        }
        SetCursorCaptured(true);
    }

    private void RestoreFlashlightFog()
    {
        if (!flashlightFogApplied) return;
        RenderSettings.fogDensity = normalFogDensity;
        flashlightFogApplied = false;
    }

    private void SetFlashlight(bool turnOn, bool playSound)
    {
        if (flashlight == null) return;
        if (turnOn && flashlightCharge <= 0f)
        {
            if (playSound) PlayFlashlightClick(false, .45f);
            return;
        }
        flashlight.enabled = turnOn;
        if (turnOn)
        {
            ApplyFlashlightPower();
            if (extendVisibilityWithFlashlight && RenderSettings.fog &&
                (RenderSettings.fogMode == FogMode.Exponential || RenderSettings.fogMode == FogMode.ExponentialSquared))
            {
                normalFogDensity = RenderSettings.fogDensity;
                RenderSettings.fogDensity = Mathf.Min(normalFogDensity, Mathf.Max(0f, flashlightOnFogDensity));
                flashlightFogApplied = true;
            }
        }
        else RestoreFlashlightFog();
        if (playSound) PlayFlashlightClick(turnOn, 1f);
    }

    private void PlayFlashlightClick(bool turnOn, float scale)
    {
        AudioClip clip = turnOn ? flashlightOnClip : flashlightOffClip;
        if (clip == null) clip = flashClick;
        if (clip != null && personalAudio != null)
            personalAudio.PlayOneShot(clip, flashlightClickVolume * scale);
    }

    private void ApplyFlashlightPower()
    {
        if (flashlight == null) return;
        float factor = flashlightCharge < flashlightLowThreshold
            ? Mathf.Lerp(flashlightLowIntensityFactor, 1f,
                Mathf.Clamp01(flashlightCharge / Mathf.Max(.01f, flashlightLowThreshold)))
            : 1f;
        flashlight.intensity = flashlightIntensity * factor;
    }

    private void UpdateFlashlight(float dt)
    {
        if (!IsFlashlightOn) return;
        flashlightCharge = Mathf.Max(0f, flashlightCharge - dt / Mathf.Max(1f, flashlightBatterySeconds));
        if (flashlightCharge <= .000001f)
        {
            flashlightCharge = 0f;
            SetFlashlight(false, true);
        }
        else ApplyFlashlightPower();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (pauseMenu.IsOpen)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && pauseMenu.EscapeRequestsResume())
                ResumeGame();
            return;
        }
        if (resumeFrame == Time.frameCount || ESISGameOver.IsCaught || Time.timeScale <= 0f) return;
        if (activeComputer != null)
        {
            UpdateFlashlight(Time.deltaTime);
            if (!activeComputer.isActiveAndEnabled) { CloseComputer(); return; }
            if (activeComputer.Tick(Time.unscaledDeltaTime, this)) return;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { CloseComputer(); return; }
            if (keyboard != null) UpdateJournalMovement(keyboard);
            return;
        }
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !journal.IsOpen && !inventory.IsOpen && !panelOpen)
        {
            OpenPause();
            return;
        }
        UpdateFlashlight(Time.deltaTime);
        if (keyboard == null || mouse == null)
            return;

        if (panelOpen)
        {
            if (openPanel == null || !openPanel.isActiveAndEnabled || keyboard.escapeKey.wasPressedThisFrame)
                CloseElectricalPanel();
            UpdateJournalMovement(keyboard);
            return;
        }
        if (journal.IsOpen)
        {
            if (journal.Tick(Time.unscaledDeltaTime, this)) return;
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame)
                CloseJournal();
            UpdateJournalMovement(keyboard);
            return;
        }
        if (!inventory.IsOpen && keyboard.jKey.wasPressedThisFrame)
        {
            OpenJournal(null);
            UpdateJournalMovement(keyboard);
            return;
        }

        if (keyboard.tabKey.wasPressedThisFrame || (inventory.IsOpen && keyboard.escapeKey.wasPressedThisFrame))
        {
            if (inventory.IsOpen)
            {
                inventory.SetOpen(false);
                SetCursorCaptured(cursorBeforeInventory);
            }
            else
            {
                cursorBeforeInventory = cursorCaptured;
                inventory.SetOpen(true);
                SetCursorCaptured(false);
            }
            focusedDoor = null; focusedSwitch = null; focusedPickup = null; focusedPanel = null; focusedComputer = null;
            sprinting = false;
            if (footAudio != null) footAudio.Stop();
            interactHeld = keyboard.eKey.isPressed;
            return;
        }
        if (inventory.IsOpen)
        {
            noiseTravel = 0f;
            // Inventory is NOT a pause: time, enemies, flashlight and recovery continue.
            sprinting = false;
            if (characterController.isGrounded && verticalSpeed < 0f) verticalSpeed = -1.5f;
            verticalSpeed += Physics.gravity.y * Time.deltaTime;
            characterController.Move(Vector3.up * verticalSpeed * Time.deltaTime);
            UpdateStamina(Time.deltaTime);
            UpdateBreathing(Time.deltaTime);
            if (footAudio != null && footAudio.isPlaying) footAudio.Stop();
            interactHeld = keyboard.eKey.isPressed;
            if (keyboard.rKey.wasPressedThisFrame) inventory.UseBattery(this);
            return;
        }
        bool recaptureClick = !cursorCaptured && mouse.leftButton.wasPressedThisFrame;
        if (recaptureClick) SetCursorCaptured(true);
        if (cursorCaptured && keyboard.rKey.wasPressedThisFrame) inventory.UseBattery(this);

        if (keyboard.fKey.wasPressedThisFrame && flashlight != null)
            SetFlashlight(!IsFlashlightOn, true);

        if (cursorCaptured)
            Look(mouse);

        bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        if (exhausted && !shiftHeld && stamina >= restartThreshold) exhausted = false;
        sprinting = false;
        if (cursorCaptured)
        {
            UpdateCrouch(keyboard);
            Move(keyboard);
        }
        else noiseTravel = 0f;
        UpdateStamina(Time.deltaTime);
        UpdateBreathing(Time.deltaTime);
        FindInteraction();
        bool pressed=keyboard.eKey.isPressed;
        if(cursorCaptured&&pressed&&!interactHeld&&focusedDoor!=null){focusedDoor.TryToggle(transform.position, inventory);}
        interactHeld=pressed;
        // Use the same selection that drives the HUD, without casting again on click.
        if (cursorCaptured && !recaptureClick && mouse.leftButton.wasPressedThisFrame)
        {
            if (focusedPickup != null) InteractPickup(focusedPickup);
            else if (focusedComputer != null) { OpenComputer(focusedComputer); return; }
            else if (focusedPanel != null) { OpenElectricalPanel(focusedPanel); return; }
            else if (focusedSwitch != null) focusedSwitch.Toggle();
        }
        UpdateFootsteps(keyboard);
    }

    private void OpenPause()
    {
        if (ESISGameOver.IsCaught || pauseMenu.IsOpen) return;
        focusedDoor = null; focusedSwitch = null; focusedPickup = null; focusedPanel = null; focusedComputer = null;
        sprinting = false;
        if (footAudio != null) footAudio.Stop();
        noiseTravel = 0f;
        noiseAt = -100f;
        pauseMenu.Open(gameObject.scene);
        SetCursorCaptured(false);
    }

    private void ResumeGame()
    {
        pauseMenu.Close();
        SetCursorCaptured(true);
        resumeFrame = Time.frameCount;
        interactHeld = Keyboard.current != null && Keyboard.current.eKey.isPressed;
    }

    private void ChangeSceneFromPause(bool restart)
    {
        string sceneName = restart ? gameObject.scene.name : "MenuPrincipal";
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            pauseMenu.ShowError("No se encuentra la escena: " + sceneName);
            return;
        }
        pauseMenu.Close();
        resumeFrame = Time.frameCount;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(sceneName);
    }

    private void OnDisable()
    {
        CloseElectricalPanel(false);
        focusedPanel = null;
        noiseTravel = 0f;
        noiseAt = -100f;
        if (footAudio != null) footAudio.Stop();
        activeComputer = null; focusedComputer = null;
        // Never leave global time or audio paused when this player is removed.
        pauseMenu.Close();
    }

    private void OpenElectricalPanel(ESISElectricalPanel panel)
    {
        if (panel == null || !panel.isActiveAndEnabled || IsUsingComputer || Time.timeScale <= 0f || ESISGameOver.IsCaught || pauseMenu.IsOpen || journal.IsOpen || inventory.IsOpen) return;
        cursorBeforePanel = cursorCaptured;
        openPanel = panel;
        panelOpen = true;
        panel.ResetView();
        focusedDoor = null; focusedSwitch = null; focusedPickup = null; focusedPanel = null; focusedComputer = null;
        sprinting = false; noiseTravel = 0f; noiseAt = -100f;
        if (footAudio != null) footAudio.Stop();
        SetCursorCaptured(false);
    }

    private void CloseElectricalPanel(bool restoreCursor = true)
    {
        if (!panelOpen) return;
        panelOpen = false;
        openPanel = null;
        if (restoreCursor && !ESISGameOver.IsCaught) SetCursorCaptured(cursorBeforePanel);
        resumeFrame = Time.frameCount;
        interactHeld = Keyboard.current != null && Keyboard.current.eKey.isPressed;
    }

    private bool InteractPickup(ESISPickup pickup)
    {
        if (pickup == null || !pickup.Available) return false;
        if (pickup.ItemKind != ESISPickup.Kind.Note) return pickup.Collect(inventory);
        if (ESISGameOver.IsCaught || inventory.IsOpen || journal.IsOpen) return false;
        OpenJournal(pickup);
        return true;
    }

    private void OpenJournal(ESISPickup note)
    {
        cursorBeforeJournal = cursorCaptured;
        if (note == null) journal.Open();
        else journal.Read(note);
        focusedDoor = null;
        focusedSwitch = null;
        focusedPickup = null;
        focusedPanel = null;
        focusedComputer = null;
        sprinting = false;
        if (footAudio != null) footAudio.Stop();
        SetCursorCaptured(false);
    }

    private void CloseJournal()
    {
        journal.Close();
        if (!ESISGameOver.IsCaught) SetCursorCaptured(cursorBeforeJournal);
    }

    private void UpdateJournalMovement(Keyboard keyboard)
    {
        noiseTravel = 0f;
        // Like the inventory, the journal blocks movement but never pauses the world.
        sprinting = false;
        if (characterController.isGrounded && verticalSpeed < 0f) verticalSpeed = -1.5f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        characterController.Move(Vector3.up * verticalSpeed * Time.deltaTime);
        UpdateStamina(Time.deltaTime);
        UpdateBreathing(Time.deltaTime);
        if (footAudio != null && footAudio.isPlaying) footAudio.Stop();
        interactHeld = keyboard.eKey.isPressed;
    }

    // Finds the first solid surface or switch trigger on this ray.
    // Ignore the player's own colliders and unrelated triggers, but never skip walls.
    private bool TryFirstInteractionHit(Vector3 origin, Vector3 direction, float reach, out RaycastHit nearest)
    {
        nearest = default;
        int count = Physics.RaycastNonAlloc(origin, direction, interactionHits, reach, ~0, QueryTriggerInteraction.Collide);
        RaycastHit[] hits = interactionHits;
        if (count == interactionHits.Length)
        {
            hits = Physics.RaycastAll(origin, direction, reach, ~0, QueryTriggerInteraction.Collide);
            count = hits.Length;
        }
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            Collider c = hit.collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.isTrigger && c.GetComponentInParent<ESISLightSwitch>() == null && c.GetComponentInParent<ESISPickup>() == null && c.GetComponentInParent<ESISComputerMinigame>() == null && c.GetComponentInParent<ESISElectricalPanel>() == null) continue;
            if (hit.distance >= best) continue;
            best = hit.distance;
            nearest = hit;
        }
        return nearest.collider != null;
    }

    private void FindInteraction()
    {
        focusedDoor = null;
        focusedSwitch = null;
        focusedPickup = null;
        focusedComputer = null;
        focusedPanel = null;
        if (panelOpen || !cursorCaptured || viewCamera == null || (inventory != null && inventory.IsOpen) || journal.IsOpen || IsUsingComputer) return;
        Transform cameraTransform = viewCamera.transform;
        Vector3 origin = cameraTransform.position;
        Vector3 direction = cameraTransform.forward;
        float reach = Mathf.Max(0f, switchReach);

        // Keep the original door interaction and its 3.25 m range.
        if (Physics.Raycast(origin, direction, out var doorHit, 3.25f, ~0, QueryTriggerInteraction.Ignore))
            focusedDoor = doorHit.collider.GetComponentInParent<ESISDoor>();

        // Direct hit on a switch: its actual visible collider, not its root pivot or forward axis.
        float pickupDistance = Mathf.Max(0f, pickupReach);
        if (TryFirstInteractionHit(origin, direction, Mathf.Max(reach, pickupDistance, 2.25f), out var centerHit))
        {
            var item = centerHit.collider.GetComponentInParent<ESISPickup>();
            if (item != null && item.Available && centerHit.distance <= pickupDistance)
            { focusedPickup = item; focusedDoor = null; return; }
            if (centerHit.distance <= 2.25f)
            {
                var computer = centerHit.collider.GetComponentInParent<ESISComputerMinigame>();
                if (computer != null && computer.isActiveAndEnabled)
                { focusedComputer = computer; focusedDoor = null; return; }
            }
            var panel = centerHit.collider.GetComponentInParent<ESISElectricalPanel>();
            if (panel != null && panel.isActiveAndEnabled && centerHit.distance <= pickupDistance)
            { focusedPanel = panel; focusedDoor = null; return; }
            if (centerHit.distance <= reach) focusedSwitch = centerHit.collider.GetComponentInParent<ESISLightSwitch>();
            if (focusedSwitch != null) return;
        }
        // Small aim tolerance around the crosshair. Each ray independently respects occlusion.
        // Prefer the inner ring and the nearest visible switch when there is more than one.
        for (int ring = 1; switchAimTolerance > 0f && ring <= 2; ring++)
        {
            float spread = switchAimTolerance * ring * .5f;
            float nearestDistance = float.PositiveInfinity;
            foreach (Vector2 offset in switchAimOffsets)
            {
                Vector3 rayDirection = (direction + cameraTransform.right * (offset.x * spread)
                    + cameraTransform.up * (offset.y * spread)).normalized;
                if (!TryFirstInteractionHit(origin, rayDirection, reach, out var hit)) continue;
                ESISLightSwitch target = hit.collider.GetComponentInParent<ESISLightSwitch>();
                if (target == null || hit.distance >= nearestDistance) continue;
                nearestDistance = hit.distance;
                focusedSwitch = target;
            }
            if (focusedSwitch != null) return;
        }
        float bestItem = float.PositiveInfinity;
        foreach (Vector2 offset in switchAimOffsets)
        {
            Vector3 rayDirection = (direction + cameraTransform.right * (offset.x * .025f)
                + cameraTransform.up * (offset.y * .025f)).normalized;
            if (!TryFirstInteractionHit(origin, rayDirection, pickupDistance, out var hit)) continue;
            var item = hit.collider.GetComponentInParent<ESISPickup>();
            if (item == null || !item.Available || hit.distance >= bestItem) continue;
            focusedPickup = item; bestItem = hit.distance;
        }
        if (focusedPickup != null) focusedDoor = null;
    }
    public bool TryInteract()
    {
        if (pauseMenu.IsOpen || ESISGameOver.IsCaught || Time.timeScale <= 0f || panelOpen || IsUsingComputer || journal.IsOpen || inventory.IsOpen) return false;
        FindInteraction();
        if(focusedPickup!=null) return InteractPickup(focusedPickup);
        if(focusedComputer!=null) { OpenComputer(focusedComputer); return IsUsingComputer; }
        if(focusedPanel!=null){OpenElectricalPanel(focusedPanel);return true;}
        if(focusedSwitch!=null){if(!focusedSwitch.HasPower)return false;focusedSwitch.Toggle();return true;}
        if(focusedDoor!=null) return focusedDoor.TryToggle(transform.position, inventory);
        return false;
    }
    public bool TryClickSwitch(){if(pauseMenu.IsOpen || ESISGameOver.IsCaught || Time.timeScale <= 0f || panelOpen || IsUsingComputer)return false;FindInteraction();if(focusedSwitch==null || !focusedSwitch.HasPower)return false;focusedSwitch.Toggle();return true;}

    private void Look(Mouse mouse)
    {
        Vector2 delta = mouse.delta.ReadValue();
        transform.Rotate(Vector3.up, delta.x * mouseSensitivity);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -82f, 82f);
        if (viewCamera != null)
            viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void UpdateCrouch(Keyboard keyboard)
    {
        bool requested = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        float targetHeight = Mathf.Min(standingHeight,
            Mathf.Max(crouchHeight, characterController.radius * 2f + .02f));
        if (requested && !crouching)
        {
            characterController.stepOffset = Mathf.Min(standingStepOffset, targetHeight * .45f);
            // Keep the bottom of the capsule at the same height.
            characterController.height = targetHeight;
            characterController.center = standingCenter - Vector3.up * ((standingHeight - targetHeight) * .5f);
            crouching = true;
            noiseTravel = 0f;
        }
        else if (!requested && crouching && CanStand())
        {
            characterController.center = standingCenter;
            characterController.height = standingHeight;
            characterController.stepOffset = standingStepOffset;
            crouching = false;
            noiseTravel = 0f;
        }
        if (viewCamera != null)
        {
            float drop = standingHeight - characterController.height;
            Vector3 worldOffset = transform.TransformVector(Vector3.down * drop);
            Transform parent = viewCamera.transform.parent;
            Vector3 offset = parent != null ? parent.InverseTransformVector(worldOffset) : worldOffset;
            Vector3 target = standingCameraLocal + offset;
            viewCamera.transform.localPosition = Vector3.MoveTowards(viewCamera.transform.localPosition,
                target, crouchCameraSpeed * Time.deltaTime);
        }
    }

    private bool CanStand()
    {
        // Test the additional upper volume rather than the floor-touching whole capsule.
        // World dimensions also account for the scale of the player object.
        float horizontalScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        float verticalScale = Mathf.Abs(transform.lossyScale.y);
        float localRadius = characterController.radius;
        float worldRadius = Mathf.Max(.01f, (localRadius - .015f) * horizontalScale);
        Vector3 lower = transform.TransformPoint(characterController.center + Vector3.up *
            Mathf.Max(0f, characterController.height * .5f - localRadius));
        Vector3 upper = transform.TransformPoint(standingCenter + Vector3.up *
            Mathf.Max(0f, standingHeight * .5f - localRadius));
        // A small extra clearance above the head prevents standing into a low ceiling.
        upper += transform.up * (.025f * verticalScale);
        foreach (Collider obstacle in Physics.OverlapCapsule(lower, upper, worldRadius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (obstacle == null || obstacle.transform == transform || obstacle.transform.IsChildOf(transform)) continue;
            if (Physics.GetIgnoreLayerCollision(gameObject.layer, obstacle.gameObject.layer)) continue;
            if (Physics.GetIgnoreCollision(characterController, obstacle)) continue;
            return false;
        }
        return true;
    }

    private void RecordFootstepNoise(float planarDistance)
    {
        if (!characterController.isGrounded || planarDistance <= .08f * Time.deltaTime || planarDistance > 1.5f)
        {
            noiseTravel = 0f;
            return;
        }
        float stride = crouching ? crouchNoiseStride : sprinting ? runNoiseStride : walkNoiseStride;
        noiseTravel += planarDistance;
        if (noiseTravel < Mathf.Max(.1f, stride)) return;
        noiseTravel = 0f;
        noiseSequence++;
        noiseAt = Time.time;
        noisePosition = transform.position;
        noiseRadius = crouching ? crouchNoiseRadius : sprinting ? runNoiseRadius : walkNoiseRadius;
    }

    private void Move(Keyboard keyboard)
    {
        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;

        Vector3 direction = transform.right * input.x + transform.forward * input.y;
        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        bool sprintRequested = !crouching && shiftHeld && !exhausted && stamina > 0f && direction.sqrMagnitude > .01f;
        float speed = crouching ? crouchSpeed : sprintRequested ? runSpeed : walkSpeed;
        Vector3 beforeMove = transform.position;
        if (characterController.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -1.5f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;

        Vector3 velocity = direction * speed + Vector3.up * verticalSpeed;
        characterController.Move(velocity * Time.deltaTime);
        // Drain only while actually moving, not while standing or pushing into a wall.
        float planarDistance = Vector3.ProjectOnPlane(transform.position - beforeMove, Vector3.up).magnitude;
        sprinting = sprintRequested && planarDistance > .35f * Time.deltaTime;
        RecordFootstepNoise(planarDistance);
    }

    private void UpdateStamina(float dt)
    {
        if (sprinting)
        {
            stamina = Mathf.Max(0f, stamina - dt / Mathf.Max(.1f, sprintDuration));
            recoveryWait = Mathf.Max(0f, recoveryDelay);
            if (stamina <= .00001f) { stamina = 0f; exhausted = true; }
            return;
        }
        // Consume only the part of this frame after the recovery delay has expired.
        float blocked = Mathf.Min(recoveryWait, dt);
        recoveryWait -= blocked;
        stamina = Mathf.Min(1f, stamina + (dt - blocked) / Mathf.Max(.1f, recoveryDuration));
    }

    private void UpdateBreathing(float dt)
    {
        if (breathingAudio == null || breathingAudio.clip == null) return;
        float target = stamina < .30f ? breathingVolume * Mathf.InverseLerp(.30f, 0f, stamina) : 0f;
        if (target > .001f && !breathingAudio.isPlaying) breathingAudio.Play();
        breathingAudio.volume = Mathf.MoveTowards(breathingAudio.volume, target, dt * .35f);
        if (target <= .001f && breathingAudio.volume <= .001f && breathingAudio.isPlaying) breathingAudio.Stop();
    }

    private void DrawFlashlightBattery()
    {
        if (flashlight == null) return;
        float scale = Mathf.Clamp(Screen.height / 768f, .85f, 1.5f);
        float w = 50f * scale, h = 20f * scale;
        float x = Screen.width - 24f - w - 5f * scale;
        float y = Screen.height - 47f * scale;
        Color original = GUI.color;
        Color chargeColor = flashlightCharge <= 0f ? new Color(.75f,.26f,.24f,.95f)
            : flashlightCharge <= flashlightLowThreshold ? new Color(.88f,.63f,.32f,.95f)
            : new Color(.86f,.86f,.81f,.92f);
        GUI.color = new Color(.035f,.035f,.035f,.75f);
        GUI.DrawTexture(new Rect(x-5f*scale,y-5f*scale,w+15f*scale,h+28f*scale),Texture2D.whiteTexture);
        GUI.color = chargeColor;
        float border = 1.4f * scale;
        GUI.DrawTexture(new Rect(x,y,w,border),Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x,y+h-border,w,border),Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x,y,border,h),Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x+w-border,y,border,h),Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x+w+1f*scale,y+h*.30f,4f*scale,h*.40f),Texture2D.whiteTexture);
        float pad = 3f*scale, gap = 2f*scale;
        float cellWidth = (w-2f*pad-3f*gap)/4f;
        int cells = Mathf.CeilToInt(flashlightCharge*4f);
        for(int i=0;i<4;i++)
        {
            GUI.color = i<cells ? chargeColor : new Color(.23f,.23f,.23f,.8f);
            GUI.DrawTexture(new Rect(x+pad+i*(cellWidth+gap),y+pad,cellWidth,h-2f*pad),Texture2D.whiteTexture);
        }
        GUI.color = original;
        var label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(11f*scale), alignment = TextAnchor.MiddleRight };
        label.normal.textColor = chargeColor;
        string state = flashlightCharge <= 0f ? "SIN PILAS" : Mathf.CeilToInt(flashlightCharge*100f)+"%";
        GUI.Label(new Rect(x-45f*scale,y+h, w+50f*scale,19f*scale), state, label);
    }

    private void DrawStamina()
    {
        if (stamina >= .9999f && !exhausted) return;
        float width = Mathf.Clamp(Screen.width * .16f, 100f, 230f);
        const float height = 6f;
        float x = 24f, y = Screen.height - 36f;
        Color original = GUI.color;
        GUI.color = new Color(.08f, .08f, .08f, .78f);
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = stamina < .25f ? new Color(.75f, .32f, .30f, .92f) : new Color(.85f, .85f, .80f, .88f);
        GUI.DrawTexture(new Rect(x, y, width * stamina, height), Texture2D.whiteTexture);
        GUI.color = original;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
        label.normal.textColor = new Color(.84f, .84f, .80f, .9f);
        string status = exhausted ? (stamina >= restartThreshold ? "SUELTA SHIFT" : "AGOTADO") : "RESISTENCIA";
        GUI.Label(new Rect(x, y - 21f, width + 20f, 20f), status, label);
    }

    private void UpdateFootsteps(Keyboard keyboard)
    {
        if(footAudio==null)return;
        bool moving=characterController.isGrounded&&new Vector2(characterController.velocity.x,characterController.velocity.z).magnitude>.45f&&cursorCaptured;
        if(!moving){if(footAudio.isPlaying)footAudio.Stop();return;}
        bool running=sprinting;
        AudioClip clip=running?footRun:footWalk;
        if(clip==null)return;
        if(footAudio.clip!=clip){footAudio.clip=clip;footAudio.Play();}
        else if(!footAudio.isPlaying)footAudio.Play();
        footAudio.pitch = crouching ? .82f : running ? 1.15f : 1f;
        footAudio.volume = crouching ? .075f : .22f;
    }

    private void SetCursorCaptured(bool captured)
    {
        cursorCaptured = captured;
        Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !captured;
    }

    private void OnGUI()
    {
        if (pauseMenu.IsOpen)
        {
            var action = pauseMenu.Draw();
            if (action == ESISPauseMenu.Action.Resume) ResumeGame();
            else if (action == ESISPauseMenu.Action.Restart) ChangeSceneFromPause(true);
            else if (action == ESISPauseMenu.Action.MainMenu) ChangeSceneFromPause(false);
            return;
        }
        if (activeComputer != null)
        {
            if (activeComputer.Draw()) CloseComputer();
            return;
        }
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            padding = new RectOffset(12, 12, 8, 8),
            normal = { textColor = new Color(0.95f, 0.91f, 0.84f) }
        };

        style.fontSize=Mathf.Clamp(Mathf.RoundToInt(Screen.width/85f),11,16);
        DrawStamina();
        DrawFlashlightBattery();
        GUI.Box(new Rect(18, 18, Mathf.Min(1200,Screen.width-36), 38), "WASD MOVER · SHIFT CORRER · CTRL AGACHARSE · E PUERTAS · CLIC LUCES/OBJETOS · F LINTERNA · TAB INVENTARIO · R RECARGAR · J DIARIO · ESC PAUSA", style);
        if (panelOpen)
        {
            if (openPanel == null || openPanel.Draw(inventory)) CloseElectricalPanel();
            return;
        }
        if (journal.IsOpen)
        {
            if (journal.Draw()) CloseJournal();
            return;
        }
        if (inventory != null && inventory.IsOpen)
        {
            inventory.Draw(this);
            inventory.DrawNotice();
            return;
        }
        if (inventory != null) inventory.DrawNotice();
        string hint=focusedDoor!=null?focusedDoor.GetPrompt(inventory):null;
        if(hint!=null){style.alignment=TextAnchor.MiddleCenter;GUI.Box(new Rect(Screen.width/2-240,Screen.height-100,480,40),hint,style);}

        if (cursorCaptured)
        {
            GUI.color = new Color(1f, 0.85f, 0.72f, 0.85f);
            if (focusedPickup != null && handIcon != null)
            {
                GUI.DrawTexture(new Rect(Screen.width*.5f-9,Screen.height*.5f-11,18,22),handIcon);
                var pickupStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
                pickupStyle.normal.textColor = new Color(.90f,.88f,.82f);
                GUI.Label(new Rect(Screen.width*.5f-150,Screen.height*.5f+16,300,22),(focusedPickup.ItemKind == ESISPickup.Kind.Note ? "Clic para leer: " : "Clic para recoger: ") + focusedPickup.DisplayName,pickupStyle);
            }
            else if(focusedComputer!=null&&handIcon!=null)
            {
                GUI.DrawTexture(new Rect(Screen.width*.5f-9,Screen.height*.5f-11,18,22),handIcon);
                var pcStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=12};
                pcStyle.normal.textColor=new Color(.90f,.88f,.82f);
                GUI.Label(new Rect(Screen.width*.5f-200,Screen.height*.5f+16,400,22),(focusedComputer.HasPower ? "Clic para usar: " : "Sin electricidad: ")+focusedComputer.DisplayName,pcStyle);
            }
            else if (focusedPanel != null && handIcon != null)
            {
                GUI.DrawTexture(new Rect(Screen.width*.5f-9,Screen.height*.5f-11,18,22),handIcon);
                var panelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
                panelStyle.normal.textColor = new Color(.90f,.88f,.82f);
                GUI.Label(new Rect(Screen.width*.5f-180,Screen.height*.5f+16,360,22),"Clic para revisar: " + focusedPanel.PanelName,panelStyle);
            }
            else if(focusedSwitch!=null&&handIcon!=null)
            {GUI.DrawTexture(new Rect(Screen.width*.5f-9,Screen.height*.5f-11,18,22),handIcon);var hintStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=11};hintStyle.normal.textColor=new Color(.86f,.86f,.82f);GUI.Label(new Rect(Screen.width*.5f-90,Screen.height*.5f+16,180,19),!focusedSwitch.HasPower?"Sin electricidad":focusedSwitch.IsOn?"Clic para apagar":"Clic para encender",hintStyle);}
            else GUI.Label(new Rect(Screen.width * 0.5f - 6f, Screen.height * 0.5f - 10f, 12f, 20f), "+");
            GUI.color = Color.white;
        }
    }
}
