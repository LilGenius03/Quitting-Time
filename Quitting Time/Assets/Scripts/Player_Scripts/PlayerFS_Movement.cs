using System.Diagnostics.Contracts;
using System.Runtime.CompilerServices;
using UnityEditor.AdaptivePerformance.Editor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;


public class PlayerFS_Movement : MonoBehaviour
{
    public PlayerFPSController PlayerControls;
    public Rigidbody rb;
    public Collider playerCollider;
    private Vector3 MoveDirection = Vector3.zero;

    [Header ("Standing Settings")]
    public int moveSpeed = 3;
    public int SprintSpeed = 6;
    public float SprintTime = 1.5f;
    private bool isSprinting;
    private float sprintTimer;

    [Header("Crouch_Settings")]
    public float crouchspeed = 1.5f;
    public float pronespeed = 0.5f;
    public float crouchHoldTime = 1.0f;
    public float transitionDuration = 0.2f;

    public float standHeight = 2.0f;
    public float crouchHeight = 1.2f;
    public float proneHeight = 0.6f;
    public float standCenterY = 0f;
    public float crouchCenterY = -0.4f;   // (standHeight - crouchHeight) / 2 
    public float proneCenterY = -0.7f;    // (standHeight - proneHeight) / 2 

    public float standCameraY = 1.6f; 
    public float crouchCameraY = 1.0f;
    public float proneCameraY = 0.4f;

    public float standRadius = 0.5f;
    public float crouchRadius = 0.45f; //slightly narrower when crouched
    public float proneRadius = 0.3f;  // must satisfy: proneHeight >= 2 * proneRadius → 0.6 >= 0.6 ✓

    private enum Stance { Idle, Crouched, Prone}
    private Stance currentStance = Stance.Idle;
    private Stance targetStance = Stance.Idle;
    private float crouchHoldTimer = 0f;
    private float transitionTimer = 0f;
    private bool isTransitioning = false;
    private CapsuleCollider capsule;

    private bool isCrouched;
    private bool isProne;

    [Header("Camera Settings")]
    public Transform playerCamera;
    public float lookSensitivity = 100f;
    public float maxLookAngle = 90f;
    public float verticalRotation = 0f;

    [Header("Breathing Settings")]
    private bool isBreathing;
    public float Breathing_Time_Held;
    private float Breath_Recovery;
    private float Held_Time;

    [Header("Hiding Settings")]
    private bool isHidden;

    [Header("Inventory Settings")]
    private bool InventoryOpen;
    public int InventorySpace = 6;

    [Header("Bobbing Settings")]
    public float walkBobSpeed = 14f;
    public float walkBobAmount = 0.05f;
    public float SprintBobSpeed = 18f;
    public float SprintBobAmount = 0.1f;
    public float BobbingFadeOut = 5f;
    private float bobOffset = 0f;
    private bool isBobbing = false;
    private float baseCameraY;

    [Header("Input Actions")]
    private InputAction Move;
    private InputAction Look;
    private InputAction sprint;
    private InputAction Crouch;
    private InputAction Breath;
    private InputAction Inventory;
    private InputAction Physics_Interact;
    private InputAction Objects_Interact;


    private void Awake()
    {
        PlayerControls = new PlayerFPSController();
        capsule = GetComponent<CapsuleCollider>();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        isHidden = false;
        isSprinting = false;
        InventoryOpen = false;
        isCrouched = false;
        isProne = false;
        isBreathing = false;

        baseCameraY = standCameraY;
        playerCamera.localPosition = new Vector3(0f, baseCameraY, 0f);
        Cursor.lockState = CursorLockMode.Locked;

    }

