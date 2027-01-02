# Discs and power-ups

[Controls](../README.md#controls) · [Aiming](#aiming) · [Pickups](#pickups) · [VR](#vr) · [Tests](#verification)

![Solstice with the disc held low on the right and three charges](neon/disc-after.png)

For the [original HUD-only layout](neon.md#discs), enter `rr_showdisc false` in the desktop console.

Each ring is a disc. One comes back every 0.9 seconds. The arcs on the left and right show parry and dash cooldowns. Hold **Tab** for [scores, radar and controls](combat/tab.png).

## Decapitator

Press **R** with all three discs ready to throw a [red blade](combat/incoming.png). A hit takes the pilot’s head off for one point, or two after a bank. Respawn takes two seconds.

![A Decapitator hit on Solstice](combat/cut.png)

**Right-click** as the blade reaches you. Face the incoming disc. A 0.22-second parry redirects one disc with its powers intact and gives you credit for the hit.

## Aiming

You can always look up and down. By default, discs leave your hand horizontally, even during a jump. Banks still follow the surface they hit.

![Looking up 12 degrees with the reticle on the horizon](combat/horizontal.png)

The gold double arrow grants **12 seconds** of vertical throws and parries. At the same camera angle, the reticle moves to centre. The gold timer runs beside your ammo. Here it’s paired with Triple Shot.

![Same angle, with Vertical Aim and Triple Shot active](combat/vertical.png)

## Pickups

Every pickup refills all three discs and resets dash and parry. You can hold **one weapon power plus Vertical Aim**. A new weapon power replaces the old one. Dying clears both.

| Pickup | Effect |
| --- | --- |
| [Triple Shot](combat/triple.png) | Three volleys. Each [fans out](combat/fan.png) at −7°, 0° and +7°. R makes the entire volley lethal. |
| [Fast Shot](combat/fast.png) | Nine throws at 1.5× speed, three per disc. Fire every 0.2 seconds. R costs one disc and up to three fast throws. |
| [Power Shot](combat/power.png) | Three lethal primary throws. Use left-click to spend just one disc each. |
| [Freeze Shot](combat/freeze.png) | Three throws that steer sideways before the first bank. The first hit slows the target and blocks dashing for seven seconds. A Decapitator shatters them. |
| [Vertical Aim](combat/aim.png) | Aim above or below the horizon for 12 seconds. Collect it again to reset the timer. |

![A follow-up Decapitator shatters the ice](combat/shatter.png)

Each pickup point cycles through all five powers, returning ten seconds after collection. Start on either summit in Solstice, between the stacks on Crucible or on the two lower side decks on Parallax. Switchyard has two points. The classic maps use the original pickup locations, including airborne ones.

## VR

Use the right trigger to throw, the left trigger to parry and the right stick click to fire a Decapitator. The dotted line follows the permitted throw angle. Hold **Y** for scores.

![Vertical Aim active on the left wrist with simulated tracking](combat/vr.png)

## Verification

**159 native s&box checks passed.** All 12 pickup locations worked across seven maps. Bot matches on Solstice and `rc_arena` reached 12 points and restarted. The 55 simulation checks also passed in Debug and Release.

The images are from scripted s&box sessions on Solstice. Close-ups use staged cameras. The VR checks used simulated poses. Physical headset play and live multiplayer still need testing.

[Simulation checks](../tests/PowerChecks.cs) · [Native results](combat/results.txt) · [Original disc behaviour](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/wpn_shared/disc_weapon_disc.cpp)
