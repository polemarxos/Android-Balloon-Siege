# Balloon Siege

*Shoot, split and pop your way around the world.*

A Pang-style 3D arcade game for Android (landscape), made in Unity 6. Your harpoon shoots straight up; big balloons split into two smaller ones and the smallest just pop. Clear every balloon before the time runs out. Play alone or online co-op with a friend.

**Download:** the latest APK is under [Releases](https://github.com/polemarxos/Android-Balloon-Siege/releases/latest). The game is also in **Agora** and on the [launcher site](https://polemarxos.github.io/). Once installed, it updates itself (see *Auto update* below).

| | | |
|---|---|---|
| ![](hub/screens/1.jpg) | ![](hub/screens/2.jpg) | ![](hub/screens/3.jpg) |
| ![](hub/screens/4.jpg) | ![](hub/screens/5.jpg) | ![](hub/screens/7.jpg) |

## The game
- **Controls:** left thumb is a stick (walk, climb ladders, push up on a spring to jump); right thumb is FIRE. On a desktop: arrows/WASD and Space.
- **World Tour:** 50 stages, 5 in each of 10 places, each with its own landmark and trick:

  | Place | Trick |
  |---|---|
  | Athens, Paris | none (warm-up places) |
  | Mt Fuji | icy ground: you slide |
  | Giza | soft sand slows you down |
  | London, Sydney | wind gusts push you and the balloons |
  | New York | moving platforms |
  | Rio | springs: push up to jump |
  | Venice | floating platforms bob up and down |
  | Great Wall | conveyor belts |

  The light goes from morning to sunset across a place's five stages. Up to 3 stars per stage.
- **Bosses:** every 10th stage, each with its own trick and look:
  - King Bloat belly-flops from up high.
  - Madame Puff spits little balloons at you.
  - Baron Gust blows you across the stage.
  - Count Inflato splits in two at half health.
  - Emperor Pop does all of it.
- **Balloons:** 4 sizes, plus hexagons (straight lines), ice (shatters into shards), bombs (blow up their neighbours) and gold (gives gold). They wobble, watch you, flinch from your harpoon and float away when time runs out.
- **Power-ups:**
  - Weapons: double, triple and sticky wire, vulcan gun, laser.
  - Pick up a second weapon and both work together for 8 seconds.
  - Also: shield, freeze clock, slow-mo, magnet, dynamite, +1 life, fruit and gold.
  - The top bar shows icons and timers. Items blink before they vanish, and a power-up is sure to drop if none has for a while.
- **Scoring:** chain combo with a bar, TOP POP (hit a balloon at the top of its bounce, ×1.5) and PERFECT AIM (+2,000 for a stage without a miss).
- **Difficulty:** Easy (more time, slower balloons), Normal, or Arcade (one life, double gold).
- **Online co-op (two phones):** one player makes a room (public or private) and gets a 4-digit code; the other joins with the code, from the room list or with Quick Join. You share lives. A hit player is knocked into a bubble for 8 seconds and the mate walks into it to revive them (an arrow points to a mate who needs help). Each player has their own colour, hero and harpoon.
- **Shop** (gold from stages, points, gold balloons and coins):
  - **Heroes:** 21 Kenney mini characters. Theo and Lena are free; Golden Theo and Zed are earned with awards.
  - **Upgrades:** Head Start, Long Power, Lucky Pops, Shield Start and Second Chance. Each can be switched off again.
  - **Wires:** 11.
  - **Pop effects:** 10.
- **Awards:** 23, some unlocking special items.
- **Looks:** Day Tour, Calm Night and Soft Neon, plus 6 seasonal event themes (Christmas, Easter, Valentine's, Halloween, Chinese New Year, Summer) on the same dates as the other games. While an event is on, its theme is open to everyone; 20,000 points during the event keeps it for good.
- **Settings:**
  - name
  - difficulty
  - sound and music
  - vibration and button size
  - graphics (Low / Medium / High)
  - updates (Auto / Ask)

## Auto update
- About 3 seconds after start (and when you come back to the game after an hour or more), the game reads `hub/feed.json` from this repo. The release build writes that file on every release (`versionCode` = build number, `versionName`, `apk` = the release's APK).
- **Updates: Auto** (the default): if the feed has a higher version code than the installed game, the new APK downloads in the background. The title screen then shows *Update x.y.z is ready* with **INSTALL** and **LATER**.
- **Updates: Ask:** the title screen shows *Update x.y.z is out* with a **DOWNLOAD** button first.
- **INSTALL** opens Android's own install screen. Android asks once to allow installs from Balloon Siege. The game never interrupts a stage.
- Updates install over the old version only because every release is signed with the same key (repo secrets).
- Code:
  - `Scripts/Game.Updates.cs`: checking, downloading and the title card.
  - `Plugins/Android/BalloonUpdater.java`: reads the installed version code and hands the APK to the installer through a tiny file provider of its own, so no extra library is needed.
  - `Editor/UpdaterManifest.cs`: adds the install permission and that provider to the generated Android manifest.

## How it's made
- **Everything is built in code.** The game boots from `RuntimeInitializeOnLoadMethod`. Menus are IMGUI in a virtual screen 1080 high, with one clear UI font (Fredoka). The look's decorative font is used only for the logo and stage banners.
- **Simulation:** `Scripts/Sim.cs` covers players, harpoons, balloons, blocks, ladders, items, place tricks, bosses, upgrades and revives, plus a computer player for tests and screenshots. `Scripts/Stages.cs` holds the 50 stages, `Theme.cs` the looks, `Festival.cs` the event dates and `Shop.cs` the heroes, upgrades, cosmetics and awards.
- **3D:**
  - **Rendering:** a perspective camera over the flat play plane, one sun with soft shadows, and per-vertex materials. The stage, the hero, harpoons, items and particles are a few batched meshes (`Mesh3D.cs`).
  - **Shaders:** `Resources/Lit.shader` and `Glass.shader` share `SiegeLight.cginc`, which handles sky reflections, light through thin balloons, swaying plants, water waves, fine surface detail and haze.
  - **Post effects:** `PostFX.cs` adds bloom, colour grading and a vignette.
  - **Graphics settings:** `Game.Visuals.cs` handles quality, time of day, landmarks, weather and the place tricks.
- **Models:** Kenney CC0 kits (Mini Characters, Nature, Holiday, Graveyard, Food, Castle, Pirate, City Commercial, City Suburban, Fantasy Town) are baked by `tools/bake_models.py` into small `.bytes` files in `Resources/Models`. Each holds per-vertex colours; characters are stored as one part per bone, with 16 animations sampled at 30 fps. `Model3D.cs` loads them and `Game.Hero.cs` animates the hero. Shop portraits are rendered from the real models.
- **Online:** `Net.cs` and `Mqtt.cs` run rooms on the Agora MQTT server (`boardgamesagk.duckdns.org:1884`), using topics `bg/balloonsiege/r/<code>/info|c|h`. The host runs the game and sends snapshots 20 times a second; the joined phone sends its buttons, hero and upgrades.
- **Audio:** recorded CC0 sounds and music in `Resources/Audio` (see `CREDITS.txt`). The music streams (`Editor/AudioImport.cs`) and speeds up in the last 10 seconds.

## Builds and releases
GitHub Actions (GameCI) builds everything:
- **Branch `preview`:** the APK and about 60 screenshots from a desktop build that plays itself, uploaded as artifacts only (no release). New work goes here first.
- **Branch `main`:** a GitHub Release (`BalloonSiege.apk`), `hub/feed.json` (Agora and the in-game updater read it) and the screenshots in `hub/shots/`. `hub/screens/1–8.jpg` are the hand-picked store pictures used by Agora and the launcher site.
- **Version:** `version.txt` is the version name and the build number is the version code. `changelog.json` holds the change list.
- **Docker Hub:** the Unity image is pulled first, from `mirror.gcr.io` if Docker Hub fails.
- **Secrets:** needs `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD`, and `ANDROID_KEYSTORE_BASE64` / `ANDROID_KEYSTORE_PASS` for the permanent signing key (the alias is read from the keystore).

## Credits
- **3D models:** Kenney (kenney.nl), CC0.
- **Music:** Juhani Junkala, *Retro Game Music Pack* and *Chiptune Adventures*, CC0.
- **Sounds:** Kenney Interface Sounds, RPG Audio and Music Jingles; *Breaking/falling/hit SFX*; AntumDeluge's balloon sounds. All CC0, via OpenGameArt.
- **Fonts:**
  - SIL OFL: Fredoka, Nunito, Press Start 2P, Orbitron, Bungee, Creepster, Pacifico and Lilita One.
  - Apache 2.0: Chewy and Mountains of Christmas.
