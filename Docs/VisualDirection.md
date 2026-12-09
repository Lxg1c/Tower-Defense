# Visual direction

## Authored level selection — 2026-09-20

The menu now presents Level 1, Level 2 and Level 3, with the same dark/cyan
controls and a preview of difficulty, starting coins, wave count and enemy types.
All load the shared Level scene. The previous seeded pack controls are replaced.
Nightfall: Kingdom Frontier TD is the user's gameplay reference; this pass adds
authored encounters, without adding progression unlocks or a separate map scene.

Verification: 44 Edit Mode and 17 Play Mode tests passed. Each of the three real
menu actions loaded its expected waves and coins; Level 3 retained its recipe
on scene reload. The menu was inspected at 1334×750 and 1920×750. When switching
from Device Simulator to Game View, the preview canvas needed a runtime refresh
to discard the simulator's stale dimensions. No preview-only changes were saved.
The existing Constant Pixel Size mode remains unchanged. These are Editor
startup and layout checks, not complete balance playthroughs or device tests.


## Modal, menu and environment pass — 2026-09-20

Build cards and the shared tower/base upgrade modal now use opaque dark surfaces,
smooth cyan borders, readable current/next columns and capsule primary actions.
Close buttons are explicitly wired in Level; prefab overrides are recorded so
scene reloads retain both styling and callbacks. Existing artwork and purchase
references remain attached. Main Menu uses the same palette for wave setup.
Its existing Constant Pixel Size canvas is retained pending the user's scaling
decision; the compact panel was checked at 1334×750 and 1920×750.

`MobileEnvironment.shader` is applied through `MobileRocks.mat` to the 38 rock
renderers in Level. It preserves the original albedo texture and tint, adds a
cooler shaded-face tint, soft main-light wrap and a subtle view-dependent edge
accent. The original rock material is retained for comparison/reversion. The
floor, trees, buildings and character materials are unchanged.

The shader targets opaque, unbaked environment meshes. It uses one albedo sample
in the forward pass, main-light shadows, spherical-harmonic ambient and fog. It
has instancing support and a shared per-material constant buffer, plus shadow,
depth and depth-normal passes used when requested by URP. It adds no full-screen
pass, geometry outline, normal-map sampling, additional-light loop or new texture.
It intentionally does not implement baked lightmaps, transparency or the full
URP Lit feature set; do not replace unrelated materials indiscriminately.

Verification: 39 Edit Mode and 15 Play Mode tests passed. The generated Main Menu
preview was compared with the loaded Level recipe for Air Pressure / seed 12345;
empty seed input disabled Start. A real cannon upgrade spent 4 coins, applied the
first tier, disabled the locked next tier and closed through the new callback.
Modal layouts were inspected at 1334×750 and 1920×750. The rock shader was compared
with the original material in Play Mode and reported no Editor shader messages.

These are Editor checks, not an Android/iOS build or a device GPU benchmark.
Before shipping, compare GPU frame time and thermals on the weakest supported
phone, including a full final wave, with the original and new rock materials.
Only retain wider shader adoption if that measurement fits the frame budget.

## Current direction

Move Level 1 towards an operational high-tech outpost: technical equipment,
service channels, cargo facilities, and restrained cyan/amber markings. Preserve
the original textured floor; keep building cells and combat approaches clear.
Use cyan/pink sci-fi accents consistently with the existing player and buildings.
Use quieter surfaces behind units, dark UI panels, near-white functional text,
and cyan for important actions. The UI Toolkit pass uses Oswald Bold for display
headings and Liberation Sans for functional labels and numbers; legacy screens
retain their authored fonts.

The November 2026 environment pass uses selected Kenney Space Kit models (CC0),
with a darker shared URP Simple Lit palette. Generated service scenery has six
combined material groups and about 7,850 triangles, with no additional lights or
shadow casting. Solid props carve stationary NavMesh holes. This is an Editor
visual/navigation check; mobile GPU cost still needs a device measurement.
Outside the base, a freight terminal, power yard and communications post give
the approaches distinct silhouettes while leaving the portal routes open.

The K-7 yard uses violet-tinted composite panels and paired power conduits.
Bright violet pulses travel from the node along a central conduit and three
branches with right-angle turns on each side. The conduits are dark until the
node is built.
The sidewalk immediately around the base stays open. Civilian workshop,
apartment and corner-office models make up the surrounding district.
Their Blender source is `ArtSource/Level1/K7CivilianKit.blend`. The
[facade concept](Concepts/K7-Civilian-Street.png) establishes the proportions
and material palette. Both layouts use the civilian models, terminal, substation
and operations centre alongside three buildings from the supplied city pack.
Buildings form rows across the street from the base, with space for sidewalks.

