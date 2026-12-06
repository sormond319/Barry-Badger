using UnityEngine;

// Per-guard placement settings: patrol route, reaction and squad.
//
// Put this on a SpawnPoint that spawns a Guard (or on a Guard placed directly in the scene).
// Why it's separate from GuardAI: guards are spawned from one shared prefab, and a prefab can't
// hold references to scene objects like waypoints or squads. The spawn point lives in the scene,
// so it holds them and hands them to the guard it spawns.
public class GuardPost : MonoBehaviour
{
    public enum Reaction
    {
        Investigate,    // Walk to where the player was seen and look around
        Alert           // Chase the player (and later shoot); alerts the squad
    }

    [Tooltip("Leave empty for a stationary guard. 2 or more points = patrol between them.")]
    [SerializeField] private Transform[] patrolPoints = new Transform[0];

    [Tooltip("On: A > B > C > B > A. Off: A > B > C > A.")]
    [SerializeField] private bool pingPong = true;

    [SerializeField] private float waitAtPoint = 1.5f;      // Seconds to pause at each patrol point

    [Tooltip("Direction a stationary guard faces while idle.")]
    [SerializeField] private Vector2 idleFacing = Vector2.down;

    [Tooltip("What the guard does when it spots the player.")]
    [SerializeField] private Reaction reaction = Reaction.Investigate;

    [Tooltip("If an investigating guard keeps the player in sight, it goes on Alert.")]
    [SerializeField] private bool escalateToAlert = true;

    [Tooltip("Optional. Every guard in the same squad goes on Alert when one does.")]
    [SerializeField] private Squad squad;

    public Transform[] PatrolPoints => patrolPoints;
    public bool PingPong => pingPong;
    public float WaitAtPoint => waitAtPoint;
    public Vector2 IdleFacing => idleFacing.sqrMagnitude > 0.0001f ? idleFacing.normalized : Vector2.down;
    public Reaction GuardReaction => reaction;
    public bool EscalateToAlert => escalateToAlert;
    public Squad Squad => squad;

    // Draw the route, the idle facing and a line to the squad when this object is selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null)
            {
                continue;
            }

            Gizmos.DrawWireSphere(patrolPoints[i].position, 0.2f);

            int next = i + 1;
            if (next < patrolPoints.Length && patrolPoints[next] != null)
            {
                Gizmos.DrawLine(patrolPoints[i].position, patrolPoints[next].position);
            }
        }

        // Close the loop when not ping-ponging
        if (!pingPong && patrolPoints.Length > 2 && patrolPoints[0] != null && patrolPoints[patrolPoints.Length - 1] != null)
        {
            Gizmos.DrawLine(patrolPoints[patrolPoints.Length - 1].position, patrolPoints[0].position);
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + (Vector3)IdleFacing);

        if (squad != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(transform.position, squad.transform.position);
        }
    }
}
