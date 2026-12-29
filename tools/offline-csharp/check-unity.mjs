// node tools/offline-csharp/check-unity.mjs
// Compiles the game and interface assemblies against the installed editor without starting it.
import { spawnSync } from 'node:child_process';
import { mkdirSync, readdirSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..', '..');
const scripts = path.join(root, 'KINGDOMS-Unity', 'Assets', '_Project', 'Scripts');
const data = process.env.UNITY_DATA ?? 'C:/Program Files/Unity/Hub/Editor/6000.3.31f1/Editor/Data';
const compiler = 'C:/Program Files (x86)/Microsoft Visual Studio/2022/BuildTools/MSBuild/Current/Bin/Roslyn/csc.exe';
const out = path.join(root, '.cache', 'unity-check');
mkdirSync(out, { recursive: true });
const list = (folder, ending) => readdirSync(folder, { recursive: true }).filter((f) => f.endsWith(ending)).map((f) => path.join(folder, f));
const engine = [path.join(data, 'NetStandard/ref/2.1.0/netstandard.dll'), ...list(path.join(data, 'Managed/UnityEngine'), '.dll').filter((f) => /UnityEngine(\.|\\)?[A-Za-z]*(Module)?\.dll$/.test(f) && !/UnityEditor/.test(f))];

function compile(name, sources, references) {
  const target = path.join(out, `${name}.dll`);
  const result = spawnSync(compiler, ['/nologo', '/noconfig', '/nostdlib', '/langversion:9', '/nullable:disable', '/nowarn:1701,1702,0649', '/target:library', `/out:${target}`, ...references.map((r) => `/reference:${r}`), ...sources], { encoding: 'utf8' });
  const errors = result.stdout.split(/\r?\n/).filter((l) => /error|warning/.test(l)).map((l) => l.replace(root, ''));
  console.log(`${name}: ${result.status === 0 ? 'compiles' : 'FAILS'}${errors.length ? `\n  ${errors.slice(0, 25).join('\n  ')}` : ''}`);
  if (result.status !== 0) process.exit(1);
  return target;
}

const simulation = ['Core', 'Economy', 'Population', 'Construction', 'Kingdom', 'Military', 'Diplomacy', 'Dynasty', 'World', 'AI', 'SaveSystem', 'Presentation', 'Multiplayer'].flatMap((f) => list(path.join(scripts, f), '.cs'));
const sim = compile('Simulation', simulation, engine);
const input = compile('InputStub', [path.join(here, 'InputSystemStub.cs')], engine);
const game = compile('Game', list(path.join(scripts, 'Game'), '.cs'), [...engine, sim, input]);
const ui = compile('UI', list(path.join(scripts, 'UI'), '.cs'), [...engine, sim, input, game]);
const urp = compile('UrpStub', [path.join(here, 'UrpStub.cs')], engine);
const editor = list(path.join(data, 'Managed/UnityEngine'), '.dll').filter((f) => /UnityEditor[.A-Za-z]*\.dll$/.test(f));
compile('Editor', list(path.join(scripts, 'Editor'), '.cs'), [...engine, ...editor, sim, input, game, ui, urp]);
