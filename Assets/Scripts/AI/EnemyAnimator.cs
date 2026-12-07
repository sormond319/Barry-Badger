using UnityEngine;

// Picks the right walk/idle animation from how the enemy is moving and which way it faces.
// Uses the same "AnimationState" int parameter as the Player's animator.
// Reusable for the dog: give its controller the same parameter and states.
[RequireComponent(typeof(EnemyMover))]
[RequireComponent(typeof(Animator))]
public class EnemyAnimator : MonoBehaviour
{
    // Values must match the transition conditions in the Animator Controller
    // (Any State -> state, condition "AnimationState Equals N").
    // Each idle is its walk value + 4. IdleEast (5) is also the old single "Idle", so controllers
    // with only one idle state (the dog's) keep working.
    private enum AnimState
    {
        WalkEast = 1,
        WalkSouth = 2,
        WalkWest = 3,
        WalkNorth = 4,
        IdleEast = 5,
        IdleSouth = 6,
        IdleWest = 7,
        IdleNorth = 8
    }

    [SerializeField] private float minWalkSpeed = 0.1f;   // Slower than this counts as standing still

    [Tooltip("Turn on if the Animator Controller has idle states for all 4 directions (6-8). " +
             "Off = always use the single idle (5), e.g. the dog.")]
    [SerializeField] private bool directionalIdles = false;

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
        bool walking = mover.Velocity.magnitude >= minWalkSpeed;

        // The sprite direction comes from Facing (not velocity), the same value the VisionCone
        // uses, so the cone always points the way the sprite is looking. Facing is always one of
        // the 4 directions (EnemyMover snaps it), so exact comparisons are safe here.
        Vector2 facing = mover.Facing;
        AnimState state;

        if (walking)
        {
            if (facing == Vector2.right) state = AnimState.WalkEast;
            else if (facing == Vector2.left) state = AnimState.WalkWest;
            else if (facing == Vector2.up) state = AnimState.WalkNorth;
            else state = AnimState.WalkSouth;
        }
        else if (!directionalIdles)
        {
            state = AnimState.IdleEast;
        }
        else
        {
            if (facing == Vector2.right) state = AnimState.IdleEast;
            else if (facing == Vector2.left) state = AnimState.IdleWest;
            else if (facing == Vector2.up) state = AnimState.IdleNorth;
            else state = AnimState.IdleSouth;
        }

        animator.SetInteger(AnimationStateParam, (int)state);
    }
}
