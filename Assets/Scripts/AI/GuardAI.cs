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
    [Tooltip("Seconds the player must stay in view before a guard that lost them during a chase starts chasing again. " +
             "Much shorter than escalateTime: the guard already knows who it's looking for.")]
    [SerializeField] private float reacquireTime = 0.15f;
    [Tooltip("While investigating or on Alert, the guard notices a player this close in ANY direction (walls still block it).")]
    [SerializeField] private float closeSenseRadius = 1.5f;
    [Tooltip("Seconds after losing sight during a chase that the guard keeps following the player's real position.")]
    [SerializeField] private float chaseMemoryTime = 1f;
    [Tooltip("While on Alert, how often (seconds) to update the squad with the player's position.")]
    [SerializeField] private float squadUpdateInterval = 0.5f;

    [Header("Alert")]
    [Tooltip("Preferred distance from the player: investigating guards stop here, shooting guards line up about this far away.")]
    [SerializeField] private float engageDistance = 3.5f;
    [Tooltip("Once stopped, the guard only moves again when the player is this much further than engageDistance. Stops stuttering.")]
    [SerializeField] private float engageBuffer = 1f;

    [Header("Shooting")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private float fireInterval = 0.8f;     // Seconds between shots
    [SerializeField] private float firstShotDelay = 0.4f;   // Grace period after the guard goes on Alert
    [SerializeField] private float shootRange = 6f;         // Won't fire at a player further than this
    [SerializeField] private float minShootDistance = 1.5f; // Closest a guard will try to line up from
    [Tooltip("How far off the guard's row/column the player can be and still get shot. About half the player's width.")]
    [SerializeField] private float alignTolerance = 0.35f;
    [Tooltip("Where bullets appear, relative to the guard's position (the middle of the sprite).")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.1f);
    [SerializeField] private float muzzleForward = 0.5f;    // How far in front of the guard bullets appear

    [Header("Investigate")]
    [SerializeField] private float lookAroundTime = 4f;     // Seconds spent looking around at the spot
    [SerializeField] private float lookStepTime = 1f;       // Seconds facing each direction while looking around

    [Header("Return")]
    [Tooltip("Distance between remembered points on the way out, used to walk back the same way.")]
    [SerializeField] private float trailSpacing = 0.5f;

    [Header("Cone colors")]
    [SerializeField] private Color calmColor = new Color(1f, 1f, 0.4f, 0.25f);
    [SerializeField] private Color investigateColor = new Color(1f, 0.55f, 0f, 0.35f);
    [SerializeField] private Color alertColor = new Color(1f, 0.1f, 0.1f, 0.4f);

    [Header("State icons (child sprites above the guard's head)")]
    [Tooltip("Shown while investigating. If empty, uses a child object named \"Investigate\".")]
    [SerializeField] private SpriteRenderer investigateIcon;
    [Tooltip("Shown while on Alert. If empty, uses a child object named \"Alert\".")]
    [SerializeField] private SpriteRenderer alertIcon;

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
    private float timeSinceSeen;
    private bool holdingPosition;       // Standing at engage distance (see ShouldHoldPosition)

    // The player's position is at their feet; this is the offset to the middle of their body,
    // which is what the guard aims at.
    private Vector2 playerAimOffset;
    private Player cachedPlayer;
    private float fireTimer;
    private bool lockedOn;              // In a firing position (see IsInFiringPosition)
    private Vector2 lastKnownPlayerPosition;
    private float suspicion;            // 0..1 "notice meter"
    private float squadUpdateTimer;

    // True while investigating after losing the player in a chase. Such a guard is already on edge,
    // so it goes back to chasing after only reacquireTime (instead of escalateTime), and does so
    // even if its post has escalateToAlert turned off.
    private bool searchingAfterChase;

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

        // Fallback if the Inspector slots weren't filled: look for the children by name
        if (investigateIcon == null)
        {
            investigateIcon = FindChildSprite("Investigate");
        }
        if (alertIcon == null)
        {
            alertIcon = FindChildSprite("Alert");
        }
    }

    private SpriteRenderer FindChildSprite(string childName)
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<SpriteRenderer>() : null;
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
        UpdateStateIcons();
    }

    private void LookForPlayer()
    {
        Player player = GameManager.sharedInstance != null ? GameManager.sharedInstance.CurrentPlayer : null;
        if (player == null)
        {
            canSeePlayer = false;
            return;
        }

        // A dead player is no longer a threat: guards stop "seeing" them, and a chasing guard
        // goes to check the body (Investigate), looks around, then walks back to its post
        if (player.IsDead)
        {
            canSeePlayer = false;
            if (CurrentState == State.Alert)
            {
                EnterInvestigate(lastKnownPlayerPosition);
            }
            return;
        }

        Vector2 playerPosition = player.transform.position;
        canSeePlayer = vision.CanSee(playerPosition);

        if (player != cachedPlayer)
        {
            cachedPlayer = player;
            playerAimOffset = GetBodyCenter(player) - playerPosition;
        }

        // A suspicious guard also notices a player right next to it, whichever way it faces.
        // Calm guards don't, so sneaking up behind a patrolling guard still works.
        if (!canSeePlayer && CurrentState != State.Patrol && CurrentState != State.Return)
        {
            canSeePlayer = vision.CanSeeNearby(playerPosition, closeSenseRadius);
        }

        if (canSeePlayer)
        {
            lastKnownPlayerPosition = playerPosition;
            timeSinceSeen = 0f;
            return;
        }

        timeSinceSeen += Time.deltaTime;
        holdingPosition = false;

        // Chase memory: for a moment after losing sight, a chasing guard still "knows" where the
        // player went (like hearing their footsteps), so a quick sidestep or corner doesn't
        // shake it off. After chaseMemoryTime it only has the last spot it actually saw.
        if (CurrentState == State.Alert && timeSinceSeen <= chaseMemoryTime)
        {
            lastKnownPlayerPosition = playerPosition;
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
        // Must be checked before CurrentState is changed below
        searchingAfterChase = CurrentState == State.Alert;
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

            float timeToAlert = searchingAfterChase ? reacquireTime : escalateTime;
            suspicion += Time.deltaTime / Mathf.Max(timeToAlert, 0.01f);
            if ((post.EscalateToAlert || searchingAfterChase) && suspicion >= 1f)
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
            if (canSeePlayer && ShouldHoldPosition(toPlayer.magnitude))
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

        // Look around in the 4 sprite directions: ahead, left, ahead, right, ahead...
        // Each step lasts lookStepTime. Dividing the timer by the step time and taking the
        // remainder (% 4) gives which of the 4 steps we're on.
        lookTimer += Time.deltaTime;
        int step = (int)(lookTimer / Mathf.Max(lookStepTime, 0.01f)) % 4;
        float turn = step == 1 ? 90f : step == 3 ? -90f : 0f;
        mover.TurnTowards(Quaternion.Euler(0f, 0f, turn) * lookCenter);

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

        if (!wasAlert)
        {
            fireTimer = firstShotDelay;
            lockedOn = false;
        }

        if (notifySquad && !wasAlert)
        {
            TellSquad();
        }
    }

    private void UpdateAlert()
    {
        fireTimer -= Time.deltaTime;

        // Also keep repositioning during the chase-memory moment after losing sight: walking
        // sideways to line up a shot turns the cone away from the player, and that shouldn't
        // make the guard forget them. It only fires while it can actually see them, though.
        if (canSeePlayer || timeSinceSeen <= chaseMemoryTime)
        {
            if (canSeePlayer)
            {
                // Keep the rest of the squad updated on where the player is
                squadUpdateTimer -= Time.deltaTime;
                if (squadUpdateTimer <= 0f)
                {
                    TellSquad();
                }
            }

            // Guards can only shoot straight up/down/left/right (the 4 sprite directions), so they
            // need to be in the same row or column as the player with nothing in between.
            // In position: stand still and fire. Otherwise: walk to the best spot to shoot from.
            Vector2 toTarget = PlayerAimPoint - MuzzleBase;
            if (IsInFiringPosition(toTarget))
            {
                mover.Stop();
                mover.SetFacing(toTarget);
                if (canSeePlayer)
                {
                    TryShoot();
                }
            }
            else
            {
                mover.MoveTowards(FindFiringSpot(), chaseSpeed);
            }
            return;
        }

        lockedOn = false;

        // Lost sight: run to where the player was last seen, then search there
        if (mover.MoveTowards(lastKnownPlayerPosition, chaseSpeed) || mover.IsStuck)
        {
            EnterInvestigate(lastKnownPlayerPosition);
        }
    }

    // ---------- Shooting ----------

    // Where the guard aims: the middle of the player's body at their last known position
    private Vector2 PlayerAimPoint => lastKnownPlayerPosition + playerAimOffset;

    // The muzzle position before it's pushed forward in the facing direction
    private Vector2 MuzzleBase => mover.Position + muzzleOffset;

    // Can the guard hit the player by shooting straight along one of the 4 directions right now?
    private bool IsInFiringPosition(Vector2 toTarget)
    {
        Vector2 axis = EnemyMover.ToCardinal(toTarget);
        // 'along' = distance in the shooting direction; 'across' = how far the player is off that line.
        // (Dot product projects onto the axis; for a 4-way axis, 'across' is just the other coordinate.)
        float along = Vector2.Dot(toTarget, axis);
        float across = Mathf.Abs(axis.x != 0f ? toTarget.y : toTarget.x);

        // Once lined up, allow a bit more drift before giving up the position, so a player
        // wiggling on the edge doesn't make the guard stop-start (same idea as engageBuffer)
        float tolerance = lockedOn ? alignTolerance * 1.75f : alignTolerance;

        lockedOn = along <= shootRange && across <= tolerance &&
                   Obstacles.HasLineOfSight(MuzzleBase, MuzzleBase + axis * along, ~0, transform);
        return lockedOn;
    }

    // Picks a spot in the player's row or column, with a clear line to them, that's quickest to reach.
    // Candidates: stay on our side of the player at our current distance (clamped to a sensible
    // range), or line up at engageDistance on any of the 4 sides.
    private Vector2 FindFiringSpot()
    {
        Vector2 target = PlayerAimPoint;
        Vector2 offsetFromTarget = MuzzleBase - target;

        float dx = Mathf.Abs(offsetFromTarget.x);
        float dy = Mathf.Abs(offsetFromTarget.y);
        float sideX = offsetFromTarget.x >= 0f ? 1f : -1f;
        float sideY = offsetFromTarget.y >= 0f ? 1f : -1f;

        firingCandidates[0] = target + new Vector2(sideX * Mathf.Clamp(dx, minShootDistance, engageDistance), 0f);
        firingCandidates[1] = target + new Vector2(0f, sideY * Mathf.Clamp(dy, minShootDistance, engageDistance));
        firingCandidates[2] = target + Vector2.right * engageDistance;
        firingCandidates[3] = target + Vector2.left * engageDistance;
        firingCandidates[4] = target + Vector2.up * engageDistance;
        firingCandidates[5] = target + Vector2.down * engageDistance;

        Vector2 best = lastKnownPlayerPosition;     // Nothing works: just close in on the player
        float bestDistance = float.MaxValue;

        for (int i = 0; i < firingCandidates.Length; i++)
        {
            Vector2 muzzle = firingCandidates[i];
            float distance = (muzzle - MuzzleBase).sqrMagnitude;
            if (distance < bestDistance && Obstacles.HasLineOfSight(muzzle, target, ~0, transform))
            {
                bestDistance = distance;
                best = muzzle - muzzleOffset;   // Convert from muzzle position back to guard position
            }
        }
        return best;
    }

    private readonly Vector2[] firingCandidates = new Vector2[6];

    private void TryShoot()
    {
        if (fireTimer > 0f || bulletPrefab == null)
        {
            return;
        }
        fireTimer = fireInterval;

        Vector2 direction = mover.Facing;
        Vector2 spawn = MuzzleBase + direction * muzzleForward;
        Bullet bullet = Instantiate(bulletPrefab, spawn, Quaternion.identity);
        bullet.Launch(direction, transform);
    }

    // Middle of everything the player is made of (feet collider + body hitbox)
    private static Vector2 GetBodyCenter(Player player)
    {
        Collider2D[] colliders = player.GetComponentsInChildren<Collider2D>();
        if (colliders.Length == 0)
        {
            return player.transform.position;
        }

        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++)
        {
            bounds.Encapsulate(colliders[i].bounds);
        }
        return bounds.center;
    }

    // Should the guard stand still (true) or keep closing in (false)?
    // Uses two distances instead of one to stop stuttering: with a single cut-off, a guard right
    // at the line would stop, the player would drift a hair further, the guard would step, stop,
    // step... every frame. Now it stops at engageDistance but only starts moving again once the
    // player is engageBuffer further away, so tiny movements don't flip it back and forth.
    private bool ShouldHoldPosition(float distanceToPlayer)
    {
        if (holdingPosition)
        {
            holdingPosition = distanceToPlayer <= engageDistance + engageBuffer;
        }
        else
        {
            holdingPosition = distanceToPlayer <= engageDistance;
        }
        return holdingPosition;
    }

    private void TellSquad()
    {
        squadUpdateTimer = squadUpdateInterval;
        if (post.Squad != null)
        {
            post.Squad.RaiseAlert(lastKnownPlayerPosition, this);
        }
    }

    // Called by Enemy when this guard is hit (and survives). It didn't necessarily see the
    // shooter, but darts come from the player, so it goes on Alert toward them and tells its squad.
    public void OnDamaged()
    {
        Player player = GameManager.sharedInstance != null ? GameManager.sharedInstance.CurrentPlayer : null;
        if (!enabled || player == null || player.IsDead)
        {
            return;
        }

        lastKnownPlayerPosition = player.transform.position;
        // Treat it like a fresh sighting, so chase memory tracks the player for a moment
        // even if they're out of view (e.g. shooting from behind)
        timeSinceSeen = 0f;
        mover.SetFacing(lastKnownPlayerPosition - (Vector2)transform.position);
        EnterAlert(true);
    }

    // A dead guard's AI is switched off (enabled = false). Hide the ?/! icons, which
    // would otherwise stay frozen showing whatever state it died in.
    private void OnDisable()
    {
        if (investigateIcon != null)
        {
            investigateIcon.enabled = false;
        }
        if (alertIcon != null)
        {
            alertIcon.enabled = false;
        }
    }

    // ISquadMember: another member of our squad saw the player
    public void OnSquadAlert(Vector2 playerPosition)
    {
        // A dead guard (AI switched off) stays in the squad list but ignores alerts
        if (!enabled)
        {
            return;
        }

        // Ignore late alerts about a player who has already died
        Player player = GameManager.sharedInstance != null ? GameManager.sharedInstance.CurrentPlayer : null;
        if (player != null && player.IsDead)
        {
            return;
        }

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

    // Only the renderer is switched, not the GameObject, so the icons stay in place in the
    // hierarchy. Both start disabled on the prefab.
    private void UpdateStateIcons()
    {
        if (investigateIcon != null)
        {
            investigateIcon.enabled = CurrentState == State.Investigate;
        }
        if (alertIcon != null)
        {
            alertIcon.enabled = CurrentState == State.Alert;
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Close-sense radius (only active while investigating / on Alert)
        Gizmos.color = new Color(1f, 0.55f, 0f);
        Gizmos.DrawWireSphere(transform.position, closeSenseRadius);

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
