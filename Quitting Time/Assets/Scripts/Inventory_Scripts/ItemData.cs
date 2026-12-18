using UnityEngine;

public enum ItemType { Key, boxes, Barcode_Scanner, Breakable, Letter, Cash }
[CreateAssetMenu(menuName = "Inventory/ShopItem", fileName = "StoreItem")]
public class ItemData : ScriptableObject
{
    public string itemName; //Display name
    public Sprite Icon; //Sprite that appears on item button
    public ItemType type; //Type of item above
    [Min(1)]
    public int maxAmount = 1; //max amount per item slot

    [Header("Physical Item")]

    public GameObject worldPrefab; // The physical version spawned when an item is equipped or dropped.

    [Header ("Breakable Settings")]
    public GameObject BreakablePrefab; //Breakable item e.g., jar

    [Header("Item Behaviour")]
    public bool isUseable; //Item has option to be used by pressing E
}