    // Update is called once per frame
    void Update()
    {
        Vector2 moveInput = Move.ReadValue<Vector2>();
        MoveDirection = new Vector3(moveInput.x, 0, moveInput.y);

        if (MoveDirection.magnitude > 0)
        {
            isBobbing = true;
        }

        else
        {
            isBobbing = false;
        }

        if (isSprinting)
        {
            sprintTimer -= Time.deltaTime;

            if (sprintTimer <= 0)
            {
                StopSprinting();
            }
        }

        Vector2 lookInput = Look.ReadValue<Vector2>();
        RotateCamera(lookInput);

        bobOffset = Mathf.Lerp(bobOffset, (isSprinting ? SprintBobAmount : walkBobAmount) * Mathf.Sin(Time.time * (isSprinting ? SprintBobSpeed : walkBobSpeed)), Time.deltaTime);

        if (currentStance == Stance.Crouched && targetStance == Stance.Crouched)
        {
            float isHeld = Crouch.ReadValue<float>();

            if (isHeld > 0f)
            {
                crouchHoldTimer += Time.deltaTime;

                if(crouchHoldTimer >= crouchHoldTime)
                {
                    SetTargetStance(Stance.Prone);
                    crouchHoldTimer = 0f;
                }
            }

            else
            {
                crouchHoldTimer = 0f;
            }
        }

        if(isTransitioning)
        {
            transitionTimer += Time.deltaTime;
            float t = Mathf.Clamp01(transitionTimer/ transitionDuration);
            t = t * t * (3f - 2f * t);

            float fromHeight = GetHeightForStance(currentStance);
            float toHeight = GetHeightForStance(targetStance);
            float fromCenter = GetCenterYForStance(currentStance);
            float toCenter = GetCenterYForStance(targetStance);
            float fromCamY = GetCameraYForStance(currentStance);
            float toCamY = GetCameraYForStance(targetStance);

            capsule.height = Mathf.Lerp(fromHeight, toHeight, t);
            capsule.center = new Vector3(0f, Mathf.Lerp(fromCenter, toCenter, t), 0f);
            playerCamera.localPosition = new Vector3 (playerCamera.localPosition.x,
                baseCameraY = Mathf.Lerp (fromCamY, toCamY, t),
                playerCamera.localPosition.z);

            float fromRadius = GetRadiusForStance(currentStance);
            float toRadius = GetRadiusForStance(targetStance);

            capsule.radius = Mathf.Lerp(fromRadius, toRadius, t);

            if (t >= 1f)
            {
                isTransitioning = false;
                currentStance = targetStance;
                transitionTimer = 0f;
            }
        }

    }

    private void FixedUpdate()
    {
        float currentSpeed = GetSpeedForStance();

        Vector3 forwardMovement = transform.forward * MoveDirection.z;
        Vector3 rightMovement = transform.right * MoveDirection.x;

        rb.linearVelocity = (forwardMovement + rightMovement) * currentSpeed + new Vector3(0, rb.linearVelocity.y, 0);

        if (isBobbing)
        {
            bobOffset = Mathf.Lerp(bobOffset,
           (isSprinting ? SprintBobAmount : walkBobAmount) * Mathf.Sin(Time.time * (isSprinting ? SprintBobSpeed : walkBobSpeed)),
            Time.deltaTime);
        }
        else
        {
            bobOffset = Mathf.Lerp(bobOffset, 0f, Time.deltaTime * BobbingFadeOut);
        }

        if (MoveDirection.magnitude <= 0 && !isBobbing)
        {
            bobOffset = 0;
        }

        float camY = baseCameraY + bobOffset;
        playerCamera.localPosition = new Vector3(playerCamera.localPosition.x, camY, playerCamera.localPosition.z);
    }

    private void HandleMovement()
    {
        Vector2 moveInput = Move.ReadValue<Vector2>();
        Vector3 forwardMovement = transform.forward * moveInput.y;
        Vector3 rightMovement = transform.right * moveInput.x;

        rb.linearVelocity = (forwardMovement + rightMovement) * moveSpeed + new Vector3(0, rb.linearVelocity.y, 0);
    }

