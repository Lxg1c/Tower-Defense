# Tower Defense architecture

This describes the incremental refactors for building transactions, session state
and health presentation. Enemy AI and entity death/respawn remain component-based.

## Asset ownership

`Assets/Tower-Defense` owns game code and content. Runtime components live in
`Scripts` by system; `Data/Enemies`, `Data/Loadouts` and `Levels` hold
authored configuration; `Prefabs` holds reusable scene objects. `Art` owns
visual source files: current and still-referenced legacy building models,
character models, environment assets, materials, shaders, animations and UI
images. `Settings` contains this game's render and build profiles. Imported
vendor packages stay in their original folders under `Assets` or `Packages`.

## Start reading here

Mixed waves spawn vanguard enemies first. Ranged ground enemies join at intervals
in the second half of the wave. Each entry keeps its authored spawn point and interval.
Ground enemies fan out at the exit and follow lateral offsets from the street
waypoints. NavMesh bounds limit those offsets on corners and narrow approaches.
Ground agents disable automatic braking between street waypoints and restore
their configured braking when they switch to a combat destination.
The giant has a minimum lead interval and intercepts ordinary projectiles aimed
at enemies behind it. Flying raiders select mines first, then nearby towers,
then the core. Ground enemies can target barracks soldiers through their
Ally-layer colliders. PulseTowerAnimator expands a ring on each pulse attack.

Level 1's `High Tech Services` prefab contains baked service equipment and floor
inlays. `HighTechEnvironmentSetup` is an Editor-only authoring command: it combines
selected Kenney source submeshes by shared material, checks building/interaction
footprints, and creates static collisions with stationary NavMesh carving. It
does not generate geometry at runtime or overwrite the floor/NavMesh asset.
Stacked barrels, individual tanks and open cages are excluded from the bake.

The `CourtyardDetails` prefab sits at the top centre of the base floor in `Levels/City.prefab`.
The Editor command **Tools → Tower Defense → Rebuild Courtyard Details** bakes
the approach markings, K-7 stencil and service kit from `Level1DesktopApproach`
into one mesh grouped by shared material. It preserves the mesh GUID. The prefab
has no lights, colliders, navigation obstacles or runtime scripts. The floor,
power conduits and construction zones remain separate.

The `Level1DesktopApproach` prefab adds the front gate beacons, service channels,
node junctions, and local lighting to the city. `DesktopLevelArt` uses the
same build-target check as the desktop HUD to activate this visual layer.
The outer loading bay and power yard have desktop route markings and a service
enclosure with its own collider and stationary NavMesh carving. Perimeter and
terrain collision remain authored in the level.
The two front gate signal boxes match the visible models in the city and
are included in the baked NavMesh.
The four `Map bounds` colliders stop the player inside the playable terrain.
`Outer terrain` extends the paving beyond the playable area at the edges of the
camera's view. Cinemachine follows the player all the way to those colliders.
`MapCameraBounds` fits the temporary squad-order view while Cinemachine is disabled.
The `Outer District` child combines the K-7 kit with three original city-pack
buildings that retain their authored facade materials. The campaign city uses
the same mix. Existing district colliders and stationary NavMesh carving live
on the original parcels. New street blocks have their own box colliders and
carving obstacles outside the construction grid and streets.
The `Base courtyard` mesh uses `K7 Anti-slip Steel` for the campaign floor.
`YardPowerDisplay` aligns the floor material to the seams of the active
`LevelGrid` and drives the separate conduit mesh after the node is purchased.
The floor dressing is a single clipped copy of the ground surface alongside the
gate route. Its desktop URP Lit material blends a wear map over the authored tile
texture, with a second map for highlights around the beacon and node lights.
`WaveEnvironmentLighting` passes its phase blend to the assigned desktop layer.
The prefab stores day and night intensities for the three existing point lights.
Two fixed contact shadows under the node junctions share one transparent mesh.
On desktop, placed buildings use the same contact-shadow shader in a separate
batch. The batch uploads new geometry when building footprints change. The
approach's existing URP Lit overlay reuses the tile normal map and its tint
follows the same day/night blend as the gate and node lighting.
The transverse floor channels and rear entrance beacons are authored prefab objects.
The previous flat inlays were removed from the shared High Tech Services bake.

`WallSpan` mounts the authored gate and flanking pieces from `Wall` on its central cell.
`BuildingSlot` verifies the complete gate and both flanks before charging for the wall.
The gate and all sections use one build reveal and share the root's health and price.
Level 1 starts with two open entrances. Gates are part of purchased walls.
The front wall point uses a dedicated grid across the inside of the front
perimeter. Its three-cell gate section is aligned to the road center, with
ordinary wall sections joining the side fences.
The front and side wall meshes face the street with their emissive panels.
The rear run already faces outward. Gate mounts and collision use the authored orientation.
`WallGate` moves the leaves, configures the passage colliders and chooses the navigation link.
Automatic mode uses the Allied Gate area and keeps the leaves closed while ground
enemies approach from the street. Locked closed removes the link, and locked open
uses the Walkable area once the leaves clear the passage. The inner marker sells the wall.
After purchase the same `TowerPlacementZone` mirrors its marker across the gate.
The nearer marker hosts the shared timer and opens gate controls even in combat.
Crossing the threshold clears the old interaction. Both markers follow gate health
and share one slot and mode. During preparation the panel also offers the wall upgrade.
The existing emissive strips on the leaves indicate the mode.
`WallCollision` opens only the gateway on death. The rest of the perimeter
retains its renderers, colliders and NavMesh carving. Wave completion closes the
breach and retains the gate's selected mode.
Each leaf tips toward the defended core around its bottom edge, staying aligned with its
original slot. The gateway collider and NavMesh obstacle are disabled on destruction.
Ground attackers retarget immediately and skip the street waypoints they already passed.
The leaves lie for 0.8 seconds and sink over 0.35 seconds.
Wave-end restoration uses the construction projection on the two gate leaves.
Each leaf has three authored damage meshes. The first appears when the wall takes
damage, with additional stages at half and quarter health. Restoring health to
full clears all damage marks.

`RunSelection` carries `TestRunSettings` through loading and restart. `LevelSetup` seeds
credits and places the requested core through its real construction slot. `WaveSpawner`
starts `GameSession` at the requested wave index. The test route skips campaign rewards.

1. `GameSession`, then `WaveSpawner.Start`, `StartNextWave` and `RunCombat`: the session rules and build/combat loop.
2. `Damageable.TakeDamage` and `MobHealth.OnDeath`: damage and wave completion.
3. `MobCore.Update`: enemy targeting, navigation and attack coordination.
4. `BuildingSlot`: building ownership, purchases and upgrades.
5. `TowerPlacementZone`: player interaction and presentation around a slot.
6. `TowerUpgrade` / `BaseUpgrade`, then `BuildingLevelList` and `GameplayToolkitView`:
   upgrade numbers and their UI Toolkit presentation.

## Permanent player progression

