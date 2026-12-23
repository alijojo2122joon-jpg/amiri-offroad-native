# Amiri Offroad – Native Unity: Island (Milestone 2 test candidate)

**Status: native source prototype. Cloud Build #4 succeeded and the owner confirmed the app opens on a Realme GT3; Stage 2 changes below still require compilation and device testing.** The original HTML game remains unchanged. This is a separate offline, native C# Unity 6 project. No WebView or browser is used at runtime. The Unity Editor, Android toolchain, and device execution are not available on the machine that prepared this package. C# syntax and data integrity were checked; actual Unity compilation, material rendering, touch behavior, physics feel and FPS must still be verified.

## Run it
1. Install **Unity 6 (6000.0.87f1 or a compatible patched 6000.0 LTS version)** in Unity Hub. Add **Android Build Support**, including Android SDK & NDK Tools and OpenJDK, if APK testing is desired.
2. Unzip this package; in Unity Hub choose **Add → Add project from disk**, and select the directory containing Assets, Packages, ProjectSettings.
3. Wait for Universal RP 17 packages and both FBX models to import. In Unity choose **Amiri Offroad → 1. Prepare test project**. This creates the scene, URP settings, shader materials and build settings. If using a newer Unity patch, resolve its package dependencies first. This menu is for preparing the prototype; it replaces its generated scene.
4. Press **Play**. Keyboard W/up = gas, S/down/space = brake, A/D or arrows = steering, R = switch forward/reverse when stopped. In the Game tab choose a landscape resolution. Mobile has touch buttons for steering, gas, brake, camera, gear, reset and quality.
5. Choose **Amiri Offroad → 2. Build Android test APK**. The editor will attempt a development build in Builds/AmiriOffroad-Island-Test.apk using Android ARM64, package com.amiri.offroadnative. Install this on a test Android device. It is a distinct package from the current game. Do not publish a development APK to Google Play.
6. Record startup, driving for 3 minutes, steering, climbing and memory/temperatures across at least two phones. The on-screen FPS is an approximate rolling measurement, not a promise of 60 FPS. Check the Console/Profiler for errors or frame spikes. Report device model, settings, and where any hitch occurs. AAB and proper signing are future release work.

Unity Android prerequisites: https://docs.unity3d.com/6000.0/Documentation/Manual/android-sdksetup.html

## Implemented in source
- Original procedurally generated free island (not Daykundi/Bamiyan), sampled on 561×561 elevation lattice at 10m: 5.6km square including sea. Original generator's same seed, geography, trail heights, 42 trail segments (~31.2 km in total), 15 POIs and 3 lakes. The north slopes have snow, south coast, and woodland in middle. Terrain/foliage colors and simple scenery are native first-pass approximations; the original intricate props and art are not fully ported yet.
- Original Cruiser medium and low detail meshes exported to FBX. Original engine loops. Stage 2 replaces the original prototype’s terrain-following controller with Rigidbody suspension and four tyre probes; forward/reverse, braking, wheel pivots and both camera modes remain. Native prototype steering and speed model is **not yet a full port of the original suspension, driving rules, collisions, shops or multiplayer**.
- Chunked mesh streaming using a worker task and one upload per frame. Shared edge positions, batched woodland, no realtime shadow, mobile URP render scale and quality tiers, automatic downgrade after sustained low FPS. A separate simple POI discovery save. No account/server integration.
- Source-only offline QA: Tools/check_island.py; Test-Report.json. Node Tools/bake_island.js reproduces terrain from the extracted original algorithm. Tools/convert_car.py exports the original GLB with Blender. See the accompanying map image for data-derived visualization; it is **not** a Unity screenshot.

## First device test checklist
- Editor must compile without errors; all objects render correctly (not magenta). Validate FBX orientation, scale, wheel pivots and texture appearance.
- Road does not pop or clip at streamed tile seams; middle forest and north are reachable; sea and lake boundaries make sense. Compare the source map with the existing web game.
- Check touch controls simultaneously, driving direction, stop/reverse, camera switching, reset, quality changes and frame spikes.
- Only after successful testing: validate and tune the new suspension/grip, refine collisions, port remaining props/UI and original rules, add more cars, then other maps and online play. No old files or update channel should be modified.

