using UnityEngine;

// Basic enemy: stands idle in place. Movement / AI will be added later
[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : Character
{
    private Rigidbody2D rb2D;   // Reference to the Rigidbody2D component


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
        hitPoints -= amount;
        print(gameObject.name + " took " + amount + " damage. Hit points left: " + hitPoints);

        if (hitPoints <= 0)
        {
            Die();
        }
    }


    private void Die()
    {
        // For now just remove the enemy; later leave a corpse or play a death animation
        Destroy(gameObject);
    }
}
