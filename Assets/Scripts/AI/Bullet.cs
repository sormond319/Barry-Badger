using System.Collections.Generic;
using UnityEngine;

// An enemy bullet: flies straight, hurts the player on contact, stops at walls and objects.
//
// Why move it with a cast instead of physics + OnTriggerEnter2D: a fast, small bullet can move
// further in one frame than a thin wall is thick and skip straight past it ("tunnelling").
// Casting a small circle along the exact distance it moves this frame catches everything in
// between, and needs no Rigidbody2D or collider on the bullet at all.
public class Bullet : MonoBehaviour
{
    [SerializeField] private float speed = 12f;     // Units per second
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifetime = 2f;   // Seconds before it's removed (it's off screen by then)
    [SerializeField] private float radius = 0.08f;  // Size of the bullet for hit detection

    // Shared by all bullets so casting doesn't allocate garbage every frame
    private static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    private Vector2 direction = Vector2.up;
    private Transform shooter;      // Never hit whoever fired it

    // Called by the shooter right after Instantiate
    public void Launch(Vector2 newDirection, Transform newShooter)
    {
        direction = newDirection.normalized;
        shooter = newShooter;

        // The sprite is drawn pointing up, so rotate it to point along the direction.
        // Atan2 gives the angle from the right (+x); "up" is 90 degrees, hence the -90.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Start()
    {
        // Destroy(object, delay) schedules removal; simpler than tracking a timer ourselves
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;
        Vector2 position = transform.position;

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;      // The player's body hitbox is a trigger, so include triggers
        int count = Physics2D.CircleCast(position, radius, direction, filter, hits, step);

        // Find the closest thing along this frame's movement that the bullet should stop at
        Collider2D closest = null;
        Player closestPlayer = null;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = hits[i];
            if (hit.distance >= closestDistance)
            {
                continue;
            }
            if (shooter != null && hit.collider.transform.IsChildOf(shooter))
            {
                continue;
            }

            Player player = hit.collider.GetComponentInParent<Player>();
            // Walls/objects stop the bullet. Other enemies and pickups don't (no friendly fire).
            if (player != null || Obstacles.IsBlocking(hit.collider, null))
            {
                closest = hit.collider;
                closestPlayer = player;
                closestDistance = hit.distance;
            }
        }

        if (closest != null)
        {
            if (closestPlayer != null)
            {
                closestPlayer.AdjustHitPoints(-damage);
            }
            Destroy(gameObject);
            return;
        }

        transform.position = position + direction * step;
    }
}
