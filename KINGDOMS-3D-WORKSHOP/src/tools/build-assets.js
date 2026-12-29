// npm run export [asset id ...]   Writes GLB files, the scene layout and the catalog.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { buildLayout, SIZE, WATER_LEVEL } from '../../assets/scenes/milestone_village.js';
import { ASSETS } from '../core/registry.js';
import { exportAsset } from '../export/glb.js';
import { applyOverrides } from '../materials/library.js';
import { GLB_DIR, LAYOUT_DIR, OVERRIDES } from './paths.js';

if (existsSync(OVERRIDES)) applyOverrides(JSON.parse(readFileSync(OVERRIDES, 'utf8')));
mkdirSync(GLB_DIR, { recursive: true });
mkdirSync(LAYOUT_DIR, { recursive: true });

const wanted = process.argv.slice(2);
for (const asset of ASSETS) {
  if (wanted.length > 0 && !wanted.includes(asset.id)) continue;
  const started = performance.now();
  const buffer = await exportAsset(asset.id);
  writeFileSync(path.join(GLB_DIR, `${asset.id}.glb`), new Uint8Array(buffer));
  console.log(`${asset.id.padEnd(32)} ${(buffer.byteLength / 1e6).toFixed(2).padStart(6)} MB  ${((performance.now() - started) / 1000).toFixed(1)} s`);
}

if (wanted.length === 0) {
  const round = (v) => Math.round(v * 1000) / 1000;
  const instances = buildLayout().map((item) => ({
    asset: item.asset, group: item.group, position: [round(item.x), round(item.y), round(item.z)], rotationY: round(item.ry), scale: round(item.scale),
  }));
  const layout = {
    name: 'milestone_village',
    note: 'glTF axes: right-handed, +Y up, metres, radians. Unity importers mirror X.',
    size: SIZE,
    waterLevel: WATER_LEVEL,
    terrain: ['SM_ENV_Terrain_Milestone', 'SM_ENV_Surroundings_Milestone', 'SM_ENV_River_Milestone'],
    instances,
  };
  writeFileSync(path.join(LAYOUT_DIR, 'milestone_village.json'), JSON.stringify(layout));
  console.log(`layout: ${instances.length} instances`);
}
