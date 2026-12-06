using System.Collections.Generic;
using UnityEngine;

// The guard's brain: a state machine.
//
//   Patrol ──sees player (notice meter fills)──> Investigate or Alert (set on the GuardPost)
//   Investigate: walk to where the player was seen, look around, then Return
//                (if the player stays in view while investigating -> Alert, if escalation is on)
//   Alert:       chase the player; tells the squad. Lose the player -> Investigate their last spot
//   Return:      walk back the way it came, then Patrol again
//
// "Patrol" also covers stationary guards: they just stand at their post facing one way.
[RequireComponent(typeof(EnemyMover))]
[RequireComponent(typeof(VisionCone))]
public class GuardAI : MonoBehaviour, ISquadMember
{
    public enum State
    {
        Patrol,
        Investigate,
        Alert,
        Return
    }

    [Header("Speeds")]
    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float investigateSpeed = 2.2f;
    [SerializeField] private float chaseSpeed = 3.2f;

    [Header("Detection")]
    [Tooltip("Seconds the player must stay in view before a calm guard reacts. Brief glimpses are forgiven.")]
    [SerializeField] private float noticeTime = 0.6f;
    [Tooltip("Seconds the player must stay in view before an investigating guard goes on Alert.")]
    [SerializeField] private float escalateTime = 1.2f;
    [Tooltip("While on Alert, how often (seconds) to update the squad with the player's position.")]
    [SerializeField] private float squadUpdateInterval = 0.5f;

    [Header("Alert")]
    [Tooltip("Guards stop this far from a player they can see (chasing guards will shoot from here, once weapons exist).")]
    [SerializeField] private float engageDistance = 2.5f;

    [Header("Investigate")]
    [SerializeField] private float lookAroundTime = 4f;     // Seconds spent looking around at the spot
    [SerializeField] private float lookAroundAngle = 70f;   // How far left/right it looks (degrees)

    [Header("Return")]
    [Tooltip("Distance between remembered points on the way out, used to walk back the same way.")]
    [SerializeField] private float trailSpacing = 0.5f;

    [Header("Cone colors")]
    [SerializeField] private Color calmColor = new Color(1f, 1f, 0.4f, 0.25f);
    [SerializeField] private Color investigateColor = new Color(1f, 0.55f, 0f, 0.35f);
    [SerializeField] private Color alertColor = new Color(1f, 0.1f, 0.1f, 0.4f);

    [Header("Placement (set by the SpawnPoint)")]
    [SerializeField] private GuardPost post;

    public State CurrentState { get; private set; } = State.Patrol;

    private EnemyMover mover;
    private VisionCone vision;

    private Vector2 homePosition;       // Where the guard was spawned; stationary guards stand here
    private int waypointIndex;
    private int waypointStep = 1;       // +1 or -1 when ping-ponging
    private float waitTimer;

    private bool canSeePlayer;
    private Vector2 lastKnownPlayerPosition;
    private float suspicion;            // 0..1 "notice meter"
    private float squadUpdateTimer;

    private Vector2 investigateTarget;
    private bool lookingAround;
    private float lookTimer;
    private Vector2 lookCenter;         // Direction the guard looks around

    // Breadcrumbs of where the guard walked since leaving its patrol. Walking them backwards
    // gets it home without a pathfinding system, because it already walked that path once.
    private readonly List<Vector2> homeTrail = new List<Vector2>();

    // Called by SpawnPoint right after Instantiate (before Start runs)
    public void SetPost(GuardPost newPost)
    {
        post = newPost;
    }

    private void Awake()
    {
        mover = GetComponent<EnemyMover>();
        vision = GetComponent<VisionCone>();
    }

    private void Start()
    {
        // A guard dropped straight into the scene (not spawned) can carry its own GuardPost.
        // If there's none at all, add one with default settings: a stationary guard.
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

        EnterPatrol();
    }

    private void OnDestroy()
    {
        // Leave the squad when killed, so it doesn't try to alert a destroyed guard
        if (post != null && post.Squad != null)
        {
            post.Squad.Leave(this);
        }
    }

    private void Update()
    {
        LookForPlayer();

        switch (CurrentState)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Investigate: UpdateInvestigate(); break;
            case State.Alert: UpdateAlert(); break;
            case State.Return: UpdateReturn(); break;
        }

        RecordTrail();

