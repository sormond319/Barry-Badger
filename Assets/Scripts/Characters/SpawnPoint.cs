using UnityEngine;

public class SpawnPoint : MonoBehaviour
{
    // Any prefab object that you want to spawn (player or enemy in our game)
    public GameObject prefabToSpawn;

    // Used to spawn multiple copies at a set interval (primarily for enemy objects)
    public float repeatInterval;

    // Start is called before the first frame update
    void Start()
    {
        // If the object should be repeatedly spawned
        if (repeatInterval > 0)
        {
            // Call the "SpawnObject" method repeatedly
            // Wait 0.0 time before calling the first time
            // repeatInterval is how often to call the method
            InvokeRepeating(nameof(SpawnObject), 0.0f, repeatInterval);
        }
    }

    // Used to spawn a new game object
    public GameObject SpawnObject()
    {
        if (prefabToSpawn != null)
        {
            // Instantiate the prefab at the location of the current SpawnPoint object
            // Quaternion is a data structure used to represent rotations; identity = no rotation
            GameObject spawned = Instantiate(prefabToSpawn, transform.position, Quaternion.identity);

            // If this spawn point has guard settings (patrol route, squad...), hand them to the
            // new guard. Instantiate runs the guard's Awake but not its Start yet, so the guard
            // has its settings before its first Start/Update.
            if (TryGetComponent(out GuardPost post))
            {
                if (spawned.TryGetComponent(out GuardAI guard))
                {
                    guard.SetPost(post);
                }
                // Dogs use the same GuardPost for their route, facing and squad
                if (spawned.TryGetComponent(out DogAI dog))
                {
                    dog.SetPost(post);
                }
            }

            return spawned;
        }

        return null;
    }
}
