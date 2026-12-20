using JetBrains.Annotations;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
public struct InventorySlot
{
    public ItemData item;// Which item is stored in this slot.
    public int count;//how many of that item are stored here
    [TextArea(3, 10)]
    public string Description; //optional description to use later.
}

public class Inventory : MonoBehaviour
{
    [Header ("Inventory slots")]
    public InventorySlot[] itemSlots = new InventorySlot[5];   //Five physical Inventory slots. This can be changed.

    public InventorySlotUI[] slotUIs = new InventorySlotUI[5]; //The UI component belonging to each inventory slot.

    [Header("Player References")]
    public PlayerFS_Movement playerMovement;
    public PickupController pickupController;
    public Camera playerCamera;

    [Header("World Item Collection")]
    public float addItemRange = 5f;     //Maximum distance at which Q can collect an item.

    public LayerMask collectibleLayers = ~0;    //Layers that the inventory raycast is allowed to hit.
    public float SphereCastRadius = 0.1f;

    private InputAction addToInventoryAction;  //Input actions from generated Input Action class
    private InputAction useItemAction;

    private int openOptionsSlot = -1;    //Tracks which inventory slot currently has its options open

    [Header("Inventory Quality of life")]
    public bool autoStoreHeldItemWhenInventoryOpen = true;

    private void Awake()
    {
        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerFS_Movement>();
        }

        if(pickupController == null)
        {
            pickupController = GetComponent<PickupController>();
        }

        
        //Get Camera from movement script
        if(playerCamera == null && playerMovement != null)
        {
            if(playerMovement.playerCamera != null)
            {
                playerCamera = playerMovement.playerCamera.GetComponent<Camera>();
            }
        }

        if(playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        // Make sure all inventory slots have an instance.
        if (itemSlots == null || itemSlots.Length == 0)
        {
            itemSlots = new InventorySlot[3];
        }
    }

    private void Start()
    {
        //Connect each UI button to its corresponding inventory slot.
        for(int i = 0; i < slotUIs.Length; i++)
        {
            if (slotUIs[i] != null)
            {
                slotUIs[i].Initialise(this, i);
            }
        }

        // Connect the Q and E input actions.
        SetupInputActions();

        // Display the initial empty inventory.
        RefreshUI();
    }

    private void SetupInputActions()
    {
        if(playerMovement == null || playerMovement.PlayerControls == null)
        {
            Debug.LogError("Inventory cannot find player controls!");
            return;
        }

        // Get the actions from your existing Player Input Actions asset.
        var actions = playerMovement.PlayerControls.Player_Controls;

        addToInventoryAction = actions.Add_To_Inventory;
        useItemAction = actions.Use_Item;

        addToInventoryAction.performed += OnAddToInventory;
        useItemAction.performed += OnUseItem;

        addToInventoryAction.Enable();
        useItemAction.Enable();

        Debug.Log("Inventory input actions connected!");
    }

    private void OnDestroy()
    {
        // Disconnect the input events when this component is destroyed.
        if (addToInventoryAction != null)
        {
            addToInventoryAction.performed -= OnAddToInventory;
            addToInventoryAction.Disable();
        }

        if (useItemAction != null)
        {
            useItemAction.performed -= OnUseItem;
            useItemAction.Disable();
        }

        //Adding Items
    }


    public bool AddItem(ItemData item)
    {
        // Reject invalid items.
        if (item == null)
        {
            Debug.LogWarning("Cannot add an item without ItemData!");
            return false;
        }

        // Get the maximum number allowed in one slot.
        int maximumStack = Mathf.Max(1, item.maxAmount);


        // FIRST: Look for an existing stack with available space.
        for (int i = 0; i < itemSlots.Length; i++)
        {
            if (itemSlots[i].item == item && itemSlots[i].count < maximumStack)
            {
                // Get the slot from the array.
                InventorySlot slot = itemSlots[i];

                // Increase its item count.
                slot.count++;

                // IMPORTANT: Write the modified slot BACK into the array.
                itemSlots[i] = slot;

                Debug.Log(
                    "Added " + item.itemName +
                    " to existing stack. Amount: " + slot.count
                );

                RefreshUI();

                return true;
            }
        }


        // SECOND: Find an empty slot.
        for (int i = 0; i < itemSlots.Length; i++)
        {
            if (itemSlots[i].item == null || itemSlots[i].count <= 0)
            {
                // Get the empty slot.
                InventorySlot slot = itemSlots[i];

                // Assign the new item.
                slot.item = item;

                // Start the stack at one.
                slot.count = 1;

                // Store its description.
                slot.Description = item.itemName;

                // IMPORTANT: Save the modified slot back into the array.
                itemSlots[i] = slot;

                Debug.Log(
                    "Successfully added " + item.itemName +
                    " to slot " + (i + 1)
                );

                RefreshUI();

                return true;
            }
        }


        // THIRD: No available slots.
        Debug.LogWarning(
            "INVENTORY FULL! Cannot add " + item.itemName
        );

        return false;
    }


