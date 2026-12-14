# LAST MECHANIC: AFTER THE END — Android 3D voxel prototype v0.3

## Included
- Native MonoGame Android project structure (`net8.0-android`).
- 32×32 colored-cube voxel world with workshop, trees, ruins, scrap, crystals and road.
- Bald voxel mechanic placeholder with orange scarf and cyan power cell.
- Mobile joystick, right-side camera swipe, mine/build action pads.
- Basic settings overlay, music toggle, sound toggle placeholder, inventory overlay.
- Day/night tint, clear/rain/fog weather states and rain particle streaks.
- Original ambient synth drone (`Content/ambient.wav`) and custom app icon (`Resources/drawable/icon.png`).

## Build / install
This archive contains a project source tree. Android compilation requires a computer with .NET 8 SDK, Android workload, Java JDK and Android SDK. An APK cannot be built in this environment.

1. Install .NET 8 SDK and Visual Studio with .NET MAUI/Android workload (or install Android workload with `dotnet workload install android`).
2. In the project folder run `dotnet restore`.
3. Connect an Android phone with USB debugging enabled, or start an Android emulator.
4. Run `dotnet build -t:Install -f net8.0-android` or open the `.csproj` in Visual Studio and press Run.

MonoGame Android template/package versions may need updating to match the .NET SDK installed on your PC. If your installed MonoGame template generates Android bootstrap files, use its generated Activity/manifest and copy this project's `Game1.cs`, `Content/ambient.wav`, and icon into that template project.

## Touch controls
- Hold lower-left pad to walk.
- Drag on the right half to rotate the camera.
- Orange lower-right pad mines nearby resources.
- Cyan lower-right pad places a rust block (2 scrap).
- Top-right two pads open Settings and Inventory.
- In Settings, tap the large rows to toggle music/sound; tap the bottom row to close.

## Current honest limitations
- This is a playable prototype foundation, not a finished production game.
- Settings/inventory overlays are visual and basic; text rendering is omitted because no font asset is bundled yet.
- Player is composed of cubes; no skeletal animation yet.
- Weather is a simple visual state; rain particles are screen-space streaks.
- World is a single small map, rendered cube-by-cube. Chunk meshing, persistence, farming, enemies, NPCs and full crafting are future milestones.
- Sound effects toggle is reserved; ambient music is implemented.