`SkillTreeState` owns permanent money, 36 one-time skills, prerequisites,
the hull, two guns, the shared module and each level's highest cleared difficulty.
`PlayerProgression` saves that state to PlayerPrefs and migrates old skill
points at 100 money per point; it never spends `PlayerWallet` coins. `LevelSetup`
resolves the selected difficulty and configures its waves. It grants the
permanent victory reward when `WaveSpawner` enters `AllCompleted`, or a
defeat reward when `WaveSpawner` enters `Defeated`: full reward multiplied by
completed waves divided by total waves, rounded down. A shared reward gate
allows only one outcome award per run; replaying a level can pay again.
The Victory Skills button requests the skill screen
in the next MainMenu scene. `MenuToolkitView` displays the skill tree and submits
purchases. `PlayerSkillBonus` on the Player prefab
applies an immutable `R07Build` to health, movement, both guns, the rig and
the ultimate once at level start. New levels need a unique progression ID and three authored
difficulty configurations.

`SkillWeb` defines the persisted bit indices, prices and direct prerequisite
masks. A junction requires every bit in its mask. `SkillWebView` draws links
from the same masks and highlights the ancestors of the selected node. The
36 UXML buttons serve both touch and keyboard input. The first available
step action only changes the selection. Only a separate purchase spends money.
The new save key is `TowerDefense.Progression.v3`. On first load, v2 takes
precedence over v1. Validation grants missing predecessors, returns the cost of
obsolete extra ranks, then writes a validated v3 profile while preserving the
older record. `R07Build` takes an immutable skill snapshot for combat.
Each arm in `Shooter` schedules its next shot using double-precision game time.
Only the delay within the current frame carries over. Suppression and long
interruptions never queue a burst of missed shots.
Conditional gun effects are evaluated at launch. Only successful enemy hits
count toward healing. Recovery, shield and ultimate effects belong to the
player, so towers and friendly soldiers retain their own stats.

`LevelSetup.RecordDamage` marks the current wave on actual core damage.
Healing and multiple hits cannot change a marked wave. The victory transaction
saves the clean count with the reward in the existing v3 profile. Each level
has one optional score per difficulty. `BestDefense` compares runs of equal
length and distinguishes older saves from a recorded zero. `GameplayToolkitView`
renders the marks once on an awarded victory. Defeats, benchmarks and test
launches leave the record untouched.

Difficulty variants can set enemy health, damage and movement-speed multipliers.
`WaveSpawner` applies them to each spawned or reused mob; the prefab remains the
source of base health, attack damage and movement speed. Level 1 uses 1.5x/2x
health and 1.08x/1.16x movement speed on Hard/Nightmare, while damage stays 1x.
`LevelDefinition.LevelWave.approachSpeedMultiplier` defaults to 1. Level 1
uses 1.5 for the opening stretch of the first wave on Normal only.
`DefaultNav` applies it once, after difficulty scaling, when the agent gets
a valid waypoint before the last segment. It restores combat speed on the
last segment, on leaving the route for combat, at the first navigation refresh
after taking damage, or on disable. A new route resets the previous march.
`MobSlowEffect` ends the march before capturing the speed to restore after a
pulse. Flying enemies use their own navigation and ignore this setting.
The shared gameplay scene
uses `LevelSetup.IsFirstLocation` to select first-location building rules.
`TowerPlacementZone` may hide a point there or use a location-specific loadout
without removing the point or its general options from later levels.

`MineIncome` tracks active surviving mines for income and the Bat target selector.
`PlayerWallet.AwardWave` records the base reward and resets the mine subtotal.
Surviving mines credit the same wallet through `AwardMine` during wave completion.
The next build phase displays both actual amounts for five seconds. Purchases
and trap refunds leave this breakdown intact.
Bat chooses the nearest surviving mine, then the base; Destroyer uses the
base-only selector. Spider and Shooter still use nearest-threat selection.
`PulseTower` excludes the Flying tag, grows its overlap buffer when crowded,
and damages each target once per pulse even with multiple colliders.

`PauseMenu` owns run exit confirmation in active Build and Combat phases. It
pauses the clock before showing the UI Toolkit confirmation and restores time
on cancellation or scene transition. A foregrounded Android run remains paused
after the app returns from the background. Closing the app does not serialize
an unfinished run.

## Building flow

```mermaid
sequenceDiagram
    participant Zone as TowerPlacementZone
    participant UI as Selection / upgrade modal
    participant Slot as BuildingSlot
    participant Upgrade as TowerUpgrade / BaseUpgrade
    participant Wallet as PlayerWallet
    Zone->>UI: Show choices after player waits in zone
    UI->>Zone: Submit selected option or upgrade request
    Zone->>Slot: TryBuild / TryUpgrade with current phase and unlock level
    Slot->>Slot: Validate availability and one action per phase
    alt New building
        Slot->>Wallet: TrySpend
        Slot->>Slot: Instantiate and record building
    else Upgrade
        Slot->>Upgrade: TryUpgrade
        Upgrade->>Wallet: TrySpend
        Upgrade->>Upgrade: Apply stats and notify listeners
    end
    Slot-->>Zone: Success / failure
    Zone->>Zone: On success, animate new building and refresh visibility
```

`BuildingSlot` is a plain C# object. It owns the built-object references and
`UsedThisPhase`. `BeginBuildPhase` clears the action limit without removing the
building. Purchases reject the wrong slot type, options outside the loadout,
negative costs, missing wallets, insufficient coins, locked slots and combat.
The phase and unlock checks run at submission time, including upgrades.

`TowerPlacementZone` keeps the existing serialized Inspector fields, so current
prefabs and scenes need no field migration. It handles player proximity, progress
indicators, modal interactions and spawn animation. Its public building properties
delegate to its slot. Leaving the zone, losing interaction eligibility, combat
and disabling the zone close its owned panel. Shared panels record their owning
zone; overlapping zones cannot steal or close another zone's interaction.
Build and upgrade submissions recheck physical proximity before spending coins.
An optional `requiredBuiltZone` reference keeps a point hidden until its source
point has been built. The prerequisite is checked again when a purchase is submitted.
The city prefab has no assigned prerequisite zones. Its town-hall
thresholds and per-pad loadouts unlock the two initial cannon pads, then two
mixed cannon and Pulse pads, then two mortar pads.
The panel roots have no active full-screen backdrop or pointer blocker, and no
Close buttons. The joystick remains available while a panel is open.

