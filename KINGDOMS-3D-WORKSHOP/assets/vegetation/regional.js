// Trees and rocks of the other lands.
import { Vector3 } from 'three';
import { broadleafTree, pineTree, rock, tube } from '../../src/geometry/nature.js';
import { shade, vary } from '../../src/geometry/parts.js';
import { ROCK } from '../buildings/regions.js';

const plant = (id, name, region, budget, build) => ({ id, name, category: 'vegetation', region, budget, build, grime: 0 });
const stone = (id, name, region, budget, build) => ({ id, name, category: 'environment', region, budget, build, grime: 0.25, origin: 'embedded' });

function deadTree(b, height) {
  const sides = [7, 5, 3][b.lod];
  const charred = [0.2, 0.17, 0.16];
  const grow = (from, dir, length, r, depth) => {
    const bend = new Vector3(b.rng.jitter(0.35), b.rng.range(0.05, 0.3), b.rng.jitter(0.35));
    const middle = from.clone().addScaledVector(dir, length * 0.5).addScaledVector(bend, length * 0.18);
    const tip = from.clone().addScaledVector(dir, length).addScaledVector(bend, length * 0.32);
    tube(b, 'M_Bark', [{ p: from, r }, { p: middle, r: r * 0.7 }, { p: tip, r: depth ? r * 0.42 : 0.012 }], sides, charred);
    if (depth === 0) return;
    const count = depth === 2 ? 5 : 3;
    for (let i = 0; i < count; i += 1) {
      const a = (i / count) * Math.PI * 2 + b.rng.jitter(0.6);
      const next = dir.clone().multiplyScalar(0.55).add(new Vector3(Math.cos(a) * 0.75, b.rng.range(0.15, 0.6), Math.sin(a) * 0.75)).normalize();
      const start = (i % 2 ? middle : tip).clone();
      grow(start, next, length * b.rng.range(0.42, 0.62), r * 0.4, depth - 1 - (b.lod === 2 ? 1 : 0) < 0 ? 0 : depth - 1);
    }
  };
  grow(new Vector3(0, -0.3, 0), new Vector3(0, 1, 0), height * 0.55, 0.24, b.lod === 2 ? 1 : 2);
}

// Six-sided columns as they cool out of lava.
function basaltColumns(b, { rows, reach, height }) {
  const size = 0.62;
  for (let i = -rows; i <= rows; i += 1) {
    for (let j = -rows; j <= rows; j += 1) {
      const x = size * Math.sqrt(3) * (i + (j % 2 ? 0.5 : 0));
      const z = size * 1.5 * j;
      const far = Math.hypot(x, z) / reach;
      if (far > 1) continue;
      if (b.lod === 2 && (i + j) % 2) continue;
      const top = height * (1 - far ** 1.6) * b.rng.range(0.62, 1.05) + 0.25;
      const r = size * (b.lod === 2 ? 1.3 : 0.99);
      const tint = vary(b, 0.15, 0.03);
      const ring = Array.from({ length: 6 }, (_, k) => [x + Math.sin((k * Math.PI) / 3) * r, z + Math.cos((k * Math.PI) / 3) * r]);
      for (let k = 0; k < 6; k += 1) {
        const [p, q] = [ring[k], ring[(k + 1) % 6]];
        b.face('M_Rock', [[p[0], -0.5, p[1]], [q[0], -0.5, q[1]], [q[0], top, q[1]], [p[0], top, p[1]]], { tint });
      }
      b.face('M_Rock', ring.map(([px, pz]) => [px, top, pz]), { normal: [0, 1, 0], tint: tint.map((v) => v * 1.25) });
    }
  }
  b.collider([reach * 1.5, height * 0.8, reach * 1.5], [0, height * 0.4, 0]);
}

export const wilds = [
  plant('SM_Tree_Snowpine_A', 'Snow spruce, tall', 'Varkhen', [2400, 700, 260], (b) => pineTree(b, { height: 13, trunk: 0.25, radius: 2.7, whorls: 20, material: 'M_NeedlesSnow' })),
  plant('SM_Tree_Snowpine_B', 'Snow spruce, young', 'Varkhen', [2000, 600, 240], (b) => pineTree(b, { height: 7.5, trunk: 0.17, radius: 2, whorls: 14, bare: 0.08, material: 'M_NeedlesSnow' })),
  plant('SM_Tree_Cypress_A', 'Coastal cypress', 'Thalmor', [2600, 800, 300], (b) => pineTree(b, { height: 9.5, trunk: 0.18, radius: 0.95, whorls: 24, bare: 0.05 })),
  plant('SM_Tree_Stonepine_A', 'Stone pine', 'Thalmor', [2600, 1000, 340], (b) => broadleafTree(b, { height: 8.6, trunk: 0.3, crownRadius: 3.7, crownBase: 5.6, material: 'M_LeavesOak', clusters: 130, clusterSize: 1.5, lean: 0.7 })),
  plant('SM_Tree_Golden_A', 'Golden beech', 'Eldraeth', [2800, 1100, 360], (b) => broadleafTree(b, { height: 12, trunk: 0.4, crownRadius: 3.6, crownBase: 3.4, material: 'M_LeavesGold', clusters: 150, clusterSize: 1.75, lean: 0.4 })),
  plant('SM_Tree_Elder_A', 'Elder tree of Eldraeth', 'Eldraeth', [4200, 1600, 520], (b) => broadleafTree(b, { height: 19, trunk: 0.85, crownRadius: 6.2, crownBase: 6.4, material: 'M_LeavesBirch', clusters: 220, clusterSize: 2.6, lean: 0.8 })),
  plant('SM_Tree_Dead_A', 'Charred tree', 'Drakhmar', [2400, 1400, 300], (b) => deadTree(b, 8)),
  plant('SM_Tree_Dead_B', 'Charred stump', 'Drakhmar', [2400, 1400, 300], (b) => deadTree(b, 4.6)),
  stone('SM_Rock_Frost_A', 'Frost boulder', 'Varkhen', [2100, 520, 90], (b) => rock(b, { size: [2.8, 2.4, 2.4], seed: 61, cuts: 15, tint: ROCK.VAR })),
  stone('SM_Rock_Coast_A', 'Washed boulder', 'Thalmor', [2100, 520, 90], (b) => rock(b, { size: [2.6, 1.6, 2.1], seed: 66, cuts: 9, roughness: 0.04, tint: ROCK.THA })),
  stone('SM_Rock_Moss_A', 'Moss boulder', 'Eldraeth', [2100, 520, 90], (b) => rock(b, { size: [2.5, 1.9, 2.3], seed: 64, cuts: 12, tint: [0.42, 0.62, 0.26] })),
  stone('SM_Rock_Basalt_A', 'Basalt columns', 'Drakhmar', [1400, 1400, 700], (b) => basaltColumns(b, { rows: 4, reach: 2.7, height: 4.2 })),
  stone('SM_Rock_Basalt_B', 'Low basalt columns', 'Drakhmar', [1400, 1400, 700], (b) => basaltColumns(b, { rows: 3, reach: 2.1, height: 1.7 })),
];
