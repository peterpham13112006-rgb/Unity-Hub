# Sketchfab Island — Unity validation

UTC: 2026-11-09T15:57:28.9164606Z
Scene: Assets/Scenes/FloatingIslandGameplay.unity
Unity: 6000.6.7f1

Actual Unity inspection: True
Structural checks passed: False
Texture bindings verified: True; temporary collider feasibility verified: True
Visual review required: true. Review all captures before accepting colors, transparency and completeness.

Renderers: 637; unique meshes: 637; materials: 48; source images matched by bindings: 44
Skinned renderers: 1; persistent mesh colliders: 25
Compared transforms: 1284; vertices: 290455; triangles: 193492
Renderer bounds: (115.40, 103.63, 82.46); measured static/baked geometry bounds: (115.40, 96.49, 82.46)

## Errors

- NavMesh ground support failed: 13 unsupported out of 362 sampled triangles.
- Navigation route unresolved: mff_island_large_0 -> mff_stone_path_0.001_0: No complete connection; review actual geometry. No automatic link was added.
- Navigation route unresolved: mff_island_large_0 -> Castle-stairs.001_0: No complete connection; review actual geometry. No automatic link was added.
- Navigation route unresolved: Castle-stairs.001_0 -> Castle-bridge.001_0: No complete connection; review actual geometry. No automatic link was added.
- Navigation route unresolved: mff_island_large_0 -> Bridge-wooden-dark.001_0: No complete connection; review actual geometry. No automatic link was added.
- Navigation route unresolved: Bridge-wooden-dark.001_0 -> mff_island_small_0: No complete connection; review actual geometry. No automatic link was added.

## Warnings / pending checks

- Texture color, transparency, all buildings/trees and shader appearance require review of the actual PNG captures. Missing optional texture slots are not treated as missing required textures.
- Baked/static geometry bounds match source; larger Renderer bounds are conservative skin/culling bounds, not proof of shifted geometry.
- FPS controls require Play-mode observation. E only acts on existing interactable components; Sketchfab decorative objects remain decorative.
- Review sampled navigation boundaries for island-edge fall risks. No edge barriers or NPCs were added.
- Fresh navigation/raycast details: NavigationAndColliders.json. Curated surfaces only; no automatic links or NPCs.

## Four rendered views

![Rendered view](view_1.png)
![Rendered view](view_2.png)
![Rendered view](view_3.png)
![Rendered view](view_4.png)

## Collider feasibility probes (not a walkability certification)

- mff_island_large_0: Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed.
- mff_island_small_0: Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed.
- House_3_AO.002_0: Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed.

## Console messages captured during this operation

Pre-existing Console history was not cleared and is not declared error-free.

