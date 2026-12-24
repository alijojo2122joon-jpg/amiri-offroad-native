# Island only — user scope (24 Dec, 10:19 Kabul)
Do not ship or expose Daykundi, Bamiyan or separate geographic maps.
Original regional archive is retained separately, not included in this build.
The original game remains the reference for the single island's content.

## Priority candidate (after successful UI/map loader retry)
- Recovered actual embedded GLB images: 12 CruiserMid and 7 CruiserLow
  image payloads, SHA-256 verified against source. 38 mid and 26 low material
  profiles preserve original texture associations and material factors.
- Case-sensitive material names (material and Material) are allocated
  separate numeric asset filenames on Windows. Original transparent glass
  gets the original lightly tinted, transparent blend instead of opaque gray.
  Original lamp maps retained; body/rim paint tint remains configurable.
  Unity editor import audit checks actual used texture and glass materials.
- Main menu has only the free island, garage, settings, help and quit.
  No placeholder or fictional regional map. Pause returns to main menu.
- Five camera modes from original; per-mode touch yaw/pitch, two-finger
  zoom & shift, saved positions, terrain-safe smoothing. UI touches remain
  separate from camera gestures.
- Original color/normal textures, day/night/automatic and manual weather,
  wipers, settings/UI, map, garage, seed vegetation and collision from
  preceding candidates are retained.
- C# syntax and texture hash checks passed; actual Unity compile,
  render, material mapping, touch, and FPS verification pending.
- The installed build is not claimed to contain these staged features until
  the verified APK and device test succeed.
