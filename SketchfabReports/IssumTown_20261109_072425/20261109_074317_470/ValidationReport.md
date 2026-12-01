# Sketchfab Island — Unity validation

UTC: 2026-11-09T07:43:17.4705775Z
Scene: Assets/Scenes/SketchfabIslandTest.unity
Unity: 6000.6.7f1

Actual Unity inspection: True
Structural checks passed: False
Texture bindings verified: True; temporary collider feasibility verified: True
Visual review required: true. Review all captures before accepting colors, transparency and completeness.

Renderers: 637; unique meshes: 637; materials: 48; source images matched by bindings: 44
Skinned renderers: 1; persistent mesh colliders: 0
Compared transforms: 1284; vertices: 290455; triangles: 193492
Bounds size: (115.40, 103.63, 82.46)

## Errors

- Local transform differs from the imported prefab: ImportedRoot/0/30/0/Tower_2_AO.001_0
- Local transform differs from the imported prefab: ImportedRoot/0/33/0/House_4_AO.002_0

## Warnings / pending checks

- No persistent walkable colliders have been added. Temporary feasibility probes do not define walkable areas.
- Texture color, transparency, all buildings/trees and shader appearance require review of the actual PNG captures. Missing optional texture slots are not treated as missing required textures.
- Imported bounds differ from source bind-mesh estimates on axis 1. Check transforms and the skinned Golem in the captures.

## Four rendered views

![Rendered view](view_1.png)
![Rendered view](view_2.png)
![Rendered view](view_3.png)
![Rendered view](view_4.png)

## Collider feasibility probes (not a walkability certification)

- Plane.004_0: Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed.
- mff_stone_0.000_0: Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed.
- mff_island_large_0: Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed.

## Console messages captured during this operation

Pre-existing Console history was not cleared and is not declared error-free.

