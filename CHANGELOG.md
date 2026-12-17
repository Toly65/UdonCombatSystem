# Changelog

All notable changes to the Udon Combat System package.

## [Unreleased]

## [2.5.1] - 2026-12-17

### Changed
- Arcade gun animation setup is now four clip slots in the `UCS_ArcadeGun` inspector (Idle, Fire, Fire Empty, Reload) instead of a hand-built state machine.
  - **Create Arcade Animator** makes an override of the shared template `Runtime/Guns/Arcade/UCS_ArcadeTemplate.controller`. Clips are borrowed from the gun's previous controller where state names match.
  - The reload has its own animator state, driven on every client (late joiners included) by `IsReloading`, and the reload clip is stretched to fit `Reload Time` (`ReloadSpeed`).
- The arcade example prefabs use new animators, `Runtime/Guns/G17/G17 Arcade Animator` and `Runtime/Guns/M4/M4 Arcade Animator`. The 2.5.0 controllers `G17 Arcade.controller` and `M4 Arcade.controller` are no longer used; if your own arcade gun used one, click **Create Arcade Animator** on it.

### Added
- Example reload animations for the arcade G17 and M4 (`Runtime/Guns/G17/Reload.anim`, `Runtime/Guns/M4/Reload.anim`).
- Left-handed arcade reloads: an optional **Reload (Left Hand)** slot plays when a VR player holds the gun in the left hand (`LeftHanded`). **Create Mirrored** generates it from the right-hand clip; left empty, the normal reload plays. Both examples ship with mirrored clips (`Reload Left.anim`).

### Removed
- `UCS_ArcadeGun`'s **Reload Animation** field, which needed an animator state named after the clip. Use the Reload slot instead.

## [2.5.0] - 2026-12-14

### Changed
- Editor menu items moved from **Tools > Combat System** to **Tools > UCS**: Check Setup, Create Stow HUD, Bake All Pool Icons, Bake All Stow Layout Previews, and the new Gun Animator Generator.
- New sounds when the local player takes a bullet hit (`HealthSystem.prefab`): four CC0 clips in `Runtime/New Audio/HitsRecieved`, replacing the two `hitbod` clips.
- New filler surface impact sounds on the Combat System Setup, G17 and M4 guns: six synthesized clips (dirt and concrete) in `Runtime/New Audio/Bullet Impacts`. They are original work and need no credit.
- New synthesized bullet fly-by sounds in `Runtime/New Audio/Bullet Whizzes`, replacing the `bulletltor` clips.

### Added
- `UCS_ArcadeGun` is now functional: a mag-fed gun with a single-stage reload and no physical magazine.
  - Desktop: reload key (default `Q`).
  - VR: optional reload gesture, pointing the barrel down, up, or either (`VR Reload Gesture`, with angle and hold time). Holding the pose reloads once; move out of it to re-arm.
  - Desktop and VR: `Auto Reload` reloads by itself when the gun runs empty.
  - Reload sounds play on every client, and the fire-to-empty pose is cleared on every client when the reload completes.
  - Custom inspector (`UCS_ArcadeGunEditor`).
- Arcade example prefabs: `Prefabs/Guns/G17 Arcade setup.prefab` (one-handed) and `Prefabs/Guns/M4 Arcade setup.prefab` (two-handed), with simplified animators `Runtime/Guns/G17/G17 Arcade.controller` and `Runtime/Guns/M4/M4 Arcade.controller` (fire, fire-to-empty, chamber round).
- `UCS_AmmoInventory` testing tools:
  - **Unlimited Ammo** toggle. While on, every type reports plenty of ammo, nothing is consumed and returned rounds are ignored, so turning it off restores the real counts. Local to each player. Switch it with the inspector checkbox, an optional desktop hotkey (`Unlimited Ammo Toggle Key`), or the `_ToggleUnlimitedAmmo` / `_EnableUnlimitedAmmo` / `_DisableUnlimitedAmmo` events (UI Button or `SendCustomEvent`). `UCS_BeltAmmoDisplay` hides while it is on, and whenever the belt has no ammo inventory.
  - **Prefill From Scene Mag Pools** inspector button: writes a starting count for every ammo type used by a scene `UCS_MagPool` that points at this inventory (`Prefill Mags Per Type` full mags each).
  - `_ResetToStartingAmmo` event restores the counts the inventory started with. In play mode the inspector also has buttons for the toggle and the reset.
