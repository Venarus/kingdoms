# Environment audit, 29 December 2026

| Item | Found | Verdict |
|---|---|---|
| Windows | 11 Pro, build 26300, 64 bit | Fine |
| CPU, GPU | i5-12400F, GTX 1660 SUPER 6 GB, driver 621.01 | As specified |
| Memory | 15.8 GB, 5 GB free during the audit | Tight with Unity, Blender and a browser open together |
| Disk | C: 31.3 GB free, D: 1.4 GB free | Tight. Check the size Unity Hub shows before installing |
| Unity Hub | 4.0.4, installed as a Store package. The first audit missed it | Fine |
| Unity Editor | None during the audit. 6000.3.31f1 (6.3 LTS) installed on 29 December with approval, 7.5 GB | Needs a licence |
| Visual Studio | Build Tools 2022 (17.14), no IDE. VS Code is installed | C# compiler usable |
| .NET SDK | None. Runtimes 8, 9 and 10 | Not needed by Unity |
| Blender | 5.3.1 (Steam) | Used for import checks |
| Node.js, npm | 26.13.0, 11.20.0 | Fine |
| Git, Git LFS | 2.56.0, 3.8.1 | Fine |
| Chrome | 159 | Used for browser tests |

Only the Unity Editor was installed on the system. The workshop uses two project-local npm packages:
`three` 0.188.0 and, for development only, `gltf-validator` 2.0.0-dev.3.10.

## Unity version

Unity 6.0 LTS support ended in October 2026. Supported LTS lines are 6.3 (until December 2027)
and 6.7 (until December 2028, released this month). Suggested start: 6.3 LTS, because it has a year of
patches and package support behind it, with a later move to 6.7.
The glTF importer `com.unity.cloud.gltfast` 6.22 needs Unity 6.0 or newer and supports URP.
Netcode for Entities 1.14.4 is released for 6000.3. The game does not use it: the simulation is not made of entities and is
deterministic, so sending commands to an authoritative server needs far less data than replicating state.