    // Collecting Items with Q

    private void OnAddToInventory(InputAction.CallbackContext context)
    {
        //Do not collect world objects while using the inventory UI
        if(playerMovement != null && playerMovement.IsInventoryOpen)
        {
            return;
        }

        //Case 1: The player is already holding a physical object.
        if(pickupController != null && pickupController.IsHoldingObject)
        {
            WorldItem heldItem = pickupController.HeldWorldItem;

            //Check that the held object is a valid inventory item.
            if(heldItem == null || heldItem.Data == null)
            {
                Debug.Log("Held Object cannot be added to inventory");
                return;
            }

            // Only destroy the physical object if adding it succeeded.
            if (AddItem(heldItem.Data))
            {
                pickupController.DestroyHeldObjectForInventory();
            }

            return;
        }

        // CASE 2: The player is not holding anything.
        // Cast a ray from the centre of the player's camera.
        if (playerCamera == null)
            return;

        Ray ray = new Ray(playerCamera.transform.position,playerCamera.transform.forward);

        RaycastHit hit;

        if (Physics.SphereCast(ray, SphereCastRadius, out hit, addItemRange,collectibleLayers,QueryTriggerInteraction.Ignore))
        {
            // Search the hit object and its parents for WorldItem.
            WorldItem worldItem = hit.collider.GetComponentInParent<WorldItem>();

            // Only objects with WorldItem and valid ItemData are accepted.
            if (worldItem == null || worldItem.Data == null)
            {
                Debug.Log("This object cannot be collected!");
                return;
            }

            // Try to add the item to the inventory.
            if (AddItem(worldItem.Data))
            {
                // Find the physical object that owns the Rigidbody.
                Rigidbody objectBody = worldItem.GetComponentInParent<Rigidbody>();

                // Destroy the complete physical object after collection.
                GameObject objectToDestroy = objectBody != null ? objectBody.gameObject: worldItem.gameObject;

                Destroy(objectToDestroy);

                Debug.Log("Successfully collected " + worldItem.Data.itemName);
            }
        }
        else
        {
            Debug.Log("No inventory item found in front of the player.");
        }
    }

    //using equipped items with e

    private void OnUseItem(InputAction.CallbackContext context)
    {
        //Do not activate physical item use while viewing inventory
        if(playerMovement != null && playerMovement.IsInventoryOpen)
        {
            return;
        }

        if(pickupController == null || !pickupController.IsHoldingObject)
        {
            Debug.Log("You are not holding an item!");
            return;
        }

        // Find out what the player is holding.
        WorldItem heldItem = pickupController.HeldWorldItem;

        if (heldItem == null || heldItem.Data == null)
        {
            Debug.Log("This object does not have inventory item data!");
            return;
        }

        ItemData data = heldItem.Data;

        // Check whether this item is marked as usable.
        if (!data.isUseable)
        {
            Debug.Log(data.itemName + " cannot be used right now.");
            return;
        }

        //Actual item effects will be implemented later.
        Debug.Log("Item used: " + data.itemName + "| Type: " + data.type);
    }

    public void SelectSlot(int index)
    {
        //Make sure the requested slot exists and contains an item.
        if(index < 0 || index >= itemSlots.Length)
        {
            return;
        }

        if (itemSlots[index].item ==  null)
        {
            return;
        }

        // Clicking the already selected slot closes its options.
        if (openOptionsSlot == index)
        {
            HideAllSlotOptions();
            return;
        }

        // Close any previously opened options.
        HideAllSlotOptions();

        // Show the options for the selected slot.
        if (slotUIs[index] != null)
        {
            slotUIs[index].SetOptionsVisible(true);

            //Tells the UI that this slot is selected
            slotUIs[index].SetSelected(true);

            openOptionsSlot = index;
        }
    }

    //Hide every equip/drop option panel.
    public void HideAllSlotOptions()
    {
        for(int i = 0; i < slotUIs.Length; i++)
        {
            if (slotUIs[i] != null)
            {
                slotUIs[i].SetOptionsVisible(false);

                //Allow the hover animation to play again
                slotUIs[i ].SetSelected(false);
            }
        }

        openOptionsSlot = -1;
    }

    //equipping an item

