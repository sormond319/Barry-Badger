using System.Collections.Generic;
using UnityEngine;

// Moves an enemy toward a point and keeps track of which way it's facing.
// The AI decides WHERE to go; this component handles HOW (physics, turning, getting stuck).
// Reusable for dogs later.
//
// Why a Dynamic body (not Kinematic): a Kinematic body ignores walls completely and would walk
// straight through them. A Dynamic body collides with walls and slides along them for free.
// To stop the player shoving guards around, we make the body very heavy and set its velocity
// ourselves every physics step, which overrides any push.
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyMover : MonoBehaviour
{
    [SerializeField] private float arriveDistance = 0.15f;  // "Close enough" to count as arrived
    [SerializeField] private float turnSpeed = 270f;        // Degrees per second the facing can turn
    [SerializeField] private float stuckTime = 1f;          // Seconds without progress before IsStuck is true
    [SerializeField] private float mass = 1000f;            // Heavy, so the player can't push the enemy

    private Rigidbody2D rb2D;
    private Collider2D bodyCollider;     // The solid (non-trigger) collider, used for path checks
    private readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();

    private bool hasTarget;
    private Vector2 target;
    private float speed;
    private float stuckTimer;
    private Vector2 lastPosition;

    // Which way the enemy is looking (always normalized)
    public Vector2 Facing { get; private set; } = Vector2.down;

    public Vector2 Position => rb2D.position;

    // Current velocity (0 when standing still), used to pick animations
    public Vector2 Velocity => rb2D.linearVelocity;

    // True when the enemy has been trying to move but hasn't made progress (e.g. pressing into a wall)
    public bool IsStuck => hasTarget && stuckTimer >= stuckTime;

    private void Awake()
    {
        rb2D = GetComponent<Rigidbody2D>();
        rb2D.bodyType = RigidbodyType2D.Dynamic;
        rb2D.gravityScale = 0f;             // Top-down game: nothing should fall
        rb2D.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb2D.mass = mass;

        foreach (Collider2D collider in GetComponents<Collider2D>())
        {
            if (!collider.isTrigger)
            {
                bodyCollider = collider;
                break;
            }
        }
    }

    // Call every frame while you want to move. Returns true once the enemy has arrived.
    public bool MoveTowards(Vector2 destination, float moveSpeed)
    {
        // A new destination means a fresh start for the stuck check
        if (!hasTarget || (destination - target).sqrMagnitude > 0.01f)
        {
            stuckTimer = 0f;
        }

        target = destination;
        speed = moveSpeed;
        hasTarget = true;

        Vector2 toTarget = destination - rb2D.position;
        if (toTarget.magnitude <= arriveDistance)
        {
            Stop();
            return true;
        }

        TurnTowards(toTarget);
        return false;
    }

    public void Stop()
    {
        hasTarget = false;
        stuckTimer = 0f;
    }

    // Turn gradually toward a direction (so the vision cone sweeps instead of snapping)
    public void TurnTowards(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float current = Mathf.Atan2(Facing.y, Facing.x) * Mathf.Rad2Deg;
        float wanted = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        // MoveTowardsAngle handles the wrap-around at 360 degrees (e.g. 350 -> 10 turns 20, not 340)
        float next = Mathf.MoveTowardsAngle(current, wanted, turnSpeed * Time.deltaTime) * Mathf.Deg2Rad;
        Facing = new Vector2(Mathf.Cos(next), Mathf.Sin(next));
    }

    public void SetFacing(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.0001f)
        {
            Facing = direction.normalized;
        }
    }

    // True if the enemy's body could slide straight to 'destination' without hitting a wall.
    // Uses the real collider shape (the guard's feet), not just a thin line.
    public bool IsPathClear(Vector2 destination)
    {
        if (bodyCollider == null)
        {
            return true;
        }

        Vector2 offset = destination - rb2D.position;
        float distance = offset.magnitude;
        if (distance < 0.001f)
        {
            return true;
        }

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        int count = bodyCollider.Cast(offset / distance, filter, castHits, distance, true);

        for (int i = 0; i < count; i++)
        {
            if (Obstacles.IsBlocking(castHits[i].collider, transform))
            {
                return false;
            }
        }
        return true;
    }

    // Physics runs in FixedUpdate, so that's where we set the velocity
    private void FixedUpdate()
    {
        if (!hasTarget)
        {
            rb2D.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toTarget = target - rb2D.position;
        float distance = toTarget.magnitude;

        // Don't overshoot: on the last step, only go as fast as needed to land on the target
        float stepSpeed = Mathf.Min(speed, distance / Time.fixedDeltaTime);
        rb2D.linearVelocity = distance > 0.0001f ? toTarget / distance * stepSpeed : Vector2.zero;

        // Stuck check: did we move at least a quarter of what we expected since last step?
        float moved = (rb2D.position - lastPosition).magnitude;
        if (moved < stepSpeed * Time.fixedDeltaTime * 0.25f)
        {
            stuckTimer += Time.fixedDeltaTime;
        }
        else
        {
            stuckTimer = 0f;
        }
        lastPosition = rb2D.position;
    }
}
