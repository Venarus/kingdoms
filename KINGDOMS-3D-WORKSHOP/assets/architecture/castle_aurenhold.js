// Modular Aurenhold castle kit and the castle assembled from it.
import {
  arrowSlit, banner, blindArcade, buttress, chimney, corbelRow, flagPole, parapet, portcullis, roundTower, spireFinial,
} from '../../src/geometry/castle.js';
import { beam, box, doorUnit, quoins, shade, vary, wallPanel, windowUnit } from '../../src/geometry/parts.js';
import { gableRoof, hipRoof, spireRoof } from '../../src/geometry/roofs.js';

export const WALL_MODULE = 4;
const WALL_HEIGHT = 7;
const WALL_DEPTH = 2;

function part(id, name, budget, build, extra = {}) {
  return { id, name, category: 'castle', region: 'Aurenhold', budget, build, grime: 0.3, ...extra };
}

function rect(x0, y0, x1, y1) {
  return [[x0, y0], [x1, y0], [x1, y1], [x0, y1]];
}

function curtainWall(b) {
  const L = WALL_MODULE;
  const H = WALL_HEIGHT;
  const front = WALL_DEPTH / 2;
  // Battered base, main face, string course, corbelled parapet.
  b.face('M_AUR_StoneWall', [[-L / 2, -0.8, front + 0.5], [L / 2, -0.8, front + 0.5], [L / 2, 1.5, front + 0.06], [-L / 2, 1.5, front + 0.06]], { tint: shade(0.95) });
  wallPanel(b, 'M_AUR_StoneWall', rect(-L / 2, 1.5, L / 2, H), [], { z: front });
  box(b, 'M_AUR_StoneBlock', [L, 0.17, 0.16], [0, 1.56, front + 0.03], { grain: 'x', skip: ['-z', '-x', '+x'] });
  arrowSlit(b, { y: 4.1, z: front - 0.03 });
  const reach = 0.32;
  corbelRow(b, { length: L, y: H, z: front - 0.02, reach });
  b.face('M_AUR_StoneWall', [[-L / 2, H, front], [L / 2, H, front], [L / 2, H, front + reach], [-L / 2, H, front + reach]], { normal: [0, -1, 0], tint: shade(0.6) });
  parapet(b, { length: L, y: H, z: front + reach - 0.23 });
  // Wall walk and inner side
  b.face('M_Cobble', [[-L / 2, H + 0.02, front], [L / 2, H + 0.02, front], [L / 2, H + 0.02, -front], [-L / 2, H + 0.02, -front]], { tint: shade(0.95) });
  b.at({ ry: Math.PI }, () => {
    blindArcade(b, { length: L, y0: -0.8, y1: H, z: front, bays: 1, recess: 0.45 });
    box(b, 'M_AUR_StoneBlock', [L, 0.2, 0.34], [0, H + 0.02, front], { grain: 'x', skip: ['-x', '+x'] });
    if (b.lod >= 2) return;
    for (let i = 0; i < 3; i += 1) box(b, 'M_Timber', [0.11, 0.95, 0.11], [-L / 2 + (L * (i + 0.5)) / 3, H + 0.55, front - 0.05]);
    for (const y of [0.55, 0.98]) box(b, 'M_Timber', [L, 0.08, 0.07], [0, H + y, front - 0.05], { grain: 'x', skip: ['-x', '+x'] });
  });
  b.collider([L, H + 0.8, WALL_DEPTH + 0.3], [0, H / 2 + 0.4, 0]);
}

