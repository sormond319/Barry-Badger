using UnityEngine;

// Picks the right walk/idle animation from how the enemy is moving.
// Uses the same "AnimationState" int parameter and numbering as the Player's animator.
// Reusable for the dog: give its controller the same parameter and states.
[RequireComponent(typeof(EnemyMover))]
[RequireComponent(typeof(Animator))]
public class EnemyAnimator : MonoBehaviour
{
    // Values must match the transition conditions in the Animator Controller
    private enum AnimState
    {
        WalkEast = 1,
        WalkSouth = 2,
        WalkWest = 3,
        WalkNorth = 4,
        Idle = 5
    }

    [SerializeField] private float minWalkSpeed = 0.1f;   // Slower than this counts as standing still

    // Animator.StringToHash turns the name into a number once, so Unity doesn't
    // have to look up the string every frame
    private static readonly int AnimationStateParam = Animator.StringToHash("AnimationState");

    private EnemyMover mover;
    private Animator animator;

    private void Awake()
    {
        mover = GetComponent<EnemyMover>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        Vector2 velocity = mover.Velocity;
        AnimState state;

        if (velocity.magnitude < minWalkSpeed)
        {
            state = AnimState.Idle;
        }
        // Only 4 directions of art, so pick whichever axis the enemy is moving along most
        else if (Mathf.Abs(velocity.x) > Mathf.Abs(velocity.y))
        {
            state = velocity.x > 0 ? AnimState.WalkEast : AnimState.WalkWest;
        }
        else
        {
            state = velocity.y > 0 ? AnimState.WalkNorth : AnimState.WalkSouth;
        }

        animator.SetInteger(AnimationStateParam, (int)state);    }
}
