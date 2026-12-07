using UnityEngine;

public class Player : Character
{
    [Tooltip("Degrees the player is turned on death so they look like they're lying down.")]
    [SerializeField] private float deathRotation = 90f;

    // True once hit points reach 0. Guards stop chasing a dead player.
    public bool IsDead { get; private set; }

    // True after picking up the WMD; the extraction zone only lets you win with it
    public bool HasObjective { get; private set; }

    // True once the player can no longer act: after dying, or while winning (the fade to black).
    // A frozen player takes no damage and picks nothing up.
    public bool IsFrozen { get; private set; }

    // Called when player's collider touches an "Is Trigger" collider
    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Dead / winning players don't pick things up
        if (IsFrozen)
        {
            return;
        }

        // Retrieve the game object that the player collided with, and check the tag
        // The player has two colliders (feet + body), so touching a pickup calls this twice in
        // the same physics step. The first call hides the pickup; skip it if already hidden.
        if (!collision.gameObject.activeInHierarchy)
        {
            return;
        }

        if (collision.gameObject.CompareTag("CanBePickedUp"))
        {
            // Grab a reference to the Item (scriptable object) inside the Consumable class and assign it to hitObject
            // Note: at this point it is a coin, but later may be other types of CanBePickedUp objects
            // TryGetComponent: an object tagged CanBePickedUp but missing its Consumable is
            // skipped instead of throwing a NullReferenceException
            if (!collision.gameObject.TryGetComponent(out Consumable consumable))
            {
                return;
            }
            Item hitObject = consumable.item;

            // Check for null to make sure it was successfully retrieved, and avoid potential errors
            if (hitObject != null)
            {
                switch (hitObject.itemType)
                {
                    case Item.ItemType.COIN:
                        break;

                    case Item.ItemType.HEALTH:
                        // Store the potion to drink later (key 1). If there's no potion
                        // inventory, fall back to healing straight away like before.
                        PlayerPotions potions = GetComponent<PlayerPotions>();
                        if (potions == null || !potions.StorePotion(hitObject))
                        {
                            AdjustHitPoints(hitObject.quantity);
                        }
                        break;

                    case Item.ItemType.AMMO:
                        // The HUD's ammo counter is the ammo count for now (no weapon script yet)
                        WeaponAmmoUI ammoUI = FindAnyObjectByType<WeaponAmmoUI>(FindObjectsInactive.Include);
                        if (ammoUI != null)
                        {
                            // Already full: leave the pickup on the ground for later
                            if (ammoUI.currentAmmo >= ammoUI.maxAmmo)
                            {
                                return;
                            }
                            ammoUI.AddAmmo(hitObject.quantity);
                        }
                        break;

                    case Item.ItemType.OBJECTIVE:
                        HasObjective = true;
                        break;

                    default:
                        break;
                }

                // Hide the game object in the scene to give the illusion of picking up
                collision.gameObject.SetActive(false);
            }
        }
    }

    public void AdjustHitPoints(int amount)
    {
        // No healing or damage after death or while winning (e.g. a bullet already in the air)
        if (IsFrozen)
        {
            return;
        }

        hitPoints = hitPoints + amount;

        if (hitPoints <= 0)
        {
            hitPoints = 0;      // Keep the health bar from going negative
            Die();
        }
    }

    // The player stays in the scene as a body instead of being destroyed, so the camera keeps
    // following it and the "MISSION FAILED" screen shows over the spot where they fell.
    private void Die()
    {
        IsDead = true;
        DisableControl();

        // Tip over to lie on the ground
        transform.rotation = Quaternion.Euler(0f, 0f, deathRotation);

        if (GameManager.sharedInstance != null)
        {
            GameManager.sharedInstance.OnPlayerDied();
        }
    }

    // Stops the player moving, animating, taking damage and picking things up.
    // Used on death and when the level is won.
    public void DisableControl()
    {
        IsFrozen = true;

        // Turning a component off (enabled = false) stops its Update/FixedUpdate.
        // MovementController's OnDisable also switches its input off, so the player can't move.
        MovementController movement = GetComponent<MovementController>();
        if (movement != null)
        {
            movement.enabled = false;
        }

        // No shooting either. DartGun's OnDisable switches off its attack input.
        DartGun dartGun = GetComponent<DartGun>();
        if (dartGun != null)
        {
            dartGun.enabled = false;
        }

        // A disabled Animator stops changing the sprite, freezing whatever frame was showing
        Animator animator = GetComponent<Animator>();
        if (animator != null)
        {
            animator.enabled = false;
        }

        // Kinematic = physics no longer moves it, so guards can't shove the body around
        Rigidbody2D rb2D = GetComponent<Rigidbody2D>();
        if (rb2D != null)
        {
            rb2D.linearVelocity = Vector2.zero;
            rb2D.bodyType = RigidbodyType2D.Kinematic;
        }
    }
}
