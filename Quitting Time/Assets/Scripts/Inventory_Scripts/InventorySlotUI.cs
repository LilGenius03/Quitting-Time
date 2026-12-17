using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Rendering;
using System.Runtime.CompilerServices;

public class InventorySlotUI : MonoBehaviour
{
    [Header("Slot UI References")]
    public Button slotButton;
    public Image itemIcon;
    public TMP_Text itemNameText;
    public TMP_Text countText;

    [Header("Item Options")]
    public GameObject optionsPanel; //The panel containing the equipe and drop buttons
    public Button equipButton;
    public Button dropButton;

    private Inventory inventory; //The inventory manager that owns this slot.

    private int slotIndex; //position of this slot in the array
   
   //Connects this UI slot to its inventory manager.
    public void Initialise(Inventory owner, int index)
    {
        // Connects this UI slot to its inventory manager.
        inventory = owner;
        slotIndex = index;

       
        if (slotButton == null)
        {
            slotButton = GetComponent<Button>();
        }
        
        //Tells unity what should happen when each button is clicked
        if (slotButton  != null)
        {
            slotButton.onClick.AddListener(OnSlotClicked);
        }

        if(equipButton != null)
        {
            equipButton.onClick.AddListener(OnEquipClicked);
        }

        if(dropButton != null)
        {
            equipButton.onClick.AddListener(OnDropClicked);
        }

        //Hide Options when game starts
        SetOptionsVisible(false);
    }

    public void DisplayItem(ItemData item, int count)
    {
        bool hasItem = item != null && count > 0;

        //show or hide item Icon
        if(itemIcon != null)
        {
            itemIcon.sprite = hasItem ? item.Icon : null;
            itemIcon.enabled = hasItem && item.Icon != null;
        }

        // Display the item's name.
        if (itemNameText != null)
        {
            itemNameText.text = hasItem ? item.itemName : "";
        }

        // Only display a number when there is more than one item.
        if (countText != null)
        {
            countText.text = hasItem && count > 1 ? count.ToString() : "";
        }

        //Empty slots cannot be selected.
        if(slotButton != null)
        {
            slotButton.interactable = true;
        }

        //Hide options if this slot becomes empty.
        if(!hasItem)
        {
            SetOptionsVisible(false);
        }
    }

    //Controls whether the equip and drop buttons are visible.
    public void SetOptionsVisible(bool visible)
    {
        if(optionsPanel != null)
        {
            optionsPanel.SetActive(visible);
        }
    }

    // Called when the main inventory slot is clicked.
    private void OnSlotClicked()
    {
        if(inventory !=  null)
        {
            inventory.SelectSlot(slotIndex);
        }
    }

    private void OnEquipClicked()
    {
        if(inventory != null)
        {
            inventory.EquipFromSlot(slotIndex);
        }
    }

    // Called when Drop is clicked.
    private void OnDropClicked()
    {
        Debug.Log("DROP BUTTON PRESSED - Slot: " + slotIndex);

        if (inventory != null)
        {
            inventory.DropFromSlot(slotIndex);
        }
        else
        {
            Debug.LogError("Inventory reference is missing!");
        }
    }

    //Remove button listners when this object is destroyed
    private void OnDestroy()
    {
        if(slotButton != null)
        {
            slotButton.onClick.RemoveListener(OnSlotClicked);
        }

        if (equipButton != null)
        {
            equipButton.onClick.RemoveListener(OnEquipClicked);
        }

        if (dropButton != null)
        {
            dropButton.onClick.RemoveListener(OnDropClicked);
        }
    }
}
