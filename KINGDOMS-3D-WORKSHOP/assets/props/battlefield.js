// Things that stand on the shared battlefield: the seat of Aurenhold, markets, ruins, banners.
import { castleParts, WALL_MODULE } from '../architecture/castle_aurenhold.js';
import { around, lathe } from '../../src/geometry/castle.js';
import { rock } from '../../src/geometry/nature.js';
import { beam, box, quoins, shade, stoneCourse, vary, voussoirs, wallPanel } from '../../src/geometry/parts.js';
import { PALETTES } from '../../src/geometry/peoples.js';
import { barrel, crate, props } from './village.js';

const part = (id) => castleParts.find((p) => p.id === id);
const prop = (id) => props.find((p) => p.id === id);

function place(b, item, { x = 0, z = 0, ry = 0, scale = 1 }) {
  b.at({ x, z, ry, scale }, () => item.build(b));
}

// The castle kit on the footprint every ruler gets in a match.
function seatOfAurenhold(b) {
  const w = 15;
  const d = 12;
  const wall = part('SM_AUR_Castle_Wall_4m');
  place(b, part('SM_AUR_Castle_Gatehouse_A'), { z: d });
  for (const [x, z, id] of [[-w, d, 'A'], [w, d, 'B'], [-w, -d, 'B'], [w, -d, 'A']]) place(b, part(`SM_AUR_Castle_Tower_${id}`), { x, z, ry: Math.atan2(x, z) });
  for (const s of [-1, 1]) {
    for (let i = 0; i < 2; i += 1) place(b, wall, { x: s * (6.6 + i * WALL_MODULE), z: d });
    for (let i = 0; i < 5; i += 1) place(b, wall, { x: s * w, z: -8 + i * WALL_MODULE, ry: (s * Math.PI) / 2 });
  }
  for (let i = 0; i < 7; i += 1) place(b, wall, { x: -12 + i * WALL_MODULE, z: -d, ry: Math.PI });
  place(b, part('SM_AUR_Castle_Keep_A'), { x: 2, z: -3.5, scale: 0.86 });
  box(b, 'M_Cobble', [w * 2, 0.3, d * 2], [0, -0.08, 0], { bevel: 0, skip: ['-y'] });
  b.colliders.length = 0;
  b.collider([32, 8, 26], [0, 4, 0]);
}

function market(b) {
  box(b, 'M_Cobble', [10.4, 0.24, 8.4], [0, -0.05, 0], { bevel: 0.05, skip: ['-y'], tint: shade(0.92) });
  const stall = prop('SM_MarketStall_A');
  for (const [x, z, ry] of [[-3, -2.2, 0], [2.6, -2.4, 0], [-3.6, 2, Math.PI / 2 - 0.12], [3.7, 1.7, -Math.PI / 2 + 0.1]]) place(b, stall, { x, z, ry });
  place(b, prop('SM_Well_A'), { x: 0.1, z: 1.4, scale: 0.8 });
  for (const [x, z, s] of [[-0.6, -2.9, 0.8], [0.2, -3.1, 0.6]]) b.at({ x, z, ry: 0.4 * x }, () => crate(b, s));
  for (const [x, z] of [[4.6, -3.2], [4.9, -2.4], [-4.9, -3.3]]) b.at({ x, z }, () => barrel(b));
  b.colliders.length = 0;
  b.collider([9.6, 2.6, 7.6], [0, 1.3, 0]);
}

