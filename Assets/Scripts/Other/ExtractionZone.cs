using UnityEngine;

// The escape point. Walk into it carrying the WMD to win the level.
// Needs a trigger collider (Is Trigger ticked) covering the area around the extraction boat.
[RequireComponent(typeof(Collider2D))]
public class ExtractionZone : MonoBehaviour
{
    private bool hintShown;

    private void Reset()
    {
        // Reset runs when the component is first added in the Editor: make the collider a trigger
        GetComponent<Collider2D>().isTrigger = true;
    }

    // OnTriggerStay2D (not just Enter) so that picking up the WMD while already standing in
    // the zone still counts. It's called every physics step while the player is inside.
    private void OnTriggerStay2D(Collider2D other)
    {
        Player player = other.GetComponentInParent<Player>();
        if (player == null || player.IsFrozen)
        {
            return;
        }

        if (!player.HasObjective)
        {
            if (!hintShown)
            {
                print("Extraction zone: you need the WMD first.");
                hintShown = true;
            }
            return;
        }

        if (GameManager.sharedInstance != null)
        {
            GameManager.sharedInstance.WinLevel();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<Player>() != null)
        {
            hintShown = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Collider2D zone = GetComponent<Collider2D>();
        if (zone != null)
        {
            Gizmos.color = new Color(0f, 1f, 0.4f, 0.6f);
            Gizmos.DrawWireCube(zone.bounds.center, zone.bounds.size);
        }
    }
}
