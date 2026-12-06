using UnityEngine;
using Unity.Cinemachine;

// Runs before other scripts so the player exists by the time enemies look for it in their Start()
[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    // Reference to the spawn point designed for the player
    // Needed so the player can be re-spawned when they die
    public SpawnPoint playerSpawnPoint;

    // Parent object whose child SpawnPoints spawn one enemy each when the level starts.
    // Using a parent (instead of a list of references) means you can add a new enemy spawn
    // just by dropping another SpawnPoint under it in the Hierarchy - no Inspector wiring needed.
    public Transform enemySpawnsParent;

    // Reference to the Cinemachine camera in the scene, which will follow the player
    public CinemachineCamera virtualCamera;

    // The player currently in the scene (null until spawned)
    public Player CurrentPlayer { get; private set; }

    // A variable used to access the singleton object
    public static GameManager sharedInstance = null;

    // Ensure only a single instance of the GameManager exists
    // It's possible to get multiple instances if multiple copies of the GameManager exist in the Hierarchy
    // or if multiple copies are programmatically instantiated
    private void Awake()
    {
        if (sharedInstance != null && sharedInstance != this)
        {
            Destroy(gameObject);
            return;
        }

        sharedInstance = this;
    }

    // Clear the static reference when this object is destroyed (e.g. on scene change)
    private void OnDestroy()
    {
        if (sharedInstance == this)
        {
            sharedInstance = null;
        }
    }

    // Start is called before the first frame update
    private void Start()
    {
        SetupScene();
    }

    public void SetupScene()
    {
        // Player first, so enemies can find GameManager.CurrentPlayer in their own Start()
        SpawnPlayer();
        SpawnEnemies();
    }

    // Spawn one enemy at every SpawnPoint under enemySpawnsParent
    public void SpawnEnemies()
    {
        if (enemySpawnsParent == null)
        {
            Debug.LogWarning("GameManager: no Enemy Spawns Parent assigned, no enemies spawned.");
            return;
        }

        // GetComponentsInChildren also searches nested children; the 'false' skips disabled
        // objects, so you can switch a spawn off by unticking it in the Hierarchy
        SpawnPoint[] spawnPoints = enemySpawnsParent.GetComponentsInChildren<SpawnPoint>(false);
        foreach (SpawnPoint spawnPoint in spawnPoints)
        {
            // A SpawnPoint with a repeat interval already spawns on its own (InvokeRepeating
            // fires immediately), so spawning it here too would create a duplicate
            if (spawnPoint.repeatInterval > 0)
            {
                continue;
            }

            spawnPoint.SpawnObject();
        }
    }

    // Create a new player object if one does not already exist
    public void SpawnPlayer()
    {
        // Don't create a second player if one is already alive
        if (CurrentPlayer != null)
        {
            return;
        }

        // If a player was placed by hand in the scene, use that one instead of spawning
        CurrentPlayer = FindAnyObjectByType<Player>();

        if (CurrentPlayer == null)
        {
            if (playerSpawnPoint == null)
            {
                Debug.LogWarning("GameManager: no Player in the scene and no Player Spawn Point assigned.");
                return;
            }

            GameObject playerObject = playerSpawnPoint.SpawnObject();
            if (playerObject == null)
            {
                Debug.LogWarning("GameManager: the Player Spawn Point has no prefab to spawn.");
                return;
            }

            CurrentPlayer = playerObject.GetComponent<Player>();
        }

        // Set the virtual camera to follow the player
        if (virtualCamera != null && CurrentPlayer != null)
        {
            virtualCamera.Follow = CurrentPlayer.transform;
        }
    }

    // Call this when the player dies: removes the old player and spawns a fresh one at the spawn point
    public void RespawnPlayer()
    {
        if (CurrentPlayer != null)
        {
            Destroy(CurrentPlayer.gameObject);
            CurrentPlayer = null;
        }

        if (playerSpawnPoint == null)
        {
            Debug.LogWarning("GameManager: can't respawn, no Player Spawn Point assigned.");
            return;
        }

        GameObject playerObject = playerSpawnPoint.SpawnObject();
        if (playerObject == null)
        {
            return;
        }

        CurrentPlayer = playerObject.GetComponent<Player>();

        if (virtualCamera != null && CurrentPlayer != null)
        {
            virtualCamera.Follow = CurrentPlayer.transform;
        }
    }
}