- MIT `LICENSE` and `THIRD_PARTY_NOTICES.md` (credits and licenses for third-party models and audio).

- `UCS_GunAnimatorGenerator` (`Tools > UCS > Gun Animator Generator`): the gun animator generator now ships in the package and no longer needs Animator As Code. It replaces the separate UCS Animator Creator Tool.
  - Layers are named `SlideLayer`, `ChargeHandleLayer`, `ChargeHandleGrabLayer`, `FireCycleLayer` and `BulletLayer` (no `GunSlide__` prefix). Running it on a controller made by the old tool replaces the old layers and removes the empty clips the old tool left in the controller.
  - The Animator Root and Asset Container fields are gone: everything is stored in the controller itself.
  - Scripts can call `UCS_GunAnimatorGenerator.Generate(controller, config)` directly, with no dialogs.

### Removed
- The `Runtime/Audio` folder, which held audio with no recorded source. Everything that used it now points at `Runtime/New Audio`; if your own scenes or prefabs referenced a clip from the old folder, reassign it.
- The unused Mixamo death animations (`Runtime/DeathAnims`), so the package no longer redistributes Mixamo files.

### Fixed
- `UCS_MagBelt`: when another player grabs the mag off your belt, the belt now spawns you a new one. Before, the belt stayed empty until you dropped and re-grabbed your gun, and that re-grab pulled the mag out of the other player's hand. The taken mag is now loaded from, and uses up, the belt owner's ammo inventory, as if the owner had grabbed it.
- `UCS_ComplexGun`'s per-shot `Animator.Play` fallback looks up `FireCycleLayer`, but the old generator named it `GunSlide__FireCycleLayer`, so the fallback never ran. Regenerate a gun's controller with `UCS_GunAnimatorGenerator` to fix it.
- `UCS_ComplexGun`: swapping magazines with a round chambered no longer leaves the gun unable to fire (VR, reported on 2.4.0).
  - A live chambered round now stays chambered across a mag swap. It is left out of the ejected mag's count and added back to the new mag's count on insert.
  - Dry-firing no longer starts the base auto-reload. The complex gun's reload never completes, so it latched `isReloading` and blocked firing even after racking the charging handle. A dry fire now just plays the empty-fire sound.

- Grenades picked up from the floor no longer shake in the hand. `UCS_GrenadePickup` now makes the grenade kinematic while held, through its `VRCObjectSync`, and puts physics back on drop.
- Magazines picked up (from the floor, a socket or the belt) no longer shake in the hand. `UCS_MagPickup` used to force them non-kinematic with gravity on while held; they now stay kinematic until dropped.
- Firing no longer vibrates every player's controller: haptics in `FireGun` now only play for the player holding the gun (the event runs on all clients).
- The muzzle flash restarts on every shot. `Play()` does nothing on a system that is still playing, so a flash longer than the fire interval swallowed the next shot's flash.
- `UCS_TwoHandedManager` makes the primary and front grip colliders ignore each other. Their self-collision pushed a resting gun across a table and could jitter a held gun against its own front grip.
- A socketed magazine no longer collides with its own gun. Its kinematic colliders sat inside the gun and shoved the gun's rigidbody, which could make a gun resting on its side creep across a table. Collisions are ignored only while the mag is socketed (`UCS_MagSocket.SetMagCollisionIgnored`).

## [2.4.0] - 2026-10-30

