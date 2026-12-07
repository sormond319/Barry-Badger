using UnityEngine;

// The guard dog's brain: a simpler state machine than the guard's.
//
//   Patrol ──detects player──> Chase ──loses player──> Search ──gives up──> Return ──> Patrol
//
// Detection (no notice meter, a dog reacts instantly):
//   - Vision cone: like a guard's, walls block it.
//   - Smell circle (invisible): any player within smellRadius is detected, whichever way the
//     dog faces and even through walls.
// Attack: a bite when touching the player, then the dog stands still for a moment (so it
// doesn't stay glued to the player) and can't bite again until the cooldown is over.
//
// Patrol settings (route, idle facing, squad) come from a GuardPost on the dog's SpawnPoint,
// the same component guards use. The guard-only options on it (Reaction, Escalate) are ignored.
[RequireComponent(typeof(EnemyMover))]
[RequireComponent(typeof(VisionCone))]
public class DogAI : MonoBehaviour, ISquadMember
{
    public enum State
    {
        Patrol,
        Chase,
        Search,
        Return
    }

    [Header("Speeds")]
    [SerializeField] private float patrolSpeed = 1.5f;
    [Tooltip("The player walks at 4, so keep this a bit lower or the dog can never be escaped.")]
    [SerializeField] private float chaseSpeed = 3.6f;

    [Header("Detection")]
    [Tooltip("Invisible circle: a player this close is detected in any direction, even through walls.")]
    [SerializeField] private float smellRadius = 2f;
    [Tooltip("Seconds without detecting the player before the dog stops chasing and searches.")]
    [SerializeField] private float loseTime = 1.5f;
    [Tooltip("Seconds to sniff around the last known spot before going back to patrol.")]
    [SerializeField] private float searchTime = 3f;

    [Header("Attack")]
    [SerializeField] private int biteDamage = 1;
    [Tooltip("How close (gap between the dog's and the player's colliders) counts as touching.")]
    [SerializeField] private float biteReach = 0.15f;
    [Tooltip("Minimum seconds between bites.")]
    [SerializeField] private float biteCooldown = 2f;
    [Tooltip("Seconds the dog stands still after biting, so the player can get away.")]
    [SerializeField] private float biteStandStill = 1f;

    [Header("Cone colors")]
    [SerializeField] private Color calmColor = new Color(1f, 1f, 0.4f, 0.25f);
    [SerializeField] private Color chaseColor = new Color(1f, 0.1f, 0.1f, 0.4f);

    public State CurrentState { get; private set; } = State.Patrol;

    // Directions the dog turns through while sniffing around. static readonly = one shared
    // array made once, instead of a new one every frame.
    private static readonly Vector2[] SniffDirections = { Vector2.down, Vector2.left, Vector2.up, Vector2.right };

    private EnemyMover mover;
    private VisionCone vision;
    private Collider2D bodyCollider;    // The dog's solid collider, used for the bite distance
    private GuardPost post;

    private Vector2 homePosition;
    private Vector2 lastKnownPlayerPosition;
    private bool detectsPlayer;
    private float timeSinceDetected;

    private int waypointIndex;
    private int waypointStep = 1;
    private float waitTimer;

    private float searchTimer;
    private float biteCooldownTimer;
    private float standStillTimer;

    // Called by SpawnPoint right after Instantiate (before Start runs)
    public void SetPost(GuardPost newPost)
    {
        post = newPost;
    }

    private void Awake()
    {
        mover = GetComponent<EnemyMover>();
        vision = GetComponent<VisionCone>();

        foreach (Collider2D candidate in GetComponents<Collider2D>())
        {
            if (!candidate.isTrigger)
            {
                bodyCollider = candidate;
                break;
            }
        }
    }

    private void Start()
    {
        // Same fallbacks as the guard: a GuardPost on the dog itself, or a default (stationary) one
        if (post == null)
        {
            post = GetComponent<GuardPost>();
        }
        if (post == null)
        {
            post = gameObject.AddComponent<GuardPost>();
        }

        homePosition = transform.position;
        mover.SetFacing(post.IdleFacing);

        if (post.Squad != null)
        {
            post.Squad.Join(this);
        }
    }

    private void OnDestroy()
    {
        if (post != null && post.Squad != null)
        {
            post.Squad.Leave(this);
        }
    }

    private void Update()
    {
        biteCooldownTimer -= Time.deltaTime;

        Player player = GameManager.sharedInstance != null ? GameManager.sharedInstance.CurrentPlayer : null;
        DetectPlayer(player);

        switch (CurrentState)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Chase: UpdateChase(player); break;
            case State.Search: UpdateSearch(); break;
            case State.Return: UpdateReturn(); break;
        }