`LevelGrid` defines placement geometry. Its custom Inspector supports level authoring.
The selected scene grid draws cell and building-footprint previews even with
Scene view Gizmos turned off. **Добавить площадку** at the top of the Inspector
focuses the Scene view and starts placing zones. Placement first fixes the
future building footprint, then restricts the interaction marker
to adjacent free cells. `LevelGrid.GetAdjacentZoneAnchors` also offers the shared
edge between two cells, including either end of a one-cell facade. The node
defaults to the middle of its chosen side. Shift allows individual cell selection.
`LevelGridPlacedZone.ZoneCell` stores a 1×1 cell or a 2×1 / 1×2 reservation.
`GetMarkerCenter` keeps a shared edge aligned with the grid. Rendering and
selection use a one-cell square there, while occupancy checks reserve both cells.
The connected `TowerBuildZone` prefab keeps its spawn
point at the building anchor and its marker at the selected side.
`LevelGrid.GetPlacementCenter` offsets anchors touching the left, right or rear
edge by the grid's optional `perimeterInset`. The courtyard uses 1.55 m at
the sides and 1.20 m at the rear to clear the wall built along the floor edge.
The floor, power seams, cell indices and separate gate grid stay fixed.
The inspector's Align command updates saved positions after inset changes.
The first placement faces the marker. `PlotRotationTool` turns the construction
anchor independently in quarter turns, or half turns for a gate. Moving a marker
or aligning a grid preserves that orientation. Resizing a wall along a different
axis turns the span with it. Existing footprints and markers block occupied cells. Runtime purchase
and interaction rules remain in `TowerPlacementZone` and `BuildingSlot`.
Grid-created zones carry `LevelGridPlacedZone` authoring metadata so clicking
their footprint or marker selects the pair. A line shows their relationship,
and the LevelGrid Inspector can move either the building with its marker or
just the marker, or delete the pair. Placement checks ignore the selected
zone's old cells during a move, while all other occupied cells still block it.
Unity Undo handles creation, movement, deletion and type changes; at runtime
the saved footprint determines wall length. The build option sets one price for
the whole wall.
Each grid is independent; the Scene view painter checks zones across the scene
for occupied cells. A temporary purple model follows the pointer. Each
grid-created zone stores an automatically chosen representative preview prefab
for its building type; the selected grid draws
cyan editor-only ghosts for its placed zones and red/orange occupancy marks for
all building footprints and interaction cells. Preview objects have no active
behaviors or colliders and are destroyed when the grid is deselected. Existing
zones without a saved model use the first matching option in their loadout.
The grid's Wall tool takes a first and last cell to reserve a one-cell-wide
horizontal or vertical span. Only interaction cells along the long sides are
offered, so `LevelGrid.GetBuildingRotation` keeps the wall model aligned with
its occupied cells. `LevelGridPlacedZone.BuildingCells` retains each wall's
individual length; the selected zone can be resized without changing the grid's
other buildings. `WallSpan` repeats sections at the cell pitch and sizes one
shared collider and carved NavMesh obstacle to the full span.
`BuildingSlot` charges the Wall option's fixed price for the whole span.
Wall locations are authored through the grid.

`TowerPlacementZone` starts `BuildingProjection` after a successful purchase.
The effect uses the existing meshes and their textures. The projection fills
from the ground up on buildings and from the gate outward on walls, then
restores the original materials.
`TowerPlacementZone` starts `BuildingUpgradeFeedback` after the slot commits
an upgrade. The temporary world-space badge uses the same level number as the
upgrade card, and the pulse restores the building's renderer properties when it ends.
`LevelGridTileSurface` can generate a separate preview floor with per-cell or
continuous UVs and an optional collider. The city's authored `Base courtyard`
has its own surface. All three maps use `MapPaving` for sparse 4 m cell overrides.
It combines the edited cells into a temporary mesh with asphalt, sidewalk and
courtyard submeshes. Erasing cells reveals the imported surface and markings.
Painting has no effect on navigation, bounds or waypoint data.

The **Редактировать карту** button on any campaign level opens its prefab
and selects the main grid. `CampaignMapTools` provides the Scene toolbar for
switching maps, painting, picking whole props and moving route anchors. Grid
occupancy includes the separate wall grids in the prefab. `CampaignPlotEditing`
keeps lane gates on their assigned edge, moves the last approach along with
the gate and protects linked gates and the town hall from grid deletion.

`TowerSelectionModal` owns both construction and upgrades as data for the
UI Toolkit build panel. Zones supply their validated purchase
operation and the original `BuildingSlot.BuiltOption`, so the same name, icon and
authored progression remain available after construction. The separate
`TowerUpgradeModal` controller and prefab have been removed. A card from an older
opening cannot submit a transaction after the panel is closed or repopulated.

`BuildingLevelList` reads prefab stats and every authored upgrade without spawning
objects. Cannon and mortar ranges come from `DetectionZone`, pulse range from
`PulseTower`. Every range multiplier applies to the original radius. The build
panel shows the radius or the surviving mine's income before purchase, then
compares current and next-level stats. A separate UI Toolkit element draws
each upgrade arrow between the values, independent of the localized font.
For a core upgrade, `GameplayToolkitView`
compares the options available at both core levels via `TowerPlacementZone`.
It removes existing types by prefab and respects location and prerequisite checks.
`MortarTower` uses `DetectionZone` to choose a target position, while
`MortarShell` owns the arc and one-hit-per-enemy splash at that position.
`GroundTrapPlacement` validates the ground below the hero and spends credits
only during preparation. The same HUD slot and F shortcut recover the nearest
armed mine within reach and refund its cost. Each placed mine displays its
damage radius in preparation. Combat uses this HUD slot for squad rally. `GroundTrap` uses a kinematic trigger to detect a
ground enemy. Each blast damages enemies once, with solid cover blocking damage.
`WallCollision` keeps the wall's collider and carved NavMesh obstacle active only
while its `TowerHealth` is alive. The Level 1 perimeter scenery leaves the front
and rear entrances open. Each purchased `WallGate` opens for R-07 and allied soldiers and
provides a NavMesh link on the Allied Gate area, excluded by ground enemy
agents. Ground enemies approaching a closed gate choose the shared wall health
and approach individual points across its street-facing frontage.
A gate in the open passage state cannot receive enemy attacks.
A breached wall disables its collider and obstacle until wave-end repair.
`BuildingSlot` sorts available choices by cost,
preserving loadout order for equal prices.
`BuildingSlot.CanInteract` hides built-building points unless a next upgrade is
unlocked; Town Hall points need only a remaining level. Town Hall changes refresh
zone visibility immediately. Insufficient funds disable purchasing in the panel.
`TowerPlacementZone` creates a floor-facing sprite from its authored zone icon
and a world-space progress ring at runtime. The ring appears while R-07 is in
the zone, fills before opening the UI Toolkit build panel, stays full while the
choice is open, and disappears immediately on exit. The zone controller stays
active when a LevelGrid point uses its own GameObject as `visualRoot`, allowing
town-hall and prerequisite unlocks to reveal it later.

## Allied squads

