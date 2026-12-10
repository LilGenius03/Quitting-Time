using UnityEngine;

public class Inventory : MonoBehaviour
{
    public InventorySlot[] itemSlots = new InventorySlot[5];    
}

[System.Serializable]
public struct InventorySlot
{
    public ItemData item;
    public int count;
    [TextArea(3,10)]
    public string Description;
}
