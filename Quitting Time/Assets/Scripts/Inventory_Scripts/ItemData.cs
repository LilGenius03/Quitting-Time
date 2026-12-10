using UnityEngine;

public enum ItemType { Key, boxes, Barcode_Scanner, Breakable, Letter, Cash }
[CreateAssetMenu(menuName = "Inventory/Item")]
public class ItemData : ScriptableObject
{
    public string itemName;
    public Sprite Icon;
    public ItemType type;
    public int maxAmount;
    public GameObject BreakablePrefab;
}
