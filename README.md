# Swarmfall Tower

A 3D survivor game for Windows. Explore three open zones while your moves fire on their
own, catch wild creatures to fight beside you, and climb to the final boss.

## Play

1. Download [`Swarmfall.exe`](Swarmfall.exe) (open it, then use the download button), or
   [`Swarmfall.zip`](Swarmfall.zip), or clone this repository.
2. Double-click `Swarmfall.exe`.

The title screen has **Start Run**, **Continue Run**, **Options** and **Quit**. Options sets the window size,
fullscreen, and overall, music and effects volume. If you quit in the middle of a run, Continue Run picks it up
where you left off (it is greyed out when there is nothing to continue).

The soundtrack is built into `Swarmfall.exe` (since Release 13), so updating through the game brings the music
too. M mutes music and sound.

It needs no install and no internet. It only needs the .NET Framework 4 and OpenGL, which are part of Windows.
Windows may warn that the file is from an unknown publisher the first time you run it. Keep `Swarmfall.exe` in a
folder you own, such as Documents, so it can update itself.

## Android

Download [Swarmfall.apk](Swarmfall.apk) (about 75.3 MB, including the painted HD creatures) for Android 10 or newer on a 64-bit phone or tablet (arm64, which nearly all recent devices are). Open the downloaded file and allow installation from your browser or file manager when prompted. The APK is a test build signed with the Android debug key; it includes the same game, music and creature art as Windows. Touch controls appear during play. To update, install a newer APK over the existing app; keep the app installed to retain its save.

## Release 28

Choose **Arena Rush** on the partner screen. Each compact map gives you 30 seconds to collect loot, catch creatures and use stations. Press E at the center obelisk to summon early. Each boss drops a gold chest. Clear the entire wave to open the portal. After every four floors, another boss joins the fight.

**Coanitzo** is the Sky starter. It evolves into Rafagato at level 16 and Borrasccoa (Sky/Volt) at level 36. Existing Chichar owners keep their partner. New players can find Chichar in the wild after 300 knockouts. Spitter now has painted swimming animations in eight directions.

The Windows download fits the 64 MiB limit in older updaters. If Release 26 failed to download, try **Check for updates** again. The new updater allows larger future builds and verifies size and SHA-256 before installation. Android version 0.1.28 is signed with the same test key as Release 26.

## Release 26

Batling now has 48 painted animation frames, Sky typing, and Gust as its starting move. The Windows ZIP and Android APK were built locally from the same release source. Android version 0.1.26 uses the same signing key as the previous APK.

## Release 25

Fixes two map bugs:

- Bosses and other ground creatures could lose their way to you while you stood right against a tree, rock or ledge,
  so a boss fight might never end.
- In Crystal Caves, a hard push could squeeze you through a gap in the wall and out of the cave.

Release 26 also brings these fixes to Android.

## Release 24

Fixes Release 23 closing with "Object reference not set to an instance of an object" as soon as it opens, on the
title screen. The Crystal Caves scenery behind the menu looked for the player before a run had started.

**If Release 23 closes on launch**, it can't reach its in-game updater. Download the new
[`Swarmfall.exe`](Swarmfall.exe) and replace the old one, or put [`Update Swarmfall.cmd`](Update%20Swarmfall.cmd)
next to your `Swarmfall.exe` and double-click it: it updates without opening the game. Your save is kept.

## Release 23

New painted animation for **Bachibebi, Porkcelin, Pygpot and Boarder**, with connected snake segments, rigid pottery hops, a rear-hinged lid and a stiff four-legged boar walk with a moving belly chamber. Updated **Fusion Pedestal**, **Guardian Stone** and **portal** artwork.

All four areas now have themed scenery and connected seeded layouts: **Crystal Caves**, **Moss Vault**, **Drowned Valley** (formerly Drowned Steps), and sunset-lit **Arid Mesas** (formerly Cinder Gate). Ice is slippery, quicksand slows movement, and Mesa pitfalls apply a falling penalty and return you to safe ground. Steep visible rims bound the other areas; reachable Mesa scenery pillars are solid.

Includes the Release 22 growth, temperament, favourite-move and level-up option changes, plus the scrollable creature roster, charge-circle bubble fading, and Chichar/Bijiban tail repairs. Windows and Android use the same content. Existing saves remain compatible.

## Release 22