## توضیح دری
این فایل کدِ نسخهٔ آزمایشی یونیتی است، نه APK آماده. نقشهٔ جزیرهٔ اصلی از کد قبلی استخراج شده، مدل ماشین همان Cruiser قبلی است؛ کنترل پایهٔ رانندگی و لود مرحله‌ای محیط در کد جدید نوشته شده. در Unity Hub پوشهٔ پروژه را باز کنید، بعد از import از منوی Amiri Offroad گزینهٔ Prepare test project را بزنید؛ سپس Play. برای فایل نصب اندروید Build Android test APK را بزنید. نصب Android Build Support ضروری است. اول روی گوشی‌های مختلف تست می‌کنیم، بعد کاملش می‌کنیم.

## Unity Cloud Build (Android)
Connect this repository, branch android-test-release for controlled automatic builds, project subdirectory blank (root). Choose Android APK, a compatible available Unity 6000.0 LTS version, free tier builder, auto-build ON for android-test-release only, auto-generated debug keystore. In Build target > Advanced settings > Script hooks > Pre-export method, enter `AmiriOffroad.Native.Editor.NativeSetup.Prepare`. It generates and configures the runtime scene, URP materials, renderer and player settings before the first cloud build. Do not run a build until the pre-export hook is configured. Build #4 includes SDK 35 and the test-only mandatory updater, and opens on the owner's phone. Keep the feed disabled until the next APK and signer are verified; production release is separate. Unity's GitHub push webhook was configured on December 23, 2026. Trigger builds only through intentional updates to the test branch, and leave the recurring schedule off.

## Test-only in-app updater
See [updates/README.md](updates/README.md). The original update background clip is bundled locally and plays only on the update gate. Do not publish a mandatory update before verifying the APK and signing continuity.

## Stage 2 experimental changes
This milestone adapts the original Cruiser's acceleration, material grip and four independent spring/tyre probes to a native Unity Rigidbody, including per-wheel compression, tyre friction circle, approximate hull terrain contact, reverse, brake, and surface feedback. The landmark scene includes native geometry for the original lighthouse and cabins, flags and discovery marker; the original 26 m discovery threshold and 1,500 coin reward are preserved. These changes still require a new Unity compile and physical device drive test. They do not contain the final collision system, traffic, multiplayer or tuning. This is a checkpoint for next iteration, not a release.

### Asset credits
Original game / terrain data: Amiri Offroad, https://github.com/alijojo2122joon-jpg/amiri-offroad.
The original Cruiser model is credited in the game's source to **DR1KING100K**, “Land Cruiser 2006” on Sketchfab, CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Modified by the original game (badges removed), then converted from GLB to FBX and used with adapted scale, wheel pivots, materials and LODs here.

## Physics and input stabilization — next test
Uses the original car's mass-scaled rotational inertia (rather than the defaults for a colliderless Rigidbody), measured Cruiser wheel centers, improved stable contact forces, original steering-wheel artwork, 390-degree steering and speed-based self-centering, analogue brake/gas and P/R/N/D including the original auto reverse behavior. Original update video AAC audio is enabled; engine loops mute during update. Offline numerical smoke model passes idealized flat/turning/climb/braking cases; Unity compilation and real mobile driving verification remain necessary. Stage 3 and visual polish remain separate until this test passes.

## Original-style map and progress candidate
Supports tap-to-select discovery markers, touch pan/pinch and zoom/center/all controls, original Dari POI labels (pre-rendered with Noto Sans Arabic), fast travel only to discovered locations, trail rescue rather than always resetting to camp, saved position and odometer. The physical steering/pedal hotfix and audio updater are retained. Driving input is suspended while map is open to prevent automatic reverse. This development candidate is not released until the physics hotfix is tested on the phone.

## Original garage and tuning — development candidate
Three levels of engine, suspension, tire and brake upgrades, original test-free convention and handling formulas. Paint and rim colors use the original palette and matched Cruiser material names (source model inspected), tire pressure 55–100%, persistent PlayerPrefs, stationary garage with vehicle preview. Persian static labels are shaped and rasterized for the native GUI. The old game remains untouched. Pending Unity compilation and mobile testing; do not promote before physics and map candidates pass.

## Terrain visual refinement candidate
Restores original driving interface and settings from the preceding milestones while improving the weak visuals: gravel texture, terrain shading detail, seamless miter-joined trails and varied pine geometry. Same map and positions, no new draw calls for individual trees. Source/mesh QA only; mobile performance validation required.
