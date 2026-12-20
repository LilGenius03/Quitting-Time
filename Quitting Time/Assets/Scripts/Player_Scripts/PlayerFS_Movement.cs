using System.Diagnostics.Contracts;
using System.Runtime.CompilerServices;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.InputSystem.InputAction;


public class PlayerFS_Movement : MonoBehaviour
{
    #region Settings/Variables
    public PlayerFPSController PlayerControls;
    public Rigidbody rb;
    public Collider playerCollider;
    private Vector3 MoveDirection = Vector3.zero;
    public PickupController pickupController;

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

    private enum BreathState { Ready, Holding, Recovering}
    private BreathState breathState = BreathState.Ready;
    private BreathState previousBreathState = BreathState.Ready;


    [Header("Breathing Settings")]
    public float breathHoldTime = 20f;
    public float breathRecoveryTime = 2f;

    private float breathHoldTimer = 0f;
    private float breathRecoveryTimer = 0f;

    [Header("Hiding Settings")]
    private bool isHidden;

    [Header("Inventory Settings")]
    private bool isInventoryOpen = false;
    public GameObject Inventory_UI;
    private Vector3 inventoryCanvasStartingPosition;

    [Tooltip("Positive values make the camera look down.")]
    public float InventoryPitch = 40f;
    public float transitionSpeed = 10f;

    private float returnCameraPitch;
    private bool cameraTransitioning;

    public bool IsInventoryOpen => isInventoryOpen;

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
    private InputAction Breathing_Held;
    private InputAction Inventory;

    [Header("Breathing Post Processing Effects Settings")]
    public float maxVignetteIntensity = 0.85f;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;
    public float LowestContrastValue = -95f;
    public float LowestSaturationValue = -100f;

    [Header("Breath Particle Settings")]
    public Transform breathOrigin; 
    public float particleScale = 0.1f;
    private UnityEngine.ParticleSystem breathParticle;
    private float particleCooldown = 0.1f;
    private float cooldownTimer = 0f;

    #endregion
    #region Start/Awake
    private void Awake()
    {
      
        PlayerControls = new PlayerFPSController();
        capsule = GetComponent<CapsuleCollider>();

        
        PlayerControls.Player_Controls.Move.Enable();
        PlayerControls.Player_Controls.Look.Enable();
        PlayerControls.Player_Controls.Sprint.Enable();
        PlayerControls.Player_Controls.Crouch.Enable();
        PlayerControls.Player_Controls.Breathing_Held.Enable();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        isHidden = false;
        isSprinting = false;
        isCrouched = false;
        isProne = false;
        
        if (Inventory_UI != null)
        {
            Inventory_UI.SetActive(false);

            inventoryCanvasStartingPosition = transform.InverseTransformPoint(Inventory_UI.transform.position);
        }

        else
        {
            Debug.LogError("Inventory UI is not assigned");
        }

        returnCameraPitch = verticalRotation;

        baseCameraY = standCameraY;
        playerCamera.localPosition = new Vector3(0f, baseCameraY, 0f);
        Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Rendering.Volume[] allVolumes = FindObjectsOfType<UnityEngine.Rendering.Volume>();

        foreach (UnityEngine.Rendering.Volume vol in allVolumes)
        {
            if (vol.isGlobal && vol.profile != null)
            {
                bool found = vol.profile.TryGet<Vignette>(out vignette) && vol.profile.TryGet<ColorAdjustments>(out colorAdjustments);
                Debug.Log("Breathing effects " + found);
                break;
            }
        }

        breathState = BreathState.Ready;
        previousBreathState = breathState;

        if (breathParticle == null && breathOrigin != null)
        {
            breathParticle = breathOrigin.GetComponentInChildren<ParticleSystem>();
        }

        if (breathParticle != null)
        {
            breathParticle.Stop();
            breathParticle.Clear();

            var main = breathParticle.main;
            main.simulationSpeed = 1f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSize = particleScale;
            main.duration = 1f;

            breathParticle.Play();
            Debug.Log("Particles playing at start with Ready settings!");
        }
        else
        {
            Debug.LogError("Still can't find particle system!");
        }
    }
    #endregion
    #region Update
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

