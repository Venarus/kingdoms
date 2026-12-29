# Changelog

## 0.2.0, 29 December 2026

Simulation (tested outside Unity, 62 tests)
- Military: six unit types, five formations, morale, rout, supply, wages, terrain and flank effects, charges, siege.
- Pathfinding on a grid that follows buildings, water, bridges and landmarks.
- Diplomacy: eight treaty types, reasoned answers, truces, defensive pacts, broken word.
- Dynasty: births, deaths, marriages, two laws of succession, regency, council, noble houses.
- World of five kingdoms on six regions; AI kingdoms build, trade, negotiate and wage war by the rules of the player.
- Foreign trade, upkeep, daily distribution of work.
- Multiplayer over TCP: authoritative server, turns of commands, checksums, correction, reconnection, match files.

Workshop
- Nine workplaces and military buildings, scaffolding, eleven resource models, interface icons.
- Skinned figures with animation: eight citizens and five soldier types for each of five kingdoms, two siege engines.
- Export of height field, material and asset lists for the game.

Unity project (compiles against the 6000.3.31f1 assemblies, not yet opened in the editor)
- URP project skeleton, three shaders, asset pipeline, scene factory, quality levels, Windows build tool.
- Camera, selection, orders, building placement, building, citizen and soldier views, day cycle, interface, menu, save and load.

Problems found by the checks and fixed: workers locked in the wrong jobs, famine caused by a full warehouse, carriers
busy with crumbs, a peaceful ruler who started most wars, envoys who only ever visited the player.

## 0.1.0, 29 December 2026

- Three.js asset workshop with geometry kit, procedural PBR textures, GLB export with LOD and collision scenes,
  asset validation and generated catalog.
- 42 Aurenhold and common assets, among them a castle assembled from modular parts.
- Milestone scene with terrain, village, river, fields and forest; strategy camera with pan, edge scroll, rotation and zoom.
- Engine-free C# simulation core with economy, population, construction and save system, 31 tests.
