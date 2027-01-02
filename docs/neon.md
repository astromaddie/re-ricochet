# Neon and plasma

[Discs](#discs) · [Gold arrows](#gold-arrows) · [Arena lighting](#arena-lighting)

## Solstice gates

Walk or dash through the upright violet ring. You come out of the opposite gate with your aim and speed intact. The plasma dims for you for 2.2 seconds. The floor circle marks the route.

![Approach and first-person walk through the violet plasma](neon/solstice.webp)

[Download the s&box capture](https://raw.githubusercontent.com/astromaddie/re-ricochet/main/docs/neon/solstice.mp4) · 4 seconds, silent

**Before**

![Empty gate and grey launchers](neon/gate-before.png)

**After**

![A violet plasma gate above a red pad with gold launchers](neon/gate-after.png)

## Discs

**Before**

![The smaller disc above the three charge indicators](neon/disc-before.png)

**After**

![The larger disc held low on the right at a 30° angle](neon/disc-after.png)

The original [hid the weapon](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/player.cpp#L1881-L1886) and [centred three disc icons](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/cl_dll/vgui_TeamFortressViewport.cpp#L1342-L1353). Enter `rr_showdisc false` for a [HUD-only view](neon/hud.png), or `rr_showdisc true` to show the disc again. VR keeps the right-hand grip.

**In flight**

![Glowing tracks, rim and blades around a reflective metal ring](neon/flight.png)

## Gold arrows

**Before**

![Launcher with light reflecting off the dark centre](neon/arrow-before.png)

**After**

![Gold launcher outline with black centre](neon/arrow-after.png)

The [shader](../Assets/shaders/ricochet_neon.shader) uses colour masks from the original artwork. With bloom off, a 30 × 30 pixel sample in the arrow’s centre was pure black through all eight frames. Bloom adds the soft halo around the outline.

## Arena lighting

**Solstice before**

![Blue and split pads with grey centres](neon/solstice-before.png)

**Solstice after**

![Lit blue and red pads, beacon rings, gate and rails](neon/solstice-after.png)

**rc_arena before**

![The earlier lighting on the red pad in rc_arena](neon/rc_arena-before.png)

**rc_arena after**

![Gold markings, bright beams and black gaps in the red pad](neon/rc_arena-after.png)

These scripted s&box captures use matching cameras and bloom in each pair. The flight close-up uses a staged camera.
