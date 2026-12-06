
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public class DartProjectile : MonoBehaviour
{
    // Projectile properties
    [SerializeField] private float speed = 10f;
    [SerializeField] private float damage = 1f;
    [SerializeField] private float lifetime = 3f;

    // Reference to the dart's Rigidbody2D
    private Rigidbody2D rb2D;

    // Prevents the dart from damaging an enemy multiple times
    private bool hasHit = false;

    private void Awake()
    {
        rb2D = GetComponent<Rigidbody2D>();
    }

    // Launch the dart in the player's facing direction
    public void Launch(Vector2 direction)
    {
        rb2D.linearVelocity = direction.normalized * speed;

        // Destroy the dart after its lifetime expires
        Destroy(gameObject, lifetime);
    }

    // Detect when the dart collides with another object
    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Prevent multiple impacts
        if (hasHit)
        {
            return;
        }

        // Ignore the player
        if (collision.GetComponentInParent<Player>() != null)
        {
            return;
        }

        // Check for an enemy before ignoring trigger colliders
        Enemy enemy = collision.GetComponentInParent<Enemy>();

        if (enemy != null)
        {
            hasHit = true;

            // Display the enemy that was hit in the Console
            Debug.Log("Dart hit: " + enemy.gameObject.name);

            // Use the existing enemy damage routine
            enemy.TakeDamage(damage);

            // Destroy the dart after impact
            Destroy(gameObject);
            return;
        }

        // Ignore unrelated trigger zones
        if (collision.isTrigger)
        {
            return;
        }

        // Destroy the dart when it hits a solid obstacle
        hasHit = true;
        Destroy(gameObject);
    }
}