function gatehouse(b) {
  const w = 7;
  const d = 7;
  const h = 10;
  const passage = { x: 0, y: 0, w: 3.4, h: 4.6, arch: 'round' };
  const front = d / 2;
  const upper = [-1.5, 1.5].map((x) => ({ x, y: 6.3, w: 0.8, h: 1.9, arch: 'round' }));
  for (const turn of [0, Math.PI]) {
    b.at({ ry: turn }, () => {
      wallPanel(b, 'M_AUR_StoneWall', rect(-w / 2, 0, w / 2, h), [passage, ...upper], { z: front, reveal: 0.35 });
      for (const o of upper) windowUnit(b, o, { z: front, reveal: 0.35, style: 'stone', lit: turn === 0 });
      if (b.lod < 2) box(b, 'M_AUR_StoneBlock', [w, 0.2, 0.2], [0, 5.55, front + 0.04], { grain: 'x', skip: ['-z'] });
      // Heavy arch ring
      const steps = b.lod === 0 ? 13 : 7;
      for (let i = 0; i < steps; i += 1) {
        const a0 = (Math.PI * i) / steps;
        const a1 = (Math.PI * (i + 1)) / steps;
        const am = (a0 + a1) / 2;
        const r = 1.7 + 0.27;
        b.at({ x: Math.cos(am) * r, y: 2.9 + Math.sin(am) * r, z: front, rz: am - Math.PI / 2 }, () => {
          box(b, 'M_AUR_StoneBlock', [2 * r * Math.tan((a1 - a0) / 2) * 0.98, 0.54, 0.3], [0, 0, 0.02], { bevel: 0.025, tint: vary(b, 0.9, 0.1) });
        });
      }
      for (const side of [-1, 1]) {
        for (let i = 0; i < 6; i += 1) {
          const wide = i % 2 ? 0.52 : 0.72;
          box(b, 'M_AUR_StoneBlock', [wide, 0.47, 0.3], [side * (1.7 + wide / 2), 0.24 + i * 0.483, front + 0.02], { bevel: 0.025, grain: 'x', tint: vary(b, 0.9, 0.1) });
        }
      }
      corbelRow(b, { length: w, y: h, z: front - 0.02, reach: 0.45 });
      b.face('M_AUR_StoneWall', [[-w / 2, h, front], [w / 2, h, front], [w / 2, h, front + 0.45], [-w / 2, h, front + 0.45]], { normal: [0, -1, 0], tint: shade(0.55) });
      parapet(b, { length: w, y: h, z: front + 0.22 });
    });
  }
  // Vaulted passage
  const inner = d / 2 - 0.3;
  for (const side of [-1, 1]) {
    b.at({ ry: (side * Math.PI) / 2 }, () => {
      wallPanel(b, 'M_AUR_StoneWall', rect(-d / 2, -0.8, d / 2, h), [], { z: w / 2 });
    });
    b.at({ ry: (-side * Math.PI) / 2 }, () => {
      wallPanel(b, 'M_AUR_StoneWall', rect(-inner, 0, inner, 2.9), [], { z: -1.72, tint: shade(0.6) });
    });
  }
  const seg = b.lod === 0 ? 12 : 6;
  b.surface('M_AUR_StoneWall', seg, 4, (i, j) => {
    const a = (Math.PI * i) / seg;
    return [Math.cos(a) * 1.72, 2.9 + Math.sin(a) * 1.72, inner - (inner * 2 * j) / 4];
  }, { uv: (i, j, p) => [(i / seg) * 5.4, p[2]], tint: shade(0.55) });
  b.face('M_Cobble', [[-1.75, 0.03, front + 0.4], [1.75, 0.03, front + 0.4], [1.75, 0.03, -front - 0.4], [-1.75, 0.03, -front - 0.4]], { tint: shade(0.85) });
  b.face('M_Cobble', [[-w / 2, h + 0.02, front], [w / 2, h + 0.02, front], [w / 2, h + 0.02, -front], [-w / 2, h + 0.02, -front]], { tint: shade(0.95) });
  portcullis(b, { width: 3.3, y0: 3, y1: 4.75, z: front - 0.75 });
  for (const side of [-1, 1]) {
    b.at({ x: side * 1.62, y: 0.05, z: front - 1.2, ry: side * 1.32 }, () => {
      box(b, 'M_Planks', [1.62, 3.4, 0.14], [side * -0.81, 1.7, 0], { tint: shade(0.72) });
      if (b.lod < 2) for (const y of [0.5, 1.7, 2.9]) box(b, 'M_Iron', [1.55, 0.12, 0.03], [side * -0.81, y, 0.08], { grain: 'x' });
    });
    b.at({ x: side * 4.35, z: 1.7 }, () => roundTower(b, { radius: 2.35, height: 11.4, slits: 3, facing: 0, spire: 1.95, flag: false, sides: 20 }));
  }
  banner(b, { x: 0, y: 9.3, z: front + 0.1, width: 1.35, height: 3 });
  b.collider([1.8, h, d], [-2.6, h / 2, 0]);
  b.collider([1.8, h, d], [2.6, h / 2, 0]);
  b.collider([w, h - 4.6, d], [0, (h + 4.6) / 2, 0]);
}

