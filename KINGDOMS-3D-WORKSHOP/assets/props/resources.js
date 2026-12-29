// One small model per resource, used on carts and as interface icons.
import { lathe } from '../../src/geometry/castle.js';
import { beam, box, ring, shade, vary } from '../../src/geometry/parts.js';
import { blade } from '../../src/geometry/nature.js';

const resource = (id, name, build) => ({ id: `SM_RES_${id}`, name, category: 'resource', region: 'Common', budget: [2600, 1400, 900], grime: 0, build });

function lyingLog(b, x, y, radius) {
  b.at({ x, y, rx: Math.PI / 2 }, () => {
    lathe(b, 'M_Bark', [[radius, -0.45], [radius, 0.45]], { segments: 10 });
    lathe(b, 'M_Planks', [[radius, 0.45], [0, 0.45]], { segments: 10, tint: shade(1) });
    lathe(b, 'M_Planks', [[0, -0.45], [radius, -0.45]], { segments: 10, tint: shade(1) });
  });
}

export const resources = [
  resource('Wood', 'Wood', (b) => {
    for (const [x, y] of [[-0.2, 0.14], [0.1, 0.14], [0.38, 0.14], [-0.05, 0.38], [0.24, 0.38]]) lyingLog(b, x - 0.09, y, 0.14);
  }),
  resource('Stone', 'Stone', (b) => {
    for (const [x, y, z, w] of [[-0.24, 0.16, 0, 0.44], [0.24, 0.16, 0.02, 0.44], [0.02, 0.47, 0, 0.46]]) box(b, 'M_AUR_StoneBlock', [w, 0.3, 0.4], [x, y, z], { bevel: 0.03, grain: 'x', tint: vary(b, 0.95, 0.04) });
  }),
  resource('IronOre', 'Iron ore', (b) => {
    for (const [x, y, z, s] of [[-0.2, 0.15, 0.05, 0.36], [0.2, 0.14, 0, 0.34], [0, 0.13, 0.25, 0.28], [0.02, 0.38, 0.02, 0.32]]) b.at({ x, y, z, ry: x * 5, rx: 0.3 }, () => box(b, 'M_Rock', [s, s * 0.85, s], [0, 0, 0], { bevel: 0.09, tint: [0.78, 0.45, 0.34] }));
  }),
  resource('IronIngot', 'Iron ingots', (b) => {
    for (const [x, y, z] of [[-0.17, 0.08, 0], [0.17, 0.08, 0], [0, 0.23, 0]]) {
      b.at({ x, y, z }, () => b.surface('M_Steel', 3, 1, (i, j) => {
        const [px, py] = [[0.14, -0.075], [0.1, 0.075], [-0.1, 0.075], [-0.14, -0.075], [0.14, -0.075]][i];
        return [-px, py, j ? -0.34 : 0.34];
      }, { uv: (i, j) => [i, j], normalFn: (i) => [[-0.9, 0.3, 0], [-0.4, 0.9, 0], [0.4, 0.9, 0], [0.9, 0.3, 0], [-0.9, 0.3, 0]][i], tint: shade(0.95) }));
      for (const s of [1, -1]) b.at({ x, y, z }, () => {
        const face = [[0.14, -0.075, s * 0.34], [0.1, 0.075, s * 0.34], [-0.1, 0.075, s * 0.34], [-0.14, -0.075, s * 0.34]];
        b.face('M_Steel', s > 0 ? face : face.reverse(), { tint: shade(0.85) });
      });
    }
  }),
  resource('Tools', 'Tools', (b) => {
    beam(b, 'M_Timber', [-0.3, 0.06, 0.25], [0.32, 0.5, -0.05], 0.055, 0.055);
    b.at({ x: 0.3, y: 0.49, z: -0.04, rz: -0.95 }, () => box(b, 'M_Steel', [0.17, 0.16, 0.36], [0, 0, 0], { bevel: 0.025, tint: shade(1) }));
    beam(b, 'M_Timber', [0.3, 0.05, 0.28], [-0.28, 0.5, 0], 0.05, 0.05);
    b.at({ x: -0.27, y: 0.5, z: 0.02, rz: 0.9 }, () => beam(b, 'M_Iron', [0, 0, -0.3], [0, 0, 0.3], 0.06, 0.07, { bevel: 0.015 }));
  }),
  resource('Wheat', 'Wheat', (b) => {
    for (let i = 0; i < 7; i += 1) blade(b, 'M_Wheat', b.rng.jitter(0.1), b.rng.jitter(0.1), (i / 7) * Math.PI, 0.5, 0.95);
    b.at({ y: 0.42 }, () => ring(b, 'M_Straw', [0, 0, 0], 0.15, 0.03, { facing: 'y' }));
  }),
  resource('Flour', 'Flour', (b) => {
    lathe(b, 'M_Cloth', [[0, 0], [0.27, 0.02], [0.32, 0.25], [0.26, 0.5], [0.1, 0.6], [0.15, 0.7], [0, 0.7]], { segments: 14, tint: [0.72, 0.62, 0.45] });
    ring(b, 'M_Straw', [0, 0.6, 0], 0.105, 0.018, { facing: 'y' });
  }),
  resource('Bread', 'Bread', (b) => {
    const loaf = (x, y, z, ry) => b.at({ x, y, z, ry }, () => b.surface('M_Cloth', 12, 6, (i, j) => {
      const a = (i / 12) * Math.PI * 2;
      const t = -1 + (2 * j) / 6;
      const r = Math.sqrt(Math.max(1 - t * t, 0.0001));
      return [Math.sin(a) * r * 0.15, 0.12 + Math.cos(a) * r * 0.12, -t * 0.34];
    }, { wrapU: true, uv: (i, j) => [i * 0.02, j * 0.02], tint: (i, j) => (j % 2 ? [0.5, 0.24, 0.07] : [0.72, 0.42, 0.16]) }));
    loaf(-0.17, 0, 0, 0.15);
    loaf(0.17, 0, 0.02, -0.1);
    loaf(0, 0.2, 0, 1.2);
  }),
  resource('Cloth', 'Cloth', (b) => {
    for (const [y, tint] of [[0.09, [0.2, 0.04, 0.05]], [0.26, [0.05, 0.13, 0.2]], [0.43, [0.62, 0.52, 0.34]]]) box(b, 'M_Cloth', [0.62, 0.16, 0.46], [b.rng.jitter(0.02), y, 0], { bevel: 0.06, tint });
  }),
  resource('Gold', 'Gold', (b) => {
    for (const [x, z, n] of [[-0.2, 0.05, 4], [0.12, -0.08, 7], [0.2, 0.22, 3], [-0.05, 0.28, 2]]) {
      for (let i = 0; i < n; i += 1) b.at({ x: x + b.rng.jitter(0.012), y: i * 0.058, z: z + b.rng.jitter(0.012) }, () => lathe(b, 'M_Gold', [[0, 0], [0.15, 0], [0.16, 0.012], [0.16, 0.04], [0.15, 0.052], [0.12, 0.052], [0.115, 0.045], [0, 0.045]], { segments: [12, 7, 4][b.lod], tint: shade(1) }));
    }
  }),
  resource('AetherCrystal', 'Aether crystals', (b) => {
    for (const [x, z, h, r, lean] of [[0, 0, 0.8, 0.13, 0], [0.18, 0.06, 0.52, 0.09, -0.35], [-0.17, 0.05, 0.58, 0.1, 0.3], [0.04, 0.2, 0.38, 0.08, 0.05]]) {
      b.at({ x, z, rz: lean }, () => lathe(b, 'M_Aether', [[r * 0.75, 0], [r, h * 0.35], [r * 0.85, h * 0.74], [0, h]], { segments: 6, tint: shade(1) }));
    }
    box(b, 'M_Rock', [0.6, 0.12, 0.44], [0, 0.03, 0.06], { bevel: 0.05, tint: shade(0.7) });
  }),
];
