# Island-only woodland fidelity candidate (not published)
Base: stage10-island-priorities 57ef7f69.
- Reuses the old game's deterministic bark and leaf/needle drawing instructions; no external texture source. Atlas is a rasterization of the original SVG-equivalent drawing operations, not a screenshot or texture generated from description.
- Native indexed cutout cards replace simplified cones and rounded foliage for leaf, poplar, birch and pine. Native dead trees, palms, all original placement rules and swept collisions retained.
- The material is one alpha-tested atlas, no transparent blending; one detailed combined mesh per nearby tile, cheap silhouettes for distant tiles or low quality. Existing combined rock geometry remains unchanged.
- C# source parses without syntax errors. Atlas dimensions, alpha and digest verified. Unity compile, actual device FPS/rendering and gameplay pending.
- Do not promote until preceding Android build and physical testing; no separate geographic maps.
