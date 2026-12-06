using UnityEngine;

// Anything that can belong to a Squad: guards now; dogs and security cameras later.
// An interface is a promise that a class has these methods, so Squad can talk to guards,
// dogs and cameras the same way without knowing which one it is.
public interface ISquadMember
{
    // Another squad member spotted the player at 'playerPosition'
    void OnSquadAlert(Vector2 playerPosition);
}
