# KINGDOMS

Medieval fantasy real-time strategy for Windows, set in Eldoria. Alpha 0.4: LAN matches, tactical battles, five peoples.

![Battle at the crossing](docs/screenshots/battle_clash.png)

## Play

1. Download `KINGDOMS-Alpha-0.4-Windows.zip` from **Releases** and unpack the whole folder.
2. Start `Kingdoms.exe`. Windows may warn because the program is not signed.

**With friends on one network**

- Host: *Multiplayer > Host game > Open the room*. When everybody is ready: *Start the match*.
- Friends: *Multiplayer > Find LAN games*, or *Join by address* with the address the host sees in the room.
- Allow the game in the Windows firewall on the host. Ports: TCP 27960 (match), UDP 27961 (finding rooms).
- Everybody needs the same version. After a lost connection: *Multiplayer > Return to the last match*.

| Input | Meaning |
|---|---|
| Left click, drag, Shift | Select companies |
| Right click | March, attack or storm |
| G, H, X | Advance and fight, hold, stop |
| F, Ctrl+1 to 9 | Whole army, groups |
| T, Y | Powers of the ruler |
| W A S D, Q E, wheel | Camera |

## The five peoples

| People | Nature | Elite company | Powers of the ruler |
|---|---|---|---|
| Aurenhold | Oath of the Realm: courage holds, harder charges | Knights of the Oath | Rally the Host, Riders at Dawn |
| Varkhen | Children of Winter: tough against arrows, fury of the last men | Wolfborn | Breath of Winter, Fury of the North |
| Thalmor | Lords of the Tide: rich markets, fords do not slow them | Sea Guard | Golden Fleet, Broadside |
| Eldraeth | Forest Kin: at home in woods, longer bows | Moonbow Rangers | Healing Spring, Grasp of the Elder Wood |
| Drakhmar | Stoneborn: strong walls, faster sieges, slow march | Forge Guard | Runes of Fire, Wrath of the Mountain |

![Breath of Winter](docs/screenshots/people_varkhen_power1.png)

## Repository

| Folder | Content |
|---|---|
| `KINGDOMS-Unity` | Unity 6000.3.31f1 project, URP: simulation, game layer, interface, tests |
| `KINGDOMS-3D-WORKSHOP` | Three.js workshop that makes all models, textures and icons |
| `tools/offline-csharp` | Compiles the C# assemblies and runs the simulation tests without Unity |
| `docs` | Architecture, screenshots, reports of the network tests |

Binary files are stored with Git LFS: run `git lfs install` before cloning.

Build: open `KINGDOMS-Unity`, then *KINGDOMS > 4. Build for Windows*.

Workshop, in `KINGDOMS-3D-WORKSHOP`: `npm install --ignore-scripts`, `npm start`, `npm run build`, `npm test`.

Simulation tests: `node tools/offline-csharp/run-tests.mjs`.

## State

This is an alpha. LAN matches were tested with up to four copies of the game on **one** computer, not yet with separate
computers. `TASKS.md` lists what is open, `CHANGELOG.md` what changed.

Music, sounds, fonts and one ground texture come from others under CC0 and SIL OFL, see
`KINGDOMS-Unity/Assets/_Project/ThirdParty/CREDITS.md`. Everything else is own work.