    public void EquipFromSlot(int index)
    {
        if(index < 0|| index >= itemSlots.Length)
        { return; }

        InventorySlot slot = itemSlots[index];

        if(slot.item == null || slot.count <= 0)
        {
            return;
        }

        //retrieve the item's information
        ItemData data = slot.item;

        //every equippable item needs a physical prefab
        if(data.worldPrefab == null)
        {
            Debug.LogError(data.itemName + " has no WORLD PREFAB assigned!");
            return;
        }

        if (pickupController == null)
        {
            Debug.LogError("PickupController is missing!");
            return;
        }

        // Don't overwrite an object the player is already holding.
        if (pickupController.IsHoldingObject)
        {
            Debug.Log("Drop or store your current object first!");
            return;
        }

        //Find the position where the player normally holds objects.
        Vector3 spawnPosition;

        if(pickupController.holdArea != null)
        {
            spawnPosition = pickupController.holdArea.position;
        }
        else
        {
            spawnPosition = playerCamera.transform.position + playerCamera.transform.forward * 2f;
        }

        //create the physical version of the inventory item.
        GameObject spawnedObject = Instantiate(data.worldPrefab, spawnPosition, data.worldPrefab.transform.rotation);

        // Make sure the prefab can be recognised by the inventory.
        if (spawnedObject.GetComponent<WorldItem>() == null)
        {
            Debug.LogError("The world prefab needs a WorldItem component on its root!");

            Destroy(spawnedObject);
            return;
        }

        // Give the spawned object to the existing PickupController.
        if (!pickupController.TryHoldObject(spawnedObject))
        {
            Destroy(spawnedObject);
            return;
        }

        //Only remove the item after it has been successfully equipped
        RemoveOneFromSlot(index);

        //HideAllSlotOptions();

        Debug.Log("Equipped: " + data.itemName);
    }

    public void TryAutoStoreHeldItem()
    {
        //Check whether the quality of life feature is enabled
        if (!autoStoreHeldItemWhenInventoryOpen)
        {
            return;
        }

        //Make sure the player is holding something.
        if(pickupController == null || !pickupController.IsHoldingObject)
        {
            return;
        }

        //Get the item currently being held.
        WorldItem helditem = pickupController.HeldWorldItem;

        //Only store objects that have valid inventory data.
        if(helditem == null || helditem.Data == null)
        {
            Debug.Log("Held object cannot be automatically stored");
            return;
        }

        //Attempt to add the held item to the inventory
        if(AddItem(helditem.Data))
        {
            //Only destroy the physcial object if storage succeeded
            pickupController.DestroyHeldObjectForInventory();
            Debug.Log("Automatially stored: " +  helditem.Data.itemName);
        }

        else
        {
            //If the inventory is full, leave the object held.
            Debug.Log("Inventory full. Could not automatically store item.");
        }
    }

    //Dropping an item from the inventory

    public void DropFromSlot(int index) 
    { 
       if(index < 0 || index >= itemSlots.Length)
        {
            return;
        }

       InventorySlot slot = itemSlots[index];

        if(slot.item == null || slot.count <= 0)
        {
            return;
        }

        ItemData data = slot.item;

        //We need the physical prefab to recreate the dropped item.
        if(data.worldPrefab == null)
        {
            Debug.LogError(data.itemName + " has no World Prefab!");
            return;
        }

        //Calculate a position in front of the player.
        Vector3 dropPosition = playerCamera.transform.position + playerCamera.transform.forward * 1.5f;

        //Recreate the physical item in the world
        GameObject droppedObject = Instantiate(data.worldPrefab, dropPosition, data.worldPrefab.transform.rotation);

        //Ensure that the dropped object is affected by physics
        Rigidbody droppedRB = droppedObject.GetComponent<Rigidbody>();

        if(droppedRB != null)
        {
            droppedRB.isKinematic = false;
            droppedRB.useGravity = true;
        }

        //Remove one item from the inventory
        RemoveOneFromSlot(index );

        // Hide the Equip/Drop options.
        HideAllSlotOptions();

        Debug.Log("Dropped: " + data.itemName);
    }


    private void RemoveOneFromSlot(int index)
    {
        // Make sure the requested slot exists.
        if (index < 0 || index >= itemSlots.Length)
            return;

        // Get a copy of the selected slot.
        InventorySlot slot = itemSlots[index];

        // Remove one item from the stack.
        slot.count--;

        // If the stack is empty, clear the slot.
        if (slot.count <= 0)
        {
            slot.item = null;
            slot.count = 0;
            slot.Description = "";
        }

        // IMPORTANT: Save the modified slot back into the array.
        itemSlots[index] = slot;

        // Update the visible inventory.
        RefreshUI();
    }


    //Update the inventory UI

    public void RefreshUI()
    {
        for (int i = 0; i < itemSlots.Length; i++)
        {
            //Make sure a UI slot exists for this inventory slot.
            if (slotUIs == null || i >= itemSlots.Length)
            {
                continue;
            }

            if (slotUIs[i] == null)
            { continue; }

            //Send the item and its amount to the UI.
            slotUIs[i].DisplayItem(itemSlots[i].item, itemSlots[i].count);


        }
    }
}

