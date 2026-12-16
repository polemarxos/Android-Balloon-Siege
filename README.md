# Balloon Siege

*Shoot, split and pop your way around the world.*

A Pang-style arcade game for Android (landscape) in Unity 6. Your harpoon shoots straight up; big balloons split into two smaller ones, the smallest just pop. Clear every balloon before the time runs out.

## Game (0.1.0)
- **Controls**: left thumb is a stick (walk left/right, climb ladders up/down), right thumb is FIRE. Keyboard on desktop: arrows/WASD and Space.
- **Balloons**: 4 sizes. Hexagons fly in straight lines, ice balloons shatter into three shards, bomb balloons blow up everything near them, gold balloons give gold.
- **Power-ups** (dropped by popped balloons and broken blocks): double wire, sticky wire, vulcan gun, shield, freeze clock, dynamite, slow-mo, +1 life, fruit, gold.
- **Chain combo**: pops in quick succession raise the score multiplier (shown as "x5 CHAIN").
- **World Tour**: 50 stages, 5 at each of 10 places (Athens, Mt Fuji, Paris, Giza, London, New York, Rio, Sydney, Venice, Great Wall), each with its landmark in the background. Every 10th stage is a **boss balloon** (King Bloat, Madame Puff, Baron Gust, Count Inflato, Emperor Pop) with a health bar that throws out small balloons when hit. Up to 3 stars per stage.
- **Online co-op** (two phones): one player makes a room (public or private) and gets a 4-digit code; the other joins with the code, from the room list or with Quick Join. Shared lives. A player who is hit is knocked down into a bubble for 8 seconds: the mate walks into it to revive them. If nobody comes, or both are down, the team loses a life.
- **Themes**: Pixel World Tour, Neon Arcade, Candy Toon, plus 6 seasonal event themes (Christmas ornaments, Easter eggs, Valentine's hearts, Halloween pumpkins, Chinese New Year lanterns, Summer beach balls) on the same dates as the other games. While an event is on, its theme is open to everyone; scoring 20,000 points during the event keeps it for good.
- **Gold, shop and awards**: gold from cleared stages, points (10 per 1,000), gold balloons and coins. The shop sells outfits, harpoon wires and pop effects. 23 awards pay gold, and some unlock special items (Golden Hero outfit, Gold chain wire, Fireworks pops).

## 0.4.0
- Place tricks (`Hazard` in `Sim.cs`, built in `Stages.cs`), boss tricks (`StepBosses`), Triple/Laser/Magnet and weapon combos, shop upgrades (`Upg` in `Shop.cs`), difficulty, scoring bonuses.
- Graphics: `PostFX.cs` + `Resources/PostFX.shader` (bloom, grade, vignette), `SiegeLight.cginc` (sky reflections, backlight, swaying plants, water, surface detail), `Game.Visuals.cs` (quality, time of day, landmarks, weather), `Game.UIAnim.cs` (icons, transitions).
- Audio in `Resources/Audio` (see `CREDITS.txt`); music streams (`Editor/AudioImport.cs`).

## Art (0.3.0)
Characters and scenery are free CC0 models by Kenney (kenney.nl): Mini Characters (hero `character-male-e`, co-op mate `character-female-b`, 16 animations), Nature Kit, Holiday Kit, Graveyard Kit and Food Kit. `tools/bake_models.py` turns the glTF files into small `.bytes` files in `Resources/Models` (triangles with a colour per vertex; characters as one part per bone plus their animations sampled at 30 fps). The game draws them with its own lit shader in its batched meshes (`Scripts/Model3D.cs`, `Scripts/Game.Hero.cs`).

## Graphics (0.2.0)
A real 3D stage around the flat play plane: perspective camera under the top bar, one directional light with soft shadows, a distance haze, cartoon outlines (inverted hulls) for the Toon looks and a reflective floor for Neon. Shaders: `Resources/Lit.shader`, `Glass.shader` (surface shaders sharing `SiegeLight.cginc`) and `Outline.shader`; colours and material values are stored per vertex so the stage, the hero, harpoons, items and bits are a few batched meshes (`Scripts/Mesh3D.cs`), and balloons are cached models.

## Code
- `Scripts/Sim.cs` – the game (players, harpoons, balloons, blocks, ladders, items, bosses, revives, computer player for screenshots).
- `Scripts/Stages.cs` – the 50 stages (layouts and balloon budgets). `Scripts/Theme.cs` – the 9 themes. `Scripts/Festival.cs` – event dates and points.
- `Scripts/Game*.cs` – screens, input, drawing (landmarks included), online glue, screenshots. `Scripts/Draw.cs` + `Resources/Shape.shader` – every shape is one quad with a signed-distance shader.
- `Scripts/Shop.cs` – cosmetics and awards. `Scripts/Net.cs` + `Mqtt.cs` – rooms on the Agora MQTT server (`boardgamesagk.duckdns.org:1884`), topics `bg/balloonsiege/r/<code>/info|c|h`. The host runs the game and sends snapshots 20 times a second; the joined phone sends its buttons.
- `Editor/SiegeBuild.cs` – project setup and the CI build entry points.

## Builds
GitHub Actions (GameCI) builds the APK. Branch `preview` builds the APK and the screenshots as artifacts only (no release). A push to `main` publishes a GitHub Release and `hub/feed.json`.

Needs the repo secrets `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` (same as the other games), and optionally `ANDROID_KEYSTORE_BASE64` / `ANDROID_KEYSTORE_PASS` (alias `balloonsiege`) for a permanent signing key.

Fonts: Press Start 2P, Orbitron, Fredoka, Bungee, Nunito, Creepster, Pacifico, Lilita One (SIL OFL); Chewy, Mountains of Christmas (Apache 2.0).
