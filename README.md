# KINGDOMS

Isometric medieval fantasy kingdom simulator for Windows PC, set in Eldoria. Early development.

| Folder | Content | State |
|---|---|---|
| `KINGDOMS-3D-WORKSHOP` | Three.js asset workshop: generators, textures, GLB export, validation, preview | Working |
| `KINGDOMS-Unity` | Unity 6 project tree. So far only the engine-free C# simulation and its tests | Compiles and passes its tests outside Unity. Never opened in Unity |
| `tools/offline-csharp` | Compiles the C# assemblies and runs the tests without Unity | Working |
| `docs` | Environment audit, architecture | |

`TASKS.md` lists what is done, what is not and what blocks it. `CHANGELOG.md` lists changes.

## Workshop

Needs Node.js. In `KINGDOMS-3D-WORKSHOP` (use `npm.cmd` if PowerShell blocks `npm`):

    npm install --ignore-scripts
    npm start            preview at http://localhost:5180
    npm run build        textures, GLB files, validation, asset catalog
    npm test             generator, export, validator and browser tests

- `/` is the asset viewer: LODs, wireframe, collision, measuring, lighting, material editor, export with validation.
- `/scene.html` is the milestone scene with the strategy camera and selection.
- Browser tests and `node src/tools/screenshots.js` use an installed Chrome or Edge.

## Simulation tests

    node tools/offline-csharp/run-tests.mjs

Needs the Roslyn compiler of Visual Studio or its Build Tools (or set `CSC_PATH`).

Binary files are stored with Git LFS.
