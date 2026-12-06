# AGENTS.md

Rocket Shoes: an [s&box](https://store.steampowered.com/app/590830) ([sbox.game](https://sbox.game)) addon project (`rocket_shoes.sbproj`) with `facepunch.sandbox` as its parent package. Script-only, no compiled C#.

## Files

- `rocket_shoes.sbproj`: project file, never hand-edit.
- `Assets/rocketshoes/RocketShoesPickup.csx`: the spawned pair. Holds the seven values, `RequestWear()`, the press tooltip.
- `Assets/rocketshoes/RocketShoes.csx`: the worn pair. `GiveTo`, `RemoveFrom`, `StepFuel`, thrust, timer.
- `Assets/rocketshoes/RocketShoesFx.csx`: flames, sound, shake and the fuel/timer gauge.
- `Assets/rocketshoes/rocket_shoes.prefab` + `.sent`, `rocket_shoes_fuel.*`, `rocket_shoes_timed.*`: the three pickups (spawn menu, category Fun).
- `Assets/rocketshoes/<name>.sent_c.t.png` (+ `.meta`): the spawn-menu icons, 256x256.
- `Assets/rocketshoes/rocket_shoes_worn.prefab`: what the player wears.
- `media/`: README images, not shipped.
- `workshop/`: Steam Workshop art (icon, animated icon, showcase shots), not shipped.

## Hard rules

- `.csx` only, no `Code/` folder. Exactly three scripts.
- Script limits: no static properties or mutable static fields; no expression-bodied or computed properties; enum initializers must be literals (so `Mode` has none); use `Sandbox.GameObject.Clone` inside components. Compile errors show only as `Warn` lines in `read_console`.
- Give `?.` locals an explicit type (`PlayerController pc = player?.Controller;`). An untyped `var` from a `?.` chain binds at run time: `IsValid()` on it throws when null, and passing it to an unqualified static script call fails with "unavailable for these arguments". Both compile green and fail only in play.
- The seven values live on the pickup. They are copied, clamped, onto the worn pair at wear time and never re-read.
- Thrust runs on the wearer's machine. The host decides who wears shoes and when a timer ends.
- Nothing is taken from any third-party addon's code or assets.

## Network calls that work

- `[Rpc.Host] RequestWear()` on the pickup, using `Rpc.Caller` and `Player.FindForConnection`.
- Attach order: `Sandbox.GameObject.Clone` -> set values -> `NetworkSpawn( player.Network.Owner )` -> `SetParent( player.GameObject, false )`.
- `[Sync]` flags (`Thrusting`, `Low`) are set by the wearer. Plain `[Property]` values set before spawn reach every machine.
- `GameObject.Destroy()` on the host removes the pair everywhere.
- Thrust, in `OnFixedUpdate`: `pc.Body.Velocity += dir * Thrust * Time.Delta;` only while `pc.Body.Velocity.Dot( dir ) < MaxSpeed`, then `pc.PreventGrounding( 0.2f );` every thrusting tick.
- `GameManager.ChangeProperty` does not enforce `Range`, so `GiveTo` clamps.

## Extending

- Change a default or range: the attribute and default on `RocketShoesPickup`, the worn default on `RocketShoes`, the `Sane` arguments in `GiveTo`, the prefabs, and the README table.
- Add a variant: duplicate a pickup prefab and its `.sent` in the editor, then set mode, name, defaults and an icon.
- From code, on the host: `RocketShoes.GiveTo( player, pickup )` (leaves the pickup alone) and `RocketShoes.RemoveFrom( player )`.
- Publishing: before each publish copy the icons to `.sbox/thumbnails/rocketshoes/<name>.sent.png` (gitignored), otherwise the publisher ships its own prefab render.
- Look and sound: the worn prefab and `RocketShoesFx.csx`. The gauge is drawn on Sandbox's HUD, on the wearer's machine only.

## Run and check

Use `sbox-cli` (`sbox-cli --skill sbox-cli` first).

- `sbox-cli --list` for the editor pid, then `sbox-cli --connect <pid> --call <tool> '<json>'`.
- Compile check: after `editor_status` shows `IsCompiling` false, `read_console` with `minimumLevel` `Warn` must show no line naming a `.csx`.
- `play_start` already hosts a lobby. For a second player use `network_spawn_instance`. Its log is `<engine>\logs\sbox.log`.
- `run_csharp` reaches script types through `Game.TypeLibrary` and reflection. Static script methods cannot be called from it.
- Helper scripts go in `Assets/_scratch/` and are deleted, never committed.

## Manual checklist

Run in singleplayer, then hosted with a second player, from both sides:

- Each pair spawns, shows a tooltip and is worn on E.
- Hold C shows the seven values; a changed value applies once worn; an out-of-range value arrives clamped.
- Thrust follows the view; none on the ground, in noclip, seated or driving.
- Fuel drains, stops thrust at zero, refills only on the ground.
- The timer removes the shoes at zero. Death removes them; respawn is clean.
- The other player sees and hears the flames in the pair's color. Only the wearer sees the gauge.
- Flame grows and trails off, pitch spools, light flickers, one shake per ignition.
- A second pair replaces the first. Both players pressing E on one pickup: exactly one gets it.
