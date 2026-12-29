# KINGDOMS

Isometric medieval fantasy kingdom simulator for Windows PC, set in Eldoria. Early development.

| Folder | Content | State |
|---|---|---|
| `KINGDOMS-3D-WORKSHOP` | Three.js asset workshop: generators, textures, GLB export, validation, preview | Working |
| `KINGDOMS-Unity` | Unity 6.3 LTS project: simulation, game layer, interface, editor tools | Simulation tested. Game layer compiles, waits for its first run in Unity |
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
`node tools/offline-csharp/check-unity.mjs` compiles the Unity code against the installed editor without starting it.

Binary files are stored with Git LFS.
