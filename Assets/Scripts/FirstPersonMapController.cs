using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonMapController : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private Light flashlight;
    [SerializeField] private float walkSpeed = 3.6f;
    [SerializeField] private float runSpeed = 5.4f;
    [SerializeField] private float mouseSensitivity = 0.075f;

    private CharacterController characterController;
    private float verticalSpeed;
    private float pitch;
    private bool cursorCaptured = true;
    private ESISDoor focusedDoor;
    private ESISLightSwitch focusedSwitch;
    private bool interactHeld;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    private void Start()
    {
        SetCursorCaptured(true);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || mouse == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
            SetCursorCaptured(!cursorCaptured);

        if (!cursorCaptured && mouse.leftButton.wasPressedThisFrame)
            SetCursorCaptured(true);

        if (keyboard.fKey.wasPressedThisFrame && flashlight != null)
            flashlight.enabled = !flashlight.enabled;

        if (cursorCaptured)
            Look(mouse);

        FindInteraction();
        bool pressed=keyboard.eKey.isPressed;
        if(cursorCaptured&&pressed&&!interactHeld)TryInteract();
        interactHeld=pressed;
        if(cursorCaptured)Move(keyboard);
    }

    private void FindInteraction()
    {
        focusedDoor=null;focusedSwitch=null;
        if(!cursorCaptured||viewCamera==null)return;
        if(Physics.Raycast(viewCamera.transform.position,viewCamera.transform.forward,out var hit,3.25f,~0,QueryTriggerInteraction.Ignore))
        {focusedDoor=hit.collider.GetComponentInParent<ESISDoor>();focusedSwitch=hit.collider.GetComponentInParent<ESISLightSwitch>();}
    }
    public bool TryInteract()
    {
        FindInteraction();
        if(focusedSwitch!=null){focusedSwitch.Toggle();return true;}
        if(focusedDoor!=null){focusedDoor.Toggle(transform.position);return true;}
        return false;
    }

    private void Look(Mouse mouse)
    {
        Vector2 delta = mouse.delta.ReadValue();
        transform.Rotate(Vector3.up, delta.x * mouseSensitivity);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -82f, 82f);
        if (viewCamera != null)
            viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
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

        float speed = keyboard.leftShiftKey.isPressed ? runSpeed : walkSpeed;
        if (characterController.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -1.5f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;

        Vector3 velocity = direction * speed + Vector3.up * verticalSpeed;
        characterController.Move(velocity * Time.deltaTime);
    }

    private void SetCursorCaptured(bool captured)
    {
        cursorCaptured = captured;
        Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !captured;
    }

    private void OnGUI()
    {
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            padding = new RectOffset(12, 12, 8, 8),
            normal = { textColor = new Color(0.95f, 0.91f, 0.84f) }
        };

        style.fontSize=Mathf.Clamp(Mathf.RoundToInt(Screen.width/85f),11,16);
        GUI.Box(new Rect(18, 18, Mathf.Min(800,Screen.width-36), 38), "WASD MOVER · MOUSE MIRAR · SHIFT CORRER · E INTERACTUAR · F LINTERNA · ESC CURSOR", style);
        string hint=focusedSwitch!=null?focusedSwitch.Prompt:focusedDoor!=null?focusedDoor.Prompt:null;
        if(hint!=null){style.alignment=TextAnchor.MiddleCenter;GUI.Box(new Rect(Screen.width/2-240,Screen.height-100,480,40),hint,style);}

        if (cursorCaptured)
        {
            GUI.color = new Color(1f, 0.85f, 0.72f, 0.85f);
            GUI.Label(new Rect(Screen.width * 0.5f - 6f, Screen.height * 0.5f - 10f, 12f, 20f), "+");
            GUI.color = Color.white;
        }
    }
}
