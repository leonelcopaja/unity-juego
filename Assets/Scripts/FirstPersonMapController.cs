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
    [SerializeField] private float switchReach = 2.25f;
    private float switchHintUntil;
    private ESISLightSwitch lastHintSwitch;
    private bool interactHeld;
    private AudioSource personalAudio;
    private AudioSource footAudio;
    private AudioClip footWalk,footRun,flashClick;
    private Texture2D handIcon;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        personalAudio=gameObject.AddComponent<AudioSource>();personalAudio.spatialBlend=0;
        footAudio=gameObject.AddComponent<AudioSource>();footAudio.spatialBlend=0;footAudio.loop=true;footAudio.volume=.22f;
        footWalk=Resources.Load<AudioClip>("ESISAudio/steps_tile");footRun=Resources.Load<AudioClip>("ESISAudio/steps_run");flashClick=Resources.Load<AudioClip>("ESISAudio/switch_click");
        handIcon=new Texture2D(9,11,TextureFormat.RGBA32,false);handIcon.filterMode=FilterMode.Point;
        string[] pixels={"...WW....","...WW....","...WW....","...WW.W..","...WWWWW.",".WWWWWWW.","WWWWWWWW.",".WWWWWWW.","..WWWWWW.","...WWWW..","....WW..."};
        for(int y=0;y<11;y++)for(int x=0;x<9;x++)handIcon.SetPixel(x,10-y,pixels[y][x]=='W'?new Color(.86f,.86f,.82f):Color.clear);handIcon.Apply();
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
        {
            flashlight.enabled = !flashlight.enabled;
            if(flashClick!=null)personalAudio.PlayOneShot(flashClick,.35f);
        }

        if (cursorCaptured)
            Look(mouse);

        FindInteraction();
        bool pressed=keyboard.eKey.isPressed;
        if(cursorCaptured&&pressed&&!interactHeld&&focusedDoor!=null){focusedDoor.Toggle(transform.position);}
        interactHeld=pressed;
        if(cursorCaptured&&mouse.leftButton.wasPressedThisFrame)TryClickSwitch();
        if(cursorCaptured)Move(keyboard);
        UpdateFootsteps(keyboard);
    }

    private void FindInteraction()
    {
        focusedDoor=null;focusedSwitch=null;
        if(!cursorCaptured||viewCamera==null)return;
        Vector3 origin=viewCamera.transform.position, direction=viewCamera.transform.forward;
        if(Physics.Raycast(origin,direction,out var hit,3.25f,~0,QueryTriggerInteraction.Ignore))
        {focusedDoor=hit.collider.GetComponentInParent<ESISDoor>();if(hit.distance<=switchReach){var target=hit.collider.GetComponentInParent<ESISLightSwitch>();if(IsUsableSwitch(target,origin))focusedSwitch=target;}}
        if(focusedSwitch==null)
        {
            // A narrow cast tolerates slight aim drift. The direct ray still checks for walls.
            var candidates=Physics.SphereCastAll(origin,.075f,direction,switchReach,~0,QueryTriggerInteraction.Ignore);
            System.Array.Sort(candidates,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var candidate in candidates)
            {
                var target=candidate.collider.GetComponentInParent<ESISLightSwitch>();
                if(target==null)continue;
                if(!IsUsableSwitch(target,origin))continue;
                if(hit.collider!=null&&hit.distance+0.12f<candidate.distance)break;
                Vector3 toCenter=target.transform.position-origin;
                if(Physics.Raycast(origin,toCenter.normalized,out var blocker,toCenter.magnitude,~0,QueryTriggerInteraction.Ignore)&&blocker.collider.GetComponentInParent<ESISLightSwitch>()!=target)continue;
                focusedSwitch=target;break;
            }
        }
        if(focusedSwitch!=null){lastHintSwitch=focusedSwitch;switchHintUntil=Time.time+.12f;}
    }
    private static bool IsUsableSwitch(ESISLightSwitch target,Vector3 cameraPosition)
    {
        return target!=null&&Vector3.Dot(cameraPosition-target.transform.position,target.transform.forward)>.12f;
    }
    public bool TryInteract()
    {
        FindInteraction();
        if(focusedSwitch!=null){focusedSwitch.Toggle();return true;}
        if(focusedDoor!=null){focusedDoor.Toggle(transform.position);return true;}
        return false;
    }
    public bool TryClickSwitch(){FindInteraction();if(focusedSwitch==null)return false;focusedSwitch.Toggle();return true;}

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

    private void UpdateFootsteps(Keyboard keyboard)
    {
        if(footAudio==null)return;
        bool moving=characterController.isGrounded&&new Vector2(characterController.velocity.x,characterController.velocity.z).magnitude>.45f&&cursorCaptured;
        if(!moving){if(footAudio.isPlaying)footAudio.Stop();return;}
        bool running=keyboard.leftShiftKey.isPressed;
        AudioClip clip=running?footRun:footWalk;
        if(clip==null)return;
        if(footAudio.clip!=clip){footAudio.clip=clip;footAudio.Play();}
        else if(!footAudio.isPlaying)footAudio.Play();
        footAudio.pitch=running?1.15f:1f;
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
        GUI.Box(new Rect(18, 18, Mathf.Min(800,Screen.width-36), 38), "WASD MOVER · MOUSE MIRAR · SHIFT CORRER · E PUERTAS · F LINTERNA · ESC CURSOR", style);
        string hint=focusedDoor!=null?focusedDoor.Prompt:null;
        if(hint!=null){style.alignment=TextAnchor.MiddleCenter;GUI.Box(new Rect(Screen.width/2-240,Screen.height-100,480,40),hint,style);}

        if (cursorCaptured)
        {
            GUI.color = new Color(1f, 0.85f, 0.72f, 0.85f);
            if((focusedSwitch!=null||Time.time<switchHintUntil)&&lastHintSwitch!=null&&handIcon!=null)
            {GUI.DrawTexture(new Rect(Screen.width*.5f-9,Screen.height*.5f-11,18,22),handIcon);var hintStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=11};hintStyle.normal.textColor=new Color(.86f,.86f,.82f);GUI.Label(new Rect(Screen.width*.5f-90,Screen.height*.5f+16,180,19),lastHintSwitch.IsOn?"Clic para apagar":"Clic para encender",hintStyle);}
            else GUI.Label(new Rect(Screen.width * 0.5f - 6f, Screen.height * 0.5f - 10f, 12f, 20f), "+");
            GUI.color = Color.white;
        }
    }
}
