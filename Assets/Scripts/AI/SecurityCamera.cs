using UnityEngine;

// A wall-mounted security camera. If it sees the player it raises the alarm straight away:
// every guard in its Squad goes on Alert and heads for the player.
//
// Hierarchy (see the SecurityCamera prefab):
//   SecurityCamera   <- this script + the base sprite (the wall mount)
//     Pivot          <- the hinge; this is what rotates
//       Head         <- the camera body sprite
//       Lens         <- VisionCone, at the tip of the head so the cone starts at the lens
//
// Angles are in degrees, measured like a clock hand going anticlockwise from "right":
//   0 = right, 90 = up, 180 = left, 270 = down.
public class SecurityCamera : MonoBehaviour, ISquadMember
{
    [Header("Parts")]
    [SerializeField] private Transform pivot;       // Rotates to aim the head
    [SerializeField] private VisionCone vision;     // On the Lens

    [Header("Aim")]
    [Tooltip("Direction the camera points (degrees): 0 = right, 90 = up, 180 = left, 270 = down. " +
             "For a sweeping camera this is the middle of the sweep.")]
    [SerializeField] private float centerAngle = 270f;

    [Tooltip("Off = stationary camera. On = swings back and forth across sweepRange.")]
    [SerializeField] private bool sweeps = false;
    [SerializeField, Range(10f, 360f)] private float sweepRange = 180f;  // Total swing, centred on centerAngle
    [SerializeField] private float sweepSpeed = 30f;      // Degrees per second
    [SerializeField] private float pauseAtEnds = 1f;      // Seconds to hold at each end of the swing

    [Header("Alarm")]
    [Tooltip("Seconds the player must be in view before the alarm goes off. 0 = instantly.")]
    [SerializeField] private float spotTime = 0f;
    [Tooltip("While the player stays in view, re-send their position to the guards this often (seconds).")]
    [SerializeField] private float alertInterval = 0.5f;
    [Tooltip("A sweeping camera that spots the player turns to follow them (within its sweep range) at this speed.")]
    [SerializeField] private float trackSpeed = 90f;
    [Tooltip("After losing the player, seconds before a sweeping camera starts sweeping again.")]
    [SerializeField] private float resumeDelay = 2f;

    [Tooltip("Guards and dogs in this squad are alerted. If empty, every enemy within alertRadius is alerted instead.")]
    [SerializeField] private Squad squad;
    [SerializeField] private float alertRadius = 15f;

    [Header("Cone colors")]
    [SerializeField] private Color calmColor = new Color(0.4f, 0.8f, 1f, 0.25f);
    [SerializeField] private Color alertColor = new Color(1f, 0.1f, 0.1f, 0.45f);

    // Current aim, as an offset from centerAngle (so the sweep is just -half..+half)
    private float offset;
    private float sweepDirection = 1f;
    private float pauseTimer;

    private float spotTimer;
    private float alertTimer;
    private float resumeTimer;
    private bool canSeePlayer;

    private float HalfRange => sweepRange * 0.5f;

    private void Start()
    {
        if (squad != null)
        {
            squad.Join(this);
        }
        ApplyAim();
    }

    private void OnDestroy()
    {
        if (squad != null)
        {
            squad.Leave(this);
        }
    }

    private void Update()
    {
        if (vision == null || pivot == null)
        {
            return;
        }

        Player player = GameManager.GetPlayer();
        // A dead (or escaping) player doesn't set off the alarm
        canSeePlayer = player != null && !player.IsFrozen && vision.CanSee(player.transform.position);

        if (canSeePlayer)
        {
            spotTimer += Time.deltaTime;
            resumeTimer = resumeDelay;

            if (spotTimer >= spotTime)
            {
                // Alert straight away, then keep the guards updated while the player is in view
                alertTimer -= Time.deltaTime;
                if (alertTimer <= 0f)
                {
                    alertTimer = alertInterval;
                    RaiseAlarm(player.transform.position);
                }
            }

            if (sweeps)
            {
                TrackPlayer(player.transform.position);
            }
        }
        else
        {
            spotTimer = 0f;
            alertTimer = 0f;    // So the alarm fires immediately the next time it spots the player

            if (sweeps)
            {
                // Hold where the player was last seen for a moment, then carry on sweeping
                resumeTimer -= Time.deltaTime;
                if (resumeTimer <= 0f)
                {
                    Sweep();
                }
            }
        }

        ApplyAim();
        vision.ConeColor = canSeePlayer && spotTimer >= spotTime ? alertColor : calmColor;
    }

