import { lathe } from '../../src/geometry/castle.js';
import { beam, box, ring, shade, stoneCourse, vary, wallPanel } from '../../src/geometry/parts.js';
import { hipRoof } from '../../src/geometry/roofs.js';
import { blade } from '../../src/geometry/nature.js';

export function barrel(b, scale = 1) {
  const n = b.lod === 0 ? 14 : b.lod === 1 ? 8 : 6;
  const h = 0.95 * scale;
  const r = 0.33 * scale;
  lathe(b, 'M_Planks', [[r * 0.84, 0], [r, h * 0.32], [r * 1.02, h * 0.5], [r, h * 0.68], [r * 0.84, h], [r * 0.76, h], [r * 0.76, h * 0.95], [0, h * 0.95]], { segments: n, tint: shade(0.8) });
  if (b.lod < 2) {
    for (const [t, k] of [[0.1, 0.9], [0.3, 0.99], [0.7, 0.99], [0.9, 0.9]]) {
      lathe(b, 'M_Iron', [[r * k + 0.004, h * t - 0.025], [r * k + 0.02, h * t - 0.025], [r * k + 0.02, h * t + 0.025], [r * k + 0.004, h * t + 0.025]], { segments: n });
    }
  }
}

export function crate(b, s = 0.8) {
  box(b, 'M_Planks', [s * 0.94, s * 0.94, s * 0.94], [0, s / 2, 0], { bevel: 0, tint: shade(0.82) });
  if (b.lod >= 2) return;
  for (const x of [-1, 1]) {
    for (const z of [-1, 1]) box(b, 'M_Timber', [0.09, s, 0.09], [x * (s / 2 - 0.04), s / 2, z * (s / 2 - 0.04)]);
  }
  for (const y of [0.05, s - 0.05]) {
    for (const side of [-1, 1]) {
      box(b, 'M_Timber', [s - 0.12, 0.1, 0.05], [0, y, side * (s / 2 - 0.022)], { grain: 'x' });
      box(b, 'M_Timber', [0.05, 0.1, s - 0.12], [side * (s / 2 - 0.022), y, 0], { grain: 'z' });
    }
  }
}

export function firewood(b, { length = 1.6, height = 0.9 }) {
  if (b.lod >= 2) {
    box(b, 'M_Bark', [length, height, 0.5], [0, height / 2, 0]);
    return;
  }
  const r = 0.085;
  const rows = Math.floor(height / (r * 1.8));
  for (let j = 0; j < rows; j += 1) {
    const count = Math.floor(length / (r * 2.05)) - (j % 2);
    for (let i = 0; i < count; i += 1) {
      const x = -length / 2 + r + (i + (j % 2) * 0.5) * r * 2.05;
      const radius = r * b.rng.range(0.82, 1.04);
      b.at({ x, y: r + j * r * 1.8, z: b.rng.jitter(0.03) - 0.25, rx: Math.PI / 2 }, () => {
        lathe(b, 'M_Bark', [[radius, 0], [radius, 0.5]], { segments: b.lod === 0 ? 7 : 4, tint: vary(b, 0.9, 0.1) });
        lathe(b, 'M_Planks', [[radius, 0.5], [0, 0.5]], { segments: b.lod === 0 ? 7 : 4, tint: vary(b, 0.9, 0.1) });
      });
    }
  }
}

function wheel(b, radius) {
  const n = b.lod === 0 ? 20 : 10;
  b.at({ rz: -Math.PI / 2 }, () => {
    lathe(b, 'M_Timber', [[radius - 0.1, -0.04], [radius, -0.04], [radius, 0.04], [radius - 0.1, 0.04], [radius - 0.1, -0.04]], { segments: n });
    lathe(b, 'M_Iron', [[radius, -0.045], [radius + 0.018, -0.045], [radius + 0.018, 0.045], [radius, 0.045]], { segments: n });
    lathe(b, 'M_Timber', [[0, -0.12], [0.1, -0.12], [0.1, 0.12], [0, 0.12]], { segments: 10 });
  });
  const spokes = b.lod === 0 ? 10 : 6;
  for (let i = 0; i < spokes; i += 1) {
    const a = (i / spokes) * Math.PI * 2;
    beam(b, 'M_Timber', [0, Math.cos(a) * 0.08, Math.sin(a) * 0.08], [0, Math.cos(a) * (radius - 0.08), Math.sin(a) * (radius - 0.08)], 0.05, 0.05, { facing: [1, 0, 0], bevel: 0.008 });
  }
}