Changes since 2.3.0. Requires Udon Stow System 1.2.x.

### Added
- `Gun Spawner.prefab` (Prefabs/Gun Spawner): a world-space menu that dispenses M4, Glock 17, M67, M84 and T13 from `BulkPreOrderPool`s, with a return bin. The table, screen and bin are placeholder cubes; swap in your own models.
  - `UCS_PoolSpawnerMenu` + `UCS_PoolSpawnerTile`: tile per pool with quantity selectors, a spawn queue and Spawn All. Spawning goes through each pool's `UCS_PoolDispenser`, and remaining counts are read from the synced pool.
  - `UCS_PoolReturnBin`: a trigger that returns a dropped item to its pool.
- **Tools > Combat System > Check Setup**: lists what is missing or miswired in the open scene (stow manager with no points or mismatched keys, missing or duplicate stow HUD, pools without an icon or name, stowables with unset references or sharing a root, guns whose muzzle, pickup, sounds, mag socket, mag belt, required mag pool, slide handler or two-handed manager are missing or point at the wrong gun, mag pools and mags with missing references, UdonSharp scripts with no program asset or Udon behaviour). Each line has a Select button, with one-click fixes for baking an icon and creating the HUD. Repeats across copies of a pooled gun fold into one line with a count. It lives in this package (`Editor/UCS_SetupValidator.cs` and `UCS_SetupValidator.Guns.cs`) and also checks the stow system's setup, since this package depends on it; the stow package has no checker of its own.
- `UCS_PoolItemRules` (on a `BulkPreOrderPool`): returns items left idle (not held, stowed or moved) after **Idle Seconds**, returns a player's items when they leave, and has **Swap Owner On Pickup** and **Owner Only Pickup** toggles. `UCS_PickupEventTransferer` and `UCS_GrenadePickup` find it automatically.
- `BulkPreOrderPool` has an **Item Name** and **Item Icon**. `UCS_PoolIconBaker` (a **Bake Icon** button under Item Icon on the pool, greyed out until the pool has objects; or Tools > Combat System > Bake All Pool Icons) renders the icon from the pool's first object.
- `UCS_PoolDispenser.IsBusy()`.
- `UCS_StowHud` (Tools > Combat System > Create Stow HUD): a desktop-only, Half-Life 2 style stow display along the top of the screen, styled like the ammo panel. Slots that share a key form a column: collapsed it shows one tile (the item most recently stowed or cycled to), and while that key is used it expands downward to list every slot, with the slot in front of you lit and its key badge green. Tiles show the item's icon (or the first letter of its name), a circle for the slot's size class and the key badge. Adjust the strip's anchored position to clear VRChat's own HUD. Inside a prefab instance the menu rebuilds the HUD in the prefab itself.
  - Icons come from the item, not from a pool list: set **Item Icon** on a `BulkPreOrderPool` and it passes the icon and **Item Name** to its items' `StowableManager` at start (an icon set on the item itself wins). Icons missing from pools in the open scenes are baked automatically before entering play mode or a VRChat build (`UCS_PoolIconAutoBake`), and baking also fills in an empty Item Name from the first object.
- `UCS_StowLayoutPreviewBaker`: renders a stow layout's pockets (seen from behind) into its **Preview Image**, for the stow system's layout switcher menu. Use the **Bake Preview** button on the `PlayerStowPointManager` inspector (the stow package finds the baker by reflection, so the button is greyed out without this package), or **Tools > Combat System > Bake All Stow Layout Previews**. `UCS_PoolIconBaker.BakeObjectAt` is `BakeObject` with the camera pitch, yaw and object turn as parameters.
- `UCS_StowHud` has an optional **Switcher** field. With the HUD added to the stow layout switcher's **Changed Event Targets** (`OnStowLayoutChanged`), the hotbar rebuilds for the active layout whenever the player switches.
- Stow system (see its changelog): key groups, **Display Linger Seconds** for tap-then-click, and the getters and per-item icon the stow HUD reads.