    private void Sweep()
    {
        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.deltaTime;
            return;
        }

        offset += sweepDirection * sweepSpeed * Time.deltaTime;

        // Reached an end: clamp, flip direction, and pause there
        if (Mathf.Abs(offset) >= HalfRange)
        {
            offset = Mathf.Clamp(offset, -HalfRange, HalfRange);
            sweepDirection = -sweepDirection;
            pauseTimer = pauseAtEnds;
        }
    }

    // Turn toward the player, but never past the ends of the sweep (it's still bolted to the wall)
    private void TrackPlayer(Vector2 playerPosition)
    {
        Vector2 toPlayer = playerPosition - (Vector2)pivot.position;
        float playerAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
        // DeltaAngle gives the shortest signed difference (-180..180), handling the wrap at 360
        float wantedOffset = Mathf.Clamp(Mathf.DeltaAngle(centerAngle, playerAngle), -HalfRange, HalfRange);
        offset = Mathf.MoveTowards(offset, wantedOffset, trackSpeed * Time.deltaTime);
    }

    // Rotate the pivot and tell the VisionCone which way it's looking
    private void ApplyAim()
    {
        float angle = centerAngle + offset;

        // The head sprite is drawn pointing down (-90 degrees), so rotate by the difference
        if (pivot != null)
        {
            pivot.localRotation = Quaternion.Euler(0f, 0f, angle + 90f);
        }

        if (vision != null)
        {
            float radians = angle * Mathf.Deg2Rad;
            vision.Facing = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }
    }

    private void RaiseAlarm(Vector2 playerPosition)
    {
        if (squad != null)
        {
            squad.RaiseAlert(playerPosition, this);
            return;
        }

        // No squad: alert every enemy (guards and dogs) close enough to hear the alarm.
        // Dead enemies ignore it themselves (their brain is switched off).
        foreach (Enemy enemy in FindObjectsByType<Enemy>())
        {
            if (Vector2.Distance(enemy.transform.position, transform.position) <= alertRadius &&
                enemy.TryGetComponent(out IEnemyBrain brain))
            {
                brain.OnSquadAlert(playerPosition);
            }
        }
    }

    // ISquadMember: another squad member spotted the player. Cameras don't move to help, so
    // there's nothing to do; being in the squad is just so the camera can alert the guards.
    public void OnSquadAlert(Vector2 playerPosition)
    {
    }

    // Runs in the Editor whenever a value is changed in the Inspector, so the head turns to
    // show the new centerAngle without pressing Play
    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            offset = 0f;
            ApplyAim();
        }
    }

    // Show the sweep range (cyan) and the alert radius (red, only used without a squad)
    private void OnDrawGizmosSelected()
    {
        if (pivot == null)
        {
            return;
        }

        Vector3 origin = pivot.position;
        float range = vision != null ? vision.Range : 6f;

        Gizmos.color = Color.cyan;
        if (sweeps)
        {
            DrawRay(origin, centerAngle - HalfRange, range);
            DrawRay(origin, centerAngle + HalfRange, range);
        }
        Gizmos.color = Color.yellow;
        DrawRay(origin, centerAngle, range);

        if (squad == null)
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, alertRadius);
        }
    }

    private static void DrawRay(Vector3 origin, float angle, float length)
    {
        float radians = angle * Mathf.Deg2Rad;
        Gizmos.DrawLine(origin, origin + new Vector3(Mathf.Cos(radians), Mathf.Sin(radians)) * length);
    }
}