function keep(b) {
  const w = 14;
  const d = 11;
  const h = 15;
  for (const [turn, length, distance] of [[0, w, d / 2], [Math.PI, w, d / 2], [Math.PI / 2, d, w / 2], [-Math.PI / 2, d, w / 2]]) {
    b.at({ ry: turn }, () => {
      const isFront = turn === 0;
      const columns = length > 12 ? [-4.5, -1.7, 1.7, 4.5] : [-3, 0, 3];
      const openings = [];
      for (const x of columns) {
        if (!isFront || Math.abs(x) > 2) openings.push({ kind: 'window', x, y: 5.4, w: 0.95, h: 2.3, arch: 'round' });
        openings.push({ kind: 'window', x, y: 9.9, w: 1, h: 2.5, arch: 'pointed' });
      }
      if (isFront) openings.push({ kind: 'door', x: 0, y: 2.1, w: 1.9, h: 3.3, arch: 'round' });
      const outline = rect(-length / 2, 1.4, length / 2, h);
      wallPanel(b, 'M_AUR_StoneWall', outline, openings, { z: distance, reveal: 0.4 });
      b.face('M_AUR_StoneWall', [[-length / 2 - 0.5, -0.8, distance + 0.5], [length / 2 + 0.5, -0.8, distance + 0.5], [length / 2, 1.4, distance + 0.05], [-length / 2, 1.4, distance + 0.05]], { tint: shade(0.95) });
      for (const o of openings) {
        if (o.kind === 'door') doorUnit(b, o, { z: distance, reveal: 0.4, style: 'stone', ground: 0 });
        else windowUnit(b, o, { z: distance, reveal: 0.4, style: 'stone', panes: [2, 4], lit: b.rng.chance(0.3) });
      }
      if (b.lod < 2) {
        for (const y of [1.45, 8.9]) box(b, 'M_AUR_StoneBlock', [length, 0.24, 0.22], [0, y, distance + 0.05], { grain: 'x', skip: ['-z'] });
      }
      if (!isFront) {
        const spots = length > 12 ? [-3.1, 0, 3.1] : [-1.5, 1.5];
        for (const x of spots) buttress(b, { x, z: distance, height: 7.4, width: 0.8, depth: 1.1 });
      } else {
        for (const x of [-3.1, 3.1]) banner(b, { x, y: 8.6, z: distance + 0.1, width: 1.2, height: 3.3 });
        for (const x of [-1.55, 1.55]) buttress(b, { x, z: distance, height: 6.2, width: 0.6, depth: 0.7 });
      }
      corbelRow(b, { length, y: h, z: distance - 0.02, reach: 0.42 });
      b.face('M_AUR_StoneWall', [[-length / 2, h, distance], [length / 2, h, distance], [length / 2, h, distance + 0.42], [-length / 2, h, distance + 0.42]], { normal: [0, -1, 0], tint: shade(0.55) });
      parapet(b, { length: length + 0.6, y: h, z: distance + 0.2 });
    });
  }
  b.face('M_Cobble', [[-w / 2, h + 0.05, d / 2], [w / 2, h + 0.05, d / 2], [w / 2, h + 0.05, -d / 2], [-w / 2, h + 0.05, -d / 2]], { tint: shade(0.9) });
  for (const [turn, length, distance] of [[0, w - 2.6, d / 2 - 1.3], [Math.PI, w - 2.6, d / 2 - 1.3], [Math.PI / 2, d - 2.6, w / 2 - 1.3], [-Math.PI / 2, d - 2.6, w / 2 - 1.3]]) {
    b.at({ ry: turn }, () => wallPanel(b, 'M_AUR_StoneWall', rect(-length / 2, h, length / 2, h + 1.5), [], { z: distance }));
  }
  hipRoof(b, { material: 'M_AUR_Slate', width: w - 1.9, depth: d - 1.9, rise: 6.4, eaveY: h + 1.45, step: 2 });
  for (const x of [-1.5, 1.5]) spireFinial(b, h + 7.8, x > 0 ? 0.9 : 0.9001);
  for (const side of [-1, 1]) chimney(b, { x: side * 3.9, z: -1.4, y0: h + 1, y1: h + 7.6, w: 0.9, d: 0.8, material: 'M_AUR_StoneWall' });
  const corners = [[-1, 1], [1, 1], [1, -1], [-1, -1]];
  corners.forEach(([sx, sz], i) => {
    b.at({ x: (sx * w) / 2, z: (sz * d) / 2 }, () => roundTower(b, {
      radius: 1.75,
      height: i === 2 ? 22.5 : 17.4,
      slits: 3,
      facing: Math.atan2(sx, sz),
      spire: i === 2 ? 2.5 : 2.3,
      batter: 0.4,
      flag: i === 2,
      sides: 16,
    }));
  });
  b.collider([w, h, d], [0, h / 2, 0]);
}