### Fixed
- `BulkPreOrderPool` releases a stowed item's stow lock before hiding it (return-all and single returns), so a holster can't drag a returned item back out.

## [2.3.0] - 2026-10-18

Changes since 2.2.0.

### Added

#### Pooled explosions
- New `UCS_Explosion` hit effect: radius damage with linear falloff (**Max Damage** to **Min Damage**), occlusion by **Occlusion Layers**, a mass-independent rigidbody push (**Rigidbody Push Speed**, 8 m/s at the centre), local player knockback (**Player Launch Speed**, 6 m/s at the centre, 0 disables), and close / mid / far audio picked by distance.
  - Runs on every client like other hit effects. Hitbox damage is sent with `DamageType.explosion` and only applied from the blamed player's client, same as bullets. Each player takes one hit per explosion (the closest of their hitboxes).
- `UCS_HitEffectsPool.SpawnAt(position, rotation, blamedPlayerID, attackerTeamID)`: positions the instance before enabling it and passes blame to the effect via the new virtual `UCS_HitEffectBase.OnSpawned`. Guns, projectiles and grenades can all spawn explosions through a pool reference.
- `ExplosionPoolExample.prefab`: a ready-to-use explosion pool with the explosion audio clips assigned.

#### Grenades
- `UCS_Grenade`: one generic grenade script for frag, impact and flashbang types. It lives on an always-active parent with Manual sync. `UCS_GrenadePickup` on the pickup forwards pickup, drop, use and collision events to it, so the pickup can be stowed or disabled freely.
  - Pins are pulled with a physbone in VR (polled from a delayed-frame loop, no poller objects). Any number of pins is supported, and all must be pulled to arm (the M84 has two). Pin physbone chains end at the pin's pull ring with a 3 cm grab radius, so the ring is easy to grab.
  - Releasing an armed grenade ejects the safety lever and starts the fuse. Pins and the lever detach as local physics objects on every client, then hide after **Loose Part Lifetime**. Attached parts keep their rigidbodies kinematic with interpolation off, so they stay put when the grenade is teleported (dispensers, respawns).
  - **Detonate On Impact** turns it into an impact grenade, with **Impact Arm Delay** so it doesn't go off in the thrower's hand. **Fuse Time** acts as a fallback (0 = none). Impact grenades also go off when their flight path crosses a UCS hitbox (**Impact Hitbox Layers**, Interactive by default), since pickups don't physically collide with players.
  - The fuse is timed in server time, so it keeps counting if the thrower leaves or someone picks up a live grenade.
  - Detonation spawns whatever pool is in **Detonation Pool** via `SpawnAt`, blaming the thrower. **Respawn Delay** resets the grenade at its spawn point, or returns it to **Return Pool** (defaults to a `BulkPreOrderPool` on a parent). `ResetGrenade()` is public for pools and spawners.
  - Held with **Gun** orientation and an exact gun point (same as the guns): fuze up, lever against the palm, pins on the off-hand side, so they're held the same way every time. Left-handed pickups flip the grenade upside down about the grip (**Hand Flip Root**), matching the real left-handed grip: thumb on the lever, pins on the inside at the bottom. Synced, so everyone sees it.
  - VR throws get a pickup **Throw Velocity Boost** scaled to the holder's eye height (x2 at 0.93 m, divided by eye height, clamped x1 to x3), set on every pickup, so throw distance stays the same across avatar sizes. The boost starts at 1 m/s, so gentle drops and hand-offs aren't boosted.
  - Desktop: click to pull every pin, click again to throw. Looking level or up throws overhand along the look direction plus **Click Throw Lift** at **Click Throw Speed**. Looking at the floor blends (between **Click Underhand Pitch Start** and **Full**) into a fast underhand toss at **Click Underhand Speed** that leaves the hand no steeper than **Click Underhand Max Down Degrees**, so it skims in and rolls on. Also applies in VR to grenades with no pin physbones.
  - Stowable: grenade prefabs carry a `StowableManager` (size **ExtraSmall**) and `StowablePickup`, so they fit the hip pockets. While a stow manager is present, a spent grenade despawns through it (`SetItemSpawned`) instead of toggling the pickup itself, and grenades force an unstow before returning to their pool.