`TowerLoadout` offers the melee barracks card at town hall level 2 and the ranged
card at level 3. The ranged card builds `BarracksRanged`, a variant of the melee Barracks
prefab with `squadType` set to Ranged. Each barracks trains its entire `squadSize`
from its selected ally prefab; the squad type stays fixed after construction.
When an ally dies, its slot respawns with the same selected type. Both types
obey the existing formation, attack and follow commands. A ranged `AllySoldier`
requires an assigned `Projectile` prefab and fire point; its shot deals damage
only on projectile impact. The `Ally Ranged` prefab is a variant of `Ally Soldier`.
In autonomous combat, each soldier scans the active `MobHealth` set in its scene
on its destination refresh interval and selects the nearest enemy with a complete
NavMesh path to a position within attack reach.
`SquadOrderController` handles taps and mouse clicks on the barracks badge.
`MapCameraBounds` uses the active level's ground collider for both framing
and order raycasts. `CampaignPrototype` supplies this collider from the selected
prefab. The order view keeps the camera heading and tilts up to
a 74-degree overhead view, allowing room for the prompt and cancel button.
Orders wait for the camera to settle. Cancellation preserves the guard point.
After confirmation or cancellation the view returns to Cinemachine. Each
`BarracksBuilding` validates the NavMesh destination, returns the route corners
for brief line feedback, and owns one independent
guard point for its squad. The follow toggle uses the same `AllyCommand`
state and highlights both the mobile and desktop controls. Soldiers hold their assigned formation and acquire
enemies near that point during combat; replacements inherit the order. The
Rally button temporarily switches all squads to following the hero and restores
their own guard/default modes when switched off. A lightweight world ring shows
the selected barracks and each assigned guard point.

`SquadPositions` samples a row on the NavMesh for each barracks and checks
the approach to each active build site, including both sides of a gate.
The first candidate faces the road in front of the barracks. If it would
occupy an interaction area or another plot, the squad checks the flanks
and rear before trying a more distant row.
The guard marker retains the point the player selected. If that point is
reserved, the squad looks for a clear row nearby on the same side of the
obstacle. A failed search leaves the previous order intact. Each recruit
or replacement assembles at its home slot and starts `AllyAssembly` on
the soldier's effects source with the 0.62 s projection. Soldiers ignore
collisions with the hero in formation, guard, attack and follow modes.

## Player health and enemy roster

`EnemyLoadout` lists the enemy options that a wave may spawn. Enemy defeat
advances wave and combat statistics.

`LevelSetup` ignores physical collisions between Player and Enemy layers while
the level is loaded, so the player cannot stand on mobs. `PlayerHealth` restores
only collisions it temporarily changed during ghost state. `HealthBarManager`
projects HP into UI Toolkit from scene anchors and owns binding lifetimes.

`FirstLevelTutorial` stores which first-level hints have appeared. The ultimate hint
waits for a target and a ready ability after the auto-fire hint. Losing the target
hides the prompt. The hint does not restrict ability input. `GameplayToolkitView`
supplies the current build offer, phase and combat context. The settings screen queues
a replay in local preferences and the next first-level entry consumes it. The main menu
builds the guide from `TowerLoadout` previews and the localized unit entries saved in
MainMenu. It tracks discovery of the Pulse tower independently of run state.

The guide and wave forecast both read enemy portraits from `EnemyOption.icon`.
Each enemy card in `MainMenu` references the same option used by the waves.
Only other units and the trap have a direct `preview` sprite. Keep enemy
portraits in `Art/UI/Previews/Enemies` and update the option when replacing a model.
Selecting a guide entry reuses the visible buttons. It changes the selected
class, the detail panel and the Pulse discovery badge in place. Rebuilding the
scroll view and focusing a replacement button can move a row under the player's finger.

On its first checkout from `MobPool`, each enemy requests one death effect
from the shared `MobDeathBlastPool` on its spawner or benchmark container.
The reserve builds one inactive clone per frame up to 48 per owner. Separate
prefab queues preserve effect identity. Each checkout restores the authored
scale times the current enemy multiplier and applies the sound gate before
activation. Expiry uses scaled time. Recycling clears particles, stops audio
and resets mute flags. The prefab's pitch randomizer runs once per clone.
Overflow and standalone deaths still instantiate an independent effect.
The owner and its reserve leave the scene together.

`FlyerExhaust` on Bat measures world displacement in LateUpdate against
`FlyingNav.CruiseSpeed` and scaled frame time. Both nozzles use a shared
four-triangle mesh and the existing additive flight material. A stopped
flyer hides the renderer, pause preserves the last pose, and death or pool
return hides both plumes. On checkout, the component samples the new spawn
position before measuring travel. It never writes to the navigation transform.

`MobAttackWindup` is assigned only to the Destroyer and Shooter prefabs.
`MobCore` cancels preparation on target changes, loss of range, an inaccessible
gate, death or deactivation. The combat behavior commits the hit or projectile
after the scaled delay. The shooter checks cover at both ends of preparation.
The next cycle starts one attack interval after the previous start. The
warning restores the previous renderer property block on exit.
`HeavyRobotMotion` owns the Destroyer's rigid joints while its Animator is disabled.
Distance travelled drives the step. The two arm segments pull back and thrust
forward with the existing windup. Only a committed strike plays the follow-through.
Disabling the pooled robot restores its rest pose.

Enemy combat behaviors report attacks on the core through `MobCore`. The core
keeps attackers registered between strikes and releases them when they leave
attack range, change target, die, or return to the pool. `GameplayToolkitView`
uses this state for the warning, plays the wave-start clip on the combat phase
event, and highlights the ultimate when it becomes ready again.

`GamePerformanceSettings` saves lighting, normal maps, SSAO, Android render
quality, and the independent Android render scale. Each URP asset includes
renderers with and without SSAO so both variants are available in Player builds.
The level camera selects the renderer on entry, and the benchmark temporarily
switches the camera renderer for its comparison stage.
It selects the saved Android Quality Settings level at startup and on level
entry. Medium and Low use separate URP assets with an SSAO-disabled renderer.
The render scale overrides the active profile at startup and level entry.
At level entry and when a mob, building, or ally is created, `GraphicsMaterialProfiles`
assigns shared material variants from the catalog baked by **Tools → Tower
Defense → Refresh Graphics Materials**. The catalog supports opaque URP Lit and
Simple Lit materials and preserves custom Shader Graph materials. It borrows
renderer and material lists during each traversal, including inactive children.
The standard lighting profile with normal maps skips the traversal.
`PerformanceMeasurement` uses bounded timing distributions to collect frame
times and optional platform counters throughout each unpaused run. After the
last benchmark stage, the Player log includes P95 and P99 frame time in ms
for each stage. The gameplay view stops sampling at the outcome and shows a
summary with a copyable report.
The Graphics menu starts `PerformanceBenchmark` on the first map through
`RunSelection`. It presents the same fixed camera and activates 0, 16, 32 and 64
enemy models in sequence, sampling each stage separately after warm-up.
The 0- and 64-model stages are repeated with one temporary graphics change per
profile. The benchmark restores render scale, camera shadows, and renderer SSAO
on completion or disposal. The report stores the settings used for each stage.
The Combat tab measures live AI and combat with the same target of 32 active
enemies and 0, 6 or 12 towers. The setup uses the level's tower loadout and mixes
cannon, pulse and mortar towers. Enemies spawn at 0.07 second intervals until
the target count is reached and deaths are replaced during the sample. The
report includes the number of enemies spawned and the observed peak. Benchmark
mode blocks campaign waves and progression rewards.