function greatHall(b) {
  const w = 14;
  const d = 7.6;
  const h = 5.6;
  const pitch = (53 * Math.PI) / 180;
  const gable = (Math.tan(pitch) * d) / 2;
  for (const [turn, length, distance, peak] of [[0, w, d / 2, 0], [Math.PI, w, d / 2, 0], [Math.PI / 2, d, w / 2, gable], [-Math.PI / 2, d, w / 2, gable]]) {
    b.at({ ry: turn }, () => {
      const openings = [];
      if (!peak) {
        for (const x of [-5.6, -2.8, 0, 2.8, 5.6]) {
          if (turn === 0 && x === 2.8) openings.push({ kind: 'door', x, y: 0.5, w: 1.5, h: 2.7, arch: 'pointed' });
          else openings.push({ kind: 'window', x, y: 1.5, w: 1, h: 3.1, arch: 'pointed' });
        }
      } else {
        openings.push({ kind: 'window', x: 0, y: 2.2, w: 1.9, h: 4.6, arch: 'pointed' });
      }
      const outline = [[-length / 2, -0.8], [length / 2, -0.8], [length / 2, h]];
      if (peak) outline.push([0, h + peak]);
      outline.push([-length / 2, h]);
      wallPanel(b, 'M_AUR_StoneWall', outline, openings, { z: distance, reveal: 0.35 });
      for (const o of openings) {
        if (o.kind === 'door') doorUnit(b, o, { z: distance, reveal: 0.35, style: 'stone' });
        else windowUnit(b, o, { z: distance, reveal: 0.35, style: 'stone', panes: [o.w > 1.5 ? 4 : 2, 5], lit: b.rng.chance(0.55) });
      }
      if (!peak) {
        for (const x of [-7, -4.2, -1.4, 1.4, 4.2, 7]) buttress(b, { x: Math.max(Math.min(x, 6.7), -6.7), z: distance, height: 4.1, width: 0.6, depth: 0.95 });
        if (b.lod < 2) box(b, 'M_AUR_StoneBlock', [length, 0.24, 0.24], [0, h - 0.16, distance + 0.04], { grain: 'x', skip: ['-z'] });
      }
    });
  }
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) quoins(b, { x: (sx * w) / 2, z: (sz * d) / 2, sx, sz, y0: 0, y1: h });
  const overhang = 0.45;
  const halfSpan = d / 2 + overhang;
  const rise = Math.tan(pitch) * halfSpan;
  const eave = h - Math.tan(pitch) * overhang + 0.2;
  gableRoof(b, { material: 'M_AUR_Slate', length: w + 0.5, halfSpan, rise, eaveY: eave, step: 2 });
  const ridge = eave + rise;
  box(b, 'M_Timber', [1.1, 1.5, 1.1], [0, ridge + 0.35, 0]);
  if (b.lod < 2) {
    for (const turn of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) {
      b.at({ y: ridge, ry: turn }, () => {
        for (let i = 0; i < 4; i += 1) box(b, 'M_Planks', [0.84, 0.05, 0.16], [0, 0.42 + i * 0.17, 0.58], { grain: 'x' });
      });
    }
  }
  spireRoof(b, { material: 'M_AUR_Slate', sides: 4, soffitRadius: 0, profile: [[0.78, ridge + 1.05], [0.5, ridge + 1.6], [0.03, ridge + 3.1]] });
  spireFinial(b, ridge + 3.05, 0.6);
  chimney(b, { x: -4.6, z: -d / 2 + 0.4, y0: h - 0.4, y1: ridge + 0.6, w: 1, d: 0.8, material: 'M_AUR_StoneWall' });
  b.collider([w, h, d], [0, h / 2, 0]);
  b.collider([w, gable * 0.6, d * 0.6], [0, h + gable * 0.3, 0]);
}

