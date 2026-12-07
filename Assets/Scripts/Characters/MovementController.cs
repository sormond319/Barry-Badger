using UnityEngine;
using UnityEngine.InputSystem;

public class MovementController : MonoBehaviour
{
    private InputSystem_Actions controls;  // The generated class from your Input Action asset
    private Vector2 movement;       // Variable to store 2D (X and Ymovement input
    private Rigidbody2D rb2D;       // Reference to the Rigidbody2D component for physics-based movement
    private Animator animator;       // Reference to the Animator component for handling animations

    // used to refer to the animation parameter that will be updated
    // use a variable to refer to this instead of hard-coding this name each time it's needed
    private string animationState = "AnimationState";

    [SerializeField] private float movementSpeed = 3f;      // Speed at which the player moves


    // enumerated constants to correspond to the values assigned to the animations
    enum CharStates
    {
        walkEast = 1,
        walkSouth = 2,
        walkWest = 3,
        walkNorth = 4,
        idleSouth = 5,    
        aimEast = 6,
        aimSouth = 7,
        aimWest = 8,
        aimNorth = 9,
    }


    // Runs once when the script instance is being loaded.
    private void Awake()
    {
        // Get references to the global InputActions object
        controls = new InputSystem_Actions();
        // Get reference to the Rigidbody2D and Animator components attached to the same GameObject as this script
        // so we don't have to call GetComponent every time we want to use them, which is more efficient
        rb2D = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }


    // Runs every time the object becomes active (is enabled) in the scene
    private void OnEnable()
    {
        // Always enable your controls when the object becomes active
        controls.Enable();
    }


    // Runs every time the object becomes inactive (is disabled) in the scene
    private void OnDisable()
    {
        // Disable controls when inactive to save resources and prevent stuck inputs
        controls.Disable();
    }


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }


    // Update is called once per frame
    void Update()
    {
        // update the animation state machine
        UpdateState();
    }


    // FixedUpdate is called at a fixed interval and is independent of frame rate. It is used for physics calculations
    private void FixedUpdate()
    {
        MoveCharacter();
    }

    private CharStates lastWalk = CharStates.aimSouth; // Default to walkSouth

    private void UpdateState()
    {
        CharStates newState;

        // determine if GetAxisRaw returns -1, 0 or 1, and which axis
        // and change the state of the specified animation parameter accordingly
        if (movement.x > 0) newState = CharStates.walkEast;
        else if (movement.x < 0) newState = CharStates.walkWest;
        else if (movement.y > 0) newState = CharStates.walkNorth;
        else if (movement.y < 0) newState = CharStates.walkSouth;
        else newState = IdleFor(lastWalk);   // not moving: face the last direction

        // only remember actual walking states, never idles
        if (newState != IdleFor(lastWalk))
            lastWalk = newState;

        animator.SetInteger(animationState, (int)newState);
    }

    // maps each walk direction to its matching idle
    private CharStates IdleFor(CharStates walk)
    {
        return walk switch
        {
            CharStates.walkNorth => CharStates.aimNorth,
            CharStates.walkEast => CharStates.aimEast,
            CharStates.walkWest => CharStates.aimWest,
            _ => CharStates.aimSouth   // walkSouth or anything else
        };
    }

    private void MoveCharacter()
    {
        // Read the Vector2 value directly from your "Move" action.
        // Returns a 2D vector { x, y } with values:
        //         1 = right key or "d" (up key or "w")
        //        -1 = left key or "a"  (down key or "s")
        //         0 = no key pressed
        movement = controls.Player.Move.ReadValue<Vector2>();

        // If you want to see the movement input in the console for debugging purposes, you can uncomment the following line:
        // Debug.Log($"Movement Input: {movement}");

        // Keeps player moving at the same rate of speed diagonally
        movement.Normalize();

        // Set velocity of RigidBody2D and move it
        //rb2D.linearVelocity = movement * movementSpeed;
        rb2D.MovePosition(rb2D.position + movement * movementSpeed * Time.fixedDeltaTime);
    }
}