`ResponsiveGameplayHud` selects Mobile or Desktop UI Toolkit controls from the
build target. Editor `Automatic` previews the active build target. The Inspector
override can switch the HUD during Play Mode. The main menu and HUD share the
desktop platform check and reuse their UXML with desktop layout rules.
`PlayerMovement` accepts WASD, arrow keys, and movement from the UI Toolkit
joystick. Space and the HUD button call `PlayerUltimate`, which owns automatic
and manual charging. `GameplayToolkitView` dispatches desktop HUD shortcuts to
the same actions as the buttons and routes focus to the current panel. During
squad orders, `SquadOrderController` moves the order point with the arrow keys
and validates the route through the same code used for pointer orders.

## Upgrade data and display

`TowerUpgrade.GetCurrentStats` reads current component values. `GetNextStats`
returns the next level calculated from cached original values, not the previous
upgrade's results. The same calculation supplies tower upgrade application.

`BaseUpgrade` exposes current and next health through the same `BuildingStats`
value type. Missing stats are nullable: a mine has income and HP, but no attack
stats. A maxed building returns no next snapshot.

`UpgradeStatsFormatter` owns labels, ordering, number formatting and lock messages.
Both upgrade modals use it. Gameplay components no longer produce UI strings.
Existing multipliers, costs, HP top-ups and the displayed base-level numbering
are preserved.

## Courtyard and campaign checks

`CourtyardDetailBuilder` bakes the beacon and side-channel meshes into the
city prefab. `CourtyardLighting` listens for core replacement, death and
town hall upgrades. It switches the shared mesh from 4 to 28 triangles at
level II. One transparent renderer uses the existing ground light shader.
`WaveEnvironmentLighting` drives its strength during phase transitions.
Only the city instantiates the street lights and binds their phase settings.

Both flat campaign maps set the height of R-07 from the top of the floor
and the sphere collider, then lock vertical movement. The main city keeps its
original physics. The control centre prefab supplies the live flank mine
positions to gameplay and the generated comparison. The sketch test retains
the historical comparison. The HUD moves an entrance badge out of
the tutorial panel when their bounds overlap.

## Checks

Use **Window > General > Test Runner** to run `TowerDefense.EditMode.Tests` and
`TowerDefense.PlayMode.Tests`. See the README for commands and coverage limits.

The two explicit `StageZero` scenarios reuse `PatrolRun` with a per-run
`PreparationLog`. They drive the player through the entrance and between
purchases with normal movement input. `actions.csv` tracks choices and credits.
`timeline.csv` partitions preparation and combat time. Ground units crossing
the entrance and damage to an actual wall gate are distinct events.
These measurements describe scripted play. The harness does not estimate
how long a human player spends making decisions.

The explicit `StageOne` comparisons use the same timeline for two waves.
They isolate settings on live instances in the additive test scene.
The reference uses the original speed and two march multipliers.
The combined approach and drive run can be compared with each single change.
The speed comparison keeps preparation speed constant. The charge comparison
keeps the automatic charge fraction constant. The menu comparison changes
only the first cannon pad. A steering callback in `RecordWave` orders a return
to the core after the first normal shot on wave two. Test teardown unloads
the scene and restores the previous run settings.

The explicit `StageTwo` scenarios create a temporary progression state before
loading Level. They use `RecordVictory` and `TryUpgrade` on that instance and
check the actual health and shot damage after `PlayerSkillBonus.Start`.
On Nightmare, `StageTwoBudget*` reads the current campaign rewards. Other
`StageTwo*Nightmare*` comparisons use a cloned level with the original first
four payouts (4, 8, 4, 4). The credit experiment adds one to the third payout.
The 30 Hz combat runs share the patrol and purchases with the original opening.
Their frame timings cannot be used for performance comparisons. After 100 s,
the wave recorder allows up to 15 s since damage to a mob or the core, with
an absolute limit of 180 s. A timeout records the survivors and a screenshot.

`CitySupportSide` and `CitySupportFront` check a purchase and both directions
through the automatic gate. The forward trial moves the pad and anchor in
the additive scene and updates the reserved grid cells before construction.
It checks the route to the tower with the same grid reservations as the live
power network. The saved scene keeps its original positions.

The explicit `LevelTempoTests.GateImpact` scenarios share the fifth-wave setup
with `FinalWave` through `PrepareGate`. Movie runs step the simulation at 30 Hz
and read the Game View. Timing runs use the editor's variable frame step and
buffer damage and frame data until combat ends. `GateImpactBurst` and
`GateImpactNoBlast` inject 48 lethal hits two seconds after the breach.
The control clears the death effect reference on each live instance for
the duration of the hit and restores it in a `finally` block.

With Unity outside Play mode, **Tools > Tower Defense > Run Architecture Checks**
also runs the original regression sweep. It uses a temporary preview scene and
closes it afterward without saving.
They test cannon/pulse/mine/base calculations and display text, base-level unlocks,
HP recovery, purchase rejection, placement and one-action-per-phase behavior.
They are edit-mode checks, not a full playthrough or UI pointer simulation.

Required shooter and enemy-module references are now validated explicitly. Enemy
prefabs supply all three module references. Missing projectiles cannot turn into
instant damage, and missing wallets cannot make upgrade menus assume unlimited money.

## Attack range

`DetectionZone` defines a horizontal targeting radius and a separate maximum
height difference. A physics box query collects colliders; aim-point checks narrow
them to a cylinder and deduplicate damageable entities. This keeps aerial coverage
consistent with the ground range indicator. `GetClosest` uses horizontal distance
and drops dead/out-of-range cached targets. `Shooter` picks the nearest enemy
with a clear projectile path and checks each muzzle again before firing,
including delayed shots in a volley. Tower range upgrades change the radius;
vertical reach is configured separately. See `Docs/Balance.md` for tuning targets.

On the cannon, `Shooter.LateUpdate` asks `Tower.Track` to aim the turret and
barrel after the Animator has sampled its pose. The base stays fixed. The muzzle
is a child of the barrel bone and follows the end of the visible mesh. Both
axes must settle before firing. Acquisition checks cover from the turret axis
at barrel height, then launch checks the actual muzzle path. When an enemy
overlaps the barrel and its center is behind the tip, launch starts just before
the center to prevent a backwards shot. `PlayerGunAim` uses the same collider
center as the projectile for the robot's vertical aim, with its own joint limits.

## Session ownership

### Authored levels

LevelDefinition is a ScriptableObject containing presentation metadata, starting
coins and waves. It is the only authored source of the initial wallet balance;
PlayerWallet requires LevelSetup to pass that balance before its Awake. The
dedicated wave/group/entry types expose only the supported
authoring fields, without the spawner's legacy prefab or icon alternatives.
Validation rejects missing enemies, invalid counts/timings/rewards and invalid
spawn-point indices. CreateWaves copies data into fresh runtime arrays.

Enemy options reference the gameplay prefabs in `Prefabs/Mobs`. The nested
`Visual` instance owns the model scale and offset. Its animator uses the
gameplay controller with clips from the imported model in `Assets/Units/enemies`.
Mobs can switch to a targetable player within a short horizontal radius.
Outside that radius, each mob follows its configured building-target selector.

