# Experimental widescreen for stages 1–8

**Current status:** opt-in and incomplete. The user reported corrupted imagery and objects appearing or disappearing at the side margins. A successful build or passing patch-state checks does not demonstrate correct rendering.

The goal is a 16:9 view with more scenery visible, original sprite proportions, and a 4:3 comparison option. The first rendering experiment preserves the reference physics and camera.

```sh
CHRONICLES_WIDESCREEN=1 ./scripts/run-macos.sh
```

Choose **OPTION → RECOMP OPTION → ASPECT RATIO → 16:9** in the original game menu. Alternatively, open the in-game menu with F1, then choose **Graphics → Widescreen (16:9, experimental)**. The same option is available in **System → Settings → Display**. F8 also toggles it; the choice is saved automatically and applies on the next game frame. A saved choice takes precedence over the environment variable. The default is 4:3. Menus retain 4:3 and HUD elements retain their central positions. The active overlay must match the stage index (0–7) and gameplay state (15–22). Each stage uses its own overlay size for terrain and background calls. The outdoor camera adjustment is specific to stage 1. Introduction, loading and menu states retain 4:3. Background, terrain and actor margins share the gameplay guard, including when a previous frame still had a wide viewport.

## Rendering approach

RecompOne supports side surfaces through `Display.WideAspect`. The experiment adds 43 pixels on either side of the original 256-pixel surface, for a rounded width of 342. The backend extends the clipping region of a full-screen surface while preserving the central content's horizontal scale.

`GsSortFastBg` receives background strips with X at +4, width at +8, and horizontal map offset at +12. First-stage captures showed 256×32 strips and maps of 24 tiles, each 32 pixels wide. The patch temporarily extends these parameters and restores them after drawing. At the map start, it limits the left extension to avoid wrapping to the final map fragment.

`TileMargins` adds actual map columns to the 32-pixel tile routines. Early first-room captures showed continuous walls, floor, and platforms, but later user reports demonstrate that the experiment is not generally correct.

## Sprite visibility experiment

The September 21 experiment uses `scripts/patch-sprite-visibility.py` before compilation and checks the expected instruction sequences. It extends the direct drawing branch in `80106804` from [-16, 273) to [-59, 316). In `80022118`, it extends the strict limits (-16, 288) to (-59, 331), only for entries calling `80024678` and `80025568`.

Other entries include timers, particle movement, or unverified destinations and retain their original limits. Both copies of the delay-slot instructions and their PGXP tracking are preserved. Disabling the experiment with F8 also disables these margins.

The shared horizontal actor loader now tests the displayed viewport at room entry and during normal scrolling. It retains 32 pixels of preparation space beyond each edge. At a centered camera the activation limits move from -32 and 288 to -75 and 331. At room ends the test follows only the distance the displayed view actually moves. Vertical scrolling keeps the original thresholds.

This activates some enemies and other actors earlier, so their movement or attacks may start earlier. Enabling 16:9 halfway through a room can miss actors whose new threshold has already passed. Enable it before entering the room for testing.

## Remaining validation

- Reproduce and fix corrupted imagery and side-margin pop-in.
- Visually verify introduction and gameplay separation (the state guard is covered by regression checks).
- Check other sprite types and enemy activation.
- Test room edges, transitions, and graphics packet capacity.
- Compare every change with the 4:3 reference.

The synthetic checks cover start, partial scroll, full scroll, and original-mode patch state. They do not cover the visual failures reported during gameplay.

## October 9 scope correction

Five new regression cases reproduced background writes in intro/loading states and unrelated stage overlays. Shared eligibility now prevents those writes and terrain-packet emission. All 12 widescreen checks pass. This establishes state isolation, not correct scenery or enemy behavior at every room edge.

## October 12: presentation transition correction

A native OpenGL regression reproduced a stale wide render target being presented
with width 342 and aspect 0 after switching back to 4:3. The presenter now clips
old side margins to the currently requested mode and offsets the texture origin
so the original 256-pixel center is preserved. This also avoids stretching a
normal render target before a wide replacement exists.

`tests/WidescreenGpuChecks` verifies both output dimensions/aspect and actual GPU
pixels using differently colored center/side regions. It passed on macOS Gl33.
Windows/Linux use the same corrected presenter but have not yet run this native
GPU regression. `tests/WidescreenReferenceChecks` compares 32 margin packets with
the game's original tile routines across scroll positions and all four flip
combinations; these cases pass. Neither suite proves full-stage correctness.

