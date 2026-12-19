using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using NUnit.Framework.Constraints;

public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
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

    [Header("Hover Animation")]
    public RectTransform hoverVisual;
    public float hoverHeight = -12f; //how far the button moves upwards. Keep minus numbers as I had to change it to a vector3 
    public float hoverLerpSpeed = 12f; //How quickly the button moves between positions

    private Vector2 StartingVisualPosition; //Stores the orignal position of the visual child
    private bool isHovered; //True when mouse is over slot.
    private bool isSelected; //True while item's options are open.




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

            // Find the Visual child.
            if (hoverVisual == null)
            {
                Transform visual = transform.Find("Visual");

                if (visual != null)
                {
                    hoverVisual = visual.GetComponent<RectTransform>();
                }
            }

            // Remember its original position.
            if (hoverVisual != null)
            {
                StartingVisualPosition = hoverVisual.anchoredPosition;
            }
            else
            {
                Debug.LogError("Visual child is missing!");
            }
            //Register the main slot click.
            slotButton.onClick.AddListener(OnSlotClicked);
        }

        if(equipButton != null)
        {
            equipButton.onClick.AddListener(OnEquipClicked);
        }

        if(dropButton != null)
        {
            dropButton.onClick.AddListener(OnDropClicked);
        }

        //Hide Options when game starts
        SetOptionsVisible(false);
    }

    private void Update()
    {
        if (hoverVisual == null)
        { return; }

        // Move upwards when hovered, unless selected.
        float targetOffset = (isHovered && !isSelected) ? hoverHeight: 0f;

        // Calculate the position relative to its starting position.
        Vector3 targetPosition = (Vector3)StartingVisualPosition + Vector3.forward * targetOffset;

        // Smoothly animate towards the target.
        hoverVisual.localPosition = Vector3.Lerp(hoverVisual.localPosition,targetPosition,hoverLerpSpeed * Time.unscaledDeltaTime);
    }

    //Called automatically when the mouse enters the slot
    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
    }

    //Called automatically when the mouse leaves the slot
    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }
    
    //Called by inventory when the slot is selected or deselected.
    public void SetSelected(bool selected)
    {
        isSelected = selected;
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
            SetSelected(false);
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