export const castleParts = [
  part('SM_AUR_Castle_Wall_4m', 'Curtain wall module, 4 m', [5200, 1600, 400], curtainWall),
  part('SM_AUR_Castle_Tower_A', 'Round tower with spire', [22000, 6000, 1500], (b) => {
    roundTower(b, { radius: 3, height: 11.5, spire: 2, flag: true, slits: 3 });
  }),
  part('SM_AUR_Castle_Tower_B', 'Round tower, open platform', [12000, 3500, 900], (b) => {
    roundTower(b, { radius: 2.8, height: 10.2, cap: 'open', flag: true, slits: 3 });
  }),
  part('SM_AUR_Castle_Gatehouse_A', 'Twin-towered gatehouse', [48000, 14000, 3500], gatehouse),
  part('SM_AUR_Castle_Keep_A', 'Royal keep', [75000, 24000, 6500], keep),
  part('SM_AUR_Castle_GreatHall_A', 'Great hall', [32000, 11000, 3000], greatHall),
];

// ---- assembled castle ---------------------------------------------------
const RING = [
  { x: -17.5, z: 19, r: 3, asset: 'SM_AUR_Castle_Tower_A' },
  { x: 0, z: 19, r: 5.6, asset: 'SM_AUR_Castle_Gatehouse_A' },
  { x: 17.5, z: 19, r: 3, asset: 'SM_AUR_Castle_Tower_A' },
  { x: 23.5, z: 0, r: 2.8, asset: 'SM_AUR_Castle_Tower_B' },
  { x: 16.5, z: -19, r: 3, asset: 'SM_AUR_Castle_Tower_A' },
  { x: -16.5, z: -19, r: 3, asset: 'SM_AUR_Castle_Tower_A' },
  { x: -23.5, z: 0, r: 2.8, asset: 'SM_AUR_Castle_Tower_B' },
];

export function castleLayout() {
  const list = [];
  RING.forEach((from, i) => {
    const to = RING[(i + 1) % RING.length];
    const isGate = from.asset.includes('Gatehouse');
    list.push({ asset: from.asset, x: from.x, z: from.z, ry: isGate ? 0 : Math.atan2(from.x, from.z) });
    const dx = to.x - from.x;
    const dz = to.z - from.z;
    const distance = Math.hypot(dx, dz);
    const count = Math.ceil((distance - (from.r + to.r) * 0.85) / WALL_MODULE);
    const slack = distance - count * WALL_MODULE;
    const start = (slack * from.r) / (from.r + to.r);
    const ry = Math.atan2(-dz, dx);
    for (let k = 0; k < count; k += 1) {
      const t = (start + WALL_MODULE * (k + 0.5)) / distance;
      list.push({ asset: 'SM_AUR_Castle_Wall_4m', x: from.x + dx * t, z: from.z + dz * t, ry });
    }
  });
  list.push({ asset: 'SM_AUR_Castle_Keep_A', x: 1.5, z: -7.5, ry: 0 });
  list.push({ asset: 'SM_AUR_Castle_GreatHall_A', x: -14.2, z: 3.2, ry: Math.PI / 2 });
  return list;
}

export const castles = [{
  id: 'SM_AUR_Castle_A',
  name: 'Castle Aurenhold (assembled from the kit)',
  category: 'castle',
  region: 'Aurenhold',
  budget: [420000, 130000, 34000],
  compose: castleLayout,
}];

void beam;
void flagPole;
