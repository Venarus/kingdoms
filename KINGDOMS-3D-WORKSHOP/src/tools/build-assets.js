// npm run export [asset id ...]   Writes GLB files, the scene layout and the catalog.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { buildLayout, heightAt, SIZE, WATER_LEVEL } from '../../assets/scenes/milestone_village.js';
import { ASSETS } from '../core/registry.js';
import { exportAsset, exportFiles } from '../export/glb.js';
import { applyOverrides, MATERIALS, textureFiles } from '../materials/library.js';
import { GLB_DIR, LAYOUT_DIR, OVERRIDES } from './paths.js';

if (existsSync(OVERRIDES)) applyOverrides(JSON.parse(readFileSync(OVERRIDES, 'utf8')));
mkdirSync(GLB_DIR, { recursive: true });
mkdirSync(LAYOUT_DIR, { recursive: true });

const wanted = process.argv.slice(2);
for (const asset of ASSETS) {
  if (wanted.length > 0 && !wanted.includes(asset.id)) continue;
  for (const [file, lod] of exportFiles(asset)) {
    const buffer = await exportAsset(asset.id, { lod });
    writeFileSync(path.join(GLB_DIR, `${file}.glb`), new Uint8Array(buffer));
    console.log(`${file.padEnd(36)} ${(buffer.byteLength / 1e6).toFixed(2).padStart(6)} MB`);
  }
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

  // Height field of the terrain mesh, row by row from -Z to +Z, in centimetres.
  const cells = 176;
  const heights = [];
  for (let j = 0; j <= cells; j += 1) {
    for (let i = 0; i <= cells; i += 1) heights.push(Math.round(heightAt((i / cells - 0.5) * SIZE, (j / cells - 0.5) * SIZE) * 100));
  }
  writeFileSync(path.join(LAYOUT_DIR, 'milestone_heights.json'), JSON.stringify({ size: SIZE, cells, waterLevel: WATER_LEVEL, centimetres: heights }));

  const materials = Object.entries(MATERIALS).map(([name, def]) => ({
    name,
    color: def.color ?? [1, 1, 1],
    emissive: def.emissive ?? [0, 0, 0],
    roughness: def.roughness,
    metallic: def.metallic,
    normalScale: def.normalScale ?? 1,
    mask: !!def.mask,
    doubleSided: !!def.doubleSided,
    baseColor: textureFiles(def)?.baseColor ?? '',
    normal: textureFiles(def)?.normal ?? '',
    orm: textureFiles(def)?.orm ?? '',
  }));
  writeFileSync(path.join(LAYOUT_DIR, 'materials.json'), JSON.stringify({ materials }, null, 1));
  const assets = ASSETS.map((asset) => ({
    id: asset.id, name: asset.name, category: asset.category, region: asset.region, figure: !!asset.figure, assembled: !!asset.compose,
  }));
  writeFileSync(path.join(LAYOUT_DIR, 'assets.json'), JSON.stringify({ assets }, null, 1));
}
