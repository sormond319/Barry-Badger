// What every enemy AI script (GuardAI, DogAI, and any future enemy) can do, so other scripts can
// talk to "the enemy's brain" without knowing which kind it is. Enemy uses it when it's hit or
// killed, and cameras without a squad use it to alert every nearby enemy.
//
// Inherits ISquadMember, so every brain also has OnSquadAlert(Vector2).
public interface IEnemyBrain : ISquadMember
{
    // Hit by the player (and survived): react, e.g. go on Alert
    void OnDamaged();

    // Same name as MonoBehaviour's own 'enabled' property, so every MonoBehaviour already
    // fulfils this without writing anything. Lets Enemy switch the brain off when it dies.
    bool enabled { get; set; }
}