Two repainted areas: **Crystal Caves** (formerly Ashen Hollow), a gem mine with frozen pools you glide across, and
**Moss Vault**, mossy ruins with quicksand that slows you down. Every creature line now plays to its own strengths,
with its own stat spread, growth pattern and favourite moves (offered more often and tagged Favourite). Each run rolls
a temperament that raises one stat and lowers another. Three-stage lines evolve at levels 16 and 36, and Chichar's
stages each grow differently, so when you evolve shapes the final build. Stats are weighed at level 100: creatures
that never evolve, plus Sleach and Quilven, grow faster to keep up. Runs can level past 100 for more picks, and
**Options > Level-ups** can auto-pick or take gold instead of asking. New Lab upgrades: Brawn, Insight, Plating and
Resolve.

## Release 21

Smaller HD-only downloads. Compact UI sprites and masks are generated from HD art instead of shipping duplicate sheets. Lossless image and music-payload compression preserves the artwork and existing decoded audio. The Windows ZIP contains only Swarmfall.exe; all game assets, music and the in-game updater are built in. All current gameplay content and save compatibility are retained.

## Release 20

Corrected Nogiseki’s tail visibility: profiles show three distinct near-side flame tails and at most one partial stone tail behind them, with no pose exceeding five tails. Bachibebi’s four forward-right movement poses now keep a consistent angle. Both Windows and Android include these corrections and the Release 19 gameplay additions.

## Release 19

Luck matters more. Every item now rolls a rarity that scales its numbers, new moves can arrive already upgraded, and blessings and fusions roll rarities too; luck pushes all of them toward Legendary. And keep an eye out: very rarely, something made of porcelain hops into a zone. Break it before it gets away.

## Release 18

The drawn creature roster now uses smooth hand-painted 128px sprites with antialiased edges. Corrected facing directions, cell spacing, fox tail fans, Nogiseki’s blue back wisps and Pygpot’s lid motion. HD textures load for visible species and are released after they leave view. Saves and type-matching move pools remain compatible. Windows and Android downloads include the update.

## Release 17

Creatures are easier to see. Your own creature has a soft warm outline, and ordinary enemies have a thin dark one, so they no longer blend into floors of their own colour. Quilven is drawn larger. 25 creature animations were cleaned up: no stray pixels, no second shadow under Bachibebi's jump, no sideways sliding, and walkers stand on the ground instead of hovering.

## Release 16

Kitseki, Nogiseki and Kyubishi join with their approved sprite sheets. Kitseki replaces Toyat as the Stone starter. Newly learned attacks and offered fusion results match current types. Base Quilven keeps its special multi-type pool and Mercuric Haze reward. Previously learned attacks remain after evolution.

## Updating

Click **Start Run** on the title screen, then **Check for updates** at the top right. If a newer release is out, click again to download
it, then once more to restart into it. The game only goes online when you click. The download is checked against
its published checksum before it replaces anything, and your save is kept.

You can also update without opening the game: put [`Update Swarmfall.cmd`](Update%20Swarmfall.cmd) next to
`Swarmfall.exe` and double-click it, or run `Swarmfall.exe --update`.

Release 1 had no updater, so if you have it, download `Swarmfall.exe` again once by hand.

## Controls

WASD move, mouse camera, Space jump, Shift slide (or dive in the air), R ultimate, E interact, Esc pause, M mute,
F11 fullscreen. Q and C also turn the camera.

## How a run works

Three zones, each on a large map with a 4-minute timer. The guardian arrives at 0:00, or earlier if you challenge
it at the guardian stone for bonus gold. Beating it opens a portal and starts the final swarm, which keeps growing,
and every minute its enemies get tougher, hit harder and move faster, with bursts of elites, until you reach the
portal and press **E**. The third zone ends with a final boss.

Level-ups offer move upgrades, new moves and vitamins, with limited Refresh, Skip and Banish uses. Your creature's
stats also grow a little every level up to 100, along the stats it favours; past 100 you keep levelling for more picks.
Options > Level-ups can auto-pick or take gold instead of asking, past level 100 or always. Items come from
chests, the merchant and guardians, and most stack. Two level 8 moves can fuse at a fusion machine: the partner's
signature pair first, then an element reaction, then a shared element, otherwise Glitch.