- `UCS_Flashbang` hit effect: each client works out its own player's exposure (distance, line of sight to the head, facing) and whites out the view with the new FOV-agnostic `UCS/FlashOverlay` shader, with a fade and optional ringing. Skipped in mirrors and the photo camera.
- Low-poly grenade models in `Runtime/Models/Grenades`: M67 (frag), T13 Beano (impact) and M84 (flashbang), all sharing one palette-atlas material. Pins, safety levers (M67, M84) and the M84's second pin are separate child meshes, with each lever's pivot at its hinge.
- Prefabs:
  - Grenade-only prefabs `Prefabs/Grenades/M67 Grenade`, `T13 Impact Grenade` and `M84 Flashbang` for pooling, with no detonation pool attached: point **Detonation Pool** at a shared pool in the scene.
  - `... setup` versions of each, nesting the grenade with its own detonation pool.
  - `FlashPoolExample.prefab`.

#### Pooling and dispensers
- `BulkPreOrderPool` (`Runtime/Scripts/Pooling`): a networked object pool for guns and grenades. Players reserve items in bulk, then the reservations are fulfilled (activated and handed over) in one go; all claims are resolved by the pool's owner, so concurrent requests can't double-claim a slot. `GetClaimantAt(slot)` reports who holds a slot.
- `UCS_PoolDispenser` + `Pool Dispenser.prefab`: a coffee-machine style dispenser that reserves, fulfills and pops one item out of a `BulkPreOrderPool` for the local player.
  - When the pool is empty it recycles an item nobody is holding or has stowed (live or spent grenades are left to return themselves). Items are unstowed before being placed.
  - **Size** (width, height, depth): the body, tray, button, label and spawn point lay themselves out to fit, in the editor only. Tooltip presets: grenade 0.16 x 0.3 x 0.16, pistol 0.32 x 0.32 x 0.2, rifle 1.0 x 0.42 x 0.28. Rotate the `SpawnPoint` child to orient the item (rifles lie across the tray).
  - Handles multi-grip guns: the authored local pose of every synced child grip is baked in the editor and restored on dispense, so a reused gun comes out in one piece instead of every grip landing on the spawn point. Rebaked whenever the dispenser is edited; touch it after adding items to its pool.
  - `UCS_DispenserButton`: the Interact target on the dispenser's Button child, forwarding presses to the public `UCS_PoolDispenser._Dispense()`. The dispenser itself lives on the prefab root, where the pool and size are set.
- `Combat System Setup.prefab` gained a `Gun Dispensers` group: a G17 dispenser and an M4 dispenser, each with a 4-gun `BulkPreOrderPool`. The pooled guns share the setup's existing `G17Magpool` / `M4 Magpool`.

### Changed
- `UCS_BaseGun` spawns its hit effects and bullet sparks through `SpawnAt`, passing the shooter as blame, so an explosion pool in either slot gives explosive rounds.
- Package assembly now references `com.toly65.udon-stow-system` (already a package dependency).

### Fixed
- Mag belt sat in the wrong place on avatars with backwards or upside-down hip bones. It now measures the hip bone against the player rotation per avatar (re-measured on avatar change), the same fix the stow system's stow points use.
- Items dispensed by a player who wasn't the pool owner could float with no gravity on their first spawn: VRCObjectSync held them kinematic from when another player owned them. The dispenser now bakes each synced rigidbody's authored kinematic and gravity settings and reapplies them through `SetKinematic` / `SetGravity` after taking ownership, and again 0.5 s later unless the item has been picked up.