        vision.Facing = mover.Facing;
        vision.ConeColor = GetConeColor();
    }

    private void LookForPlayer()
    {
        Player player = GameManager.sharedInstance != null ? GameManager.sharedInstance.CurrentPlayer : null;
        canSeePlayer = player != null && vision.CanSee(player.transform.position);

        if (canSeePlayer)
        {
            lastKnownPlayerPosition = player.transform.position;
        }
    }

    // ---------- Patrol ----------

    private void EnterPatrol()
    {
        CurrentState = State.Patrol;
        waitTimer = 0f;
        homeTrail.Clear();
    }

    private void UpdatePatrol()
    {
        if (NoticePlayer())
        {
            return;
        }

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
                // Something is blocking the way (another guard, the player standing on the point,
                // a wall). Without this, two heavy guards pushing head-on would freeze forever.
                // Give up on this point and head for the next one instead.
                mover.Stop();
                AdvanceWaypoint();
            }
        }
        else
        {
            // Stationary: stand at the post (one patrol point) or the spawn position, facing the idle direction
            Vector2 standPosition = points.Length == 1 && points[0] != null ? (Vector2)points[0].position : homePosition;
            if (mover.MoveTowards(standPosition, patrolSpeed))
            {
                mover.TurnTowards(post.IdleFacing);
            }
        }
    }

    private void AdvanceWaypoint()
    {
        int count = post.PatrolPoints.Length;

        if (post.PingPong)
        {
            // Bounce back when the next step would go past either end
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

    // While calm (Patrol/Return): if the player is in view, stop, face them and fill the notice
    // meter. Returns true while busy noticing, so the caller skips its normal movement.
    private bool NoticePlayer()
    {
        if (!canSeePlayer)
        {
            // Meter drains at half the fill speed, so peeking in and out still adds up
            suspicion = Mathf.MoveTowards(suspicion, 0f, Time.deltaTime / (Mathf.Max(noticeTime, 0.01f) * 2f));
            return false;
        }

        mover.Stop();
        mover.TurnTowards(lastKnownPlayerPosition - mover.Position);

        suspicion += Time.deltaTime / Mathf.Max(noticeTime, 0.01f);
        if (suspicion >= 1f)
        {
            if (post.GuardReaction == GuardPost.Reaction.Alert)
            {
                EnterAlert(true);
            }
            else
            {
                EnterInvestigate(lastKnownPlayerPosition);
            }
        }
        return true;
    }

    // ---------- Investigate ----------

    private void EnterInvestigate(Vector2 position)
    {
        StartTrailIfLeavingPatrol();
        CurrentState = State.Investigate;
        investigateTarget = position;
        lookingAround = false;
        suspicion = 0f;     // Reused as the "escalate to Alert" meter while investigating
    }

    private void UpdateInvestigate()
    {
        if (canSeePlayer)
        {
            // Alert-type guards that spot the player again go straight back to chasing
            if (post.GuardReaction == GuardPost.Reaction.Alert)
            {
                EnterAlert(true);
                return;
            }

            suspicion += Time.deltaTime / Mathf.Max(escalateTime, 0.01f);
            if (post.EscalateToAlert && suspicion >= 1f)
            {
                EnterAlert(true);
                return;
            }

            // Follow the player's latest position
            investigateTarget = lastKnownPlayerPosition;
            lookingAround = false;
        }
        else
        {
            suspicion = Mathf.MoveTowards(suspicion, 0f, Time.deltaTime / Mathf.Max(escalateTime, 0.01f));
        }

        if (!lookingAround)
        {
            // Player in view and close: stand and stare instead of walking into them
            // (the guard is very heavy, so it would shove the player)
            Vector2 toPlayer = lastKnownPlayerPosition - mover.Position;
            if (canSeePlayer && toPlayer.magnitude <= engageDistance)
            {
                mover.Stop();
                mover.TurnTowards(toPlayer);
                return;
            }

            // Walk to the spot. If something blocks the way, look around from where we got stuck.
            if (mover.MoveTowards(investigateTarget, investigateSpeed) || mover.IsStuck)
            {
                mover.Stop();
                lookingAround = true;
                lookTimer = 0f;
                lookCenter = mover.Facing;
            }
            return;
        }

        // Look left and right around the direction we arrived in. Sin goes -1..1 smoothly,
        // so the facing swings back and forth by lookAroundAngle; one full swing every 2 seconds.
        lookTimer += Time.deltaTime;
        float swing = Mathf.Sin(lookTimer * Mathf.PI) * lookAroundAngle;
        mover.TurnTowards(Quaternion.Euler(0f, 0f, swing) * lookCenter);

        if (lookTimer >= lookAroundTime)
        {
            EnterReturn();
        }
    }

    // ---------- Alert ----------

    // notifySquad is false when the alert came FROM the squad, so guards don't keep re-alerting each other
    private void EnterAlert(bool notifySquad)
    {
        StartTrailIfLeavingPatrol();

        bool wasAlert = CurrentState == State.Alert;
        CurrentState = State.Alert;
        suspicion = 1f;

        if (notifySquad && !wasAlert)
        {
            TellSquad();
        }
    }

    private void UpdateAlert()
    {
        if (canSeePlayer)
        {
            // Keep the rest of the squad updated on where the player is
            squadUpdateTimer -= Time.deltaTime;
            if (squadUpdateTimer <= 0f)
            {
                TellSquad();
            }

            Vector2 toPlayer = lastKnownPlayerPosition - mover.Position;
            if (toPlayer.magnitude > engageDistance)
            {
                mover.MoveTowards(lastKnownPlayerPosition, chaseSpeed);
            }
            else
            {
                mover.Stop();
                mover.TurnTowards(toPlayer);
                // TODO: shoot at the player here once the weapon system is ready
            }
            return;
        }

        // Lost sight: run to where the player was last seen, then search there
        if (mover.MoveTowards(lastKnownPlayerPosition, chaseSpeed) || mover.IsStuck)
        {
            EnterInvestigate(lastKnownPlayerPosition);
        }
    }

    private void TellSquad()
    {
        squadUpdateTimer = squadUpdateInterval;
        if (post.Squad != null)
        {
            post.Squad.RaiseAlert(lastKnownPlayerPosition, this);
        }
    }

    // ISquadMember: another member of our squad saw the player
    public void OnSquadAlert(Vector2 playerPosition)
    {
        // If we can see the player ourselves, our own information is better
        if (!canSeePlayer)
        {
            lastKnownPlayerPosition = playerPosition;
        }
        EnterAlert(false);
    }

    // ---------- Return ----------

    private void EnterReturn()
    {
        CurrentState = State.Return;
        suspicion = 0f;
    }

    private void UpdateReturn()
    {
        if (NoticePlayer())
        {
            return;
        }

        if (homeTrail.Count == 0)
        {
            EnterPatrol();
            return;
        }

        // Shortcut: head for the earliest breadcrumb we can walk straight to, skipping any
        // detours (e.g. circling around while chasing). homeTrail[0] is where we left the patrol.
        int nextIndex = homeTrail.Count - 1;
        for (int i = 0; i < homeTrail.Count - 1; i++)
        {
            if (mover.IsPathClear(homeTrail[i]))
            {
                nextIndex = i;
                break;
            }
        }
        // Forget everything after the breadcrumb we're heading to
        homeTrail.RemoveRange(nextIndex + 1, homeTrail.Count - nextIndex - 1);

        if (mover.MoveTowards(homeTrail[nextIndex], patrolSpeed) || mover.IsStuck)
        {
            homeTrail.RemoveAt(nextIndex);
        }
    }

    // ---------- Trail ----------

    private void StartTrailIfLeavingPatrol()
    {
        if (CurrentState == State.Patrol)
        {
            homeTrail.Clear();
            homeTrail.Add(mover.Position);
        }
    }

    private void RecordTrail()
    {
        // Only record on the way out (Investigate/Alert), not while walking back
        if (CurrentState == State.Patrol || CurrentState == State.Return || homeTrail.Count == 0)
        {
            return;
        }

        if (Vector2.Distance(mover.Position, homeTrail[homeTrail.Count - 1]) >= trailSpacing)
        {
            homeTrail.Add(mover.Position);
        }
    }

    // ---------- Visuals ----------

    private Color GetConeColor()
    {
        switch (CurrentState)
        {
            case State.Alert:
                return alertColor;
            case State.Investigate:
                return Color.Lerp(investigateColor, alertColor, suspicion);
            default:
                return Color.Lerp(calmColor, investigateColor, suspicion);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        // Last known player position
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(lastKnownPlayerPosition, 0.3f);

        // The breadcrumb trail home
        Gizmos.color = Color.green;
        for (int i = 1; i < homeTrail.Count; i++)
        {
            Gizmos.DrawLine(homeTrail[i - 1], homeTrail[i]);
        }
    }
}
