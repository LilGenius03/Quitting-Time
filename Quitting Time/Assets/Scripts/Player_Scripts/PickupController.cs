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
    private Inventory inventory;

    [Header("Pickup Settings")]
    public float pickupRange = 5f;
    public float holdDistance = 2f;
    public float moveSpeed = 15f;
    public float SphereCastRadius = 0.25f; //Grab radius
    public GameObject PickupOptionsUI;


    //Reticle for visuals
    [Header("Reticle Settings")]
    public GameObject Default_Reticle;
    public GameObject Hovering_Reticle;
    public GameObject Holding_Reticle;

    [Header("Hover Shader Settings")]
    public bool enableHoverHightLight = true;
    
    [SerializeField] private string highlightFloatProperty = "_Highlight_Thickness"; //Reference name of the float property (this can be changed to a different shader)
    [SerializeField] private float highlightOnValue = 4f;
    [SerializeField] private float highlightOffValue = 0f;

    private GameObject currentHighlightedObject; //Object currently highlighted.

    //Used to change shader values without creating material copies
    private MaterialPropertyBlock highlightBlock;
    private int highlightPropertyID;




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

    private void Awake()
    {
        highlightBlock = new MaterialPropertyBlock();
        
        //Convert the shader property name into an ID.
        highlightPropertyID = Shader.PropertyToID(highlightFloatProperty);
    }

    private void Start()
    {
        inventory = GetComponent<Inventory>();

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


        if (Physics.SphereCast(rayOrigin,SphereCastRadius, rayDirection, out hit, pickupRange, targetLayers))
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
        //Remove the hover highlight when an object is picked up.
        UpdateHoverHighlight(null);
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

    //Finds the actual object the player is looking at.
    //Returns true if an interactable object is found.
    private bool TryGetLookedAtObject(out GameObject targetObject)
    {
        targetObject = null;
        
        if (playerCamera == null)
        {
            return false;
        }

        Vector3 origin = playerCamera.transform.position;
        Vector3 direction = playerCamera.transform.forward;

        RaycastHit hit;

        // Check for physically pickable objects.
        if (Physics.SphereCast(origin,SphereCastRadius,direction,out hit,pickupRange,targetLayers))
        {
            Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();

            if (rb != null)
            {
                targetObject = rb.gameObject;
                return true;
            }
        }

        // Check for objects that can be collected directly into the inventory.
        if (inventory != null)
        {
            if (Physics.SphereCast(origin,inventory.SphereCastRadius,direction,out hit,inventory.addItemRange,inventory.collectibleLayers,QueryTriggerInteraction.Ignore))
            {
                WorldItem worldItem = hit.collider.GetComponentInParent<WorldItem>();

                if (worldItem != null && worldItem.Data != null)
                {
                    Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();
                    //Use the Rigidbody object if one exists
                    //Otherwise, use the WorldItem object itself

                    targetObject = rb != null ? rb.gameObject : worldItem.gameObject;
                    return true;
                }
            }
        }
        return false;
    }

    //Controls which reticle is currently visible.
    private void UpdateReticle()
    {
        //Hide all when inventroy is open
        if (playerMovement != null && playerMovement.IsInventoryOpen)
        {
            UpdateHoverHighlight(null);
            SetReticle(false, false, false);
            return;
        }

        // Don't highlight anything while holding an object.
        if (heldObjRB != null)
        {
            UpdateHoverHighlight(null);
            SetReticle(false, false, true);
            return;
        }

        //Check whether the player is hovering over an item
        bool isHovering = TryGetLookedAtObject(out GameObject targetObject);

        //Update the shader separately from the reticle
        UpdateHoverHighlight(isHovering ? targetObject : null);

        //Update the reticles
        SetReticle(!isHovering, isHovering, false);
    }

    //Activates the requested reticle and disbales the other two.
    private void SetReticle(bool showDefault, bool showHover, bool showHolding)
    {
        if(Default_Reticle != null)
        {
            Default_Reticle.SetActive(showDefault);
        }

        if (Hovering_Reticle != null)
        {
            Hovering_Reticle.SetActive(showHover);        
        }

        if(PickupOptionsUI != null)
        {
            PickupOptionsUI.SetActive(showHover);
        }

        if(Holding_Reticle != null)
        {
            Holding_Reticle.SetActive(showHolding);
        }
    }

    private void SetObjectHighlight(GameObject targetObject, float value)
    {
        if(targetObject == null)
        {
            return;
        }

        //Find Renderers on the object and all its children
        Renderer[] objectRenderers = targetObject.GetComponentsInChildren<Renderer>(true);

        foreach(Renderer objectRenderer in objectRenderers)
        {
            if(objectRenderer == null)
            {
                continue;
            }

            //Check each material without creating material instances.
            Material[] materials = objectRenderer.sharedMaterials;

            for(int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                if(material == null || !material.HasProperty(highlightPropertyID))
                {
                    continue;
                }

                //Preserve any other property-block values already assigned
                objectRenderer.GetPropertyBlock(highlightBlock, i);

                //Change the shader's float property
                highlightBlock.SetFloat(highlightPropertyID, value);

                //Apply the updated values to this material slot.
                objectRenderer.SetPropertyBlock(highlightBlock, i);
            }
        }
    }

    //Keep track of the currently highlighted object.
    private void UpdateHoverHighlight(GameObject newTarget)
    {
        //Disable hightlighting globally if the player option is switched off
        if(!enableHoverHightLight)
        {
            newTarget = null;
        }

        //Nothing has changed, so don't repeatedly update the shader.
        if(currentHighlightedObject == newTarget)
        {
            return; 
        }

        // Turn off the previous object's highlight.
        SetObjectHighlight(currentHighlightedObject, highlightOffValue);

        // Remember the new object.
        currentHighlightedObject = newTarget;

        // Turn on the new object's highlight.
        SetObjectHighlight(currentHighlightedObject, highlightOnValue);
    }

    private void FixedUpdate()
    {
        if (heldObjRB != null)
        {
            Vector3 targetPosition = holdArea.position;
            Vector3 newPosition = Vector3.Lerp(heldObjRB.position,targetPosition,moveSpeed * Time.fixedDeltaTime);
            heldObjRB.MovePosition(newPosition);
        }
    }

    private void LateUpdate()
    {
        if (holdArea != null && playerCamera != null)
        {

            holdArea.position = playerCamera.transform.position + playerCamera.transform.forward * holdDistance;
        }

       UpdateReticle();
    }
}

