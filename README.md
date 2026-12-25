# Local playtest candidate — December 25, 2026

This branch is for development only. Build 21 remains the public test release. Do not enable the mandatory update feed from this candidate.

## Integrated candidate scope

- 50 streamed stages, 49 traversable bridge connectors, 44 new deterministic destinations; original six retained. The offline reference test `node Tools/check_sky_campaign.js` covers 88,836 route and shoulder samples. This is a mathematical reference, not a Unity playtest.
- Steering lock stays at 34.4° at all speeds; the existing contact-patch traction budget still governs slip. The original HTML game's five camera equations, width-normalized touch direction, pinch/pan controls and long-hold reset are reinstated in Sky Journey.
- 89 precision gates across the 44 added destinations: slow slalom, forward/reverse gate and stop-and-hold parking. The 801 additional geometric samples support the marker and maneuver locations; actual driving remains untested.
- Stages 7–16 use a Red Canyon biome from the old game: red sandstone, sparse bare trunks/pines, 14 circling vultures/crows per streamed stage, and warm sand/clear climates. Existing terrain geometry, route, waterfalls and bridge progression remain in place.
- English-only runtime controls. The garage is accessible from the main menu, pause menu and settings, with a live vehicle preview and per-car settings for rack/projectors, fuel cans, crate and bag, rear spare, bull bar, snorkel and 24 country flags on the antenna. Gear is attached to the vehicle and saved locally; remote accessory replication remains future online work.
- Invite-only Internet co-drive pilot with 2–4 total players, Relay join codes, remote vehicle interpolation and independent offline saves. See [README-ONLINE.md](README-ONLINE.md) for project linking, package restore and two-device test instructions. No live rooms have been provisioned and no paid billing enabled. The online pilot uses the Cruiser for all players.
- The public release remains Build 21. The next step is Unity compile, Play Mode, then independent test APK and real device/network testing.

## Open and build on your laptop

- Use Unity Hub and Unity 6 LTS matching ProjectSettings/ProjectVersion.txt (6000.0.87f1). Android Build Support, Android SDK & NDK Tools, and OpenJDK are required for Android; Play Mode needs the editor and imported URP packages.
- Download this branch as ZIP or clone the repository and switch to it. Open the folder containing Assets, Packages, and ProjectSettings in Unity Hub.
- Allow asset import and C# compilation to finish. Choose **Amiri Offroad → 1. Prepare test project**, then **Play** in landscape view.
- To test on Android, choose **Amiri Offroad → 3. Build independent local test APK**. The output is Builds/AmiriOffroad-LocalTest.apk. This creates a distinct app ID, com.amiri.offroadnative.localtest, so the installed public build and its data remain untouched. It uses local debug signing and is not for publication.
- The local test APK alone skips the public update gate. The public package continues its existing mandatory updater. No Unity Cloud minutes are required.

## Test checklist

- Drive out of shallow water slowly, then fast and sideways. The runoff should remain connected, extend up to 4.72 m at high speed, and retract over approximately 2.8 s without appearing through cliffs.
- Examine Cruiser and BMW doors at several light angles and under rain. Check both rear running lamps, brake lamps and reverse lights stay on their actual lenses.
- Enter wet, foggy, clear and snowy floating islands. Check the snow is present on the entire island, including its approach from the previous bridge, and that the car traverses its real surface without floating.
- Drive the mud incline. Test wheel support, traction, climbing, the bridge seams and checkpoint progression.
- Compare camera movement side by side with the old browser version. Drag both directions, pinch, two-finger pan, switch all five camera modes, long-hold Camera to reset. Check camera clipping and cockpit alignment in both cars.
- In stages 7–16 verify red rock shading, leafless trees, circling birds, no snow leakage and correct transitions to other biomes. Complete a slalom, reverse gate and precise parking stop. On stage transitions, check all original gates still count.
- Open the garage from all three entry points. Fit and remove each equipment item, choose an antenna flag, switch vehicles and reopen the game to verify local persistence. Check paint, lights, attachment alignment and English controls. In multiplayer, only basic vehicle pose/paint are synchronized for this pilot.
- Verify Console, FPS, mobile install and all visual effects before claiming a working APK.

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
