# Architecture

## Asset pipeline

    recipe (assets/**.js) -> MeshBuilder (src/core) -> Three.js scene -> GLTFExporter
      -> texture references added (src/export/glb.js) -> validate.js -> exports/glb/<id>.glb

Rules for every asset:

- Metres, +Y up, front faces +Z, origin on the ground in the middle of the footprint.
- Names: `SM_<region>_<thing>_<variant>`, materials `M_*`, textures `T_*_BC / _N / _ORM`.
- One GLB per asset with the glTF scenes `LOD0` (default), `LOD1`, `LOD2` and `COL` (collision boxes).
- Textures are shared files in `exports/textures`, referenced as `../textures/...`, so 42 assets do not carry copies.
- Vertex colour holds tint variation and ground grime and multiplies the base colour.
- Normal maps follow glTF (green up). ORM is occlusion, roughness, metallic.
- Generation is seeded by the asset id and byte-for-byte reproducible.

The milestone map is described by functions in `assets/scenes/milestone_village.js`. They drive the terrain mesh,
the terrain texture and `exports/layout/milestone_village.json`, which lists every placed instance in glTF axes.

## Game code

| Assembly | Content |
|---|---|
| `Kingdoms.Core` | Resources, definitions, kingdom state, seeded random numbers, terrain interface |
| `Kingdoms.Economy` | Production chains, carriers |
| `Kingdoms.Population` | Daily routine, homes, jobs, meals, taxes, migration |
| `Kingdoms.Construction` | Placement, building, upgrades, damage, repair |
| `Kingdoms.Kingdom` | Fixed order of the systems, one game hour per step |
| `Kingdoms.SaveSystem` | Versioned binary save with checksum |
| `Kingdoms.Military` | Units, formations, battle, morale, recruiting, supply |
| `Kingdoms.Diplomacy` | Treaties, opinions, judgement of proposals, war and truce |
| `Kingdoms.Dynasty` | People, succession, council, noble houses |
| `Kingdoms.World` | Regions, several kingdoms, armies on the road, ticks, terrain |
| `Kingdoms.AI` | Decisions of AI kingdoms through the same commands as a player |
| `Kingdoms.Multiplayer` | Commands, authoritative server, client, reconnection |
| `Kingdoms.Presentation` | Camera rig and selection without engine types |
| `Kingdoms.Game` | Unity components: session, camera, views, orders |
| `Kingdoms.UI` | Interface with UI Toolkit |
| `Kingdoms.Editor` | Asset pipeline, scenes, quality levels, builds |

All except the last three set `noEngineReferences`. The simulation is deterministic: whole units, seeded random numbers, ordered lists.
That keeps saves exact and carries the multiplayer mode: the server collects commands into turns of 0.2 seconds, checks
every command again and sends only commands. Every client computes the same world and proves it with a checksum every
five seconds; a client that differs receives the full state.
Citizens are plain objects for now; moving them to ECS is a later step, decided by profiling.

## Open questions for the first Unity session

- glTFast must import the extra glTF scenes and reuse the shared textures. Blender does both; Unity is untested.
- glTF is right-handed, Unity left-handed. The layout needs its X axis mirrored in the same way as the meshes.
- Terrain: keep the exported mesh or rebuild it as a Unity Terrain with blended layers for sharper close-ups.
