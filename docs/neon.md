# Neon pads

Only the red and blue markings emit light. The black gaps stay dark, even under the arena lights. These s&box captures use the same camera in each pair, with bloom enabled.

## Solstice

**Before**

![Blue and split pads with grey centres](neon/solstice-before.png)

**After**

![Blue and split pads with black centres and brighter neon edges](neon/solstice-after.png)

## rc_arena

**Before**

![Original lighting on the red pad in rc_arena](neon/rc_arena-before.png)

**After**

![Red light follows the original pattern on a black pad](neon/rc_arena-after.png)

## Checking the black areas

With bloom off, every pixel in a 12 × 12 sample at the centre of each test pad rendered at RGB (0, 0, 0). With bloom on, the halo from nearby markings reaches a little way into the gaps.

The [shader](../Assets/shaders/ricochet_neon.shader) reads a colour mask from the original artwork. Small lights above the markings cast coloured light on passing players. Split pads use one light per colour.
