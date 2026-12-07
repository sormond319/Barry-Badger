using UnityEngine;

// Basic enemy: stands idle in place. Movement / AI will be added later
[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : Character
{
    private Rigidbody2D rb2D;   // Reference to the Rigidbody2D component

    [Tooltip("Sprite shown when this enemy dies (the body stays). Leave empty to remove the enemy instead.")]
    [SerializeField] private Sprite deadSprite;

    [Tooltip("Added to the sprite's sorting order on death. Negative draws the body under living characters.")]
    [SerializeField] private int bodySortingOffset = -1;

    public bool IsDead { get; private set; }


    // Runs once when the script instance is being loaded.
    private void Awake()
    {
        rb2D = GetComponent<Rigidbody2D>();
        characterCategory = CharacterCategory.ENEMY;
    }


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Start()
    {
        // Begin with full health
        hitPoints = startingHitPoints;

        // Enemies without an EnemyMover (no AI) are locked in place so the player can't push them.
        // Enemies WITH a mover need to move; EnemyMover makes them heavy instead (see its comments).
        if (GetComponent<EnemyMover>() == null)
        {
            rb2D.linearVelocity = Vector2.zero;
            rb2D.constraints = RigidbodyConstraints2D.FreezeAll;
        }
    }


    // Called by other scripts (e.g. a player attack) to hurt this enemy
    public void TakeDamage(float amount)
    {
        // A body can't be hurt again
        if (IsDead)
        {
            return;
        }

        hitPoints -= amount;
        print(gameObject.name + " took " + amount + " damage. Hit points left: " + hitPoints);

        if (hitPoints <= 0)
        {
            Die();
            return;
        }

        // Getting shot puts a guard on Alert, even if it never saw who did it.
        // TryGetComponent instead of GetComponent + null check: it's cheaper, and enemies
        // without a GuardAI (e.g. a future dog) just skip this.
        if (TryGetComponent(out GuardAI guard))
        {
            guard.OnDamaged();
        }
        if (TryGetComponent(out DogAI dog))
        {
            dog.OnDamaged();
        }
    }


    private void Die()
    {
        IsDead = true;

        // No body sprite set: just remove the enemy like before
        if (deadSprite == null)
        {
            Destroy(gameObject);
            return;
        }

        // Leave the body lying there. Switch off everything that makes it act:
        // the AI (and its state icons), movement, and the vision cone.
        if (TryGetComponent(out GuardAI guard))
        {
            guard.enabled = false;
        }
        if (TryGetComponent(out DogAI dog))
        {
            dog.enabled = false;
        }
        if (TryGetComponent(out EnemyMover mover))
        {
            mover.enabled = false;
        }
        if (TryGetComponent(out VisionCone vision))
        {
            vision.enabled = false;     // Its OnDisable also hides the cone
        }

        // The Animator sets the sprite every frame, so it has to be off or it would
        // immediately replace the body sprite with a walk/idle frame
        if (TryGetComponent(out Animator animator))
        {
            animator.enabled = false;
        }
        if (TryGetComponent(out SpriteRenderer spriteRenderer))
        {
            spriteRenderer.sprite = deadSprite;
            spriteRenderer.sortingOrder += bodySortingOffset;
        }

        // Turn off physics on the body: it no longer blocks the player, guards or bullets, and
        // darts fly over it instead of being wasted on it
        foreach (Collider2D bodyCollider in GetComponents<Collider2D>())
        {
            bodyCollider.enabled = false;
        }
        rb2D.linearVelocity = Vector2.zero;
        rb2D.simulated = false;
    }
}