### Setup notes
- Existing `Pool Dispenser` instances keep their pool, name and label; the component move to the prefab root is handled inside the prefab.
- After updating, run UdonSharp **Compile All** before building.

## [2.2.0] - 2026-10-10

Changes since 2.1.1.

### Added

#### Segmented player hitboxes with distance LODs
Player hitboxes are no longer a single full-body capsule. Each player now has up to three hitbox tiers, and each remote player switches between them based on distance from the local player:

| LOD | Name | Hitboxes | Used |
|---|---|---|---|
| 0 | Pill | One full-body capsule (the previous behaviour) | Beyond **Segmented Pill Max Distance** (default 40 m) |
| 1 | Segmented Pill | Separate **head**, **torso** and **legs** boxes | Within 40 m |
| 2 | Articulated | Per-bone hitboxes | Within **Articulated Max Distance** (default 15 m) |

- `UCS_HitboxUpdater` re-evaluates one tracked player per frame (round robin) and swaps the active hitbox root, only subscribing the colliders of the active tier for position updates, so far players cost the same as before.
- **Max LOD** on `UCS_PlayerHealthObjectBase` caps the tier per setup. The shipped `HealthSystem.prefab` uses **Segmented Pill**; the Articulated tier is supported but ships with no hitboxes, so add per-bone hitboxes and raise Max LOD to use it.
- **Per-avatar head sizing**: the head box is measured from each avatar's head bone to eye distance and eye span, relative to eye height, so stylised and big-headed avatars get a fitting head box. Tunables on the updater: Head To Eye Ratio, Eye Span Ratio, Max Head Scale Ratio (guards against misplaced eye bones), Head Size Multiplier, and Log Head Sizing for tuning.
- **Torso box** width and depth follow the avatar's upper-arm span (**Torso Width / Depth Multiplier**).
- **Bone Offset** on `UCS_PlayerHitbox`: offset from the tracked bone in bone-local space, in multiples of eye height (e.g. lift a head box).
- Leg box and full-body pill now extend down to the soles of the feet instead of stopping at the ankles.
- Existing per-hitbox **Damage Multiplier** applies per segment, so headshot multipliers can be set on the head box.

#### Simulated projectile bullet mode
- New **Simulated Projectile** bullet mode on `UCS_BaseGun`, sitting between hitscan raycasts and Rigidbody projectiles.
  - Bullets have travel time and bullet drop (gravity multiplier), with no GameObject, Rigidbody or collider per bullet.
  - Each bullet is stepped once per frame with a single raycast covering that frame's travel, so fast bullets cannot tunnel through thin walls.
  - The per-frame loop is self-scheduling and stops when nothing is in flight, so idle guns cost nothing. It does not use `Update`, so it cannot clash with subclasses such as `UCS_ComplexGun`.
  - Damage and impact effects reuse the raycast path; damage stays shooter-authoritative.
  - Settings: Muzzle Velocity, Gravity Multiplier, Lifetime, Max In Flight (oldest bullet is recycled when full).
- **Tracers** via a LineRenderer template cloned per in-flight slot, with **Tracer Every Nth Round** (default 3, 0 = none).
- Shotgun pellet spread works in Simulated mode.

#### Bullet audio
- **Surface impact sounds** at the hit point (Raycast and Simulated modes), only on Effect Layers so player hits do not ricochet.
- **Bullet whizz-by sounds** for other players' simulated bullets passing within Whizz Radius of your head, played once at the point of closest approach.
- **Local player hit sound** on `UCS_PlayerHealthObjectBase`, played only for the player who took bullet damage (2D, never spatialized in VRChat, top priority).
- **Speed of sound** for gunshots: distant listeners hear the shot after distance / Speed Of Sound (default 343 m/s, 0 = instant). Supersonic bullets now arrive before their own bang.
- Bullet audio uses a small round-robin voice pool cloned from a 3D AudioSource template (**Voices**, default 6).
- Audio clips: `Runtime/Audio/BulletWhizzes`, `Runtime/Audio/HitEffects` (including compressed `_loud` variants of the body hit clips) and placeholder impacts in `Runtime/Audio/Placeholder Bullet SFX`.

