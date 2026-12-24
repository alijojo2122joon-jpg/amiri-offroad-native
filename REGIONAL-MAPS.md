# Regional maps — data milestone (not a released game build)

The original Amiri Offroad Daykundi and Band-e Amir maps have been converted
to lossless, compact AOR2 regional resources. The original game and its data
remain untouched. The original map credits are retained: SRTM / AWS Terrain
Tiles; © OpenStreetMap contributors (ODbL); Microsoft building footprints
where supplied by the original game. See https://www.openstreetmap.org/copyright.

- Daykundi: 55.068 km of source road, 27,835 samples, 10,068 source buildings,
  7 original named POIs, 18 rivers, 3 bridge locations.
- Bamiyan / Band-e Amir: 13.620 km + 6.068 km rim road, both independent
  tracks, asphalt flags, 663 buildings, 6 POIs, 5 lakes and lake shore-distance
  mask, waterfalls and boat location, 10 m fine DEM and 5 m satellite color.
- Elevation samples, color rasters and shore mask are preserved exactly. Routes
  retain original 2 m interpolated sample scheme with world offset to preserve
  float precision. Raw map data is not a claim of surveyed geographic accuracy.
- Binary encoding deterministically regenerates from the existing original
  source. Offline full roundtrip audit passed, including all raw dimensions,
  names, positions, road vertices, flags, river and house data.
- RegionalMapData implements on-demand reading, height sampling, fine DEM
  transitions, road lookup, lake mask and house indexing. It does not replace
  the installed island or advertise finished regional driving yet.
- NEXT: connect the regional profiles to the world streamer, terrain
  palette, save/respawn, surface physics, original map-picker and original
  navigational overlay. River/bridge and lake meshes, house collision,
  cliff/boat/waterfall features still need runtime implementation and QA.
- No full Unity compilation or device runtime verification yet. Keep
  android-test-release unchanged until Build 6 driving feedback.