`MenuToolkitView` creates page selectors from `MainMenu`'s Levels list and previews
the chosen encounter. Start stores the asset and target scene in RunSelection, then loads
the shared Level scene. LevelSetup executes before the wallet's Awake and the
spawner's Start. It resolves the selection, loads the map, validates its entrances,
configures waves and sets starting coins. Direct scene entry uses its explicitly
assigned Direct Play Level. Missing configuration stops setup with an error.
Restart retains the selection but creates fresh runtime waves and coins.
`MainMenu` keeps selection and launch eligibility; `MenuToolkitView` owns the
interactive controls and visual selection state.

Unity Localization's `Game UI` collection holds the Russian and English UI
strings in `Assets/Tower-Defense/Localization`. The language controls in
`MenuToolkitView` set the active locale. Startup selects the saved preference,
then a supported device language, then English. `GameLocalization` loads the
active string table, updates Toolkit text and tooltips tagged in UXML, and
formats dynamic labels such as the wave counter and construction cost.
C# views use `LocalizationKeys` constants. Missing entries use the same key
in the table selected by `GameLocalization.FallbackLanguage`. Change that
constant to switch the fallback language across all views.

Main Menu and Play Mode subsystem initialization clear the static selection.

`MainMenu.unity` and `Level.unity` are the two build scenes. The menu presents
three ordered `LevelDefinition` assets. Their `unlockAfter` links point to the
preceding map. A saved Normal clear or higher on that map satisfies the check
in both the menu and `LevelSetup`. Each map keeps its own difficulty record.
`VictoryScreen` starts the next map on Normal. The final map offers the next
difficulty. Test runs skip permanent rewards and cannot advance the campaign.

The shared scene contains the player, cameras, lighting controller, HUD, audio
and session systems. All three definitions reference the same `CampaignAssets`.
`LevelDefinition.mapLayout` identifies the district independently of the progress ID.
`LevelDefinition.mapPrefab` references the editable `City.prefab`, `Factory.prefab`
or `ControlCenter.prefab` in the same folder as the level asset.
Test runs can change first-location purchasing rules while keeping the city layout.
`CampaignPrototype.Prepare` creates one district before wave configuration.
For the first map it instantiates `Levels/City.prefab` under an inactive parent,
binds the camera ground, route, street lighting, collector and approach, then
activates the authored grid and baked NavMesh. The player starts at the prefab's
start marker. Six spatial alarms stay bound to the combat event in the shared scene.
`CampaignCityNavigation` compares the city's static collider transforms and shapes
against the previous prefab on save. When they change, it bakes a separate
navigation asset, preserving the original bake.

Each street lamp has a vertical capsule centred on the pole, leaving the space
under its arm clear. City poles carve the walking mesh. The background lamps
on the two other maps stand beyond the walking mesh and only need the capsule.

For locations 2 and 3, `CampaignPrototype` on the map prefab holds the links
to entrances, routes, gates, yard, floor, boundaries and player start.
`CampaignDistrict.Read` derives plot locations from the saved building anchors
and the lane plan from each entrance's `SpawnApproach`. The two districts have
their own street meshes and share references to art and materials through
`CampaignAssets`. The factory melee catalog is a persistent loadout asset.
The runtime builds the gate sectors, pad outlines and window mesh, then
installs navigation based on the saved colliders and checks purchase positions.
Unload releases generated meshes and navigation. Editor test launches and
ordinary runs share this code path.

In the city all waves spawn at one stormwater collector. Ground enemies use the baked
approach from below street level. Flying raiders spawn above the opening and
fly straight toward their selected target at hover height.
After the combat phase starts, the spawner waits for any assigned
`SewerSpawnHatch` on the wave's spawn points to open its two sliding panels.
The floor mesh descends below street level, and the ramp is included in the
NavMesh bake. The hatch closes after the wave or on defeat. Spawn points
without a hatch need no delay. The collector's street guard blocks the player
at the mouth of the ramp while allowing the enemy route.
The player can leave the courtyard to explore the surrounding streets and
inner courtyards. Low fences close roads where they meet the playable
perimeter, and invisible colliders complete the perimeter along building
frontages. `Playable ground` ends at that perimeter and retains the collector
ramp. The streets and continuous visual ground extend beyond the colliders to
cover the follow camera. They are clipped to a 384 × 216 m rectangle in
`City street grid.asset`. Background building instances stop at the separately
planned housing boundary. The courtyard driveway is where the player builds
the gate and wall. The streets encircling the courtyard are 8.5 m wide, with
14 m between each inner curb and the courtyard deck. City houses in that
strip use 8 × 8 m plots on the 2 m city layout grid. The angled model
imports retain their original scene scale when the street-facing façades are
rotated into place. Their physical footprint follows the final renderer bounds
inside the playable perimeter. The collector route and the baked NavMesh use
the relocated north street and the same central driveway. Complete crosswalks
are painted inside the playable perimeter.
`YardPowerDisplay` enables the network once the node is built and turns it off
when the node is destroyed. `YardPowerNetwork` listens for construction and tower
health state changes. It routes through the saved `LevelGrid` seams, keeps one
copy of each shared conduit segment, and draws the animated network in one mesh.
The trunk ends at a lit junction near the middle of the yard. After power
reaches the junction, branches run from it to purchased buildings, including
the gate. Endpoints within a rail's half-width of its axis are aligned with the
seam to avoid short sideways turns. When a building breaks, only its unshared
segments retract. For all three turrets, mines and both barracks, `TowerHealth`
plays `TowerDeathBlast`, hides the model and waits for power to reach it after
the wave. `TowerPlacementZone` supplies the construction material for the
restoration pass. `WallGate` keeps the perimeter standing and projects only
the two leaves after the breach closes. The base is terminal. Its death event
disables the base and pauses gameplay, so its independent blast uses unscaled
particle time and destroys itself on completion.
Moving a placement in the editor supplies the branch's new destination on the
next run.

`PlayerRecoveryView` subscribes to `PlayerHealth` and reuses one instance of
`R07Recovery` per player. At destruction, the player spawns `HeroDeathBlast`
with the dedicated `R07Explosion` audio clip on the effects mixer.
`PlayerRecoveryEffect` scatters nine pieces at the
death location while the energy core follows the player. During the last 40%
of healing, `BuildingProjection` takes its progress and height from the moving
player. Respawning restores the original renderers and materials. The effect
owns no hitboxes, combat state or respawn timer.

Ground enemies follow the authored right-angle street waypoints to the base
entrance. A spawn point can provide its own `SpawnApproach` waypoints. The
spawner validates the list and uses it for the initial lane offset and navigation.
Unmarked entrances use the common approach. Player aggro and defenders in attack
range can interrupt the approach. Ground shooters check projectile clearance when
updating their stopping distance and during windup. A blocked shooter continues
toward the target until it has a firing line.
During preparation, `EnemyRoutePreview` validates those same straight legs on
the NavMesh and projects them as separate strips in a single mesh. The visual
projection continues to the authored entrance threshold, including when a closed
gate blocks navigation. Arrows fade near the turns.

