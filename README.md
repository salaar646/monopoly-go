# Kitekiln

*Catch the wind. Build the sky.*

A portrait Unity prototype about flying a handmade kite and restoring Sunbell Haven. Choose a current, spend Breeze and follow a curved route through the clouds. Collect all eight discoveries and upgrade five Skyworks to level five.

<img src="docs/sunbell-haven.png" width="320" alt="Sunbell Haven playtest showing a kite at the launch dock, two branching routes and a floating windmill island">

*Captured from the local .NET playtest using the shared game screen.*

## Play a turn

1. Tap **Build** and spend 100 of your starting 120 Sunshards on a Skywork.
2. Pick **Gold** for more shard stops or **Azure** for Breeze and field notes. The current determines which branch you take at the dock and the top wind stop.
3. Tap **Launch** to fly one to six stops. Only the final stop pays. **Sail Power** cycles through ×1, ×2 and ×5. It multiplies Breeze cost and shard payout. Refills and discoveries stay fixed.
4. On a lightning stop, send a Mischief Gust. On a chest stop, remember the glowing crate and select it when the highlight disappears. Rivals are simulated.
5. Check **Atlas** to see your collection. Tap **?** for payouts. Recover one Breeze every five minutes up to 60.

## Run in Unity

Use Unity Hub with the Unity 6.3 LTS editor in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt). Add the repository root as a project. Open `Assets/Scenes/Sunbell.unity`, select a portrait Game view and press Play. The scene has the camera and player attached. Use the legacy Input Manager or Both for input handling.

The practice profile uses local PlayerPrefs under `kitekiln.practice.v1`. Only upgrades and settled turns save. Quitting in the middle of a flight rolls back that turn. Simulated rivals reset on restart. The first island uses a static 2D illustration with animated kite movement. Upgrades change levels and progress counters. Further islands, animated construction, audio, incoming attacks and paid products remain future work.

### Android development build

Install Android Build Support including Unity's SDK, NDK and OpenJDK. Switch to the Android build profile and use **Kitekiln → Build development APK**. The equivalent call from the repository root with a licensed Editor is

```sh
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD" -buildTarget Android \
  -executeMethod Kitekiln.Editor.AndroidPrototype.Build -logFile -
```

The intended output is `Builds/Kitekiln.apk` for ARM64 devices. The identifier `com.salaar646.kitekiln.prototype` is for development. Editor import, the build and device behavior still require verification. On device, test the safe area and touch input, restart after an upgrade, resume during a flight and verify an offline refill after five minutes.

## Run without Unity

Use the .NET 10 SDK. Both commands run from the repository root and require no account or database.

```sh
dotnet run --project Tests/Rules.csproj
dotnet run --project Tools/Playtest
```

In the cloud environment substitute `./Tools/dotnet.sh` for `dotnet` to use the workspace SDK. The first command runs 10 test groups and 6,000 pacing simulations. The second starts a local browser playtest. Open the listening address printed in the terminal on the same machine. Each page load creates a fresh island. Stop the process with Ctrl+C.

The playtest uses the same C# turn handling, coordinates, art and touch actions as the Unity host. Its SVG renderer and in-memory sessions cannot validate Unity rendering, PlayerPrefs or Android packaging.

## Project map

- [BoardManager](Assets/Kitekiln/Core/BoardManager.cs) defines the 13 stops, forks, flight weights and quadratic curves.
- [EconomyManager](Assets/Kitekiln/Core/EconomyManager.cs) manages the wallet, timed energy, buildings and collection.
- [PvPManager](Assets/Kitekiln/Core/PvPManager.cs) fetches practice opponents and resolves a single pending challenge.
- [GameSession](Assets/Kitekiln/Core/GameSession.cs) coordinates movement, landing, settlement and saves.
- [GameScreen](Assets/Kitekiln/Presentation/GameScreen.cs) lays out the portrait UI. [KitekilnPlayer](Assets/Kitekiln/KitekilnPlayer.cs) maps Unity input and drawing to that layout.
- [Art](Art/) contains the source SVGs. PNGs are included for Unity. Run `./Art/export.sh` with Inkscape to regenerate them.
- [Architecture and milestones](docs/Architecture.md) and [example server profile](docs/player-profile.json) describe the proposed production backend, live events and Google Play release requirements.

Kitekiln is a working title pending commercial clearance. This prototype has no live economy, cloud accounts, advertisements or billing.