// Shrine of the lost Aetheryn: a broken ring of columns around a crystal that still glows.
function shrine(b) {
  const n = [14, 9, 6][b.lod];
  for (let i = 0; i < 3; i += 1) lathe(b, 'M_AUR_StoneBlock', [[4.4 - i * 0.55, -0.5 + i * 0.28], [4.4 - i * 0.55, 0.05 + i * 0.28], [3.7 - i * 0.55, 0.05 + i * 0.28]], { segments: b.lod === 0 ? 32 : 14, tint: shade(0.8 + i * 0.05) });
  lathe(b, 'M_Cobble', [[3.4, 0.6], [0, 0.6]], { segments: b.lod === 0 ? 24 : 10 });
  const heights = [3.6, 1.1, 4.2, 4.2, 2.3, 0.7, 3.1, 1.8];
  around(8, (a, i) => b.at({ ry: a }, () => {
    const h = heights[i];
    b.at({ z: 3, y: 0.45 }, () => {
      box(b, 'M_AUR_StoneBlock', [0.95, 0.3, 0.95], [0, 0.1, 0], { bevel: 0.05 });
      lathe(b, 'M_AUR_StoneWall', [[0.38, 0.2], [0.33, h]], { segments: n });
      lathe(b, 'M_AUR_StoneBlock', [[0.33, h - 0.02], [0.14, h + (h > 3.5 ? 0.02 : 0.24)], [0, h + 0.05]], { segments: n });
      if (h > 3.5) box(b, 'M_AUR_StoneBlock', [0.95, 0.32, 0.95], [0, h + 0.15, 0], { bevel: 0.05 });
    });
  }));
  // Lintel over the two columns that still stand side by side, one piece fallen.
  b.at({ ry: (2.5 / 8) * Math.PI * 2, y: 5.05 }, () => b.at({ z: 2.86 }, () => box(b, 'M_AUR_StoneBlock', [3.3, 0.5, 0.8], [0, 0, 0], { grain: 'x', bevel: 0.07, tint: shade(0.88) })));
  b.at({ x: 2.2, y: 0.75, z: 3.7, rz: 0.24, ry: 0.7 }, () => lathe(b, 'M_AUR_StoneWall', [[0, -1], [0.35, -1], [0.35, 1.1], [0, 1.1]], { segments: n }));
  for (const [x, z, h, tilt] of [[0, 0, 2.3, 0], [0.55, 0.3, 1.3, 0.3], [-0.5, 0.35, 1.05, -0.35], [0.1, -0.55, 1.5, 0.12]]) {
    b.at({ x, y: 0.55, z, rz: -tilt, rx: z * 0.4 }, () => lathe(b, 'M_Aether', [[0.16 + h * 0.05, -0.2], [0.2 + h * 0.07, h * 0.68], [0, h]], { segments: 6, tint: shade(1) }));
  }
  b.collider([7, 3, 7], [0, 1.5, 0]);
}

// Stump of an old watchtower with a torn wall.
function ruinedTower(b) {
  const w = 5;
  for (const [turn, left, right] of [[0, 3.2, 5.6], [Math.PI / 2, 5.6, 7.4], [Math.PI, 7.4, 4.1], [-Math.PI / 2, 4.1, 3.2]]) {
    b.at({ ry: turn }, () => {
      const steps = 6;
      const outline = [[-w / 2, -0.6], [w / 2, -0.6]];
      for (let i = 0; i <= steps; i += 1) outline.push([w / 2 - (w * i) / steps, right + ((left - right) * i) / steps + (i > 0 && i < steps ? b.rng.jitter(0.45) : 0)]);
      const hole = turn === 0 ? [{ x: 0, y: 0, w: 1.5, h: 2.5, arch: 'round' }] : [];
      wallPanel(b, 'M_AUR_StoneRubble', outline, hole, { z: w / 2, reveal: 0.7 });
      b.at({ ry: Math.PI }, () => wallPanel(b, 'M_AUR_StoneRubble', outline.map(([x, y]) => [-x, y]).reverse(), hole, { z: -(w / 2 - 0.7), reveal: 0.02, tint: shade(0.7) }));
      if (turn === 0) voussoirs(b, hole[0], { z: w / 2, band: 0.3, depth: 0.1 });
      stoneCourse(b, { from: -w / 2 - 0.15, to: w / 2 + 0.15, y: -0.4, height: 0.7, z: w / 2 + 0.15, depth: 0.35 });
    });
  }
  for (const [sx, sz, h] of [[-1, 1, 3.1], [1, 1, 5.5], [1, -1, 7.2], [-1, -1, 4]]) quoins(b, { x: (sx * w) / 2, z: (sz * w) / 2, sx, sz, y0: 0.3, y1: h });
  for (let i = 0; i < 9; i += 1) box(b, 'M_AUR_StoneBlock', [b.rng.range(0.5, 1), b.rng.range(0.3, 0.5), b.rng.range(0.4, 0.7)], [b.rng.range(-3.6, 3.8), 0.1, b.rng.range(2.9, 4.6)], { bevel: 0.05, tint: vary(b, 0.85, 0.1) });
  for (const x of [-1.2, 0.9]) beam(b, 'M_Timber', [x, 0.1, 1.8], [x + 0.6, 4.6, -1.9], 0.24, 0.24);
  b.at({ x: 2.6, z: -2.2 }, () => rock(b, { size: [2.4, 1.4, 2], seed: 31, tint: shade(0.8) }));
  b.colliders.length = 0;
  b.collider([w, 5, w], [0, 2.4, 0]);
}