    void HandleLook()
    {
        Vector2 lookInput = Look.ReadValue<Vector2>();
        float mouseX = lookInput.x * lookSensitivity * Time.deltaTime;
        float mouseY = lookInput.y * lookSensitivity * Time.deltaTime;

        transform.Rotate(Vector3.up * mouseX);

        verticalRotation -= mouseY;
        verticalRotation = Mathf.Clamp(verticalRotation, -maxLookAngle, maxLookAngle);
        playerCamera.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);
    }

    private void OnEnable()
    {
        Move = PlayerControls.Player_Controls.Move;
        Move.Enable();
        
        Look = PlayerControls.Player_Controls.Look;
        Look.Enable();

        sprint = PlayerControls.Player_Controls.Sprint;
        sprint.Enable();
        sprint.performed += Sprinting;
        sprint.canceled += ctx => StopSprinting();

        Crouch = PlayerControls.Player_Controls.Crouch;
        Crouch.Enable();
        Crouch.performed += OnCrouchedPressed;
        Crouch.canceled += OnCrouchReleased;
    }

    private void OnDisable()
    {
        Move.Disable();
        Look.Disable();
        sprint.Disable();
        Crouch.Disable();
        Crouch.performed -= OnCrouchedPressed;
        Crouch.canceled -= OnCrouchReleased;

    }

    private void Sprinting(InputAction.CallbackContext context)
    {
        if(!isSprinting)
        {
            isSprinting = true;
            sprintTimer = SprintTime;
            Debug.Log("Sprinting started");
        }
    }

    private void StopSprinting()
    {
        if (isSprinting)
        {
            isSprinting = false;
            sprintTimer = SprintTime;
            Debug.Log("Sprinting stopped");
        }
    }

    private void OnCrouchedPressed(InputAction.CallbackContext ctx)
    {
      switch (currentStance)
        {
            case Stance.Idle:
                SetTargetStance(Stance.Crouched);
                break;

            case Stance.Crouched:
                          
                break;

            case Stance.Prone:
                SetTargetStance(Stance.Idle);

                break;
        }
    }

    private void OnCrouchReleased(InputAction.CallbackContext ctx) 
    {
        if (currentStance == Stance.Crouched && targetStance == Stance.Crouched)
        {
            if (crouchHoldTimer < crouchHoldTime)
            {
                SetTargetStance(Stance.Idle);
            }
            crouchHoldTimer = 0f;
        }
    }

    private void RotateCamera(Vector2 lookInput)
    {
        float mouseX = lookInput.x * lookSensitivity * Time.deltaTime;
        float mouseY = lookInput.y * lookSensitivity * Time.deltaTime;

        transform.Rotate(Vector3.up * mouseX);


        verticalRotation -= mouseY;
        verticalRotation = Mathf.Clamp(verticalRotation, -maxLookAngle, maxLookAngle);
        playerCamera.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);
    }

    private void SetTargetStance(Stance newStance)
    {
        if (isTransitioning)
        {
            return;
        }
        
        if(newStance == currentStance)
        {
            return;
        }

        targetStance = newStance;
        isTransitioning = true;
        transitionTimer = 0f;
        crouchHoldTimer = 0f;
    }

    private float GetHeightForStance(Stance s) => s switch
    {
        Stance.Idle => standHeight,
        Stance.Crouched => crouchHeight,
        Stance.Prone => proneHeight, _
     => standHeight};

    private float GetCenterYForStance(Stance s) => s switch
    {
        Stance.Idle => standCenterY,
        Stance.Crouched => crouchCenterY,
        Stance.Prone => proneCenterY,
        _ => standCenterY
    };

    private float GetCameraYForStance(Stance s) => s switch
    {
        Stance.Idle => standCameraY,
        Stance.Crouched => crouchCameraY,
        Stance.Prone => proneCameraY,
        _ => standCameraY
    };

    private float GetSpeedForStance() => currentStance switch
    {
        Stance.Idle => isSprinting ? SprintSpeed : moveSpeed,
        Stance.Crouched => crouchspeed,
        Stance.Prone => pronespeed,
        _ => moveSpeed
    };

    private float GetRadiusForStance(Stance s) => s switch
    {
        Stance.Idle => standRadius,
        Stance.Crouched => crouchRadius,
        Stance.Prone => proneRadius,
        _ => standRadius
    };
}
