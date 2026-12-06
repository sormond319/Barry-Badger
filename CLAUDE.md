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

### Shared pieces (implemented in `Assets/Scripts/AI`)
- **VisionCone** (guards now, security cameras later): range, angle, `Facing`. Player is "seen" if
  within range, within half-angle of facing, and line of sight is clear. Also draws a visible cone
  mesh clipped at walls; `ConeColor` shows the state. A camera = VisionCone whose Facing sweeps.
- **Obstacles** (static helper): everything is on the Default layer (there is no Walls layer), so a
  collider blocks sight/movement if it is solid (not a trigger) and not part of a `Character`.
- **Squad** + **ISquadMember**: a `Squad` component on a scene object; members join at runtime.
  `Squad.RaiseAlert(pos, raisedBy)` puts every other member on Alert. Dogs/cameras will implement
  `ISquadMember` too. (Replaces the old GameManager `RaiseAlert` idea.)
- **GuardPost**: per-placement settings (patrol points, ping-pong, idle facing, reaction
  Investigate/Alert, escalateToAlert, squad). Lives on the SpawnPoint because the shared Guard prefab
  can't reference scene objects; `SpawnPoint.SpawnObject` hands it over via `GuardAI.SetPost`.
- **ScentTrail** on the Player (not built yet): breadcrumbs for dogs to smell.
- **Caught** (not built yet): enemy within catch radius while on Alert → reload the scene
  (`SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex)`).

### Guard state machine (`GuardAI`)
`Patrol → (notice meter fills) → Investigate or Alert → Investigate → Return → Patrol`
- Patrol: 2+ patrol points = walk them; 0–1 = stationary at post facing `idleFacing`. Seeing the
  player stops the guard and fills a notice meter (`noticeTime`), so brief glimpses are forgiven.
- Investigate: walk to the last-seen position, look around, then Return. Keeping the player in view
  for `escalateTime` → Alert (if `escalateToAlert`).
- Alert: chase, stop at `engageDistance` (shooting goes here later), alert the squad. Lose sight →
  run to the last-seen spot → Investigate.
- Return: the guard records its own breadcrumbs after leaving patrol and walks them back (taking
  shortcuts where the path is clear), so no pathfinding package is needed.

### Dog state machine
`Wander/Patrol → Tracking → Bark → Wander`
- Dogs do NOT need line of sight: they smell any breadcrumb within a sniff radius (through walls,
  short range), and the player directly within a small radius.
- Tracking: follow breadcrumbs from older to newer toward the player.
- Within bark range of the player: bark, alert its Squad at the player position, keep following.
- Lose the trail (breadcrumbs expired) → return to wander.

### Movement
- `EnemyMover`: **Dynamic** Rigidbody2D, velocity set every `FixedUpdate`, mass 1000. (Kinematic was
  the original plan, but kinematic bodies walk through walls; dynamic ones slide along them, and the
  high mass + velocity override stops the player pushing them.) `Enemy` only applies `FreezeAll` to
  enemies without an EnemyMover. `IsStuck` lets the AI give up on blocked targets.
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
