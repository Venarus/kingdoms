import { shade } from '../../src/geometry/parts.js';
import { SIZE, WATER_LEVEL, heightAt, riverZ } from '../scenes/milestone_village.js';

export const environment = [
  {
    id: 'SM_ENV_Terrain_Milestone',
    name: 'Milestone terrain, 220 x 220 m',
    category: 'terrain',
    region: 'Aurenhold',
    budget: [65000, 17000, 4500],
    grime: 0,
    origin: 'free',
    build(b) {
      const n = [176, 88, 44][b.lod];
      const step = SIZE / n;
      b.surface('M_Terrain_Milestone', n, n, (i, j) => {
        const x = -SIZE / 2 + i * step;
        const z = SIZE / 2 - j * step;
        return [x, heightAt(x, z), z];
      }, { rawUv: true, uv: (i, j) => [i / n, 1 - j / n], tint: shade(1) });
    },
  },
  {
    id: 'SM_ENV_Surroundings_Milestone',
    name: 'Meadows and hills around the map',
    category: 'terrain',
    region: 'Aurenhold',
    budget: [16000, 5000, 1600],
    grime: 0,
    origin: 'free',
    build(b) {
      // Square rings growing outwards from the terrain edge.
      const sides = [176, 88, 44][b.lod];
      const rings = [11, 7, 4][b.lod];
      for (let side = 0; side < 4; side += 1) {
        const place = (i, j) => {
          const reach = SIZE / 2 + 380 * (j / rings) ** 1.7;
          const along = (-1 + (2 * i) / sides) * reach;
          return [[along, reach], [reach, -along], [-along, -reach], [-reach, along]][side];
        };
        b.surface('M_GrassFar', sides, rings, (i, j) => {
          const [x, z] = place(i, rings - j);
          const outside = Math.max(Math.abs(x), Math.abs(z)) - SIZE / 2;
          const hills = Math.min(outside / 160, 1) * (9 + 9 * Math.sin(x * 0.017 + 1) * Math.cos(z * 0.021));
          return [x, heightAt(x, z) + (Math.abs(z - riverZ(x)) < 22 ? 0 : hills) - (outside < 0.01 ? 0.03 : 0), z];
        }, { uv: (i, j, p) => [p[0], p[2]], tint: shade(1) });
      }
    },
  },
  {
    id: 'SM_ENV_River_Milestone',
    name: 'River surface',
    category: 'terrain',
    region: 'Aurenhold',
    budget: [700, 350, 180],
    grime: 0,
    origin: 'free',
    build(b) {
      const n = [160, 80, 40][b.lod];
      b.surface('M_Water', n, 2, (i, j) => {
        const x = -480 + (960 * i) / n;
        return [x, WATER_LEVEL, riverZ(x) + 9 - j * 9];
      }, { uv: (i, j, p) => [p[0], p[2]], tint: shade(1) });
    },
  },
];
