# What changed from Ricochet?

[Play Re:Ricochet](../README.md#play-the-circuit) · [See the launchers](platforms.md) · [Compare the six maps](compare.md)

**You can parry a Decapitator back at its owner.** Right-click as the red blade approaches and aim at the thrower. If you pick up the gold double arrow first, you can even send it back to a higher deck. [See the combat guide](combat.md).

## What the extra controls give you

| In Valve’s Ricochet | In Re:Ricochet |
| --- | --- |
| The disc starts out travelling horizontally. | Throws and parries start horizontal too. Vertical Aim unlocks pitch for 12 seconds while you keep your weapon power. |
| Arrows launch you automatically. You can steer in flight. | You can also jump manually and dash in midair. A well-timed dash can save a ring-out. |
| You have three returning discs. Secondary fire spends all three on a decapitating shot. | Three discs recharge over time. R spends all three on a Decapitator. Right-click opens a 0.22-second parry window. |
| Triple, Fast, Power and Freeze Shot modify your throws. | All four return alongside Vertical Aim. The HUD and VR wrist show remaining shots and time. |
| Bounces and portals can add scoring bonuses. | A direct ring-out or decapitation earns one point. Banking it earns two, and a bank adds 32% more horizontal push. On modern maps you can also score by holding the moving beacon alone for three seconds. |

## Where to play

The [modern Circuit](arenas.md#modern-circuit) adds three arenas. Flank through the gates on Solstice, bank a shot around a furnace stack on Crucible or attack between the tiers on Parallax. [Classic Circuit](arenas.md#classic-rotation) keeps all three maps from the July 2002 archive. Switchyard is a separate practice grid.

## What to try first

- **Read a crossing.** On the three modern maps, raised tips lead up, horizontal tips go straight across and tips that dip 10° lead down. Triggers sit beyond the rim so you can strafe across the whole deck.
- **Practice solo.** Three bots fill the other seats. Adjust **Bot Precision** or repeat a single arena to rehearse a route. Host a private lobby to let friends take those seats.
- **Track a bank.** The plasma trail carries the thrower’s colour. An ordinary disc turns gold after a bounce and a flash marks the contact point. A lethal disc keeps its red edge. You can tell which shots carry extra knockback.
- **Change a rule.** In the [s&box editor](../README.md#mod-the-game), add the example [Vault Boost component](../Code/VaultBoost.cs) to give airborne throws more speed or push. Changing one map link updates its arrows, bot routing, radar and editor preview together.
- **Try a different viewpoint.** Experimental [Windows OpenXR support](../README.md#play-in-vr) adds controller aiming and a wrist display. The graphics tests used simulated poses. Physical headset play and live multiplayer still need testing.

## Where the original has more to offer

The current game is a four-player free-for-all. The three imported maps preserve their layouts and artwork, with the beacon off by default. They still use Re:Ricochet’s combat rules. The original also offered queued arena matches, team play and stacking bounce bonuses. These modes and bonuses are still absent from Re:Ricochet.

## Sources

The comparison uses the July 2002 Ricochet Player’s Guide in the supplied archive, especially `ricochet/manual/ricochetstart.html` and `ricochet/manual/ricochetmaps.html`. Valve’s [disc launch code](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/wpn_shared/disc_weapon_disc.cpp#L528-L543) sets the horizontal direction from the player’s yaw. Re:Ricochet’s [match rules](../Code/Simulation/Match.cs) use yaw by default and add pitch while Vertical Aim is active. See [disc impacts and parries](../Code/Simulation/Flight.cs) and [playtest results](playtest.md) for details.