#### Damage vignette
- Fullscreen low-health vignette (`UCS/DamageVignette` shader, `DamageVignette.mat`) using the legacy VRChat combat system damage texture from the SDK.
  - Works in VR and desktop without post-processing, mapped per eye so it holds up on wide-FOV headsets.
  - Skipped in mirrors and the VRChat photo camera.
  - Flashes to a strength based on missing health on each hit, holds, then fades out (**Vignette Hold Seconds**, **Vignette Fade Seconds**). Renderer is disabled when not visible.

#### Desktop HUD
- **Ammo display** in the bottom-right of the desktop HUD, styled after VRChat's desktop HUD, with a **Q Reload** key prompt that lights up when the gun is empty. Low ammo turns red; infinite ammo shows INF.
  - Driven from `UCS_HealthBarsManager` by polling the local player's held pickup, so guns need no HUD wiring.
- New read-only gun accessors: `GetAmmoCount()`, `GetAmmoCapacity()`, `HasInfiniteAmmo()`.
- Desktop HUD canvas is now **fitted to the screen** by `UCS_HeadTracker` (resized when FOV or aspect changes), so HUD elements can use normal corner anchors. VR keeps the authored canvas size.

### Changed
- `UCS_BaseGun` inspector: the separate Raycast and Projectile sections are replaced by one **Bullet Settings** section with a **Bullet Mode** dropdown (None / Raycast / Simulated Projectile / Rigidbody Projectile). It is backed by the existing bools, so existing prefabs keep their settings.
- Firing code consolidated into a single `FireFromMuzzle` path for all modes and barrels.
- Desktop health bar is anchored to the bottom-left corner of the fitted canvas instead of a hand-tuned offset from center.
- Gun **Mechanics Audio** (reloads, slide, mag) is now 3D with a linear falloff to silence at 12 m, plus a VRChat Spatial Audio Source following the same curve.
- Gun **Barrel Audio** (gunshots) is now 3D with a logarithmic falloff (full volume to 2 m, near silent by 400 m), plus a VRChat Spatial Audio Source.
- Package assembly now references `Unity.TextMeshPro` (already required by the VRChat SDK).

### Fixed
- Hitbox boxes could flip their width and depth axes as players turned, because only the up direction was constrained; boxes now keep a stable orientation.
- Reload and gunshot sounds were 2D and audible at full volume anywhere in the world.
- Desktop health bar drifted off the corner or off screen at non-default FOV or window aspect ratios.
- Local hit sound could be quiet in VRChat because the health object does not follow the player and VRChat auto-spatialized it.
- `HealthSystem.prefab`: the health bar manager's `desktopHealthBar` reference was empty in some setups, so the VR hide logic could not reach the bar.

### Setup notes
- Hitboxes: `HealthSystem.prefab` now ships the Pill and Segmented Pill tiers with Max LOD set to Segmented Pill. Setups that override Max LOD to Pill keep the old single-capsule behaviour. Damage multipliers on the new head/torso/leg boxes default to 1, so set a head multiplier if you want headshots to count extra.
- `HealthSystem.prefab` gained `DamageVignette`, `LocalHitAudio` and `AmmoPanel`; scenes using the prefab pick them up automatically.
- To use Simulated Projectiles on other guns: set Bullet Mode, add a `BulletTracer` (LineRenderer, world space, 2 points) and a `BulletAudio` (3D AudioSource) child, and assign them. The M4 and G17 in the demo scene are already set up.
- After updating, run UdonSharp **Compile All** before building.