The seeded-wave prototype and inline scene waves have been removed. WaveSpawner
holds only a runtime copy of the selected level's waves. Missing level setup
stops the spawner with a configuration error instead of creating an empty session.
During preparation, `GameplayToolkitView` builds the wave forecast from the
same `WaveSpawner.GetWavePreviewEntries` snapshot as the map markers. The
spawner combines counts by spawn transform and enemy prefab. Each numbered exit
has one row under the wave card. Only present enemy types take space, in their
authored order. One button below the wave heading contains the localized
enemy count and the list. Expanding it replaces the count with the first
row in place. Subsequent rows extend downward. The list closes on
a second click, Escape, opening another panel, or a phase change.
Map badges remain visible while the forecast is collapsed. Off-screen points
show the exit number, direction and distance. Both touch and desktop layouts
reserve space for the start button below the distance label.

`CampaignSketchTests` uses temporary spawn transforms and the actual
`WaveSpawner.SpawnSequence` to populate `Tools/CampaignSketch.html` in
`TestResults/Preview`. It reads both speed settings from the Level scene.
`CampaignSketchTests.SavedPlan` reads each district prefab using the same conversion
as gameplay. The HTML file is an exported study. Unity holds the editable map.
The editor-only `CampaignMapStage` opens an isolated preview from
**Tools → Tower Defense → Campaign layout**, the level Inspector or the grid
Inspector. It instantiates the chosen prefab and assembles the same perimeter,
windows and pad outlines as gameplay. Only play mode installs navigation.
The preview uses each plot's authored model or the first matching option
in its loadout. Clicking the footprint or marker selects the pair. A rotation
opens the matching plot in Prefab Mode and updates the saved building anchor.
Moves preserve this heading. Closing the preview releases its temporary meshes.
`CampaignMapStageTests` checks the preview. `CampaignAuthoringTests` uses temporary
asset copies for save/reload checks. `CampaignAuthoringPlayTests` loads edited
in-memory copies in the shared gameplay scene.

The editor shortcut `CampaignPlaytest`
selects a test run and temporarily assigns Level as the Play Mode start scene.
For the factory and control centre, `CampaignTerrain` builds navigation
from the colliders for buildings, boundaries and entrance approaches. The initial navigation surface is open all around
the yard. Its bake origin is offset by one metre to avoid a polygon seam
on the straight control-room approach. Every gate owns one inactive perimeter
sector. A successful purchase enables its colliders and carving obstacles
and starts the construction projection. Each sector spans half the factory
yard or one of the three fronts at the control room. A breach opens only
the three-cell gateway. The flanks retain collision.
Both districts share a 26 by 20 grid with 4 m cells. Gates use the wall kit's
2.6 m pitch. Each purchase marker has its own saved grid address. The node's
marker straddles the two front cells. The painted corners sit 0.45 m inside
the plot boundary. Both district prefabs include the streets and sidewalks
beyond the playable area. The surrounding blocks are renderers only. The order surface, edge colliders
and navigation stay inside the district. Ground units enter via the sliding
collector or through a covered passage. Only the collector uses the sloping
navigation surface. The player can walk over the closed hatch. Each entrance
has a single approach from the district. The piers, hatch housing and rear
boundary have corresponding colliders and navigation blockers. The decorative
streets stop at the avenues instead of continuing behind each entrance.
Each `DistrictBlock` groups the facade, collision and roof equipment.
`CampaignFacades` applies the block transform to side and rear glazing in a
single window mesh. The Player releases readable mesh data for the generated
glazing and lane paint. The Editor keeps it for geometry checks. The saved
street mesh survives scene unload.

`StreetDetailBatch` marks small, fixed groups of decorative parts on the three
level prefabs. It merges compatible direct children by shared material at
startup. Source transforms and colliders stay intact. Disabling the component
restores individual rendering and unloading the scene releases generated meshes.
Keep moving parts, warning lights and independently toggled objects outside
these groups. See the [rendering measurements](Street-Rendering.md).
The city and the campaign share `WallSpan.BuildSectionModels`. The layout builder
uses the district's wall kit, aligns its sections at the corners and keeps
one collider per straight run within each sector. Health belongs to the gate span.

On Android the wall prefab uses the two meshes in `Art/Buildings/Current/Wall/MobileWall.asset`.
The 856-triangle section retains the original bounds and material. The gate flanks
and independently rising front use individual sections. Fixed runs use groups of
four plus single sections for any remainder. The strip repeats the section at
`oneCellVisualWidth / WallModel.localScale.x` in mesh space. If the prefab pitch
changes, rebuild the strip and run `LevelGridTests.FixedMobileWallStripsCoverTheSameRun`.
The gate leaf, damage overlays, collision and navigation still use the authored setup.

The explicit `LevelTempoTests` campaign trials log purchases and combat separately
under `TestResults/Tempo`. Each trial runs a real wave with only the authored
construction budget and mine payouts. The Normal comparison fixes the purchase
sequence while changing guard orders. Test setup moves the hero between pads
during preparation. In combat it sends movement and ultimate input. A stalled
assault can trigger a pursuit order after 80 seconds, recorded in `firstPursuit`.
The wave fails the trial if enemies remain at 200 seconds.

LevelDefinitionTests covers asset validity, runtime-copy isolation, restart,
scene isolation and rejected configuration. LevelSetupTests checks actual
Awake/Start ordering, initial coins and wave configuration across recreated
sessions, and rejection of nonexistent spawn points. UIConfigurationTests
protects serialized menu/modal references and persistent actions.


### Session state

`GameSession` is ordinary C# with no Unity dependencies. It receives wave rewards
and an explicit reward operation. It owns the phase and next-wave index, rejects
duplicate or out-of-order completion, and treats victory and defeat as terminal.
Completion commits its state before notifying the wallet, preventing a wallet
listener from awarding the same wave again.

`LevelSetup` snapshots projected mine income at combat start.
The five-second build-phase receipt uses the wallet's actual payout and
includes the starting forecast when mines have missed a payment. Repaired
mines and purchases during that receipt affect the next forecast only.

`WaveSpawner` adapts those rules to Unity coroutines and existing phase events.
It observes base creation/removal because the town hall is built during play;
subscriptions are detached from the exact base instance on replacement/disable.
Base death defeats the session and cancels spawning/completion coroutines.
The wallet, victory screen and game-over screen use assigned references.
Screens display outcomes; they no longer determine them.

## Health presentation lifetime

`Damageable` has no health-bar references or registration calls. `HealthBarBinding`
owns the health target, optional position anchor and death visibility.
Active bindings register in a UI-only registry. `HealthBarManager` accepts only
bindings from its scene and projects their HP into a non-interactive
UI Toolkit layer supplied by `GameplayToolkitView`. Both creation orders work;
disabling either side releases its entries. Bars at full health or on dead
entities hide according to binding and manager settings. Scene unloading removes
the layer and registry entries. Regression tests cover binding order, repeated
enable/disable, replacement and scene unloading; full-level visual checks remain
separate.