       switch (breathState)
        {
            case BreathState.Holding:

                float breathFraction = breathHoldTimer / breathHoldTime;

                //Goes from 0 to 1 as teh breath timer goes down
                float breathProgress = 1f - breathFraction;

                float Vignetteintensity = Mathf.Lerp(0f, maxVignetteIntensity, breathProgress);
                float ContrastIntensity = Mathf.Lerp(0f, LowestContrastValue, breathProgress);
                float Desaturation = Mathf.Lerp(0f, LowestSaturationValue, breathProgress);
                
                // Gradually darken the screen.
                Color ColourFilterIntensity = Color.Lerp(Color.white, Color.black, breathProgress);


                if (vignette != null && colorAdjustments != null)
                {
                    vignette.intensity.value = Vignetteintensity;
                    colorAdjustments.contrast.value = ContrastIntensity;
                    colorAdjustments.colorFilter.value = ColourFilterIntensity;
                    colorAdjustments.saturation.value = Desaturation;

                    //Debug.Log("Holding - Intensity: " + Vignetteintensity + " Timer: " + breathHoldTimer);
                    Debug.Log("Holding - contrast: " + ContrastIntensity + " Timer: " + breathHoldTimer);
                    Debug.Log("Holding - saturation value: " + Desaturation + " Timer: " + breathHoldTimer);
                }


                
                breathHoldTimer -= Time.deltaTime;
                breathHoldTimer = Mathf.Max(0f, breathHoldTimer);

                if (breathHoldTimer <= 0f)
                {
                    breathHoldTimer = 0f;
                    breathState = BreathState.Recovering;
                    breathRecoveryTimer = breathRecoveryTime;
                    Debug.Log("Out of breath! Starting recovery.");
                }
                break;

            case BreathState.Recovering:

                breathRecoveryTimer -= Time.deltaTime;
                breathRecoveryTimer = Mathf.Max(0f, breathRecoveryTimer);
                float recoveryFraction = breathRecoveryTimer / breathRecoveryTime;
                float VignetterecoveryIntensity = maxVignetteIntensity * recoveryFraction;
                float ConstrastrecoveryIntensity = LowestContrastValue * recoveryFraction;
                float SaturationrecoveryIntensity = LowestSaturationValue * recoveryFraction;
                Color ColourFilterRecovery = Color.Lerp(Color.white, Color.black, recoveryFraction);

                if (vignette != null && colorAdjustments != null)
                {
                    vignette.intensity.value = VignetterecoveryIntensity;
                    colorAdjustments.contrast.value = ConstrastrecoveryIntensity;
                    colorAdjustments.colorFilter.value = ColourFilterRecovery;
                    colorAdjustments.saturation.value = SaturationrecoveryIntensity;
                }

                if (breathRecoveryTimer <= 0f)
                {
                    breathRecoveryTimer = 0f;
                    breathState = BreathState.Ready;

                    if (vignette != null)
                    {
                        vignette.intensity.value = 0f;
                        colorAdjustments.saturation.value = 0f;
                        colorAdjustments.contrast.value = 0f;
                    }
                }
                break;

            case BreathState.Ready:
                //Reset Post Processing Values
                if (vignette != null && colorAdjustments != null)
                {
                    vignette.intensity.value = 0f;
                    colorAdjustments.contrast.value = 0f;
                    colorAdjustments.saturation.value = 0f;
                    colorAdjustments.colorFilter.value = Color.white;
                }
                    break;
        }

        

