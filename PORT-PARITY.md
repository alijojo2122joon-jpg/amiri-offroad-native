# Amiri Offroad native — original game parity tracker
The original HTML/Three.js game is the source of truth, not a simplified
replacement. Preserve game balance, controls, visual assets, geography and
content. Improve mobile rendering/performance where appropriate without
removing behavior. A code candidate is not equivalent to a verified Android
feature; only a successful Unity build and device exercise qualify.

## Reference source inventory (original index.html)
- Original Cruiser 100 model (DR1KING100K, Sketchfab CC BY 4.0), complete
  interior, high/mid/low variants; 15 original named traffic vehicle GLBs.
- Original embedded high-resolution photographic terrain color textures:
  grass, soil, gravel, rock, snow; grass/soil/gravel/rock normal maps.
- Original wheel artwork, SVG button icons, Dari/English/Albanian texts, car
  paint/rim palettes, test-free upgrades and accessory/flag choices.
- Island 15 named places; Daykundi Sheikh Miran to Nili 55 km road; Bamiyan to
  Band-e Amir 13.6 km and 6 km rim track; original river, house, POI, lake,
  falls, bridge, lake-shore, satellite and elevation assets.
- 50 stages, 3 km each, original ordered elements, difficulty, eight lands;
  original stage weather/time and challenges, stage unlocks/stars.
- Four-wheel offroad driving, 390-degree wheel steering, analog pedals,
  P/R/N/D, automatic reverse, ignition, engine/gear/tyre/gravel sounds,
  drivetrain, surface traction, snow, slopes and vehicle suspension.
- Original optional camera controls: near, far, cinematic, bonnet,
  driver view; orbit, pinch/drag per camera; car gauge/steering animation.
- Real time 20-minute day; sky colors and weather by terrain; manual weather
  and time controls for video capture; rain/snow/sand/fog/hail, snow cover,
  wetness, visibility, wind, original weather sounds, wipers and glass effects.
- Pause/main menu; garage, upgrades and cosmetics; saved discoveries and
  odometer; map/minimap, zoom, markers, rescue/fast travel; settings for
  sound/volume, steering, graphics, units, map zoom, vibration, FPS,
  language and user profile/plate; customizable positions/sizes.
- Traffic, structures, village/animal ambience, ferries/boats, vehicle damage,
  repairs, spare tyres, winch/rope, campsite sleep, rest/driver fatigue.
- Online rooms (up to six), joining peers, voice/chat, quick messages,
  peer riding/towing, synchronization; local user-supplied music player.
  Do not fetch or reconstruct missing protected music; preserve user-file
  import and playback when the user supplies accessible music.
- Original loading/update video, mandatory pre-release update pipeline,
  save continuity and stable Android package signer.

## Status as of 24 Dec 2026
| area | status |
|---|---|
| Android native start/update | Verified on user's Realme GT3; automatic Build 5/6 plus updater; stable signature. |
| Island driving | Build 6 physical user feedback confirms working, no bouncing. Keep as regression baseline. |
| Visual/steering polish | Build 7 succeeds in Unity, artifact verification/publication in progress. |
| Main controls / settings / map / garage | Stage8 candidate; original art, stop/resume, saves, drag layout, sensitivity, sound, graphics, FPS, units, map/fast travel and upgrade palette. Needs Unity/device verification. |
| Exact photos, normals, weather/time, five camera modes, wipers | Stage9 candidate: original nine byte-identical texture maps, original selected weather/hour, 20-minute clock and palette, snow/wetness visuals, original sounds, windshield-mounted blades and camera placements. C# syntax and asset manifest checks only. Real render/device QA outstanding. |
| Regional map data | Exact source conversion and roundtrip audits ready. Regional streamer, road/bridge/water/house geometry and collisions need integration and testing. |
| Full original stage landscapes/challenges | Not yet ported. Extract actual seed, geometry, route and unlock rules. |
| Full traffic and environmental objects | Original assets identified; not fully ported. |
| Garage accessories/flags, plate/profile, language, per-camera touch adjustment, rain/frost/dirt on windshield, snow tracks, damage/repair/sleep | Pending. |
| Online multiplayer/peer sync and voice/chat/towing | Pending; no claims of live network functionality. |
| User music player | Pending user-authorized file import only; no new music generation or external protected music retrieval. |

## Release gates
1. Compile each intended commit once in controlled release branch.
2. Verify artifact package, SDK, ARM64, version, checksum, same signing key.
3. Publish approved pre-release only, activate mandatory feed only after
   integrity and URL verification.
4. Test on phone: startup, install, steering/pedals/brake, 4-wheel contact,
   hills/corners, FPS/thermal, new features and saves. Keep prior verified
   build source untouched and usable for a forward-version rollback.
5. Avoid speculative builds and never spend additional money without approval.
