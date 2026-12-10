
using UnityEngine;
using UnityEngine.InputSystem;

public class PickupController : MonoBehaviour
{
    [Header("References")]
    public PlayerFS_Movement playerMovement;
    public Transform holdArea;
    public LayerMask targetLayers;

    private Camera playerCamera;
    private InputAction interactAction;

    private Rigidbody heldObjRB;

    [Header("Pickup Settings")]
    public float pickupRange = 5f;
    public float holdDistance = 2f;
    public float moveSpeed = 15f;


    private bool originalGravity;
    private float originalLinearDamping;
    private float originalAngularDamping;
    private RigidbodyConstraints originalConstraints;

    
    private Vector3 rayOrigin;
    private Vector3 rayDirection;
    private bool rayHit;

    private void Start()
    {
        if (playerMovement == null)
        {
            Debug.LogError("Player Movement is missing!");
            return;
        }

        if (holdArea == null)
        {
            Debug.LogError("Hold Area is missing!");
            return;
        }

        if (playerMovement.playerCamera != null)
        {
            playerCamera = playerMovement.playerCamera.GetComponent<Camera>();
        }

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (playerCamera == null)
        {
            Debug.LogError("No player camera found!");
            return;
        }

        interactAction = playerMovement.PlayerControls.Player_Controls.Physics_Interact;

        interactAction.performed += OnInteractPressed;
        interactAction.Enable();

        Debug.Log("Pickup Controller Ready!");
    }

    private void OnDestroy()
    {
        if (interactAction != null)
        {
            interactAction.performed -= OnInteractPressed;
        }
    }

    private void OnInteractPressed(InputAction.CallbackContext context)
    {
        if (heldObjRB == null)
        {
            TryPickup();
        }
        else
        {
            DropObject();
        }
    }

    private void TryPickup()
    {
        if (playerMovement.IsInventoryOpen)
        {
            Debug.Log("Cannot Pickup, Inventory is Open");
            return;
        }

        rayOrigin = playerCamera.transform.position;
        rayDirection = playerCamera.transform.forward;

        RaycastHit hit;


        if (Physics.Raycast(rayOrigin, rayDirection, out hit, pickupRange, targetLayers))
        {
            rayHit = true;

            Debug.Log("Ray hit: " + hit.collider.name);

           
            Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();

            if (rb != null)
            {
                PickupObject(rb);
            }
            else
            {
                Debug.Log("Object has no Rigidbody!");
            }
        }
        else
        {
            rayHit = false;
            Debug.Log("Raycast missed!");
        }

  
        Debug.DrawRay(
            rayOrigin,
            rayDirection * pickupRange,
            rayHit ? Color.green : Color.red,
            3f
        );
    }

    private void PickupObject(Rigidbody rb)
    {
        heldObjRB = rb;


        originalGravity = rb.useGravity;
        originalLinearDamping = rb.linearDamping;
        originalAngularDamping = rb.angularDamping;
        originalConstraints = rb.constraints;


        rb.useGravity = false;
        rb.linearDamping = 10f;
        rb.angularDamping = 10f;
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        Debug.Log("Picked up: " + rb.name);
    }

    private void DropObject()
    {
        if (heldObjRB == null)
            return;


        heldObjRB.useGravity = originalGravity;
        heldObjRB.linearDamping = originalLinearDamping;
        heldObjRB.angularDamping = originalAngularDamping;
        heldObjRB.constraints = originalConstraints;

        Debug.Log("Dropped: " + heldObjRB.name);

        heldObjRB = null;
    }

    public void DropHeldObject()
    {
        if(heldObjRB == null) return;

        DropObject();

        Debug.Log("Automatically drop when Inventory Open");
    }

    private void FixedUpdate()
    {
        if (heldObjRB != null)
        {
 
            Vector3 targetPosition = holdArea.position;

            Vector3 newPosition = Vector3.Lerp(
                heldObjRB.position,
                targetPosition,
                moveSpeed * Time.fixedDeltaTime
            );

            heldObjRB.MovePosition(newPosition);
        }
    }

    private void LateUpdate()
    {
        if (holdArea != null && playerCamera != null)
        {

            holdArea.position =
                playerCamera.transform.position +
                playerCamera.transform.forward * holdDistance;
        }
    }
}