`MenuToolkitView` and `GameplayToolkitView` own the presentation layer. Their
UXML, USS and shared PanelSettings live under `Assets/Tower-Defense/UI/Toolkit`;
the C# views live in `Scripts/UI`. MainMenu and Level contain no
Canvas. The views read state from menu, wave, wallet, progression, audio, pause,
build selection and squad order components, then send actions back through them.
The mobile joystick writes a normalized vector into `PlayerMovement`; desktop
keyboard movement uses its existing path. `TowerSelectionModal` exposes build
offers without instantiating uGUI cards. `GameplayToolkitView` renders those
offers, zone progress, spawn previews and combat overlays. `HealthBarManager`
projects entity health into the same panel.
`ToolkitPanelMotion` owns cancellable panel visibility transitions, using the
unscaled UI scheduler and shared `Motion.uss`. Hidden panels stop receiving
input as closing begins; reopening cancels pending hiding, and disabling a view
cleans up scheduled callbacks. Menu pages fade in at full size. Gameplay overlays
remove the outgoing panel from layout before animating the incoming panel so it
stays centered while switching between pause, settings, and confirmations.

## Next boundaries to improve

- Make tower combat shutdown explicit instead of disabling every neighboring script.
- Define ownership of ally death cleanup and replacement.
- Replace singleton lookups selectively with explicit dependencies when touching
  those systems; a new dependency-injection framework is unnecessary.

Player weapon presentation: `PlayerGunAim` applies vertical pitch to both robot
gun bones after animation, while `PlayerMovement` owns horizontal turning.
The Player prefab assigns both bones explicitly; muzzle markers are children of
their respective guns. Elevation/depression limits and turn speed are tunable on
`PlayerGunAim`. Target loss returns the guns to the animated pose.
`MenuToolkitView` holds the draft hull and guns until Equip calls
`PlayerProgression.TryEquip`. The shared module saves immediately. Old v2
profiles default to the standard hull and guns. Both preview and gameplay
derive their numbers from `R07Build`. The menu clones only the model into
`R07Portrait`, renders during the turn and releases its texture on exit.
`R07Rig` attaches the selected meshes to the two animated gun bones and
upper hull. The right arm also carries the ultimate. Each rapid gun has its own
`R07Rotor` drive. The shot event spins the `RotorBarrels` child on that arm
around local Z. Its parent handles recoil and the original bone handles aim.
Each twin gun has two `TwinBarrel` children sharing a mesh. The shot event
retracts the barrel that fired and aligns the normal muzzle with the next
barrel. A volley retracts both. All moving parts belong to the recovery view.
`R07ShotColor` tints spawned player effects and preserves the alpha curves.
Shared effect assets stay unchanged for mortars, other towers and allies.
`Shooter` schedules
per-arm timers for R‑07 and preserves the volley path for everyone else.
`Projectile` applies cryo through `MobSlowEffect`. `PlayerHealth` absorbs
damage before applying any remainder to HP. [Equipment reference](R07-Armory.md).

`GameplayToolkitView` shows node damage with a brief red edge alert and reads
the node's current health directly from `Base`.

## Menu screens and audio preferences

`GamePerformanceSettings` initializes frame pacing before scene load and owns the
saved FPS visibility preference. The UI Toolkit views expose that preference in
their settings panels and display FPS using unscaled frame time, including during
pause. Frame-rate policy and the UI Toolkit FPS readout are covered by
`FrameRatePolicyTests` and the gameplay view checks.

MainMenuScreens owns home, level selection and settings visibility. MainMenu owns
the selected level and explicitly colors the active page independently of keyboard
focus or button disabled state.

GameAudioSettings loads master, music, and effects preferences before scenes start.
Effects use AudioListener.volume with master and effects gain, including spawned
and pooled effects. UI changes are persisted on leaving settings and disabling
the menu. BackgroundMusic uses a single looping source that persists between
scenes. Music uses master and music gain.

The `K7 Mix` Audio Mixer sets the mix levels for music and effects. The effects
bus contains separate groups for player weapons, defenses, explosions,
construction, and alerts. The shared TowerLoadout assigns the group for
construction sounds spawned by build zones. The saved volume controls continue
to scale all of these sources.

PauseMenu keeps gameplay paused while its UI Toolkit audio panel is open.
`GameplayToolkitView` binds the same GameAudioSettings preferences as the home menu.
Both outcome screens offer replay and the main menu. On victory, an authored
`LevelDefinition.nextLevel` takes priority. The city leads to the factory and then the control centre.
After a campaign win the player can start the same map at the next unlocked
difficulty, up to Nightmare. Test sessions never unlock progression. Main-menu
transitions clear the selection and restore time scale.

`LevelSetup` records the first-wave opening in the city, the first wave with core
damage and the last confirmed shortfall between expected and paid mine income.
The build-phase event follows mine payments. A failed wave cannot create a missed
payment. The HUD uses the same forecast for its five-second receipt. Outcome
text is computed once per result and refreshed on language changes. The hints
do not modify rewards or write to the profile.

Both allied squads inherit the RobotDeathBlast effect from Ally Soldier. The
yard power network routes the wall branch to the fixed section beside the
gate. Opening the gate leaves the power connection in place.

PlayerGunAim now also pitches the explicitly assigned head bone, restoring its
animated pose before each frame and on disable, just like both weapon bones.

`PlayerUltimate` attaches up to three orbs to the right-hand sockets supplied
by `R07Rig`. It splits damage across the volley and passes the gun type to
each `ChargeOrbProjectile`. Each projectile checks collision and visibility
independently. The leading orb owns the burst effect. Launch bonuses, audio
and cooldown apply once per volley. Cancellation clears every attached orb.
`PlayerUltimate` adds a five-second delay to its three-to-five-second charge
cooldown, for eight to ten seconds total. `GameplayToolkitView` shows the remaining
seconds and charge progress. Both
normal bullet prefabs fly faster; `Projectile` checks the movement
segment each frame so it cannot step across a target without hitting it.


## Projectile obstruction

ProjectileObstacles performs reusable swept sphere queries against solid Default,
Obstacle, Tower, Base and Mine colliders. It excludes the projectile, its shooter
and (for direct shots) its intended damage target. Projectile checks cover before
applying contact damage, including when a fast shot crosses its whole path in
one frame. Shooter, RangedAttack and AllySoldier supply the firing transform.
ChargeOrbProjectile uses a physical collision radius separate from blast radius
and explodes on scenery as well as enemies. The orb corrects its direction
toward a flyer locked at launch while it remains targetable and ahead. Death
clears the lock before reuse from the pool. Ground shots keep their direction.
MortarShell subdivides its parabolic
path and detonates at the first obstruction. Both splash paths check cover before
damage. Bullets use the short ProjectileImpact effect. MortarTower turns its
upper rig toward the target and launches along the muzzle angle. MortarShell
reuses the player's UltimateOrb visual and UltimateExplosion effect.
PulseTower separates attack windup from impact. The animation starts on windup,
then damage and the visible ring occur together when the head strikes.