        vision.Facing = mover.Facing;
        vision.ConeColor = CurrentState == State.Chase ? chaseColor : calmColor;
    }

    private void DetectPlayer(Player player)
    {
        // A dead (or escaping) player isn't chased
        if (player == null || player.IsFrozen)
        {
            detectsPlayer = false;
            if (CurrentState == State.Chase)
            {
                EnterSearch(lastKnownPlayerPosition);
            }
            return;
        }

        Vector2 playerPosition = player.transform.position;
        bool smelled = (playerPosition - (Vector2)transform.position).sqrMagnitude <= smellRadius * smellRadius;
        detectsPlayer = smelled || vision.CanSee(playerPosition);

        if (detectsPlayer)
        {
            lastKnownPlayerPosition = playerPosition;
            timeSinceDetected = 0f;

            if (CurrentState != State.Chase)
            {
                EnterChase(true);
            }
        }
        else
        {
            timeSinceDetected += Time.deltaTime;
        }
    }

    // ---------- Patrol ----------

    private void UpdatePatrol()
    {
        Transform[] points = post.PatrolPoints;

        if (points.Length >= 2)
        {
            if (waitTimer > 0f)
            {
                waitTimer -= Time.deltaTime;
                return;
            }

            Transform point = points[waypointIndex];
            if (point == null || mover.MoveTowards(point.position, patrolSpeed))
            {
                waitTimer = point == null ? 0f : post.WaitAtPoint;
                AdvanceWaypoint();
            }
            else if (mover.IsStuck)
            {
                // Blocked (another enemy, a wall): skip to the next point instead of pushing forever
                mover.Stop();
                AdvanceWaypoint();
            }
        }
        else
        {
            // Stationary: sit at the post (one patrol point) or the spawn position, facing the idle direction
            if (mover.MoveTowards(StandPosition(), patrolSpeed))
            {
                mover.TurnTowards(post.IdleFacing);
            }
        }
    }

    private Vector2 StandPosition()
    {
        Transform[] points = post.PatrolPoints;
        return points.Length == 1 && points[0] != null ? (Vector2)points[0].position : homePosition;
    }

    private void AdvanceWaypoint()
    {
        int count = post.PatrolPoints.Length;

        if (post.PingPong)
        {
            if (waypointIndex + waypointStep >= count || waypointIndex + waypointStep < 0)
            {
                waypointStep = -waypointStep;
            }
            waypointIndex += waypointStep;
        }
        else
        {
            waypointIndex = (waypointIndex + 1) % count;
        }
    }

    // ---------- Chase ----------

    // notifySquad is false when the alert came FROM the squad, so members don't keep re-alerting each other
    private void EnterChase(bool notifySquad)
    {
        CurrentState = State.Chase;
        timeSinceDetected = 0f;

        if (notifySquad && post.Squad != null)
        {
            post.Squad.RaiseAlert(lastKnownPlayerPosition, this);
        }
    }

    private void UpdateChase(Player player)
    {
        // Just bit: stand still so the player can break away
        if (standStillTimer > 0f)
        {
            standStillTimer -= Time.deltaTime;
            mover.Stop();
            return;
        }

        if (timeSinceDetected > loseTime || player == null)
        {
            EnterSearch(lastKnownPlayerPosition);
            return;
        }

        if (IsTouching(player))
        {
            // Close enough: stop pushing into the player (the dog is very heavy and would shove them)
            mover.Stop();
            mover.TurnTowards((Vector2)player.transform.position - mover.Position);

            if (biteCooldownTimer <= 0f)
            {
                Bite(player);
            }
            return;
        }

        // Still detected = run at the player's real position; otherwise to where they were last noticed
        mover.MoveTowards(lastKnownPlayerPosition, chaseSpeed);
    }

    // Physics2D.Distance measures the gap between two colliders' edges, so this works whatever
    // the sprites' sizes and pivots are. The player has two colliders (feet + body); either counts.
    private bool IsTouching(Player player)
    {
        if (bodyCollider == null)
        {
            return false;
        }

        foreach (Collider2D playerCollider in player.GetComponents<Collider2D>())
        {
            if (playerCollider.enabled && Physics2D.Distance(bodyCollider, playerCollider).distance <= biteReach)
            {
                return true;
            }
        }
        return false;
    }

    private void Bite(Player player)
    {
        player.AdjustHitPoints(-biteDamage);
        biteCooldownTimer = biteCooldown;
        standStillTimer = biteStandStill;
        mover.Stop();
    }

    // ---------- Search ----------

    private void EnterSearch(Vector2 position)
    {
        CurrentState = State.Search;
        lastKnownPlayerPosition = position;
        searchTimer = searchTime;
    }

    // Run to the last known spot, then sniff around (turn in place) until the timer runs out
    private void UpdateSearch()
    {
        if (!mover.MoveTowards(lastKnownPlayerPosition, chaseSpeed) && !mover.IsStuck)
        {
            return;
        }

        mover.Stop();
        searchTimer -= Time.deltaTime;

        // Turn a quarter every second: a cheap "sniffing around" look
        int step = Mathf.Abs(Mathf.FloorToInt(searchTimer)) % 4;
        mover.TurnTowards(SniffDirections[step]);

        if (searchTimer <= 0f)
        {
            CurrentState = State.Return;
        }
    }

    // ---------- Return ----------

    // Walk back to the route/post. EnemyMover's pathfinding finds the way around walls.
    private void UpdateReturn()
    {
        Transform[] points = post.PatrolPoints;
        Vector2 destination = points.Length >= 2 && points[waypointIndex] != null
            ? (Vector2)points[waypointIndex].position
            : StandPosition();

        if (mover.MoveTowards(destination, patrolSpeed) || mover.IsStuck)
        {
            CurrentState = State.Patrol;
        }
    }

    // ---------- Called by others ----------

    // ISquadMember: another squad member (guard, camera, dog) spotted the player
    public void OnSquadAlert(Vector2 playerPosition)
    {
        if (!enabled || CurrentState == State.Chase)
        {
            return;
        }

        // Run over and sniff around; the smell circle / cone take over if the player is there
        EnterSearch(playerPosition);
    }

    // Called by Enemy when this dog is hit (and survives): go after the player
    public void OnDamaged()
    {
        Player player = GameManager.sharedInstance != null ? GameManager.sharedInstance.CurrentPlayer : null;
        if (!enabled || player == null || player.IsFrozen)
        {
            return;
        }

        lastKnownPlayerPosition = player.transform.position;
        EnterChase(true);
    }

    // Smell circle (green) when selected; the VisionCone draws the cone
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, smellRadius);
    }
}