        if (cameraTransitioning)
        {
            float targetPitch = isInventoryOpen ? InventoryPitch : returnCameraPitch;
            verticalRotation = Mathf.LerpAngle(verticalRotation,targetPitch, transitionSpeed * Time.deltaTime);
            playerCamera.localRotation = Quaternion.Euler(verticalRotation, 0f,0f);

            if(Mathf.Abs(Mathf.DeltaAngle(verticalRotation, targetPitch)) < 0.1f)
            {
                verticalRotation = targetPitch;

                playerCamera.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);
                cameraTransitioning = false;
            }
        }
        else if (!isInventoryOpen) 
        {
            Vector2 lookInput = Look.ReadValue<Vector2>();
            RotateCamera(lookInput);
        }

        bobOffset = Mathf.Lerp(bobOffset, (isSprinting ? SprintBobAmount : walkBobAmount) * Mathf.Sin(Time.time * (isSprinting ? SprintBobSpeed : walkBobSpeed)), Time.deltaTime);

        if (currentStance == Stance.Crouched && targetStance == Stance.Crouched)
        {
            float isHeld = Crouch.ReadValue<float>();

            if (isHeld > 0f)
            {
                crouchHoldTimer += Time.deltaTime;

                if (crouchHoldTimer >= crouchHoldTime)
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

        if (isTransitioning)
        {
            transitionTimer += Time.deltaTime;
            float t = Mathf.Clamp01(transitionTimer / transitionDuration);
            t = t * t * (3f - 2f * t);

            float fromHeight = GetHeightForStance(currentStance);
            float toHeight = GetHeightForStance(targetStance);
            float fromCenter = GetCenterYForStance(currentStance);
            float toCenter = GetCenterYForStance(targetStance);
            float fromCamY = GetCameraYForStance(currentStance);
            float toCamY = GetCameraYForStance(targetStance);

            capsule.height = Mathf.Lerp(fromHeight, toHeight, t);
            capsule.center = new Vector3(0f, Mathf.Lerp(fromCenter, toCenter, t), 0f);
            playerCamera.localPosition = new Vector3(playerCamera.localPosition.x,baseCameraY = Mathf.Lerp(fromCamY, toCamY, t),playerCamera.localPosition.z);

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

        cooldownTimer -= Time.deltaTime;
        if (cooldownTimer <= 0f)
        {
            UpdateBreathParticles();
            cooldownTimer = particleCooldown;
        }

    }
    #endregion
    #region Physics_Update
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
    #endregion
    #region Handle_Movement/Camera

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
    #endregion
    #region Enable/Disable Inputs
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

        Breathing_Held = PlayerControls.Player_Controls.Breathing_Held;
        Breathing_Held.Enable();
        Breathing_Held.performed += OnBreathHeldPressed;
        Breathing_Held.canceled += OnBreathReleased;

        Inventory = PlayerControls.Player_Controls.Inventory;
        Inventory.Enable();
        Inventory.performed += InventoryManagement;

    }

    private void OnDisable()
    {
        Move.Disable();
        Look.Disable();
        sprint.Disable();
        Crouch.Disable();
        Crouch.performed -= OnCrouchedPressed;
        Crouch.canceled -= OnCrouchReleased;
        Breathing_Held.Disable();
        Inventory.Disable();
        Inventory.performed -= InventoryManagement;

    }
    #endregion
    #region Sprinting
    private void Sprinting(InputAction.CallbackContext context)
    {
        if (!isSprinting)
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
    #endregion
    #region Breathing_System

    private void OnBreathHeldPressed(InputAction.CallbackContext callbackContext)
    {
        Debug.Log("ON BREATH PRESSED CALLED! State: " + breathState);

        if (breathState == BreathState.Ready)
        {
            breathState = BreathState.Holding;
            breathHoldTimer = breathHoldTime;
            Debug.Log("STATE CHANGED TO HOLDING! Timer: " + breathHoldTimer);
        }

        else
        {
            Debug.LogWarning("State NOT READY - is " +  breathState);
        }
    }

    private void OnBreathReleased(InputAction.CallbackContext ctx)
    {
        if (breathState == BreathState.Holding)
        {
            float breathElapsed = breathHoldTime - breathHoldTimer;
            float minHoldTime = breathHoldTime * 0.3f; // Must hold at least 30% of breath time

            if (breathElapsed < minHoldTime)
            {
                // Released too early — penalize with shorter recovery
                breathState = BreathState.Recovering;
                breathRecoveryTimer = breathRecoveryTime * 0.5f; // Half recovery time
                Debug.Log("Released too early! Reduced recovery time.");
            }
            else
            {
                // Held long enough — start normal recovery
                breathState = BreathState.Recovering;
                breathRecoveryTimer = breathRecoveryTime;
                Debug.Log("Released after good hold. Starting recovery.");
            }
        }

    }

    private void UpdateBreathParticles()
    {
        // Find the particle system if not yet assigned
        if (breathParticle == null)
        {
            if (breathOrigin != null)
            {
                breathParticle = breathOrigin.GetComponent<ParticleSystem>();
                if (breathParticle == null)
                {
                    // Try to find it in children
                    breathParticle = breathOrigin.GetComponentInChildren<ParticleSystem>();
                }
            }

            if (breathParticle == null)
            {
                Debug.LogError("No ParticleSystem found on breathOrigin or its children!");
                return;
            }

            Debug.Log("Found ParticleSystem!");
        }

        // Only act when the state changes
        if (breathState == previousBreathState) return;
        previousBreathState = breathState;

        switch (breathState)
        {
            //Normal steady breathing
            case BreathState.Ready:
                breathParticle.Stop();
                breathParticle.Clear();

                var main = breathParticle.main;
                main.simulationSpeed = 1f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                main.startSize = particleScale;
                main.duration = 1f;
                

                breathParticle.Play();
                Debug.Log("Playing Ready particles!");
                break;

           //No breath
            case BreathState.Holding:
                breathParticle.Stop();
                breathParticle.Clear();
                Debug.Log("Stopped particles for Holding");
                break;

            //Fast, Frantic, Breathing
            case BreathState.Recovering:
                breathParticle.Stop();
                breathParticle.Clear();

                var mainRecover = breathParticle.main;
                mainRecover.simulationSpeed = 5f;
                mainRecover.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                mainRecover.startSize = particleScale * 1.5f;
                mainRecover.duration = 0.3f;
                

                breathParticle.Play();
                Debug.Log("Playing Recovering particles!");
                break;
        }
    }
    #endregion
    #region Crouch/Prone_System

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

        if (newStance == currentStance)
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
        Stance.Prone => proneHeight,
        _
     => standHeight
    };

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
    #endregion

    #region Inventory
    private void InventoryManagement (InputAction.CallbackContext callback)
    {
        // Toggle inventory state.
        bool openingInventory = !isInventoryOpen;

        // Remember the current camera angle before looking down.
        if (openingInventory)
        {
            returnCameraPitch = verticalRotation;
        }

        isInventoryOpen = openingInventory;

        // Start camera transition.
        cameraTransitioning = true;

        if (isInventoryOpen)
        {

            if (pickupController != null && pickupController.IsHoldingObject)
            {
                // Find the Inventory component on the Player.
                Inventory inventorySystem = GetComponent<Inventory>();

                // attempt to store the held object.
                if (inventorySystem != null)
                {
                    inventorySystem.TryAutoStoreHeldItem();
                }

                // Only drop the object if it wasn't successfully stored.
                // If storage succeeded, the PickupController will no longer
                // be holding an object.
                if (pickupController.IsHoldingObject)
                {
                    pickupController.DropHeldObject();
                }
            }


            // Open Inventory
            Inventory_UI.SetActive(true);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log("Inventory Open");
        }
        else
        {
            // Close any currently displayed item options.
            Inventory inventorySystem = GetComponent<Inventory>();

            if (inventorySystem != null)
            {
                inventorySystem.HideAllSlotOptions();
            }

            // Hide the inventory Canvas.
            Inventory_UI.SetActive(false);

            // Lock the cursor back to the game.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Debug.Log("Inventory Closed");
        }
    }
    #endregion
    #region LateUpdate
    private void LateUpdate()
    {
        if (Inventory_UI == null)
        {
            return;
        }
        // Start with the original Canvas position.
        Vector3 canvasPosition = inventoryCanvasStartingPosition;

        // Move the Canvas down when the player crouches or goes prone.
        float heightDifference = baseCameraY - standCameraY;

        canvasPosition.y += heightDifference;

        // Convert the position back into world space.
        Inventory_UI.transform.position = transform.TransformPoint(canvasPosition);
    }
    #endregion

}



