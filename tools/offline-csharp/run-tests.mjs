// node tools/offline-csharp/run-tests.mjs
// Compiles the engine-free game assemblies one by one, exactly as their asmdef files
// describe them (C# 9 like Unity 6, warnings as errors), and runs the EditMode tests.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..', '..');
const project = path.join(root, 'KINGDOMS-Unity', 'Assets', '_Project');
const out = path.join(root, '.cache', 'csharp');
mkdirSync(out, { recursive: true });

const compiler = [
  process.env.CSC_PATH,
  'C:/Program Files (x86)/Microsoft Visual Studio/2022/BuildTools/MSBuild/Current/Bin/Roslyn/csc.exe',
  'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe',
].find((file) => file && existsSync(file));
if (!compiler) throw new Error('No Roslyn compiler found. Set CSC_PATH.');

const files = readdirSync(project, { recursive: true }).map((f) => path.join(project, f));
const modules = new Map(files.filter((f) => f.endsWith('.asmdef')).map((f) => {
  const definition = JSON.parse(readFileSync(f, 'utf8'));
  return [definition.name, { folder: path.dirname(f), definition }];
}));

const built = [];
function build(name) {
  if (built.includes(name)) return;
  const module = modules.get(name);
  if (!module) throw new Error(`Unknown assembly reference: ${name}`);
  const isTest = module.definition.defineConstraints.includes('UNITY_INCLUDE_TESTS');
  // Only engine-free assemblies and their EditMode tests run here.
  if (isTest ? !module.definition.includePlatforms.includes('Editor') : !module.definition.noEngineReferences) return;
  const references = module.definition.references.filter((r) => r.startsWith('Kingdoms.'));
  references.forEach(build);
  const sources = files.filter((f) => f.endsWith('.cs') && f.startsWith(module.folder + path.sep));
  if (isTest) sources.push(path.join(here, 'NUnitShim.cs'));
  const target = path.join(out, `${name}.${isTest ? 'exe' : 'dll'}`);
  const result = spawnSync(compiler, [
    '/nologo', '/langversion:9', '/warnaserror', '/deterministic', '/optimize',
    `/target:${isTest ? 'exe' : 'library'}`, `/out:${target}`,
    ...references.map((r) => `/reference:${path.join(out, `${r}.dll`)}`),
    ...sources,
  ], { encoding: 'utf8' });
  if (result.status !== 0) {
    console.error(`${name} does not compile:\n${result.stdout}${result.stderr}`);
    process.exit(1);
  }
  console.log(`compiled ${name} (${sources.length} files)`);
  built.push(name);
}

[...modules.keys()].forEach(build);
const run = spawnSync(path.join(out, 'Kingdoms.Tests.EditMode.exe'), { encoding: 'utf8' });
process.stdout.write(run.stdout + run.stderr);
process.exit(run.status ?? 1);
