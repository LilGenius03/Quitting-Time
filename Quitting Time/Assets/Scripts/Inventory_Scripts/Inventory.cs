using System.Linq;
using System.Threading;
using UnityEditor.ShaderKeywordFilter;
using UnityEngine;

public class Inventory : MonoBehaviour
{
    public InventorySlot[] itemSlots = new InventorySlot[5];

    public void AddItem()
    {
        for(int i = 0 ; i < itemSlots.Length; i++)
        {
            
        }
    }
}


[System.Serializable]
public struct InventorySlot
{
    public ItemData item;
    public int count;
    [TextArea(3,10)]
    public string Description;
}