Wild creatures appear during a zone and keep their distance. Beating one weakens it, and you then have 12 seconds
to get close and throw a capture orb with E. A catch fights beside you for that run and gives a bonus based on its
type, with up to 2 allies at a time.

## Creatures

The first time you play, choose **Chichar** (Volt), **Fugiri** (Tide) or **Kitseki** (Stone). The one you pick is
the only creature unlocked at the start. Every other creature is earned: complete its challenge, then catch it in
the wild, and it joins your roster for good. The menu shows each creature's challenge and progress.

- **Chichar** evolves into Bijiban at level 16 and Chamzahar (Volt/Toxic) at level 36. Chichar grows Speed and Focus, Bijiban evenly and Chamzahar Might and Speed, so staying a stage longer changes the final build.
- **Fugiri** evolves into Yugiri, then Yuninjo (Tide/Iron).
- **Kitseki** evolves into Nogiseki at level 16, then Kyubishi (Stone/Spirit) at level 36.
- **Toyat** remains earnable and evolves into Eytetl, then Xutetl (Stone/Bloom). Existing Toyat starter saves keep their choice.
- **Furrowkit** evolves into Burrowbat, then Borrog (Flame/Stone).
- **Quilven**, a Basic-type slime, changes into one of 9 typed forms from level 25. Choose any eligible form or stay Quilven; Pause > Evolve reopens the choice. Remaining Quilven until level 50 grants Mercuric Haze, which stays learned after evolution.
- **Sleach** (Basic/Iron) evolves into Dealeach at level 28, trading Iron for Volt. Only Dealeach can learn Lightning Charge, a dash forward in the direction you face every few seconds.
- **Guwug**, a clay jar, becomes whatever it trains to be: at level 16 its highest stat picks Wuguun, Gushe
  or Xigu (each gains Toxic), and each grows into Jingu (Spirit), Jiangu (Iron) or Jugu (Stone) at level 36.
- **Ghost Sprout** (Bloom/Spirit) evolves into Ghost Bell, then Ghost Queen.
- **Shuma'ko** is a Spirit-type straw spirit.
- **Bachibebi** grows by eating: a Ramhorn or Shuma'ko caught or beaten as an elite that run makes it Rambachious
  or Shumobachi, and eating the other makes Rambachi'ko (Flame/Spirit). Your roster keeps the creature it ate.
- Eight more creatures, met as enemies first, can join the roster too. Creatures that never evolve grow faster, so by
  level 100 they are about as strong as a final evolution.

The other three-stage lines also evolve at levels 16 and 36. Each run rolls a temperament (+10% to one stat, -10% to
another, or Even), shown at the start and on the pause screen.

## Modes and difficulty

- **Classic** is the three-zone climb. **Survival** is one endless map with a boss every 5 minutes; after
  45 minutes the Endless Night makes sure every run ends. Your best time is saved.
- **Difficulty:** Normal, Hard and Nightmare. Harder settings give more Shards.
- **Types:** Flame, Tide, Bloom, Volt, Stone, Iron, Toxic (formerly Venom), Spirit, Sky and Basic. Matchups do 2x, half or nothing, and
  dual types multiply. Some moves react with each other, such as Tide then Volt for Shock.
- **Physical and special:** every move is physical or special, whatever its type: strikes, cuts and crushing
  are physical, while energy, elements, sound and curses are special. Might powers physical moves and Focus
  special ones. Armor blocks physical hits and Will blocks special hits.

## The Lab

Runs earn Shards, kept even if you quit early. The Lab tab on the menu spends them on permanent upgrades to stats
and run tools, such as a fourth move slot and a revive. Brawn, Insight, Plating and Resolve each raise one stat.

## Saves

Continue Run restores your creature, build and current zone, including its timer and used landmarks. Enemies and loose pickups reset. Android stores saves inside the app.

Progress saves automatically to `%APPDATA%\SwarmfallTower\save.txt`, with the previous version kept as
`save.txt.bak`. Replacing `Swarmfall.exe` with a newer version keeps your save. A damaged save is set aside rather
than deleted.

## Engine source

`native/` holds the C# source of the included `Swarmfall.exe` (a small custom OpenGL 1.1 engine), published for
reference. This repository doesn't include a way to build it.

## Rights

Swarmfall Tower belongs to its owner. No open-source license has been granted: you may download and play the game,
but not redistribute or reuse the game, its source or its art without permission.
