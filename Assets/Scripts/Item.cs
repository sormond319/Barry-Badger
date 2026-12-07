using UnityEngine;

// Create an entry in the "Create submenu" to be able to easily create instances of the object
[CreateAssetMenu(fileName = "Item", menuName = "Scriptable Objects/Item")]

// Make sure to inherit from the ScriptableObject class
public class Item : ScriptableObject
{
    // Used for debugging, or possibly displaying the name of an item
    public string objectName;

    // Reference to the item's sprite, so it can be displayed
    public Sprite sprite;

    // Quantity of the item
    public int quantity;

    // True = multiple copies of an item can be interacted with simultaneously (such as coins)
    public bool stackable;

    public enum ItemType
    {
        COIN,
        HEALTH,
        AMMO,       // Added at the end: Unity saves enums as numbers, so inserting in the middle would change existing items' types
        OBJECTIVE   // The WMD: carry it to the extraction zone to win
    }

    // Used to identify the item in game logic
    public ItemType itemType;
}
