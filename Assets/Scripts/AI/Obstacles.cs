using System.Collections.Generic;
using UnityEngine;

// Shared rules for "what blocks sight and movement", used by VisionCone and EnemyMover.
// A static class has no GameObject: you just call Obstacles.DistanceToObstacle(...) from anywhere.
//
// Everything in the scene is on the Default layer, so instead of relying on a Walls layer we say:
// a collider blocks if it is solid (not a trigger) and does not belong to a character.
// That makes walls, the Objects tilemap, trucks and barriers all block sight, while the
// player, other guards and pickups (triggers) don't.
public static class Obstacles
{
    // Reused list so raycasts don't allocate garbage every frame
    private static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    // True if this collider should stop a ray. 'self' is the object doing the looking,
    // so a guard's own colliders never block its own view.
    public static bool IsBlocking(Collider2D collider, Transform self)
    {
        if (collider.isTrigger)
        {
            return false;
        }

        if (self != null && collider.transform.IsChildOf(self))
        {
            return false;
        }

        // Characters (player, guards, dogs) never block sight
        return collider.GetComponentInParent<Character>() == null;
    }

    // How far a ray travels before hitting something that blocks, or maxDistance if nothing does
    public static float DistanceToObstacle(Vector2 origin, Vector2 direction, float maxDistance,
                                           LayerMask mask, Transform self)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(mask);
        filter.useTriggers = false;

        // Unlike a plain Raycast (which stops at the first collider), this returns every collider
        // the ray passes through, so we can skip the ones that don't count (e.g. the player)
        int count = Physics2D.Raycast(origin, direction, filter, hits, maxDistance);

        float nearest = maxDistance;
        for (int i = 0; i < count; i++)
        {
            if (IsBlocking(hits[i].collider, self) && hits[i].distance < nearest)
            {
                nearest = hits[i].distance;
            }
        }

        return nearest;
    }

    // True if a straight line from 'from' to 'to' is not blocked
    public static bool HasLineOfSight(Vector2 from, Vector2 to, LayerMask mask, Transform self)
    {
        Vector2 offset = to - from;
        float distance = offset.magnitude;
        if (distance < 0.001f)
        {
            return true;
        }

        return DistanceToObstacle(from, offset / distance, distance, mask, self) >= distance;
    }
}