function flag(b, { height, width, drop, pole }) {
  lathe(b, 'M_Timber', [[pole * 1.2, -0.4], [pole, height * 0.5], [pole * 0.7, height]], { segments: b.lod === 0 ? 8 : 5 });
  lathe(b, 'M_Gold', [[0, height - 0.05], [pole * 2, height + pole * 2], [pole, height + pole * 4], [0, height + pole * 8]], { segments: b.lod === 0 ? 8 : 5, tint: shade(1) });
  const nu = [10, 5, 2][b.lod];
  const nv = [7, 3, 1][b.lod];
  b.surface('M_Flag', nu, nv, (i, j) => {
    const u = i / nu;
    const v = 1 - j / nv;
    // Swallow tail.
    const tail = u > 0.66 ? (u - 0.66) * 0.9 * (1 - Math.abs(v - 0.5) * 2) : 0;
    return [pole * 0.7 + (u - tail) * width, height - 0.12 - v * drop - u * drop * 0.1, Math.sin(u * 5.4 + v * 1.2) * 0.11 * width * u];
  }, { tint: (i, j) => shade(0.82 + 0.18 * Math.sin((i / nu) * 5.4 + 1)), uv: (i, j, p) => [p[0], p[1]] });
}

const NAMES = { AUR: 'Aurenhold', VAR: 'Varkhen', THA: 'Thalmor', ELD: 'Eldraeth', DRA: 'Drakhmar' };

export const fieldAssets = [
  { id: 'SM_AUR_Stronghold_A', name: 'Sunhold, seat of Aurenhold', category: 'castle', region: 'Aurenhold', budget: [190000, 70000, 18000], build: seatOfAurenhold, grime: 0.25, origin: 'embedded' },
  ...Object.entries(NAMES).map(([code, region]) => ({
    id: `SM_${code}_Market_A`, name: `${region} market`, category: 'building', region, budget: [36000, 14000, 4600],
    build: (b) => {
      b.palette = PALETTES[code] ?? {};
      market(b);
    },
  })),
  { id: 'SM_Ruin_Shrine_A', name: 'Shrine of Aetheryn, ruined', category: 'prop', region: 'Common', budget: [9000, 4000, 1600], build: shrine, origin: 'embedded' },
  { id: 'SM_Ruin_Tower_A', name: 'Ruined watchtower', category: 'castle', region: 'Common', budget: [9000, 4000, 1600], build: ruinedTower, origin: 'embedded' },
  { id: 'SM_Banner_A', name: 'Banner to be held', category: 'flag', region: 'Common', budget: [900, 400, 160], build: (b) => flag(b, { height: 8.5, width: 3.4, drop: 1.9, pole: 0.11 }), origin: 'pole' },
  { id: 'SM_Standard_A', name: 'Standard of a company', category: 'flag', region: 'Common', budget: [900, 400, 160], build: (b) => flag(b, { height: 3.6, width: 1.25, drop: 0.85, pole: 0.035 }), origin: 'pole' },
];
