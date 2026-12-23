# Amiri Offroad – Native Unity: Island (Milestone 1)

**Status: source prototype, not a compiled Android app.** The original HTML game remains unchanged. This is a separate offline, native C# Unity 6 project. No WebView or browser is used at runtime. The Unity Editor, Android toolchain, and device execution are not available on the machine that prepared this package. C# syntax and data integrity were checked; actual Unity compilation, material rendering, touch behavior, physics feel and FPS must still be verified.

## Run it
1. Install **Unity 6 (6000.0.87f1 or a compatible 6000.0 LTS patch)** in Unity Hub. Add **Android Build Support**, including Android SDK & NDK Tools and OpenJDK, if APK testing is desired.
2. Unzip this package; in Unity Hub choose **Add → Add project from disk**, and select the directory containing Assets, Packages, ProjectSettings.
3. Wait for Universal RP 17 packages and both FBX models to import. In Unity choose **Amiri Offroad → 1. Prepare test project**. This creates the scene, URP settings, shader materials and build settings. If using a newer Unity patch, resolve its package dependencies first. This menu is for preparing the prototype; it replaces its generated scene.
4. Press **Play**. Keyboard W/up = gas, S/down/space = brake, A/D or arrows = steering, R = switch forward/reverse when stopped. In the Game tab choose a landscape resolution. Mobile has touch buttons for steering, gas, brake, camera, gear, reset and quality.
5. Choose **Amiri Offroad → 2. Build Android test APK**. The editor will attempt a development build in Builds/AmiriOffroad-Island-Test.apk using Android ARM64, package com.amiri.offroadnative. Install this on a test Android device. It is a distinct package from the current game. Do not publish a development APK to Google Play.
6. Record startup, driving for 3 minutes, steering, climbing and memory/temperatures across at least two phones. The on-screen FPS is an approximate rolling measurement, not a promise of 60 FPS. Check the Console/Profiler for errors or frame spikes. Report device model, settings, and where any hitch occurs. AAB and proper signing are future release work.

Unity Android prerequisites: https://docs.unity3d.com/6000.0/Documentation/Manual/android-sdksetup.html

## Implemented in source
- Original procedurally generated free island (not Daykundi/Bamiyan), sampled on 561×561 elevation lattice at 10m: 5.6km square including sea. Original generator's same seed, geography, trail heights, 42 trail segments (~31.2 km in total), 15 POIs and 3 lakes. The north slopes have snow, south coast, and woodland in middle. Terrain/foliage colors and simple scenery are native first-pass approximations; the original intricate props and art are not fully ported yet.
- Original Cruiser medium and low detail meshes exported to FBX. Original engine loops. Basic terrain-following controller, forward/reverse, brake, wheel pivots, chase/cabin cameras. Native prototype steering and speed model is **not yet a full port of the original suspension, driving rules, collisions, shops or multiplayer**.
- Chunked mesh streaming using a worker task and one upload per frame. Shared edge positions, batched woodland, no realtime shadow, mobile URP render scale and quality tiers, automatic downgrade after sustained low FPS. A separate simple POI discovery save. No account/server integration.
- Source-only offline QA: Tools/check_island.py; Test-Report.json. Node Tools/bake_island.js reproduces terrain from the extracted original algorithm. Tools/convert_car.py exports the original GLB with Blender. See the accompanying map image for data-derived visualization; it is **not** a Unity screenshot.

## First device test checklist
- Editor must compile without errors; all objects render correctly (not magenta). Validate FBX orientation, scale, wheel pivots and texture appearance.
- Road does not pop or clip at streamed tile seams; middle forest and north are reachable; sea and lake boundaries make sense. Compare the source map with the existing web game.
- Check touch controls simultaneously, driving direction, stop/reverse, camera switching, reset, quality changes and frame spikes.
- Only after successful testing: refine suspension/grip/collision, port props/UI and original rules, add more cars, then other maps and online play. No old files or update channel should be modified.

## توضیح دری
این فایل کدِ نسخهٔ آزمایشی یونیتی است، نه APK آماده. نقشهٔ جزیرهٔ اصلی از کد قبلی استخراج شده، مدل ماشین همان Cruiser قبلی است؛ کنترل پایهٔ رانندگی و لود مرحله‌ای محیط در کد جدید نوشته شده. در Unity Hub پوشهٔ پروژه را باز کنید، بعد از import از منوی Amiri Offroad گزینهٔ Prepare test project را بزنید؛ سپس Play. برای فایل نصب اندروید Build Android test APK را بزنید. نصب Android Build Support ضروری است. اول روی گوشی‌های مختلف تست می‌کنیم، بعد کاملش می‌کنیم.

## Unity Cloud Build (Android)
Connect this repository, branch main, project subdirectory blank (root). Choose Android APK, a compatible available Unity 6000.0 LTS version, free tier builder, auto-build OFF, auto-generated debug keystore. In Build target > Advanced settings > Script hooks > Pre-export method, enter `AmiriOffroad.Native.Editor.NativeSetup.Prepare`. It generates and configures the runtime scene, URP materials, renderer and player settings before the first cloud build. Do not run a build until the pre-export hook is configured. Source is a prototype, not validated by a cloud compile yet.

## Stage 2 experimental branch
This separate branch adapts the original Cruiser's acceleration, material grip and four independent spring/tyre probes to a native Unity Rigidbody, including per-wheel compression, tyre friction circle, approximate hull terrain contact, reverse, brake, and surface feedback. The landmark scene includes native geometry for the original lighthouse and cabins, flags and discovery marker; the original 26 m discovery threshold and 1,500 coin reward are preserved. It remains UNCOMPILED and UNTESTED pending the first mobile APK; does not replace the existing main build or contain the final collision system, traffic, multiplayer or tuning. This is a checkpoint for next iteration, not a release.

### Asset credits
Original game / terrain data: Amiri Offroad, https://github.com/alijojo2122joon-jpg/amiri-offroad.
The original Cruiser model is credited in the game's source to **DR1KING100K**, “Land Cruiser 2006” on Sketchfab, CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Modified by the original game (badges removed), then converted from GLB to FBX and used with adapted scale, wheel pivots, materials and LODs here.

## Stage 3 experimental branch
Adds an offline mini-map and full landmark map using actual island elevation and trail data. A compact road graph (3,953 nodes and 4,144 edges) has verified routes from camp to every one of the 15 landmarks; route drawing and A* path selection are implemented in native C#. No network is required, and the graph is computed once offline. Adds local position/yaw/odometer/POI/route persistence, with safe-ground validation before restoration. The map texture is prepared only when the selected trail changes. Source and graph verified offline; neither Unity compile nor phone runtime has been verified. Keep the existing build branch untouched until stage-1 results and secure-version build are known.
