# Project Reconnaissance: Badger's Hunt

Top-down 2D stealth game (Unity 6000.6, URP 2D, new Input System, Cinemachine).
Class project. **Due Monday Dec 7, 2026 (night).** Prefer simple, working, and demo-able over clever.

## The game
- Player: Agent Barry "Badger" Wilson.
- Goal: infiltrate an enemy base, grab the WMD, and reach the extraction zone without being caught.
- Obstacles: patrolling guards, guard dogs that sniff out the player, and security cameras (camera art not in yet).
- Fail state: if the player is caught or dies, the level restarts (reload the scene).
- UI (built by teammates): health bar, equipped weapon + ammo counter, inventory in the corner.

## Team split — stay in scope
- **Simon (this repo owner):** level layout, guard AI, dog AI, objective + extraction, catch/restart.
- **Teammates:** player weapon/combat and all UI.
- Do NOT rewrite `MovementController`, weapon, or UI code. Keep `Enemy.TakeDamage(float)` working;
  the weapon team calls it. If AI needs something from those systems, add a small public method/event
  rather than changing their code.

## Existing code (Assets/Scripts)
- `Character` (abstract) → `Player`, `Enemy`. HP fields live on Character.
- `GameManager`: singleton (`GameManager.sharedInstance`), spawns/respawns the player, sets the
  Cinemachine follow target. `CurrentPlayer` gives the live Player. Runs at execution order -100.
- `SpawnPoint`: instantiates a prefab, optional repeat interval.
- `Item` (ScriptableObject) + `Consumable`: pickups (COIN, HEALTH). Pickups use tag `CanBePickedUp`.
- `MovementController`: player movement via `InputSystem_Actions` (generated — never hand-edit
  `InputSystem_Actions.cs`), animator int parameter `AnimationState`.
- Scene: `Assets/Scenes/SampleScene.unity`. Tilemaps under `Grid`: `Ground`, `Walls`, `Objects`.
- Prefabs: `Player`, `Guard` (has Enemy, 5 HP), `Dog` (animations only, no script yet).
- Animations: dog has idle + 4-dir walk; guard currently only has idle (walk anims still needed).

## AI design

### Shared pieces
- **VisionCone** component (reusable by guards AND future security cameras): range, angle, facing
  direction. Player is "seen" if within range, within half-angle of facing, and a
  `Physics2D.Raycast` toward the player is not blocked by the `Walls` layer (line of sight).
  A security camera = VisionCone on a stationary object that sweeps its facing back and forth.
- **ScentTrail** on the Player: drops a breadcrumb (position + timestamp) every ~0.4s while moving,
  keeps the last ~N seconds, oldest dropped. Because the player actually walked these points, they
  form a wall-free path — used by dogs (smell) and by guards (chasing around corners) so we do not
  need a pathfinding package.
- **Alert**: `GameManager` (or a small `AlertSystem`) exposes `RaiseAlert(Vector2 position)`;
  nearby guards switch to Investigate toward that position. Dog barks call this.
- **Caught**: any enemy within catch radius of the player while in Chase → reload the scene
  (`SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex)`).

### Guard state machine
`Patrol → Suspicious → Chase → Search → Patrol`
- Patrol: walk a list of waypoint Transforms (loop or ping-pong), pause briefly at each.
- Suspicious: player glimpsed briefly or alert received → stop, turn toward it; a short "notice"
  timer (~0.5–1s) fills while the player stays visible, so brief exposure is forgiving.
- Chase: player in sight → move toward player; if sight lost, follow the scent breadcrumbs from the
  last-seen point.
- Search: reached last known position, nothing found → look around a few seconds → return to Patrol.

### Dog state machine
`Wander/Patrol → Tracking → Bark → Wander`
- Dogs do NOT need line of sight: they smell any breadcrumb within a sniff radius (through walls,
  short range), and the player directly within a small radius.
- Tracking: follow breadcrumbs from older to newer toward the player.
- Within bark range of the player: bark, `RaiseAlert` at the player position, keep following.
- Lose the trail (breadcrumbs expired) → return to wander.

### Movement
- Enemies use a **Kinematic** Rigidbody2D moved with `MovePosition` in `FixedUpdate`
  (remove the `FreezeAll` constraint from `Enemy` once enemies move). Kinematic bodies are not
  pushed by the player.
- Facing direction drives both the animator and the VisionCone.

## Level layout plan
Spawn (outside) → outer yard (dog patrol) → building entrance → corridors with guard patrols and
cover → vault with the WMD objective pickup → extraction zone (trigger; only completes if the WMD
has been collected). Use the ExtractionZone_MapProps art for the exit.

## Conventions
- One MonoBehaviour per file, file name = class name, scripts in `Assets/Scripts` (AI scripts may go
  in `Assets/Scripts/AI`).
- Serialized tuning values (`[SerializeField] private`) so they can be tweaked in the Inspector.
- Draw debug gizmos (`OnDrawGizmosSelected`) for vision cones, sniff radius and patrol routes.
- Comment the "why" — Simon is learning; explain non-obvious Unity behavior in comments.
- Use `nameof(Method)` instead of string method names in `Invoke`/`InvokeRepeating`.