## Required before 1.0

Widescreen remains experimental until these checks are complete:

- Validate scenery and room boundaries in all eight stage overlays, in Original
  and Arrange; enable additional stages only after their drawing paths are checked.
- Verify enemy/item visibility and activation at both new edges without changing
  collision, timers, AI behavior or the 4:3 reference gameplay.
- Check camera locks, scrolling transitions, boss entrances and stage exits.
- Preserve HUD layout and sprite proportions; menus, artwork and movies retain
  their intended aspect ratio.
- Validate graphics packet capacity and repeated switches between modes.
- Repeat visual and performance checks on Windows, macOS and Linux.

The Graphics option and this transition correction do not satisfy the complete
1.0 gate. No 1.0 release should be published while the checks above are pending.

## October 13: first-stage sprite edge correction

A direct call to the game's `func_80106E3C` reproduced a missing sprite at
x = -32 during supported widescreen gameplay. This pure drawing helper still
used the original viewport. Its horizontal visibility checks now include the
43-pixel margins. Sprite margins also check the current stage and gameplay
state, preventing a stale wide display value from extending loading screens.

The generator composes multiple patches to the same source file before writing,
so both first-stage drawing patches survive generation and repeated builds.
`WidescreenReferenceChecks` passes 112 real sprite draw cases (including both
orientations, side limits, original mode and transitions), verifies actor bytes
and calling convention preservation, and still passes the 32 tile packet
comparisons. All 13 `WidescreenChecks` pass. These are shared code changes;
full visual validation across stages and operating systems remains pending.

## October 13: reproduced bridge boundary corruption

The reported first-room bridge discontinuity was reproduced interactively in
16:9 and compared with 4:3. A local RAM capture places the camera at x=768,
y=32 and the foreground map at 32 columns by 8 rows. Its right edge is x=1024.
The original 9x9 tile loop reads a ninth column past that edge, wrapping into
the following row. Widescreen reveals those normally hidden packets as an
unrelated piece of ground and vegetation.

TileMargins now removes out-of-map packets from that draw call's ordering
chain before adding valid margin tiles. Packet storage, ordering of valid
tiles and the previous ordering-table head are preserved. The correction only
runs near map boundaries and only in eligible widescreen gameplay. Regression
cases cover both original tile routines, all four flips and unchanged 4:3
packet counts. This removes invalid tiles; it does not supply the next room's
scenery. A complete solution still requires room-edge camera framing and
transition validation before widescreen can be called finished.

## October 13: first-room rendering-only framing

The verified outdoor room now shifts emitted world geometry at its two ends
so the 342-pixel viewport stays inside the 1024-pixel map. Camera x is clamped
for presentation to [43,725]; the game's camera value is never written. Player,
actor and scenery drawing scopes translate new polygon/sprite packets, while
the HUD stays in its original centered position. Tile/background margins follow
the same framing. This is deliberately gated to room 0 and its known map.

`WidescreenSceneChecks` accepts private local RAM/VRAM captures as arguments
and renders the same room at camera x=0,400,768 in both 4:3 and 16:9 using the
native GPU. The six macOS Gl33 renders were inspected: the bridge's stray
vegetation/ground and vertical boundary discontinuity are absent, with scenery
also covering the starting edge. The comparison additionally found identical
RAM below the scratch graphics arena in both modes, except the packet cursor.
The test captures and rendered copyrighted game imagery are not repository assets.

This verifies static views of this room, not every room transition, boss or
platform. Further room profiles and native Windows/Linux visual checks remain
required before calling widescreen complete or publishing 1.0.

## 2.0

All eight gameplay overlays now use the room limits read by the original camera routine at 80017CE0. The renderer shifts only world geometry and keeps the game camera, collision coordinates and HUD unchanged. Narrow rooms are centered. Rooms with only 256 pixels of terrain can still have empty side areas. A fixed outdoor-room fallback covers the first frame before the bounds are initialized.

The stage 2 translucent layer uses its original vertical wrap, horizontal flip and blend command. The shared actor renderer admits the five known drawing handlers. Two handlers change counters or retire objects during drawing. Outside the original horizontal range, these work on a temporary copy of the actor. Actors created by scripted triggers can still appear inside the extended view.

Reference checks use synthetic maps with the recompiled routines. They exercise both ends of the camera range, nonzero room origins, nested draws, tile flips and session transitions. These checks do not verify every room's artwork.