The `Остров моделей` object in `Level` references the
shared Editor-only `BuildingModelGallery` prefab. It sits beyond the playing
area and groups the city buildings, defense structures and small props for
inspection in Scene View.

The city scene uses world-space texture detail
for concrete courtyards, sidewalk slabs and weathered facades. Painted and
metal surfaces retain their original texture maps. Preparation uses warm
directional light and neutral fill. During a wave the directional light cools
and the street lamps cast amber pools. The lighting profile and material
overrides are assigned in the city scene.

The city facade meshes store a centre per window so entire panes share a
stable lit or unlit state. The glazing ranges from warm to cool interior
light across a common palette. The violet concrete yard is lighter than the
steel structures. Construction slots use their existing icons for available
actions.

## UI Toolkit composition

The menu keeps the original full-screen neon background, central title and
vertical capsule actions. Level selection and settings use compact central
cards, leaving the environment artwork visible. Building cards show each level
on its own row and shrink to their content when only one option is offered.
The gameplay HUD presents wave, time and enemy count as small independent badges,
with supplies at the opposite edge; offscreen
spawn badges clear the lower touch controls. The pause panel follows the
original centered composition. Review these screens in a device build before
removing the legacy Canvas presentation.
The Equipment screen uses the existing player portrait as its focus, with two
weapon modules beside it. Buttons use deeper rims, distinct icon plates and
pressed states while preserving the game's cyan and violet palette.

## Implemented in Level

- Grouped wave/time/enemy information and currency cards on dark panels.
- Cyan primary wave action and a larger backed pause control.
- Consistent typography in pause, outcome and upgrade screens; corrected defeat heading.
- Joystick, Home, Rally and charge controls share dark circular plates, cyan rims,
  white symbols and compact labels. Existing input handlers and charge/rally state
  indicators remain connected.
- The level's screen-space canvas uses a 1920×1080 reference and height-based
  scaling. HUD and touch containers stretch across the full canvas.
- A build-phase hint explains the home marker before the base exists, then prompts
  building/upgrading and starting the wave. Combat and terminal phases hide it.
- Wave-preview icons and counts share one card. A chevron points toward the spawn;
  cards stay above the lower touch-control region.
- The earlier flat-ground experiment was reverted. Level keeps the user's authored
  ground texture; subsequent material work must preserve it.

## Further refinement

- Compare player/enemy silhouettes in a full combat playthrough before changing
  lighting, outlines, effects or balance.
- Preserve ground texture while reviewing unit contrast and lighting.
- Extend onboarding with building costs and clearer marker symbols when reviewing
  the complete purchase flow.
- Review purchase cards in context: role, affordability, locked states and next stats.
- Verify touch reach and safe areas on physical target devices, and review all modals.

## Verification

The health-bar teardown exception was reproduced by a failing regression test
before the ownership/pool fix. Play Mode coverage also checks additive scene unload,
objective lifecycle and wave-preview positioning. All 11 project Play Mode tests
passed after the final code changes.

The complete runtime HUD was reviewed in Device Simulator at landscape 2658×960
(foldable) and 1334×750 (iOS Classic). The smaller layout exposed the preview/Home
label overlap, leading to the reserved touch region. Rechecked both layouts after
that correction and verified Pause/Resume on the compact phone. Restored the
foldable preset and exited Play Mode. These checks are not a Player
build, a physical-device touch test, or a full gameplay/balance playthrough.


## Touch-control edge correction

The open Level scene now uses SmoothControl materials for antialiased discs, rings
and plain icon strokes, avoiding the shaded built-in sprite's dark borders.
Home/Rally are 190, charge 260 and joystick 310 reference pixels. Verified in
Play Mode on punch-hole and compact iOS simulator presets. These scene adjustments
remain unsaved because the scene already contained unrelated unsaved edits.


## User-provided icons and Start layout

Converted the new FlagIcon, homeIcon and lightningIcon scene objects from
world-space SpriteRenderers to centered, non-raycasting UI Images. Their source
artwork is unchanged. Restored Start to unit scale with a START WAVE heading and
aligned reward row. Saved Level and verified both phone layouts in Play Mode.
Start was temporarily forced visible only during the visual preview; its normal
base/build-phase visibility rules remain unchanged.


Start styling now matches the touch controls: a dark capsule, smooth cyan outline,
white title and cyan reward accent. Verified in the complete runtime HUD. Its
scene changes remain unsaved because Level was already dirty before this pass.
