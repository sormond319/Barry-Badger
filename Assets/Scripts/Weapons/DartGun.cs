
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Animator))]
public class DartGun : MonoBehaviour
{
    // Projectile prefab
    [SerializeField] private DartProjectile dartPrefab;

    // Ammo settings
    [SerializeField] private int startingAmmo = 20;
    [SerializeField] private int maxAmmo = 20;

    // Projectile spawn settings
    [SerializeField] private float spawnOffset = 0.6f;
    [SerializeField] private float gunHeight = 0.7f;

    // Duration of the aiming animation
    [SerializeField] private float aimDuration = 0.25f;

    private int currentAmmo;
    private float aimTimer = 0f;

    // References to existing systems
    private Animator animator;
    private InputSystem_Actions controls;
    private WeaponAmmoUI ammoUI;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        controls = new InputSystem_Actions();
        currentAmmo = Mathf.Max(0, startingAmmo);
    }

    private void Start()
    {
        ammoUI = FindAnyObjectByType<WeaponAmmoUI>(FindObjectsInactive.Include);
        SyncAmmoUI();
    }

    private void OnEnable()
    {
        controls.Player.Attack.Enable();
    }

    private void OnDisable()
    {
        controls.Player.Attack.Disable();
        aimTimer = 0f;
    }

    private void OnDestroy()
    {
        controls.Dispose();
    }

    private void Update()
    {
        // Read the state assigned by MovementController
        int movementState = animator.GetInteger("AnimationState");

        // Determine the current facing direction
        Vector2 direction = GetFacingDirection(movementState);

        // Fire when the attack button is pressed
        if (controls.Player.Attack.WasPressedThisFrame() && Time.timeScale > 0f)
        {
            if (currentAmmo > 0)
            {
                FireDart(direction);
                currentAmmo = Mathf.Max(0, currentAmmo - 1);
                SyncAmmoUI();
                aimTimer = aimDuration;
            }
        }

        // Only override the animation while aiming
        if (aimTimer > 0f)
        {
            aimTimer -= Time.deltaTime;

            if (aimTimer > 0f)
            {
                animator.SetInteger(
                    "AnimationState",
                    GetAimState(direction)
                );
            }
            else
            {
                // Restore the movement controller's state
                animator.SetInteger(
                    "AnimationState",
                    movementState
                );

                aimTimer = 0f;
            }
        }
    }

    private void SyncAmmoUI()
    {
        if (ammoUI != null)
        {
            ammoUI.SetAmmo(currentAmmo, maxAmmo);
        }
    }

    // Determine the player's facing direction
    private Vector2 GetFacingDirection(int state)
    {
        switch (state)
        {
            case 1: // Walk East
            case 6: // Aim East
                return Vector2.right;

            case 2: // Walk South
            case 5: // Idle South
            case 7: // Aim South
                return Vector2.down;

            case 3: // Walk West
            case 8: // Aim West
                return Vector2.left;

            case 4: // Walk North
            case 9: // Aim North
                return Vector2.up;

            default:
                return Vector2.down;
        }
    }

    // Return the appropriate aiming animation state
    private int GetAimState(Vector2 direction)
    {
        if (direction == Vector2.right)
            return 6;

        if (direction == Vector2.left)
            return 8;

        if (direction == Vector2.up)
            return 9;

        return 7;
    }

    // Create and launch the dart
    private void FireDart(Vector2 direction)
    {
        if (dartPrefab == null)
        {
            Debug.LogWarning("Dart prefab is not assigned.");
            return;
        }

        // Calculate projectile spawn position
        Vector2 spawnPosition = (Vector2)transform.position
            + Vector2.up * gunHeight
            + direction * spawnOffset;

        // Calculate projectile rotation
        float angle = Mathf.Atan2(direction.y, direction.x)
            * Mathf.Rad2Deg;

        // Instantiate the projectile
        DartProjectile dart = Instantiate(
            dartPrefab,
            spawnPosition,
            Quaternion.Euler(0, 0, angle)
        );

        // Launch the projectile
        dart.Launch(direction);
    }
}
