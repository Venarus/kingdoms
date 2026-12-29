// Aurenhold workplaces and military buildings.
import { banner, chimney, lathe } from '../../src/geometry/castle.js';
import { hangingSign, house, leanToRoof } from '../../src/geometry/house.js';
import { beam, box, openingPath, polygonFace, quoins, ring, shade, stoneCourse, timberFrame, vary, voussoirs, wallPanel } from '../../src/geometry/parts.js';
import { gableRoof, spireRoof } from '../../src/geometry/roofs.js';
import { rock } from '../../src/geometry/nature.js';
import { barrel, crate, firewood } from '../props/village.js';

const medium = [30000, 11000, 3000];
const large = [48000, 18000, 4500];
const define = (id, name, budget, build, extra = {}) => ({ id, name, category: 'building', region: 'Aurenhold', budget, build, ...extra });

export function log(b, { x, y, z, length, radius, ry = 0 }) {
  const n = b.lod === 0 ? 9 : 5;
  b.at({ x, y, z, ry }, () => b.at({ rz: -Math.PI / 2 }, () => {
    lathe(b, 'M_Bark', [[radius * 0.94, -length / 2], [radius, length / 2]], { segments: n, tint: vary(b, 0.9, 0.08) });
    lathe(b, 'M_Planks', [[radius, length / 2], [0, length / 2]], { segments: n, tint: shade(1) });
    lathe(b, 'M_Planks', [[0, -length / 2], [radius * 0.94, -length / 2]], { segments: n, tint: shade(1) });
  }));
}

export function logPile(b, { x, z, length = 3, rows = 3, radius = 0.17, ry = 0 }) {
  b.at({ x, z, ry }, () => {
    for (let j = 0; j < rows; j += 1) {
      for (let i = 0; i < rows + 1 - j; i += 1) log(b, { x: b.rng.jitter(0.08), y: radius + j * radius * 1.74, z: (i - (rows - j) / 2) * radius * 2.04, length, radius: radius * b.rng.range(0.85, 1.02) });
    }
  });
}

export function sack(b, { x, y = 0, z, s = 0.42 }) {
  b.at({ x, y, z, ry: b.rng.range(0, 3) }, () => {
    lathe(b, 'M_Cloth', [[0, 0], [s * 0.46, 0.02], [s * 0.52, s * 0.4], [s * 0.42, s * 0.85], [s * 0.14, s * 1.02], [s * 0.2, s * 1.14], [0, s * 1.14]], { segments: b.lod === 0 ? 9 : 5, tint: [0.78, 0.7, 0.55] });
  });
}

export function bigDoors(b, { x = 0, z, y = 0.15, w = 2.6, h = 3, open = 0.5 }) {
  polygonFace(b, 'M_Dark', [[x - w / 2, y], [x + w / 2, y], [x + w / 2, y + h], [x - w / 2, y + h]], z + 0.03, shade(1));
  box(b, 'M_Timber', [w + 0.7, 0.28, 0.26], [x, y + h + 0.14, z + 0.06], { grain: 'x' });
  for (const side of [-1, 1]) {
    box(b, 'M_Timber', [0.24, h, 0.22], [x + side * (w / 2 + 0.12), y + h / 2, z + 0.05]);
    b.at({ x: x + side * w / 2, y, z: z + 0.12, ry: side * open }, () => {
      box(b, 'M_Planks', [w / 2, h - 0.05, 0.07], [side * -w / 4, h / 2, 0], { tint: shade(0.75) });
      if (b.lod < 2) for (const f of [0.16, 0.5, 0.84]) box(b, 'M_Iron', [w / 2 - 0.08, 0.1, 0.02], [side * -w / 4, h * f, 0.045], { grain: 'x' });
    });
  }
}

function forge(b, { x, z, w = 1, d = 1 }) {
  box(b, 'M_WarmLight', [w, 0.05, d], [x, 0, z], { bevel: 0, tint: shade(1) });
}

