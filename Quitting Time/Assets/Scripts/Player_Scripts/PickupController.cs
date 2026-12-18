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
    public bool IsHoldingObject => heldObjRB != null; //True is the player is currently holding something.
    public Transform HoldArea => holdArea; //Gives the inventory access to the physical hold positions.

    // Stores the Breakable_Objects component on the held item.
    private Breakable_Objects heldBreakable;

    // Remembers whether the breaking script was originally enabled.
    private bool heldBreakableWasEnabled;

    public WorldItem HeldWorldItem
    {
        get
        {
            if (heldObjRB == null)
            { return null; }

            return heldObjRB.GetComponent<WorldItem>();
        }
    }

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
        // Prevent any left click physics interaction while inventory is open.
        if (playerMovement != null && playerMovement.IsInventoryOpen)
        {
            Debug.Log("Physics interaction disabled while inventory is open.");
            return;
        }

        //Player isn't holding anything, try to pick something up
        if (heldObjRB == null)
        {
            TryPickup();
        }
       //Otherwise, drop the currently held object.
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

  
        Debug.DrawRay(rayOrigin, rayDirection * pickupRange, rayHit ? Color.green : Color.red,3f);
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

        // Find the breakable script on this object or its children.
         heldBreakable = rb.GetComponent<Breakable_Objects>();

         if (heldBreakable == null)
         {
            heldBreakable = rb.GetComponentInParent<Breakable_Objects>();
         }

         if (heldBreakable == null)
         {
           heldBreakable = rb.GetComponentInChildren<Breakable_Objects>();
         }

         // Temporarily disable breaking while the object is held.
         if (heldBreakable != null)
         {
            heldBreakableWasEnabled = heldBreakable.enabled;

            heldBreakable.enabled = false;

            Debug.Log("Breakable functionality disabled while holding item.");
         }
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
        DropObject();

        Debug.Log("Automatically drop when Inventory Open");
    }

    public bool TryHoldObject(GameObject objectToHold)
    {
        // Don't equip another object if already holding one.
        if (heldObjRB !=  null || objectToHold == null)
        {
            return false;
        }
        
        // Get the Rigidbody from the spawned object.
        Rigidbody rb = objectToHold.GetComponent<Rigidbody>();

        if (rb == null)
        {
            Debug.LogError("Equipped object has no Rigidbody!");
            return false;
        }

        // Reuse your existing pickup functionality.
        PickupObject(rb);

        return true;

    }

    public void DestroyHeldObjectForInventory()
    {
        if(heldObjRB == null)
        {
            return;
        }

        //Get the physical object currently being held.
        GameObject objectToDestroy = heldObjRB.gameObject;

        //clear the reference before destroying the object.
        heldObjRB = null;

        //Destroy the physcial version because it is now stored.
        Destroy(objectToDestroy);

        Debug.Log("Held object successfully stored!");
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