const prop = (id, name, budget, build, extra = {}) => ({ id, name, category: 'prop', region: 'Common', budget, build, ...extra });

export const props = [
  prop('SM_Scaffold_4m', 'Scaffolding module, 4 m', [2600, 900, 600], (b) => b.at({ z: -0.6 }, () => {
    for (const x of [-2, 0, 2]) {
      for (const z of [0, 0.9]) box(b, 'M_Timber', [0.11, 5.6, 0.11], [x, 2.7, z], { tint: vary(b, 0.95, 0.05) });
    }
    for (const y of [1.7, 3.5]) {
      for (const z of [0, 0.9]) box(b, 'M_Timber', [4.5, 0.09, 0.09], [0, y, z], { grain: 'x' });
      for (const z of [0.12, 0.4, 0.68]) box(b, 'M_Planks', [4.4, 0.05, 0.25], [b.rng.jitter(0.12), y + 0.08, z + 0.05], { grain: 'x', tint: vary(b, 0.9, 0.08) });
    }
    for (const side of [-1, 1]) beam(b, 'M_Timber', [side * 2, 0.1, 0.95], [side * 0.1, 3.4, 0.95], 0.08, 0.06);
    for (const x of [1.05, 1.4]) beam(b, 'M_Timber', [x, 0, 1.6], [x, 1.8, 0.95], 0.05, 0.05);
    for (let i = 0; i < 5; i += 1) box(b, 'M_Timber', [0.36, 0.04, 0.04], [1.22, 0.3 + i * 0.33, 1.5 - i * 0.12], { grain: 'x', bevel: 0.006 });
  })),
  prop('SM_Barrel_A', 'Barrel', [1600, 600, 200], (b) => barrel(b)),
  prop('SM_Crate_A', 'Crate', [1200, 500, 200], (b) => crate(b)),
  prop('SM_Fence_3m', 'Split-rail fence, 3 m', [1200, 400, 200], (b) => {
    for (const x of [-1.5, 0]) box(b, 'M_Timber', [0.14, 1.45, 0.14], [x, 0.42, 0], { bevel: 0.03, tint: vary(b, 0.85, 0.08) });
    for (const [y, tilt] of [[0.38, 0.03], [0.72, -0.02], [1, 0.025]]) {
      beam(b, 'M_Timber', [-1.6, y - tilt, 0.08], [1.6, y + tilt, 0.08], 0.1, 0.06, { bevel: 0.02 });
    }
  }),
  prop('SM_FieldWall_3m', 'Dry-stone field wall, 3 m', [9000, 600, 200], (b) => {
    for (let c = 0; c < 4; c += 1) {
      const width = 0.55 - c * 0.05;
      for (const turn of [0, Math.PI]) {
        b.at({ ry: turn }, () => stoneCourse(b, { from: -1.5, to: 1.5, y: -0.25 + c * 0.27, height: 0.27, z: width / 2, depth: width / 2, block: [0.25, 0.55] }));
      }
    }
    let x = -1.5;
    while (x < 1.45) {
      const width = Math.min(b.rng.range(0.3, 0.6), 1.5 - x);
      box(b, 'M_AUR_StoneBlock', [width - 0.015, 0.14, 0.52], [x + width / 2, 0.9, 0], { bevel: 0.035, grain: 'x', tint: vary(b, 0.85, 0.1) });
      x += width;
    }
  }),
  prop('SM_Haystack_A', 'Haystack', [900, 400, 160], (b) => {
    const n = b.lod === 0 ? 20 : b.lod === 1 ? 12 : 8;
    const profile = [[1.25, -0.05], [1.42, 0.5], [1.36, 1.1], [1.02, 1.75], [0.5, 2.25], [0, 2.42]];
    const wobble = profile.map(() => Array.from({ length: n }, () => (b.lod === 0 ? b.rng.jitter(0.07) : 0)));
    b.surface('M_Straw', n, profile.length - 1, (i, j) => {
      const a = (i / n) * Math.PI * 2;
      const r = profile[j][0] * (1 + wobble[j][i % n]);
      return [Math.sin(a) * r, profile[j][1], Math.cos(a) * r];
    }, { wrapU: true, uv: (i, j) => [(i / n) * 8.4, profile[j][1] + (1.4 - profile[j][0])], tint: shade(0.95) });
    box(b, 'M_Timber', [0.09, 1, 0.09], [0, 2.5, 0]);
  }),
  prop('SM_Cart_A', 'Two-wheeled farm cart', [6500, 2400, 900], (b) => {
    box(b, 'M_Planks', [1.35, 0.08, 2.3], [0, 0.86, 0], { grain: 'z' });
    for (const side of [-1, 1]) {
      b.at({ x: side * 0.86, y: 0.62 }, () => wheel(b, 0.62));
      box(b, 'M_Planks', [0.06, 0.46, 2.3], [side * 0.68, 1.12, 0], { grain: 'z', tint: shade(0.8) });
      beam(b, 'M_Timber', [side * 0.5, 0.78, 0.6], [side * 0.42, 0.62, 3.1], 0.09, 0.09, { facing: [1, 0, 0] });
      for (const z of [-1, 0, 1]) box(b, 'M_Timber', [0.07, 0.62, 0.08], [side * 0.74, 1.1, z]);
    }
    box(b, 'M_Planks', [1.35, 0.46, 0.06], [0, 1.12, -1.14], { grain: 'x', tint: shade(0.8) });
    box(b, 'M_Timber', [1.7, 0.12, 0.12], [0, 0.62, 0], { grain: 'x' });
    b.surface('M_Straw', 6, 8, (i, j) => {
      const u = i / 6;
      const v = j / 8;
      return [-0.64 + u * 1.28, 1.02 + Math.sin(u * Math.PI) * Math.sin(v * Math.PI) ** 0.6 * 0.62, 1.08 - v * 2.16];
    }, { uv: (i, j, p) => [p[0], p[2]] });
  }),
  prop('SM_Well_A', 'Village well', [9000, 3000, 900], (b) => {
    const n = b.lod === 0 ? 18 : 10;
    lathe(b, 'M_AUR_StoneRubble', [[1.05, -0.4], [1.02, 0.85]], { segments: n });
    lathe(b, 'M_AUR_StoneBlock', [[1.02, 0.83], [1.12, 0.85], [1.12, 1], [0.72, 1], [0.72, 0.1]], { segments: n });
    lathe(b, 'M_Water', [[0.73, 0.25], [0, 0.25]], { segments: n, tint: shade(1) });
    for (const side of [-1, 1]) {
      box(b, 'M_Timber', [0.17, 2.2, 0.17], [side * 1.02, 1.6, 0]);
      for (const z of [-1, 1]) beam(b, 'M_Timber', [side * 1.02, 2.05, 0], [side * 1.02, 2.65, z * 0.72], 0.1, 0.1, { facing: [1, 0, 0] });
    }
    b.at({ x: -1.15, y: 1.95, rz: -Math.PI / 2 }, () => lathe(b, 'M_Timber', [[0.1, 0], [0.1, 2.3]], { segments: 8 }));
    b.at({ x: -0.3, y: 1.95, rz: -Math.PI / 2 }, () => lathe(b, 'M_Straw', [[0.13, 0], [0.13, 0.6]], { segments: 8 }));
    box(b, 'M_Straw', [0.03, 0.75, 0.03], [0, 1.5, 0.12], { bevel: 0 });
    lathe(b, 'M_Planks', [[0.13, 0.95], [0.17, 1.24], [0.14, 1.24], [0.11, 1.0], [0, 1.0]], { segments: 10 });
    hipRoof(b, { material: 'M_AUR_RoofTile', width: 3.2, depth: 2.3, rise: 1.15, eaveY: 2.65 });
    b.collider([2.2, 1, 2.2], [0, 0.5, 0]);
  }),
  prop('SM_MarketStall_A', 'Market stall', [6000, 2200, 800], (b) => {
    for (const x of [-1.45, 1.45]) {
      box(b, 'M_Timber', [0.11, 2.75, 0.11], [x, 1.25, 0.85]);
      box(b, 'M_Timber', [0.11, 3.15, 0.11], [x, 1.45, -0.85]);
    }
    box(b, 'M_Planks', [3, 0.09, 1], [0, 0.95, 0.42], { grain: 'x' });
    box(b, 'M_Planks', [2.9, 0.75, 0.05], [0, 0.5, 0.88], { bevel: 0, tint: shade(0.8) });
    const nu = b.lod === 0 ? 16 : 4;
    b.surface('M_Canvas', nu, 5, (i, j) => {
      const u = i / nu;
      const v = j / 5;
      return [-1.75 + u * 3.5, 2.62 + v * 0.55 - Math.sin(v * Math.PI) * 0.1, 1.35 - v * 2.35];
    }, { uv: (i, j, p) => [p[0], p[2]] });
    b.surface('M_Canvas', nu * 2, 1, (i, j) => {
      const x = -1.75 + (i / (nu * 2)) * 3.5;
      return [x, j ? 2.62 : 2.36 - (b.lod === 0 ? Math.abs(Math.sin((i / 2) * Math.PI / 2)) * 0.1 : 0), 1.36];
    }, { uv: (i, j, p) => [p[0], p[1]] });
    for (let i = 0; i < 4; i += 1) {
      b.at({ x: -1.08 + i * 0.72, y: 1, z: 0.42 }, () => {
        box(b, 'M_Planks', [0.6, 0.16, 0.72], [0, 0.08, 0], { tint: shade(0.75) });
        if (b.lod >= 2) return;
        const goods = ['M_Straw', 'M_AUR_RoofTile', 'M_LeavesOak', 'M_Thatch'][i];
        if (goods === 'M_LeavesOak') {
          for (let k = 0; k < 4; k += 1) blade(b, goods, b.rng.jitter(0.15), b.rng.jitter(0.2), k, 0.45, 0.42);
          return;
        }
        for (let k = 0; k < 8; k += 1) {
          b.at({ x: -0.18 + (k % 3) * 0.18, y: 0.2 + (k > 5 ? 0.12 : 0), z: -0.22 + Math.floor(k / 3) * 0.22 }, () => {
            lathe(b, goods, [[0, -0.09], [0.08, -0.05], [0.095, 0.02], [0.05, 0.085], [0, 0.095]], { segments: 7, tint: vary(b, 0.9, 0.1) });
          });
        }
      });
    }
    b.collider([3, 1, 1], [0, 0.5, 0.42]);
  }),
  prop('SM_WheatField_6m', 'Wheat plot, 6 x 6 m', [700, 340, 180], (b) => {
    box(b, 'M_Soil', [6, 0.5, 6], [0, -0.22, 0], { bevel: 0, skip: ['-y'], tint: shade(0.9) });
    const rows = [13, 7, 4][b.lod];
    for (let r = 0; r < rows; r += 1) {
      const z = -2.75 + (5.5 * r) / (rows - 1);
      const cards = [5, 4, 3][b.lod];
      const width = 6 / cards;
      for (let k = 0; k < cards; k += 1) {
        b.at({ x: -3 + width * (k + 0.5) + b.rng.jitter(0.1), z: z + b.rng.jitter(0.1) }, () => blade(b, 'M_Wheat', 0, 0, b.rng.jitter(0.32), width * 1.08, 1.25 * b.rng.range(0.88, 1.08), b.rng.range(0.85, 1)));
      }
    }
  }, { grime: 0 }),
  prop('SM_Furrows_6m', 'Ploughed plot with cabbages, 6 x 6 m', [2600, 900, 400], (b) => {
    const nu = [36, 24, 12][b.lod];
    b.surface('M_Soil', nu, 1, (i, j) => [-3 + (6 * i) / nu, 0.06 + 0.09 * Math.cos((i / nu) * Math.PI * 12), 3 - 6 * j], { uv: (i, j, p) => [p[0], p[2]], tint: shade(0.95) });
    box(b, 'M_Soil', [6, 0.5, 6], [0, -0.28, 0], { bevel: 0, skip: ['-y', '+y'], tint: shade(0.8) });
    if (b.lod === 2) return;
    for (let r = 0; r < 6; r += 1) {
      for (let k = 0; k < [9, 6][b.lod]; k += 1) {
        const x = -2 + r * 1 - 0.5;
        const z = -2.7 + (5.4 * k) / ([9, 6][b.lod] - 1) + b.rng.jitter(0.08);
        b.at({ x: x, y: 0.12, z }, () => {
          for (let c = 0; c < 2; c += 1) blade(b, 'M_LeavesBirch', 0, 0, c * 1.57 + b.rng.next(), 0.62, 0.42);
        });
      }
    }
  }, { grime: 0 }),
  prop('SM_Bridge_Stone_A', 'Stone bridge, two arches', [9000, 3000, 900], (b) => {
    const length = 13;
    const half = 1.9;
    const deck = (x) => 1.55 - 0.95 * (Math.abs(x) / (length / 2)) ** 2;
    const steps = b.lod === 0 ? 20 : 8;
    const crest = [];
    for (let i = 0; i <= steps; i += 1) {
      const x = length / 2 - (length * i) / steps;
      crest.push([x, deck(x)]);
    }
    const arches = [{ x: -2.35, y: -2.2, w: 3.7, h: 3.1, arch: 'round' }, { x: 2.35, y: -2.2, w: 3.7, h: 3.1, arch: 'round' }];
    for (const turn of [0, Math.PI]) {
      b.at({ ry: turn }, () => {
        wallPanel(b, 'M_AUR_StoneWall', [[-length / 2, -2.6], [length / 2, -2.6], ...crest], arches, { z: half, reveal: half });
        for (let i = 0; i < steps; i += 1) {
          const [x1, y1] = crest[i];
          const [x0, y0] = crest[i + 1];
          beam(b, 'M_AUR_StoneWall', [x0, y0 + 0.36, half - 0.16], [x1, y1 + 0.36, half - 0.16], 0.72, 0.36, { bevel: 0, grain: 'x', skip: ['-y', '+y'], tint: shade(0.95) });
          beam(b, 'M_AUR_StoneBlock', [x0, y0 + 0.78, half - 0.16], [x1, y1 + 0.78, half - 0.16], 0.13, 0.48, { bevel: 0.03, tint: vary(b, 0.9, 0.08) });
        }
        box(b, 'M_AUR_StoneWall', [1, 3.3, 0.6], [0, -1.1, half + 0.25], { bevel: 0.1, tint: shade(0.9), skip: ['-z', '-y'] });
        b.face('M_AUR_StoneBlock', [[-0.5, 0.55, half + 0.55], [0.5, 0.55, half + 0.55], [0.5, 1.05, half], [-0.5, 1.05, half]], { tint: shade(0.9) });
      });
    }
    b.surface('M_Cobble', steps, 1, (i, j) => {
      const x = -length / 2 + (length * i) / steps;
      return [x, deck(x) + 0.02, j ? -half + 0.3 : half - 0.3];
    }, { uv: (i, j, p) => [p[0], p[2]] });
    b.collider([length, 1.2, half * 2], [0, 0.4, 0]);
  }, { origin: 'deck' }),
];

void ring;