export const workplaces = [
  define('SM_AUR_Warehouse_A', 'Warehouse with hoist', large, (b) => {
    house(b, {
      w: 11.4, d: 7.6,
      storeys: [{ h: 3.6, wall: 'stone' }, { h: 1.7, wall: 'timber', spacing: 1.4 }],
      roof: { kind: 'tile', pitch: 45, overhang: 0.5, verge: 0.45 },
      windows: { w: 0.6, h: 0.65, sill: 0.55, pitch: 2.8, plain: true },
    });
    bigDoors(b, { x: 0, z: 3.8, w: 3, h: 2.95, y: 0.12, open: 0.7 });
    b.at({ x: 0, y: 7.1, z: 3.8 }, () => {
      box(b, 'M_Timber', [2, 1.9, 0.3], [0, -0.6, 0], { tint: shade(0.8) });
      beam(b, 'M_Timber', [0, 0.6, -1], [0, 0.6, 1.7], 0.22, 0.24, { facing: [1, 0, 0] });
      box(b, 'M_Straw', [0.05, 2.6, 0.05], [0, -0.75, 1.55], { bevel: 0 });
      box(b, 'M_Iron', [0.18, 0.25, 0.1], [0, -2.1, 1.55]);
    });
    b.at({ x: -3.6, z: 4.6 }, () => crate(b, 0.95));
    b.at({ x: -4.7, z: 4.75, ry: 0.3 }, () => crate(b, 0.8));
    b.at({ x: -3.7, y: 0.95, z: 4.6, ry: 0.5 }, () => crate(b, 0.7));
    for (const [x, z] of [[3.3, 4.5], [4.1, 4.6], [3.7, 5.2]]) b.at({ x, z }, () => barrel(b));
    for (const [x, z] of [[4.9, 4.4], [5.3, 4.8], [2.6, 4.3]]) sack(b, { x, z, s: 0.55 });
  }),

  define('SM_AUR_Bakery_A', 'Bakery with stone oven', medium, (b) => {
    b.at({ x: -0.7 }, () => house(b, {
      w: 6.6, d: 5.8,
      storeys: [{ h: 2.8, wall: 'stone' }, { h: 2.2, wall: 'timber', jetty: 0.25 }],
      roof: { kind: 'tile', pitch: 50, overhang: 0.42, verge: 0.3 },
      doors: [{ side: 'front', x: -1.4, h: 2.1, arch: 'segment' }],
      windows: { w: 0.85, h: 1, shutters: true, lit: 0.4 },
      dormers: [{ x: 1 }],
    }));
    // Domed oven against the side wall
    b.at({ x: 3.35, z: -0.3 }, () => {
      const n = b.lod === 0 ? 16 : 8;
      box(b, 'M_AUR_StoneRubble', [2.2, 1.1, 2.6], [0, 0.4, 0], { bevel: 0.05 });
      lathe(b, 'M_AUR_StoneRubble', [[1.08, 0.94], [1.0, 1.5], [0.72, 1.95], [0.3, 2.15], [0, 2.18]], { segments: n });
      b.at({ z: 1.2 }, () => {
        const mouth = { x: 0, y: 1, w: 0.85, h: 0.62, arch: 'round' };
        polygonFace(b, 'M_WarmLight', openingPath(b, mouth), 0.02, shade(1));
        voussoirs(b, mouth, { z: 0, band: 0.2, depth: 0.14 });
      });
      chimney(b, { x: -0.55, z: -0.7, y0: 1, y1: 8.4, w: 0.9, d: 0.9 });
    });
    for (const [x, z] of [[1.6, 3.5], [2.1, 3.3], [1.95, 3.8]]) sack(b, { x, z });
    b.at({ x: 3.5, z: 2.6 }, () => firewood(b, { length: 1.7, height: 0.9 }));
    hangingSign(b, { x: 0.5, y: 2.75, z: 2.95 });
  }),

  define('SM_AUR_Woodcutter_A', 'Woodcutter yard', medium, (b) => {
    b.at({ x: -1.9, z: -0.9 }, () => house(b, {
      w: 3.6, d: 4.2, plinth: 0.3,
      storeys: [{ h: 2.2, wall: 'planks' }],
      roof: { kind: 'thatch', pitch: 44, overhang: 0.4, verge: 0.3 },
      doors: [{ side: 'front', x: 0.5, h: 1.85, w: 0.95 }],
      windows: { w: 0.55, h: 0.6 },
      chimneys: [{ x: -1.1, z: -0.8, w: 0.6, d: 0.55, above: 0.5 }],
    }));
    b.at({ x: 1.9, z: -2.6 }, () => {
      leanToRoof(b, { material: 'M_AUR_RoofTile', length: 3.6, depth: 2.7, yHigh: 2.9, yLow: 2.1 });
      for (const [x, z, h] of [[-1.65, 0.1, 2.85], [1.65, 0.1, 2.85], [-1.65, 2.5, 2.1], [1.65, 2.5, 2.1]]) box(b, 'M_Timber', [0.18, h, 0.18], [x, h / 2 - 0.1, z]);
      box(b, 'M_Planks', [3.4, 2.4, 0.07], [0, 1.2, 0.02]);
      b.at({ z: 0.75 }, () => firewood(b, { length: 3, height: 1.5 }));
    });
    logPile(b, { x: 1.9, z: 2.1, length: 3.4, rows: 3, radius: 0.21 });
    b.at({ x: -1.2, z: 2.5 }, () => {
      lathe(b, 'M_Bark', [[0.36, -0.05], [0.3, 0.5]], { segments: 10 });
      lathe(b, 'M_Planks', [[0.3, 0.5], [0, 0.5]], { segments: 10 });
      beam(b, 'M_Timber', [0.05, 0.55, 0], [0.45, 1.15, 0.1], 0.045, 0.045);
      box(b, 'M_Iron', [0.24, 0.16, 0.05], [0.06, 0.6, 0], { bevel: 0.015 });
    });
    for (const x of [-3.3, -2.4]) {
      for (const s of [-1, 1]) beam(b, 'M_Timber', [x, 0, 2.6 + s * 0.4], [x, 0.95, 2.6 - s * 0.3], 0.09, 0.09, { facing: [1, 0, 0] });
    }
    log(b, { x: -2.85, y: 0.82, z: 2.6, length: 1.8, radius: 0.14 });
  }),

  define('SM_AUR_Quarry_A', 'Quarry with treadwheel crane', medium, (b) => {
    for (const [x, z, size, seed] of [[-2.6, -2.9, [4.4, 4.6, 3.2], 21], [1, -3.3, [4.6, 3.8, 2.8], 33], [3.4, -1.9, [2.8, 2.6, 3], 45]]) {
      b.at({ x, z }, () => rock(b, { size, seed, cuts: 18, sink: 0.12, roughness: 0.05 }));
    }
    b.colliders.length = 0;
    for (const [x, y, z, w, h, d] of [[-3, 0.35, 1.4, 1.3, 0.7, 0.9], [-1.6, 0.35, 1.5, 1.2, 0.7, 0.9], [-2.3, 1.05, 1.45, 1.3, 0.7, 0.85], [-3.2, 0.3, 2.9, 1, 0.6, 0.8], [0.7, 0.3, -0.9, 1.4, 0.6, 0.8]]) {
      box(b, 'M_AUR_StoneBlock', [w, h, d], [x, y, z], { bevel: 0.035, grain: 'x', tint: vary(b, 0.92, 0.07) });
    }
    b.at({ x: 2.1, z: 1.6 }, () => {
      for (const side of [-1, 1]) {
        beam(b, 'M_Timber', [side * 0.95, 0, -1.1], [side * 0.6, 3.5, 0], 0.2, 0.2, { facing: [1, 0, 0] });
        beam(b, 'M_Timber', [side * 0.95, 0, 1.1], [side * 0.6, 3.5, 0], 0.2, 0.2, { facing: [1, 0, 0] });
      }
      beam(b, 'M_Timber', [0, 3.2, 1], [-2.6, 5.3, -0.9], 0.24, 0.24);
      box(b, 'M_Timber', [1.7, 0.22, 0.22], [0, 3.5, 0], { grain: 'x' });
      const seg = b.lod === 0 ? 18 : 10;
      b.at({ y: 1.35, rz: -Math.PI / 2 }, () => {
        for (const y of [-0.42, 0.36]) lathe(b, 'M_Timber', [[1.05, y], [1.2, y], [1.2, y + 0.08], [1.05, y + 0.08], [1.05, y]], { segments: seg });
        lathe(b, 'M_Planks', [[1.12, 0.38], [1.12, -0.38]], { segments: seg });
      });
      for (let i = 0; i < 4; i += 1) {
        const a = (i * Math.PI) / 4;
        for (const x of [-0.4, 0.4]) beam(b, 'M_Timber', [x, 1.35 - Math.cos(a) * 1.1, -Math.sin(a) * 1.1], [x, 1.35 + Math.cos(a) * 1.1, Math.sin(a) * 1.1], 0.08, 0.06, { facing: [1, 0, 0] });
      }
      box(b, 'M_Straw', [0.05, 3.6, 0.05], [-2.5, 3.4, -0.8], { bevel: 0 });
      box(b, 'M_AUR_StoneBlock', [0.9, 0.55, 0.65], [-2.5, 1.4, -0.8], { bevel: 0.03 });
    });
    b.collider([9, 3, 4], [0, 1.5, -2.5]);
  }),

  define('SM_AUR_IronMine_A', 'Iron mine adit', medium, (b) => {
    b.at({ z: -1.5 }, () => rock(b, { size: [9, 6.8, 5.8], seed: 62, cuts: 20, sink: 0.14, roughness: 0.08 }));
    b.at({ x: -3.4, z: 0.1 }, () => rock(b, { size: [4.6, 4.4, 4], seed: 71, cuts: 15, sink: 0.16 }));
    b.at({ x: 3.5, z: -0.6 }, () => rock(b, { size: [3.8, 3.6, 4.2], seed: 88, cuts: 15, sink: 0.16 }));
    b.colliders.length = 0;
    b.at({ z: 1.5 }, () => {
      polygonFace(b, 'M_Dark', [[-1, 0], [1, 0], [0.85, 2.3], [-0.85, 2.3]], 0.08, shade(1));
      for (const z of [0.2, 0.9, 1.6]) {
        for (const side of [-1, 1]) beam(b, 'M_Timber', [side * 1.12, -0.1, z], [side * 0.92, 2.5, z], 0.24, 0.24);
        box(b, 'M_Timber', [2.5, 0.26, 0.28], [0, 2.55, z], { grain: 'x' });
      }
      box(b, 'M_Planks', [2.3, 0.08, 1.9], [0, 2.72, 0.9], { grain: 'z' });
      for (const side of [-1, 1]) box(b, 'M_Planks', [0.07, 2.2, 1.6], [side * 1.08, 1.15, 0.9]);
      for (const side of [-1, 1]) box(b, 'M_Iron', [0.07, 0.08, 3.6], [side * 0.42, 0.1, 1.7], { grain: 'z' });
      for (let i = 0; i < 6; i += 1) box(b, 'M_Timber', [1.25, 0.09, 0.18], [0, 0.03, 0.2 + i * 0.6], { grain: 'x' });
      b.at({ z: 2.7, y: 0.14 }, () => {
        box(b, 'M_Planks', [0.95, 0.6, 1.35], [0, 0.6, 0], { grain: 'z', tint: shade(0.8) });
        for (const z of [-0.45, 0.45]) {
          for (const side of [-1, 1]) b.at({ x: side * 0.42, y: 0.18, z, rz: -Math.PI / 2 }, () => lathe(b, 'M_Iron', [[0, -0.05], [0.2, -0.05], [0.2, 0.05], [0, 0.05]], { segments: 10 }));
        }
        for (let i = 0; i < 7; i += 1) box(b, 'M_Rock', [0.3, 0.24, 0.3], [b.rng.jitter(0.28), 0.95 + b.rng.jitter(0.05), b.rng.jitter(0.45)], { bevel: 0.06, tint: [0.62, 0.45, 0.38] });
      });
      box(b, 'M_WarmLight', [0.16, 0.24, 0.16], [0.75, 2.1, 1.75], { tint: shade(1) });
    });
    for (const [x, z] of [[2.7, 2.8], [3.2, 2.3], [2.9, 3.4], [2.3, 3.3]]) box(b, 'M_Rock', [0.7, 0.55, 0.6], [x, 0.2, z], { bevel: 0.13, tint: [0.62, 0.45, 0.38] });
    b.collider([8.4, 4, 5], [0, 2, -1.4]);
  }),

  define('SM_AUR_Smelter_A', 'Smelting furnace', medium, (b) => {
    b.at({ x: -1.6, z: -0.6 }, () => {
      const seg = b.lod === 0 ? 14 : 8;
      lathe(b, 'M_AUR_StoneRubble', [[1.75, -0.4], [1.7, 0.5], [1.55, 0.5], [1.05, 4.6], [1.2, 4.7], [1.2, 4.95], [0.75, 4.95], [0.7, 4.2]], { segments: seg });
      if (b.lod < 2) for (const y of [1.4, 2.7, 3.8]) lathe(b, 'M_Iron', [[1.6 - y * 0.122, y], [1.65 - y * 0.122, y], [1.64 - y * 0.122, y + 0.14], [1.58 - y * 0.122, y + 0.14]], { segments: seg });
      b.at({ z: 1.52 }, () => {
        const mouth = { x: 0, y: 0.1, w: 1, h: 1.15, arch: 'round' };
        box(b, 'M_AUR_StoneRubble', [1.7, 1.7, 0.6], [0, 0.75, -0.18], { bevel: 0.04 });
        polygonFace(b, 'M_WarmLight', openingPath(b, mouth), 0.14, shade(1));
        voussoirs(b, mouth, { z: 0.13, band: 0.24, depth: 0.1 });
      });
      b.at({ x: 1.9, y: 0.7, z: 0.3 }, () => {
        box(b, 'M_Planks', [1.2, 0.08, 0.75], [0.1, 0.25, 0], { grain: 'x' });
        box(b, 'M_Bark', [1.05, 0.36, 0.62], [0.1, 0.03, 0], { bevel: 0.08 });
        box(b, 'M_Planks', [1.2, 0.08, 0.75], [0.1, -0.2, 0], { grain: 'x' });
        beam(b, 'M_Timber', [0.6, 0.28, 0], [1.5, 0.75, 0], 0.08, 0.08);
      });
    });
    b.at({ x: 2.1, z: -2.9 }, () => {
      leanToRoof(b, { material: 'M_AUR_RoofTile', length: 3.6, depth: 3.3, yHigh: 3.4, yLow: 2.3 });
      for (const [x, z, h] of [[-1.6, 0.1, 3.3], [1.6, 0.1, 3.3], [-1.6, 3.1, 2.25], [1.6, 3.1, 2.25]]) box(b, 'M_Timber', [0.2, h, 0.2], [x, h / 2 - 0.1, z]);
      wallPanel(b, 'M_Planks', [[-1.7, -0.2], [1.7, -0.2], [1.7, 3.3], [-1.7, 3.3]], [], { z: 0.05 });
      b.at({ ry: Math.PI }, () => wallPanel(b, 'M_Planks', [[-1.7, -0.2], [1.7, -0.2], [1.7, 3.3], [-1.7, 3.3]], [], { z: 0.03 }));
      for (let i = 0; i < 9; i += 1) box(b, 'M_Iron', [0.7, 0.12, 0.2], [-0.8 + (i % 3) * 0.05, 0.1 + Math.floor(i / 3) * 0.13, 0.7 + (i % 3) * 0.24], { grain: 'x', bevel: 0.025, tint: shade(1) });
      b.at({ x: 0.8, z: 1.1 }, () => crate(b, 0.75));
    });
    lathe(b, 'M_Dark', [[1, -0.05], [0.75, 0.35], [0.25, 0.66], [0, 0.7]], { segments: b.lod === 0 ? 11 : 6, tint: shade(1) });
    b.at({ x: 2.3, z: 2.4 }, () => firewood(b, { length: 2, height: 1 }));
    b.collider([3.2, 4.6, 3.2], [-1.6, 2.3, -0.6]);
  }),

  define('SM_AUR_Barracks_A', 'Barracks', large, (b) => {
    house(b, {
      w: 13, d: 7.4,
      storeys: [{ h: 3.1, wall: 'ashlar' }, { h: 2.5, wall: 'timber', jetty: 0.3, spacing: 1.5 }],
      roof: { kind: 'slate', pitch: 46, overhang: 0.45, verge: 0.35, step: 2 },
      doors: [{ side: 'front', x: 0, w: 1.6, h: 2.5, arch: 'round' }],
      windows: { w: 0.75, h: 1.1, pitch: 2.4, lit: 0.25 },
      chimneys: [{ x: 4.6, z: -1.6 }, { x: -4.6, z: -1.6 }],
    });
    for (const x of [-1.9, 1.9]) banner(b, { x, y: 5.3, z: 4.05, width: 0.95, height: 2.1 });
    // Weapon rack and training post
    b.at({ x: 4.4, z: 4.35 }, () => {
      for (const x of [-0.9, 0.9]) box(b, 'M_Timber', [0.1, 1.3, 0.1], [x, 0.65, 0]);
      for (const y of [0.45, 1.15]) box(b, 'M_Timber', [1.9, 0.09, 0.09], [0, y, 0.05], { grain: 'x' });
      for (let i = 0; i < 5; i += 1) {
        const x = -0.7 + i * 0.35;
        beam(b, 'M_Timber', [x, 0, 0.35], [x, 2.05, -0.02], 0.045, 0.045);
        box(b, 'M_Iron', [0.09, 0.32, 0.03], [x, 2.15, -0.04], { bevel: 0.012 });
      }
    });
    b.at({ x: -4.3, z: 4.4 }, () => {
      box(b, 'M_Timber', [0.17, 1.9, 0.17], [0, 0.9, 0]);
      box(b, 'M_Timber', [1.3, 0.13, 0.13], [0, 1.35, 0], { grain: 'x' });
      lathe(b, 'M_Straw', [[0.2, 0.75], [0.3, 1.1], [0.27, 1.5], [0.1, 1.6]], { segments: 10 });
      lathe(b, 'M_Straw', [[0, 1.62], [0.15, 1.72], [0.15, 1.9], [0, 2]], { segments: 10 });
    });
  }),

  define('SM_AUR_Stable_A', 'Stable', medium, (b) => {
    const w = 11;
    const d = 4.8;
    const h = 2.9;
    const pitch = (42 * Math.PI) / 180;
    const gable = (Math.tan(pitch) * d) / 2;
    for (const [turn, length, distance, peak] of [[Math.PI, w, d / 2, 0], [Math.PI / 2, d, w / 2, gable], [-Math.PI / 2, d, w / 2, gable]]) {
      b.at({ ry: turn }, () => {
        const outline = [[-length / 2, -0.3], [length / 2, -0.3], [length / 2, h]];
        if (peak) outline.push([0, h + peak]);
        outline.push([-length / 2, h]);
        wallPanel(b, 'M_Planks', outline, [], { z: distance, tint: shade(0.85) });
        b.at({ ry: Math.PI }, () => wallPanel(b, 'M_Planks', outline, [], { z: -distance + 0.12, tint: shade(0.5) }));
        stoneCourse(b, { from: -length / 2, to: length / 2, y: -0.3, height: 0.6, z: distance + 0.08, depth: 0.2 });
        timberFrame(b, { length, y0: 0.3, y1: h, z: distance, gable: peak, spacing: 1.8, braces: 0.7 });
      });
    }
    box(b, 'M_Soil', [w - 0.2, 0.3, d], [0, -0.1, 0], { bevel: 0, skip: ['-y'] });
    const stalls = 5;
    for (let i = 0; i <= stalls; i += 1) {
      const x = -w / 2 + 0.12 + ((w - 0.24) * i) / stalls;
      box(b, 'M_Timber', [0.24, h, 0.24], [x, h / 2, d / 2 - 0.1]);
      if (i > 0 && i < stalls) box(b, 'M_Planks', [0.08, 1.5, d - 0.5], [x, 0.85, 0], { grain: 'z', tint: shade(0.75) });
      if (i < stalls) {
        const middle = x + (w - 0.24) / stalls / 2;
        for (const y of [0.55, 0.95, 1.3]) box(b, 'M_Timber', [(w - 0.24) / stalls - 0.3, 0.1, 0.07], [middle, y, d / 2 - 0.1], { grain: 'x' });
        box(b, 'M_Straw', [1.6, 0.18, 1.6], [middle, 0.12, -0.8], { bevel: 0.05 });
      }
    }
    box(b, 'M_Timber', [w, 0.28, 0.26], [0, h - 0.1, d / 2 - 0.1], { grain: 'x' });
    const overhang = 0.6;
    const halfSpan = d / 2 + overhang;
    gableRoof(b, { material: 'M_AUR_RoofTile', length: w + 0.7, halfSpan, rise: Math.tan(pitch) * halfSpan, eaveY: h - Math.tan(pitch) * overhang + 0.18 });
    b.collider([w, h, d], [0, h / 2, 0]);
  }),

  define('SM_AUR_ArcheryRange_A', 'Archery range', medium, (b) => {
    b.at({ x: 0, z: -3 }, () => {
      leanToRoof(b, { material: 'M_AUR_RoofTile', length: 9, depth: 2.6, yHigh: 3.2, yLow: 2.3 });
      wallPanel(b, 'M_Planks', [[-4.4, -0.2], [4.4, -0.2], [4.4, 3.1], [-4.4, 3.1]], [], { z: 0.05 });
      b.at({ ry: Math.PI }, () => {
        wallPanel(b, 'M_Planks', [[-4.4, -0.2], [4.4, -0.2], [4.4, 3.1], [-4.4, 3.1]], [], { z: 0.02 });
        timberFrame(b, { length: 8.8, y0: 0, y1: 3.1, z: 0.02, spacing: 1.8 });
      });
      for (const x of [-4.3, 0, 4.3]) {
        box(b, 'M_Timber', [0.2, 3.1, 0.2], [x, 1.45, 0.12]);
        box(b, 'M_Timber', [0.2, 2.25, 0.2], [x, 1.05, 2.45]);
      }
    });
    for (const x of [-3, 0, 3]) {
      b.at({ x, z: 3, ry: Math.PI }, () => {
        for (const side of [-1, 1]) beam(b, 'M_Timber', [side * 0.55, 0, 0.2], [side * 0.3, 1.9, -0.1], 0.1, 0.1);
        beam(b, 'M_Timber', [0, 0, -0.9], [0, 1.7, -0.15], 0.1, 0.1, { facing: [1, 0, 0] });
        b.at({ y: 1.15, z: 0.12, rx: Math.PI / 2 }, () => {
          const n = b.lod === 0 ? 20 : 10;
          lathe(b, 'M_Straw', [[0.72, -0.16], [0.72, 0.06], [0.5, 0.06]], { segments: n });
          for (const [r0, r1, tint] of [[0.5, 0.3, [0.86, 0.8, 0.66]], [0.3, 0.12, [0.62, 0.12, 0.1]], [0.12, 0, [0.9, 0.7, 0.2]]]) lathe(b, 'M_Straw', [[r0, 0.065], [r1, 0.065]], { segments: n, tint });
        });
      });
    }
    b.collider([9, 3, 0.4], [0, 1.5, -3]);
  }),
];

void forge;
void quoins;
void ring;
void spireRoof;
