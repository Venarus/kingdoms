// npm run textures [name ...]
import { mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { createTerrainSampler } from '../../assets/scenes/milestone_village.js';
import { bakeCard, bakeSurface } from '../textures/bake.js';
import { FOLIAGE } from '../textures/foliage.js';
import { encodePng } from '../textures/png.js';
import { RECIPES } from '../textures/recipes.js';
import { TEXTURE_DIR } from './paths.js';

mkdirSync(TEXTURE_DIR, { recursive: true });
const jobs = {
  ...Object.fromEntries(Object.entries(RECIPES).map(([name, recipe]) => [name, () => bakeSurface(recipe)])),
  ...Object.fromEntries(Object.entries(FOLIAGE).map(([name, paint]) => [name, () => bakeCard(paint())])),
  // Colour needs twice the resolution of the relief on this 220 m sheet.
  Terrain_Milestone: () => {
    const sample = createTerrainSampler();
    const relief = bakeSurface({ size: 2048, depth: 1.6, sample });
    const { width, height, baseColor } = bakeSurface({ size: 4096, depth: 1.6, sample });
    return { ...relief, baseColor: { ...baseColor, width, height } };
  },
};
const wanted = process.argv.slice(2);
for (const [name, bake] of Object.entries(jobs)) {
  if (wanted.length > 0 && !wanted.includes(name)) continue;
  const started = performance.now();
  const set = bake();
  let bytes = 0;
  for (const [key, suffix] of [['baseColor', 'BC'], ['normal', 'N'], ['orm', 'ORM']]) {
    const file = encodePng(set[key].width ?? set.width, set[key].height ?? set.height, set[key].channels, set[key].pixels);
    bytes += file.length;
    writeFileSync(path.join(TEXTURE_DIR, `T_${name}_${suffix}.png`), file);
  }
  console.log(`${name.padEnd(20)} ${set.width}x${set.height}  ${(bytes / 1e6).toFixed(1)} MB  ${((performance.now() - started) / 1000).toFixed(1)} s`);
}
