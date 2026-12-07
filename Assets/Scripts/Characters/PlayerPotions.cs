using UnityEngine;

// Lets the player carry health potions and drink one with a button press.
//
// The HUD's PotionInventoryUI (built by the UI team) already keeps the potion count, shows it,
// and listens for the "1" key. This component just connects it to the player:
//   - picking up a potion  -> PotionInventoryUI.AddPotion
//   - pressing 1           -> PotionInventoryUI fires onUsePotion -> Drink() heals the player
//
// Why find the UI in code instead of linking it in the Inspector: the Player is spawned at
// runtime by GameManager from a prefab, and a prefab can't hold references to objects in a scene.
[RequireComponent(typeof(Player))]
public class PlayerPotions : MonoBehaviour
{
    [Tooltip("Used if a potion's Item has quantity 0. Normally the heal amount comes from the Item's quantity.")]
    [SerializeField] private int defaultHealAmount = 3;

    private Player player;
    private PotionInventoryUI inventoryUI;
    private int healAmount;

    private void Awake()
    {
        player = GetComponent<Player>();
        healAmount = defaultHealAmount;
    }

    private void Start()
    {
        // Include inactive objects: the HUD starts switched off and EndGameScreensUI turns it on
        // in its own Start, which may run after this one
        inventoryUI = FindAnyObjectByType<PotionInventoryUI>(FindObjectsInactive.Include);
        if (inventoryUI == null)
        {
            Debug.LogWarning("PlayerPotions: no PotionInventoryUI in the scene, so potions can't be stored or used.");
            return;
        }

        // AddListener subscribes Drink to the UI's event, like adding it in the Inspector would
        inventoryUI.onUsePotion.AddListener(Drink);
    }

    private void OnDestroy()
    {
        // When the player dies and respawns, the old one must unsubscribe, or the UI would
        // try to call Drink on a destroyed object
        if (inventoryUI != null)
        {
            inventoryUI.onUsePotion.RemoveListener(Drink);
        }
    }

    // Called by Player when it walks over a HEALTH item. Returns false if there's nowhere to store
    // it, so the caller can fall back to healing straight away.
    public bool StorePotion(Item potion)
    {
        if (inventoryUI == null)
        {
            return false;
        }

        if (potion.quantity > 0)
        {
            healAmount = potion.quantity;
        }
        inventoryUI.AddPotion(1);
        return true;
    }

    private void Drink()
    {
        float maxHitPoints = player.startingHitPoints;
        float missing = maxHitPoints - player.hitPoints;

        if (missing <= 0f || player.IsFrozen)
        {
            // Already at full health (or dead/winning): the UI has taken the potion off the count before
            // calling us, so give it back rather than waste it
            inventoryUI.AddPotion(1);
            return;
        }

        // Don't heal above max health
        player.AdjustHitPoints(Mathf.Min(healAmount, Mathf.CeilToInt(missing)));
    }
}
