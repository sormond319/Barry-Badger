using System.Collections.Generic;
using UnityEngine;

// A group of enemies that alert each other. Put this on an empty GameObject in the scene
// (e.g. "Squad - Courtyard") and drag it into the Squad field of each GuardPost that belongs to it.
// When one member goes on Alert, every other member goes on Alert too.
public class Squad : MonoBehaviour
{
    // Members register themselves at runtime (guards are spawned, so they can't be listed by hand)
    private readonly List<ISquadMember> members = new List<ISquadMember>();

    public void Join(ISquadMember member)
    {
        if (!members.Contains(member))
        {
            members.Add(member);
        }
    }

    public void Leave(ISquadMember member)
    {
        members.Remove(member);
    }

    // Tell every member except the one who raised it where the player was seen
    public void RaiseAlert(Vector2 playerPosition, ISquadMember raisedBy)
    {
        // Loop over a copy: a member's reaction could change the list (e.g. it dies and leaves)
        foreach (ISquadMember member in members.ToArray())
        {
            if (member != raisedBy)
            {
                member.OnSquadAlert(playerPosition);
            }
        }
    }

    // Draw a line from the squad to each guard post that uses it, so you can see who's in the squad
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        foreach (GuardPost post in FindObjectsByType<GuardPost>())
        {
            if (post.Squad == this)
            {
                Gizmos.DrawLine(transform.position, post.transform.position);
            }
        }
    }
}
