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
    [Tooltip("Degrees past the diagonal before the facing switches direction. Stops flickering near diagonals.")]
    [SerializeField] private float turnBuffer = 10f;
    [SerializeField] private float stuckTime = 1f;          // Seconds without progress before IsStuck is true
    [SerializeField] private float mass = 1000f;            // Heavy, so the player can't push the enemy

    [Header("Pathfinding (used when something blocks the straight line)")]
    [SerializeField] private float pathCellSize = 0.5f;     // Grid size; smaller = tighter gaps found, slower
    [SerializeField] private int maxPathSearch = 3000;      // Cells explored before giving up (limits lag)
    [SerializeField] private float repathInterval = 0.5f;   // Seconds between route updates while following one
    [SerializeField] private bool drawPath = true;          // Show the current route as a gizmo

    private Rigidbody2D rb2D;
    private Collider2D bodyCollider;     // The solid (non-trigger) collider, used for path checks
    private readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();

    private bool hasTarget;
    private Vector2 target;
    private Vector2 steerPoint;          // Where we're actually heading right now: the target, or the next waypoint
    private float speed;

    private readonly List<Vector2> path = new List<Vector2>();
    private int pathIndex;
    private bool followingPath;
    private float repathTimer;
    private Vector2 pathGoal;            // The destination the current path was planned for
    private float stuckTimer;
    private Vector2 lastPosition;

    // Which way the enemy is looking. Always one of the 4 directions the sprites are drawn in
    // (up/down/left/right), so the vision cone always matches the sprite the player sees.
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

        steerPoint = ChooseSteerPoint(destination);
        TurnTowards(steerPoint - rb2D.position);
        return false;
    }

    // Straight line if it's clear (cheap, the usual case); otherwise follow an A* route around
    // whatever is in the way.
    private Vector2 ChooseSteerPoint(Vector2 destination)
    {
        if (IsPathClear(destination))
        {
            followingPath = false;
            return destination;
        }

        // Plan a new route if we don't have one, it's old, or the destination moved a lot
        // (e.g. chasing the player). Planning every frame would be wasteful.
        repathTimer -= Time.deltaTime;
        if (!followingPath || repathTimer <= 0f || (destination - pathGoal).sqrMagnitude > 1f)
        {
            Vector2 bodyOffset = (Vector2)bodyCollider.bounds.center - rb2D.position;
            followingPath = Pathfinder.FindPath(rb2D.position, destination, bodyOffset, bodyCollider.bounds.size,
                                                transform, pathCellSize, maxPathSearch, path);
            pathIndex = 0;
            pathGoal = destination;
            repathTimer = repathInterval;
        }

        if (!followingPath)
        {
            return destination;     // No route found: push straight on, IsStuck will report it
        }

        // Move on to the next waypoint once we reach this one, or skip ahead if we can already
        // walk straight to the next one (smooths out the grid's zig-zags)
        while (pathIndex < path.Count - 1 &&
               ((path[pathIndex] - rb2D.position).magnitude <= pathCellSize * 0.5f || IsPathClear(path[pathIndex + 1])))
        {
            pathIndex++;
        }

        // At the end of the route but not at the destination (it was unreachable): head straight
        // for it anyway, so the stuck check notices and the AI can give up
        if (pathIndex == path.Count - 1 && (path[pathIndex] - rb2D.position).magnitude <= arriveDistance)
        {
            return destination;
        }
        return path[pathIndex];
    }

    public void Stop()
    {
        followingPath = false;
        hasTarget = false;
        stuckTimer = 0f;
    }

    // Face the closest of the 4 sprite directions to 'direction'. Snaps instantly, like the
    // sprite does, instead of sweeping the cone through in-between angles.
    public void TurnTowards(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        // Buffer against flickering: with a target almost exactly diagonal, the closest direction
        // would flip between e.g. right and up every frame. So keep the current facing until the
        // target is more than 45 + turnBuffer degrees away from it.
        if (Vector2.Angle(Facing, direction) <= 45f + turnBuffer)
        {
            return;
        }
        Facing = ToCardinal(direction);
    }

    // Face a direction immediately, no buffer (e.g. setting the starting facing)
    public void SetFacing(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.0001f)
        {
            Facing = ToCardinal(direction);
        }
    }

    // Rounds any direction to up, down, left or right: whichever axis is bigger wins.
    // E.g. (0.9, 0.4) -> right, (-0.2, -0.7) -> down.
    public static Vector2 ToCardinal(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
        {
            return direction.x > 0f ? Vector2.right : Vector2.left;
        }
        return direction.y > 0f ? Vector2.up : Vector2.down;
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

        Vector2 direction = offset / distance;
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        int count = bodyCollider.Cast(direction, filter, castHits, distance, true);

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = castHits[i];
            if (!Obstacles.IsBlocking(hit.collider, transform))
            {
                continue;
            }

            // Already touching a wall but moving along it or away from it: that wall isn't in the
            // way. (The normal points out of the wall, so a dot product >= 0 means "not into it".)
            if (hit.distance < 0.01f && Vector2.Dot(hit.normal, direction) >= -0.01f)
            {
                continue;
            }
            return false;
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

        // steerPoint is the target itself, or the next waypoint when walking around something
        Vector2 toTarget = steerPoint - rb2D.position;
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

    // Draws the planned route (cyan) when the enemy is selected and walking around something
    private void OnDrawGizmosSelected()
    {
        if (!drawPath || !followingPath || rb2D == null)
        {
            return;
        }

        Gizmos.color = Color.cyan;
        Vector3 previous = rb2D.position;
        for (int i = pathIndex; i < path.Count; i++)
        {
            Gizmos.DrawLine(previous, path[i]);
            Gizmos.DrawWireSphere(path[i], 0.08f);
            previous = path[i];
        }
    }
}
