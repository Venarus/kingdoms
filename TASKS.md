# Tasks

## Done and tested

- [x] Environment audit, repository with Git LFS
- [x] Three.js workshop with 98 assets, viewer, material editor, animation preview, export, validation
- [x] Milestone scene in the workshop
- [x] Simulation: economy, population, construction, military, diplomacy, dynasty, AI kingdoms, saves
- [x] Multiplayer protocol for two or more players, tested with real connections on one computer
- [x] Unity Editor 6000.3.31f1 installed

## Written, not yet run in Unity

The first editor start needs a Unity Personal licence. Until then these parts are only compiled, never executed:

- [ ] Asset pipeline (materials, prefabs with LODs, colliders, animations)
- [ ] Shaders for surfaces, water and previews (not even compiled, only Unity can do that)
- [ ] Scenes `Aurenhold` and `Showcase`
- [ ] Camera, selection, views, interface, menu
- [ ] Windows build

First command once the licence is active:

    Unity.exe -batchmode -quit -projectPath KINGDOMS-Unity -executeMethod Kingdoms.Editor.ProjectTools.SetUpEverything

## Next

- [ ] PlayMode tests: scene start, placing, orders, save and load, panels
- [ ] Frame rate and memory on the GTX 1660 SUPER, then decide what moves to ECS and Jobs
- [ ] Two computers in one match; checksum behaviour between different processors
- [ ] Audio

## Not started

- [ ] Architecture kits for Varkhen, Thalmor, Eldraeth, Drakhmar, Nocthara and maps for these regions
- [ ] Religion, magic, exploration of Aetheryn ruins, Aether crystals
- [ ] Hand-made castle interiors, wildlife, weather
- [ ] Steam integration, localisation, installer
- [ ] More than five players (the world has five playable kingdoms)
