// Building bodies of the four other peoples. Every people builds differently:
// Varkhen stacks logs on granite, Thalmor whitewashes stone under hipped tiles,
// Eldraeth bends pale wood into swept roofs, Drakhmar leans basalt walls inwards.
// All bodies stand on y = 0, face +Z and return { front, eave, ridge } for attachments.
import { Vector3 } from 'three';
import { lerp } from '../core/MeshBuilder.js';
import { around, chimney, lathe } from './castle.js';
import { tube } from './nature.js';
import { beam, box, doorUnit, polygonFace, quoins, shade, stoneCourse, vary, wallPanel, windowUnit } from './parts.js';
import { gableRoof, hipRoof, slopeMatrix } from './roofs.js';

const stoneSet = (rubble, wall, block, roof, banner) => ({
  M_AUR_StoneRubble: rubble, M_AUR_StoneWall: wall, M_AUR_StoneBlock: block, M_AUR_RoofTile: roof, M_AUR_Slate: roof, M_AUR_Banner: banner,
});

export const PALETTES = {
  VAR: { ...stoneSet('M_VAR_Granite', 'M_VAR_Granite', 'M_VAR_Block', 'M_VAR_Shingle', 'M_VAR_Banner'), M_AUR_Plaster: 'M_VAR_Log', M_Thatch: 'M_VAR_Shingle', M_Canvas: 'M_Cloth' },
  THA: { ...stoneSet('M_THA_Stone', 'M_THA_Limewash', 'M_THA_Block', 'M_THA_Tile', 'M_THA_Banner'), M_AUR_Plaster: 'M_THA_Limewash', M_Planks: 'M_THA_Planks', M_Canvas: 'M_Cloth' },
  ELD: { ...stoneSet('M_ELD_Stone', 'M_ELD_Stone', 'M_ELD_Stone', 'M_ELD_Leaf', 'M_ELD_Banner'), M_AUR_Plaster: 'M_ELD_Wood', M_Timber: 'M_ELD_Wood', M_Planks: 'M_ELD_Wood', M_Canvas: 'M_ELD_Leaf' },
  DRA: { ...stoneSet('M_DRA_Basalt', 'M_DRA_Basalt', 'M_DRA_Block', 'M_DRA_Metal', 'M_DRA_Banner'), M_AUR_Plaster: 'M_DRA_Basalt', M_Timber: 'M_Iron', M_Canvas: 'M_DRA_Metal' },
};

const TEAL = [0.3, 0.62, 0.66];

// Runs draw(length, distance, side) for the four walls, each in a frame whose +Z points outwards.
export function eachSide(b, w, d, draw) {
  const sides = [['front', 0, w, d / 2], ['right', Math.PI / 2, d, w / 2], ['back', Math.PI, w, d / 2], ['left', -Math.PI / 2, d, w / 2]];
  for (const [side, turn, length, distance] of sides) b.at({ ry: turn }, () => draw(length, distance, side));
}

// Doors and gates of this wall first, then windows spread over the rest.
function planWall(b, { side, length, y, storey, doors = [], gate = null, windows }) {
  const own = storey === 0 ? doors.filter((o) => (o.side ?? 'front') === side) : [];
  const list = own.map((o) => ({ kind: 'door', x: o.x ?? 0, y, w: o.w ?? 1.05, h: o.h ?? 2.05, arch: o.arch ?? windows.doorArch ?? null }));
  if (gate && storey === 0 && side === 'front') list.push({ kind: 'gate', x: gate.x ?? 0, y, w: gate.w, h: gate.h });
  const pitch = windows.pitch ?? 2.3;
  const count = Math.floor((length - 0.8) / pitch);
  for (let i = 0; i < count; i += 1) {
    const x = -length / 2 + (length * (i + 0.5)) / count;
    if (list.some((o) => o.kind !== 'window' && Math.abs(o.x - x) < (o.w + windows.w) / 2 + 0.45)) continue;
    if (side === 'back' && b.rng.chance(0.4)) continue;
    list.push({ kind: 'window', x, y: y + (windows.sill ?? 0.95), w: windows.w, h: windows.h, arch: windows.arch ?? null });
  }
  return list;
}

function fillOpenings(b, list, { z = 0, reveal = 0.2, style, lit = 0.2, panes = [2, 3], shutters = false }) {
  for (const o of list) {
    if (o.kind === 'door') doorUnit(b, o, { z, reveal, style });
    if (o.kind === 'window') windowUnit(b, o, { z, reveal, style, panes, lit: b.rng.chance(lit), shutters, shutterTint: shutters ? TEAL : null });
  }
}

const holes = (list) => list.filter((o) => o.kind !== 'gate');
const rectangle = (length, y0, y1) => [[-length / 2, y0], [length / 2, y0], [length / 2, y1], [-length / 2, y1]];

// Solid with four sloping sides: piers, plinths, towers of Drakhmar.
export function frustum(b, material, { x = 0, z = 0, w, d, y0, y1, top = 0.8, topD = top, cap = true, tint = shade(0.95) }) {
  const a = [w / 2, d / 2];
  const c = [(w / 2) * top, (d / 2) * topD];
  const at = (half, sx, sz, y) => [x + sx * half[0], y, z + sz * half[1]];
  for (const [p, q] of [[[-1, 1], [1, 1]], [[1, 1], [1, -1]], [[1, -1], [-1, -1]], [[-1, -1], [-1, 1]]]) {
    b.face(material, [at(a, ...p, y0), at(a, ...q, y0), at(c, ...q, y1), at(c, ...p, y1)], { tint });
  }
  if (cap) b.face(material, [at(c, -1, 1, y1), at(c, 1, 1, y1), at(c, 1, -1, y1), at(c, -1, -1, y1)], { tint });
}

// ---- Varkhen ---------------------------------------------------------------
// Round logs along X at the wall face z, cut at the openings, crossing at the corners.
export function logWall(b, { length, y0, y1, openings = [], z, radius = 0.17, ends = 0.32, shift = 0, material = 'M_VAR_Log' }) {
  if (b.lod >= 2) {
    wallPanel(b, material, rectangle(length, y0, y1), [], { z, tint: shade(0.8) });
    return;
  }
  wallPanel(b, material, rectangle(length, y0, y1), holes(openings), { z: z - 0.05, reveal: 0.14, tint: shade(0.4) });
  const rows = Math.round((y1 - y0) / (radius * 1.8));
  const pitch = (y1 - y0) / rows;
  const sides = b.lod === 0 ? 8 : 5;
  for (let row = 0; row < rows; row += 1) {
    const y = y0 + pitch * (row + 0.5 + shift);
    let spans = [[-length / 2 - ends, length / 2 + ends]];
    for (const o of openings) {
      if (y < o.y - radius * 0.5 || y > o.y + o.h + radius * 0.5) continue;
      const cut = [o.x - o.w / 2 - 0.1, o.x + o.w / 2 + 0.1];
      spans = spans.flatMap(([from, to]) => (cut[1] <= from || cut[0] >= to ? [[from, to]] : [[from, cut[0]], [cut[1], to]])).filter(([from, to]) => to - from > 0.08);
    }
    const r = radius * (b.lod === 0 ? b.rng.range(0.94, 1.06) : 1);
    const tint = vary(b, 0.86, 0.12);
    for (const [from, to] of spans) {
      b.surface(material, sides, 1, (i, j) => {
        const a = (i / sides) * Math.PI * 2;
        return [j ? from : to, y + Math.sin(a) * r, z - 0.03 + Math.cos(a) * r];
      }, { wrapU: true, tint, uv: (i, j, p) => [(i / sides) * 1.05, p[0]] });
      for (const [x, sign] of [[to, 1], [from, -1]]) {
        const ring = [];
        for (let i = 0; i < sides; i += 1) {
          const a = (i / sides) * Math.PI * 2 * -sign;
          ring.push([x, y + Math.sin(a) * r, z - 0.03 + Math.cos(a) * r]);
        }
        b.face('M_Planks', ring, { normal: [sign, 0, 0], tint: shade(0.95) });
      }
    }
  }
}

// Ragged snow along the ridge of a gable roof.
export function ridgeSnow(b, { length, halfSpan, rise, eaveY, cover = 0.45 }) {
  if (b.lod >= 2) return;
  const run = Math.hypot(halfSpan, rise);
  const steps = b.lod === 0 ? Math.max(12, Math.round(length * 4)) : 8;
  for (const turn of [0, Math.PI]) {
    const phase = b.rng.range(0, 6);
    const edge = Array.from({ length: steps + 1 }, (_, i) => {
      const x = (i / steps) * length;
      return cover * (0.62 + 0.2 * Math.sin(x * 1.25 + phase) + 0.12 * Math.sin(x * 2.9 + phase * 2) + b.rng.jitter(0.05));
    });
    b.withMatrix(slopeMatrix(halfSpan, eaveY, Math.atan2(rise, halfSpan), turn), () => {
      b.surface('M_Snow', steps, 2, (i, j) => [
        -length / 2 - 0.03 + ((length + 0.06) * i) / steps,
        lerp(run * (1 - edge[i]), run + 0.05, [0, 0.12, 1][j]),
        [0.045, 0.11, 0.15][j],
      ], { tint: shade(1) });
    });
  }
}

// Crossed verge boards with carved heads above each gable.
function crossedHeads(b, { x, ridgeY, pitch, reach = 1 }) {
  if (b.lod >= 2) return;
  const c = Math.cos(pitch);
  const s = Math.sin(pitch);
  for (const side of [-1, 1]) {
    for (const turn of [-1, 1]) {
      const tip = [x * side, ridgeY + reach * s, turn * reach * c];
      beam(b, 'M_Timber', [x * side + turn * 0.03, ridgeY - 0.7 * s, -turn * 0.7 * c], tip, 0.24, 0.08, { facing: [1, 0, 0] });
      beam(b, 'M_Timber', [tip[0], tip[1] - 0.05, tip[2]], [tip[0], tip[1] + 0.12, tip[2] + turn * 0.42], 0.2, 0.1, { facing: [1, 0, 0], bevel: 0.03 });
    }
  }
}

export function varkhenHall(b, { w, d, h = 2.5, floors = 1, base = 0.75, pitch = 56, doors = [], gate = null, chimneys = [], tier = null, lit = 0.25, snow = 0.42, windows = {} }) {
  const angle = (pitch * Math.PI) / 180;
  const tan = Math.tan(angle);
  const spec = { w: 0.62, h: 0.72, pitch: 2.5, sill: 0.95, ...windows };
  eachSide(b, w, d, (length, z) => {
    for (let row = 0; row < 2; row += 1) {
      const height = (base + 0.35) / 2;
      stoneCourse(b, { from: -length / 2 - 0.22, to: length / 2 + 0.22, y: -0.35 + row * height, height, z: z + 0.26 - row * 0.05, depth: 0.42, block: [0.55, 1.2] });
    }
  });
  const top = base + h * floors;
  const gable = (tan * d) / 2;
  eachSide(b, w, d, (length, z, side) => {
    const isGable = side === 'left' || side === 'right';
    for (let storey = 0; storey < floors; storey += 1) {
      const y = base + h * storey;
      const list = planWall(b, { side, length, y, storey, doors, gate, windows: spec });
      logWall(b, { length, y0: y, y1: y + h, openings: list, z, shift: isGable ? 0.5 : 0 });
      fillOpenings(b, list, { z: z + 0.12, reveal: 0.24, style: 'timber', lit, panes: [2, 2] });
      if (storey > 0) box(b, 'M_Timber', [length + 0.5, 0.2, 0.2], [0, y, z + 0.14], { grain: 'x', skip: ['-z'] });
    }
    if (isGable) {
      const attic = { x: 0, y: top + gable * 0.22, w: 0.5, h: 0.65, arch: null };
      wallPanel(b, 'M_Planks', [[-length / 2, top], [length / 2, top], [0, top + gable]], b.lod < 2 ? [attic] : [], { z: z + 0.05, tint: shade(0.72) });
      if (b.lod < 2) {
        windowUnit(b, attic, { z: z + 0.05, panes: [1, 2], lit: b.rng.chance(0.4) });
        for (const y of [top + 0.1, top + gable * 0.62]) {
          const half = ((top + gable - y) / tan) * 0.98;
          box(b, 'M_Timber', [half * 2, 0.2, 0.12], [0, y, z + 0.1], { grain: 'x', skip: ['-z'] });
        }
      }
    }
  });
  const overhang = 0.62;
  const halfSpan = d / 2 + overhang;
  const rise = tan * halfSpan;
  const lift = 0.14 / Math.cos(angle);
  const eaveY = top - tan * overhang + lift;
  const length = w + 1.2;
  gableRoof(b, { material: 'M_AUR_RoofTile', length, halfSpan, rise, eaveY, thickness: 0.14, step: 1 });
  crossedHeads(b, { x: length / 2 + 0.05, ridgeY: eaveY + rise, pitch: angle, reach: 0.95 });
  if (snow > 0) ridgeSnow(b, { length, halfSpan, rise, eaveY, cover: snow });
  for (const c of chimneys) chimney(b, { x: c.x, z: c.z ?? 0, y0: base, y1: eaveY + rise + (c.above ?? 0.7), w: c.w ?? 0.85, d: c.d ?? 0.75 });
  if (tier) {
    const y0 = eaveY + rise * 0.5;
    const y1 = eaveY + rise + tier.h;
    eachSide(b, tier.w, tier.d, (side, z, name) => {
      logWall(b, { length: side, y0, y1, z, ends: 0.2, radius: 0.14, shift: name === 'left' || name === 'right' ? 0.5 : 0 });
      if (name === 'left' || name === 'right') wallPanel(b, 'M_Planks', [[-side / 2, y1], [side / 2, y1], [0, y1 + (tan * side) / 2]], [], { z: z + 0.04, tint: shade(0.72) });
      else if (b.lod < 2) for (const x of [-0.3, 0, 0.3]) windowUnit(b, { x: x * side, y: y1 - 0.75, w: 0.4, h: 0.5, arch: null }, { z: z + 0.13, reveal: 0.02, panes: [1, 1], lit: true });
    });
    const span = tier.d / 2 + 0.45;
    const upper = { length: tier.w + 0.9, halfSpan: span, rise: tan * span, eaveY: y1 - tan * 0.45 + lift };
    gableRoof(b, { material: 'M_AUR_RoofTile', ...upper });
    crossedHeads(b, { x: upper.length / 2 + 0.05, ridgeY: upper.eaveY + upper.rise, pitch: angle, reach: 1.1 });
    if (snow > 0) ridgeSnow(b, { ...upper, cover: snow });
  }
  b.collider([w + 0.3, top, d + 0.3], [0, top / 2, 0]);
  b.collider([w, rise * 0.55, d * 0.6], [0, top + rise * 0.27, 0]);
  return { front: d / 2 + 0.1, eave: top, ridge: eaveY + rise, base };
}

// ---- Thalmor ---------------------------------------------------------------
export function thalmorHouse(b, { w, d, h = 2.7, floors = 2, base = 0.35, pitch = 27, doors = [], gate = null, chimneys = [], terrace = null, balcony = false, stairs = false, lit = 0.25, stoneGround = true }) {
  eachSide(b, w, d, (length, z) => stoneCourse(b, { from: -length / 2 - 0.12, to: length / 2 + 0.12, y: -0.35, height: base + 0.35, z: z + 0.12, depth: 0.3 }));
  const top = base + h * floors;
  eachSide(b, w, d, (length, z, side) => {
    for (let storey = 0; storey < floors; storey += 1) {
      const y = base + h * storey;
      const ground = storey === 0;
      const windows = ground ? { w: 0.72, h: 1.15, arch: 'round', doorArch: 'round', pitch: 2.3 } : { w: 0.78, h: 1.2, pitch: 2.1, sill: 0.8 };
      const list = planWall(b, { side, length, y, storey, doors, gate, windows });
      wallPanel(b, ground && stoneGround ? 'M_AUR_StoneRubble' : 'M_AUR_Plaster', rectangle(length, y, y + h), holes(list), { z, reveal: 0.24 });
      fillOpenings(b, list, { z, reveal: 0.24, style: ground ? 'stone' : 'timber', shutters: !ground, lit });
      if (!ground && b.lod < 2) box(b, 'M_AUR_StoneBlock', [length + 0.18, 0.15, 0.17], [0, y, z + 0.02], { grain: 'x', skip: ['-z'] });
    }
  });
  if (b.lod < 2) for (const sx of [-1, 1]) for (const sz of [-1, 1]) quoins(b, { x: (sx * w) / 2, z: (sz * d) / 2, sx, sz, y0: base, y1: top });
  const eaves = 0.62;
  const rise = Math.tan((pitch * Math.PI) / 180) * (Math.min(w, d) / 2 + eaves);
  const wide = Math.max(w, d) + eaves * 2;
  const deep = Math.min(w, d) + eaves * 2;
  b.at({ ry: w >= d ? 0 : Math.PI / 2 }, () => hipRoof(b, { material: 'M_AUR_RoofTile', width: wide, depth: deep, rise, eaveY: top + 0.02 }));
  if (b.lod === 0) {
    eachSide(b, w, d, (length, z) => {
      const count = Math.round(length / 0.55);
      for (let i = 0; i <= count; i += 1) box(b, 'M_Timber', [0.1, 0.14, 0.5], [-length / 2 + (length * i) / count, top - 0.08, z + 0.24], { grain: 'z', bevel: 0.01, skip: ['-z'] });
    });
  }
  if (balcony) {
    const y = base + h;
    const length = w * 0.62;
    box(b, 'M_Planks', [length, 0.1, 1.15], [0, y + 0.02, d / 2 + 0.57], { grain: 'x', tint: shade(0.9) });
    if (b.lod < 2) {
      const count = Math.round(length / 1.1);
      for (let i = 0; i <= count; i += 1) {
        const x = -length / 2 + 0.08 + ((length - 0.16) * i) / count;
        beam(b, 'M_Timber', [x, y - 0.75, d / 2 + 0.03], [x, y - 0.05, d / 2 + 0.95], 0.12, 0.12, { facing: [1, 0, 0] });
        box(b, 'M_Timber', [0.09, 1, 0.09], [x, y + 0.55, d / 2 + 1.07]);
      }
      for (const dy of [0.5, 1.03]) box(b, 'M_Timber', [length, 0.07, 0.09], [0, y + dy, d / 2 + 1.07], { grain: 'x' });
    }
  }
  if (stairs) {
    const steps = b.lod === 2 ? 1 : 9;
    for (let i = 0; i < steps; i += 1) {
      const height = ((base + h) * (steps - i)) / steps;
      const run = (d * 0.86) / steps;
      box(b, 'M_AUR_StoneBlock', [1.05, height + 0.3, run + 0.01], [-w / 2 - 0.52, height / 2 - 0.15, -d * 0.43 + run * (i + 0.5)], { grain: 'x', skip: ['-y'], tint: vary(b, 0.95, 0.05) });
    }
  }
  if (terrace) {
    const side = terrace.side ?? 1;
    const height = terrace.h ?? h + base;
    b.at({ x: side * (w / 2 + terrace.w / 2 - 0.05), z: terrace.z ?? 0 }, () => {
      eachSide(b, terrace.w, terrace.d, (length, z, name) => {
        const open = terrace.arch && name === 'front' ? [{ kind: 'arch', x: 0, y: 0.1, w: terrace.w * 0.62, h: height * 0.78, arch: 'round' }] : [];
        wallPanel(b, 'M_AUR_Plaster', rectangle(length, -0.35, height + 0.55), open, { z, reveal: 0.4 });
        for (const o of open) polygonFace(b, 'M_Dark', [[o.x - o.w / 2, o.y], [o.x + o.w / 2, o.y], [o.x + o.w / 2, o.y + o.h], [o.x - o.w / 2, o.y + o.h]], z - 0.4, shade(1));
        box(b, 'M_AUR_StoneBlock', [length + 0.16, 0.12, 0.34], [0, height + 0.6, z - 0.08], { grain: 'x', bevel: 0.03 });
      });
      box(b, 'M_Cobble', [terrace.w - 0.1, 0.1, terrace.d - 0.1], [0, height, 0], { bevel: 0, skip: ['-y'] });
      if (terrace.pergola && b.lod < 2) {
        for (const x of [-1, 1]) for (const z of [-1, 1]) box(b, 'M_Timber', [0.12, 2.1, 0.12], [x * (terrace.w / 2 - 0.2), height + 1.1, z * (terrace.d / 2 - 0.2)]);
        const n = 6;
        for (let i = 0; i < n; i += 1) box(b, 'M_Timber', [terrace.w + 0.3, 0.09, 0.09], [0, height + 2.2, -terrace.d / 2 + 0.25 + ((terrace.d - 0.5) * i) / (n - 1)], { grain: 'x' });
        sail(b, { w: terrace.w, d: terrace.d - 0.4, y: height + 2.28, sag: 0.22 });
      }
    });
  }
  for (const c of chimneys) chimney(b, { x: c.x, z: c.z ?? 0, y0: top, y1: top + rise + (c.above ?? 0.4), w: 0.62, d: 0.56 });
  b.collider([w, top, d], [0, top / 2, 0]);
  b.collider([w * 0.7, rise * 0.7, d * 0.6], [0, top + rise * 0.35, 0]);
  return { front: d / 2, eave: top, ridge: top + rise, base };
}

// Cream cloth hung between its corners, seen from above and below.
export function sail(b, { w, d, y, sag = 0.25, drop = 0, tint = [0.93, 0.88, 0.74] }) {
  const n = b.lod === 0 ? 8 : 3;
  for (const sign of [1, -1]) {
    b.surface('M_Cloth', n, n, (i, j) => {
      const u = (sign > 0 ? i : n - i) / n;
      const v = j / n;
      return [(u - 0.5) * w, y - sag * 4 * u * (1 - u) * 0.5 - sag * Math.sin(v * Math.PI) * 0.5 - drop * (1 - v) - (sign < 0 ? 0.015 : 0), (0.5 - v) * d];
    }, { tint, uv: (i, j, p) => [p[0], p[2]] });
  }
}

// ---- Eldraeth --------------------------------------------------------------
// Roof bent like the hull of a boat: concave slopes, rising ends, narrowing plan.
export function sweptShape({ length, halfSpan, eaveY, rise, lift = 0.8, narrow = 0.3 }) {
  const half = (s) => halfSpan * (1 - narrow * Math.abs(s) ** 3);
  const height = (s, t) => eaveY + rise * (0.34 * t + 0.66 * t ** 2.1) + lift * Math.abs(s) ** 2.6 * (0.45 + 0.55 * t);
  return {
    point: (s, t) => [(s * length * (1 + 0.07 * t * Math.abs(s))) / 2, height(s, t), half(s) * (1 - t)],
    y: (x, z) => {
      const s = Math.min(Math.max((x * 2) / length, -1), 1);
      return height(s, 1 - Math.min(Math.abs(z) / half(s), 1));
    },
  };
}

export function sweptRoof(b, shape, { material = 'M_ELD_Leaf', thickness = 0.16 } = {}) {
  const nu = [18, 9, 4][b.lod];
  const nv = [9, 5, 2][b.lod];
  const drop = ([x, y, z], by) => [x, y - by, z];
  for (const turn of [0, Math.PI]) {
    b.at({ ry: turn }, () => {
      const top = (i, j) => shape.point((i / nu) * 2 - 1, j / nv);
      b.surface(material, nu, nv, top, { uv: (i, j, p) => [p[0], (j / nv) * 1.25 * Math.hypot(p[1] - shape.point(0, 0)[1], shape.point(0, 0)[2])], tint: (i, j) => shade(0.82 + 0.16 * (j / nv)) });
      b.surface('M_ELD_Wood', nu, nv, (i, j) => drop(top(nu - i, j), thickness), { uv: (i, j, p) => [p[2], p[0]], tint: shade(0.5) });
      b.surface('M_ELD_Wood', nu, 1, (i, j) => drop(top(i, 0), j ? -0.02 : thickness + 0.03), { uv: (i, j, p) => [j * 0.2, p[0]], tint: shade(0.92) });
      for (const end of [nu, 0]) {
        b.surface('M_ELD_Wood', nv, 1, (k, j) => drop(top(end, end ? k : nv - k), j ? -0.03 : thickness + 0.06), { uv: (k, j, p) => [j * 0.2, p[2]], tint: shade(0.92) });
      }
    });
  }
  // Ridge pole with upturned, curled ends.
  const steps = b.lod === 0 ? 14 : 6;
  const path = [];
  for (let i = 0; i <= steps; i += 1) {
    const s = (i / steps) * 2 - 1;
    const [x, y] = shape.point(s, 1);
    path.push({ p: new Vector3(x, y + 0.03, 0), r: 0.12 });
  }
  const tips = (from, to) => {
    const dir = from.p.clone().sub(to.p).normalize();
    return [0.45, 0.85, 1.1].map((t, i) => ({ p: from.p.clone().addScaledVector(dir, t).add(new Vector3(0, [0.12, 0.42, 0.85][i], 0)), r: [0.1, 0.07, 0.025][i] }));
  };
  const full = [...tips(path[0], path[1]).reverse(), ...path, ...tips(path[steps], path[steps - 1])];
  tube(b, 'M_ELD_Wood', full, b.lod === 0 ? 7 : 4, shade(0.95));
}

// Slender trunk that forks under the eave.
export function treePost(b, { x, z, y1, y0 = -0.2, r = 0.16, spread = 0.6, turn = 0, forks = 2 }) {
  const sides = [7, 5, 3][b.lod];
  b.at({ x, z, ry: turn }, () => {
    const mid = lerp(y0, y1, 0.62);
    tube(b, 'M_ELD_Wood', [{ p: new Vector3(0, y0, 0), r: r * 1.7 }, { p: new Vector3(0, y0 + 0.45, 0), r }, { p: new Vector3(0, mid, 0), r: r * 0.8 }, { p: new Vector3(0, y1, 0), r: r * 0.62 }], sides, shade(0.9));
    if (b.lod >= 2) return;
    for (let i = 0; i < forks; i += 1) {
      const side = forks === 1 ? 1 : i * 2 - 1;
      tube(b, 'M_ELD_Wood', [
        { p: new Vector3(0, mid - 0.1, 0), r: r * 0.66 },
        { p: new Vector3(side * spread * 0.32, lerp(mid, y1, 0.42), 0.03), r: r * 0.52 },
        { p: new Vector3(side * spread * 0.72, lerp(mid, y1, 0.78), 0.05), r: r * 0.42 },
        { p: new Vector3(side * spread, y1 + 0.02, 0.05), r: r * 0.34 },
      ], sides, shade(0.92));
    }
  });
}

export function lantern(b, { x, y, z, size = 0.2 }) {
  b.at({ x, y, z }, () => {
    lathe(b, 'M_Aether', [[0, -size], [size * 0.72, -size * 0.2], [size * 0.5, size * 0.6], [0, size * 0.9]], { segments: b.lod === 0 ? 8 : 4, tint: shade(1) });
    if (b.lod < 2) lathe(b, 'M_Gold', [[size * 0.6, size * 0.45], [size * 0.66, size * 0.66], [0, size * 1.25]], { segments: 8, tint: shade(1) });
  });
}

export function eldraethHall(b, { w, d, h = 2.9, base = 0.35, rise = null, lift = 0.75, doors = [], gate = null, chimneys = [], lit = 0.35, porch = false, floors = 1 }) {
  eachSide(b, w, d, (length, z) => stoneCourse(b, { from: -length / 2 - 0.25, to: length / 2 + 0.25, y: -0.35, height: base + 0.35, z: z + 0.25, depth: 0.45, block: [0.4, 0.8] }));
  const eave = base + h * floors;
  const up = rise ?? d * 0.78;
  const overhang = 0.8;
  const shape = sweptShape({ length: w + 2.1, halfSpan: d / 2 + overhang, eaveY: eave - 0.3, rise: up, lift });
  eachSide(b, w, d, (length, z, side) => {
    const isGable = side === 'left' || side === 'right';
    const outer = (x) => (isGable ? shape.y(z, x) : shape.y(x, z)) - 0.2;
    const outline = [[-length / 2, base - 0.1], [length / 2, base - 0.1]];
    const steps = b.lod === 2 ? 4 : 10;
    for (let i = 0; i <= steps; i += 1) {
      const x = length / 2 - (length * i) / steps;
      outline.push([x, outer(x)]);
    }
    const list = [];
    for (let storey = 0; storey < floors; storey += 1) list.push(...planWall(b, { side, length, y: base + h * storey, storey, doors, gate, windows: { w: 0.72, h: 1.7, arch: 'pointed', doorArch: 'pointed', pitch: 1.75, sill: 0.7 } }));
    wallPanel(b, 'M_ELD_Wood', outline, holes(list), { z, reveal: 0.18, tint: shade(0.98) });
    fillOpenings(b, list, { z, reveal: 0.18, style: 'elven', lit, panes: [2, 3] });
    if (b.lod < 2) {
      for (const o of holes(list)) archBand(b, o, z);
      box(b, 'M_ELD_Wood', [length, 0.14, 0.12], [0, base + 0.05, z + 0.03], { grain: 'x', skip: ['-z'], tint: shade(0.7) });
    }
    if (!isGable) {
      const bays = Math.max(2, Math.round(length / 2.6));
      for (let i = 0; i <= bays; i += 1) {
        const x = -length / 2 + (length * i) / bays;
        if (list.some((o) => o.kind !== 'window' && Math.abs(o.x - x) < o.w / 2 + 0.2)) continue;
        treePost(b, { x, z: z + 0.16, y1: outer(x) + 0.02, spread: 0.7, r: 0.13 });
      }
    }
  });
  sweptRoof(b, shape);
  if (porch) {
    for (const x of [-1.15, 1.15]) treePost(b, { x, z: d / 2 + 1.5, y1: eave - 0.15, r: 0.12, spread: 0.6 });
    const small = sweptShape({ length: 3.6, halfSpan: 1.25, eaveY: eave - 0.3, rise: 1.5, lift: 0.35 });
    b.at({ z: d / 2 + 0.75, ry: Math.PI / 2 }, () => sweptRoof(b, small));
    if (b.lod < 2) for (const x of [-1.15, 1.15]) lantern(b, { x, y: eave - 0.75, z: d / 2 + 1.62, size: 0.17 });
  }
  for (const c of chimneys) {
    tube(b, 'M_AUR_StoneBlock', [[0, 0.32], [eave, 0.3], [shape.y(c.x, c.z ?? 0) + 0.5, 0.24], [shape.y(c.x, c.z ?? 0) + 1, 0.3]].map(([y, r]) => ({ p: new Vector3(c.x, y, c.z ?? 0), r })), [9, 6, 4][b.lod], shade(0.85));
  }
  b.collider([w, eave, d], [0, eave / 2, 0]);
  b.collider([w, up * 0.5, d * 0.55], [0, eave + up * 0.25, 0]);
  return { front: d / 2, eave, ridge: shape.y(0, 0), base, shape };
}

// Bent wooden band around a pointed opening.
function archBand(b, o, z) {
  const spring = o.y + o.h - (Math.sqrt(3) / 2) * o.w;
  for (const side of [-1, 1]) {
    const path = [{ p: new Vector3(o.x + side * (o.w / 2 + 0.05), o.y - 0.05, z + 0.03), r: 0.055 }, { p: new Vector3(o.x + side * (o.w / 2 + 0.05), spring, z + 0.03), r: 0.05 }];
    for (const t of [0.35, 0.7, 1]) {
      const a = Math.acos(0.5) * t;
      path.push({ p: new Vector3(o.x + side * (Math.cos(a) * (o.w + 0.05) - o.w / 2), spring + Math.sin(a) * (o.w + 0.05), z + 0.03), r: 0.05 });
    }
    tube(b, 'M_ELD_Wood', path, b.lod === 0 ? 5 : 3, shade(0.72));
  }
  if (b.lod === 0) box(b, 'M_Gold', [0.09, 0.16, 0.07], [o.x, o.y + o.h + 0.12, z + 0.04], { bevel: 0.03, tint: shade(1) });
}

// Bell-shaped roof of revolution with a finial.
export function bellRoof(b, { radius, y, rise, material = 'M_ELD_Leaf', finial = true, thickness = 0.16 }) {
  const nu = [20, 12, 8][b.lod];
  const nv = [10, 5, 3][b.lod];
  const at = (i, j, by = 0) => {
    const t = j / nv;
    const r = radius * (0.72 * (1 - t) ** 2 + 0.28 * (1 - t)) + 0.02;
    const a = (i / nu) * Math.PI * 2 + t * 0.5;
    return [Math.sin(a) * r, y + rise * (0.3 * t + 0.7 * t ** 1.35) - by, Math.cos(a) * r];
  };
  b.surface(material, nu, nv, (i, j) => at(i, j), { wrapU: true, uv: (i, j) => [(i / nu) * Math.round((radius * 6.28) / 2.4) * 2.4, (j / nv) * rise * 1.15], tint: (i, j) => shade(0.82 + 0.16 * (j / nv)) });
  b.surface('M_ELD_Wood', nu, 1, (i, j) => (j ? at(i, 0) : at(i, 0, thickness)), { wrapU: true, tint: shade(0.9), uv: (i, j) => [j * 0.2, i * 0.4] });
  b.surface('M_ELD_Wood', nu, 2, (i, j) => {
    const p = at(nu - i, 0, thickness);
    const k = 1 - j / 2;
    return [p[0] * k, p[1] + (1 - k) * 0.3, p[2] * k];
  }, { wrapU: true, tint: shade(0.5), uv: (i, j, p) => [p[0], p[2]] });
  if (finial && b.lod < 2) lathe(b, 'M_Gold', [[0.02, y + rise - 0.1], [0.12, y + rise + 0.05], [0.04, y + rise + 0.3], [0.09, y + rise + 0.42], [0, y + rise + 0.95]], { segments: 8, tint: shade(1) });
}

// Round house of ten bent wall panels.
export function eldraethRound(b, { radius, h = 2.7, base = 0.35, rise = 3, door = true, lit = 0.4, sides = 10, overhang = 0.85, floors = 1, stone = false }) {
  const facet = 2 * radius * Math.tan(Math.PI / sides);
  lathe(b, 'M_AUR_StoneRubble', [[radius + 0.42, -0.4], [radius + 0.34, base], [radius - 0.1, base]], { segments: b.lod === 2 ? 8 : 20 });
  const top = base + h * floors;
  around(sides, (a, i) => b.at({ ry: a }, () => {
    const list = [];
    for (let storey = 0; storey < floors; storey += 1) {
      const y = base + h * storey;
      if (i === 0 && storey === 0 && door) list.push({ kind: 'door', x: 0, y, w: Math.min(1.05, facet * 0.62), h: 2.15, arch: 'pointed' });
      else if ((i + storey) % 2 === 0) list.push({ kind: 'window', x: 0, y: y + 0.65, w: Math.min(0.68, facet * 0.45), h: 1.45, arch: 'pointed' });
    }
    wallPanel(b, stone ? 'M_AUR_StoneRubble' : 'M_ELD_Wood', rectangle(facet, base - 0.05, top), list, { z: radius, reveal: 0.16, tint: shade(0.98) });
    fillOpenings(b, list, { z: radius, reveal: 0.16, style: 'elven', lit });
    if (b.lod < 2) for (const o of list) archBand(b, o, radius);
    b.at({ ry: Math.PI / sides }, () => treePost(b, { x: 0, z: radius / Math.cos(Math.PI / sides) + 0.04, y1: top + 0.1, r: 0.1, spread: 0.45 }));
  }));
  bellRoof(b, { radius: radius + overhang, y: top - 0.18, rise });
  b.collider([radius * 1.8, top, radius * 1.8], [0, top / 2, 0]);
  return { front: radius, eave: top, ridge: top + rise, base };
}

// ---- Drakhmar --------------------------------------------------------------
// Storey with walls leaning inwards; returns the size at its top.
export function leaningStorey(b, { w, d, y0, y1, lean = 0.13, material = 'M_AUR_StoneWall', plan = () => [], fill = {}, reveal = 0.32, draw }) {
  const height = (y1 - y0) / Math.cos(lean);
  const inset = Math.tan(lean) * (y1 - y0);
  eachSide(b, w, d, (length, z, side) => {
    b.at({ y: y0, z, rx: -lean }, () => {
      const list = plan(side, length, height);
      wallPanel(b, material, [[-length / 2, 0], [length / 2, 0], [length / 2 - inset, height], [-length / 2 + inset, height]], holes(list), { z: 0, reveal });
      fillOpenings(b, list, { z: 0, reveal, style: 'stone', lit: 0.6, panes: [2, 2], ...fill });
      if (draw) draw(side, length, height, inset, list);
    });
  });
  return { w: w - inset * 2, d: d - inset * 2, y: y1 };
}

// Row of raised lozenges and bars, the sign of dwarven masons.
function runeBand(b, length, y, z) {
  if (b.lod > 0) return;
  const count = Math.max(2, Math.round(length / 0.9));
  for (let i = 0; i < count; i += 1) {
    const x = -length / 2 + (length * (i + 0.5)) / count;
    b.at({ x, y, z, rz: Math.PI / 4 }, () => box(b, 'M_AUR_StoneBlock', [0.27, 0.27, 0.07], [0, 0, 0], { bevel: 0.03, skip: ['-z'] }));
    box(b, 'M_Gold', [0.07, 0.07, 0.05], [x, y, z + 0.05], { bevel: 0.015, tint: shade(0.9) });
  }
}

export function stoneCornice(b, { w, d, y, reach = 0.24, height = 0.36, dentils = true }) {
  eachSide(b, w, d, (length, z) => {
    box(b, 'M_AUR_StoneBlock', [length + reach * 2, height, reach + 0.4], [0, y + height / 2, z + reach / 2 - 0.2], { grain: 'x', bevel: 0.05, tint: vary(b, 0.95, 0.04) });
    if (!dentils || b.lod > 0) return;
    const count = Math.round(length / 0.62);
    for (let i = 0; i < count; i += 1) box(b, 'M_AUR_StoneBlock', [0.3, 0.26, 0.26], [-length / 2 + (length * (i + 0.5)) / count, y - 0.12, z + 0.06], { bevel: 0.03, skip: ['-z', '+y'] });
  });
}

export function drakhmarHall(b, { w, d, h = 3.1, floors = 1, lean = 0.12, doors = [], gate = null, chimneys = [], pylons = true, roof = 'metal', pitch = 24, lit = 0.6 }) {
  eachSide(b, w, d, (length, z) => stoneCourse(b, { from: -length / 2 - 0.25, to: length / 2 + 0.25, y: -0.4, height: 0.65, z: z + 0.24, depth: 0.5, block: [0.9, 1.7] }));
  const base = 0.25;
  let size = { w, d, y: base };
  for (let storey = 0; storey < floors; storey += 1) {
    const from = size;
    size = leaningStorey(b, {
      w: from.w, d: from.d, y0: from.y, y1: from.y + h, lean,
      fill: { lit },
      plan: (side, length) => planWall(b, { side, length: length - (pylons ? 1.6 : 0.4), y: 0, storey, doors, gate, windows: { w: 0.55, h: 0.85, arch: 'chamfer', doorArch: 'chamfer', pitch: 2.2, sill: 1.25 } }),
      draw: (side, length, height, inset) => runeBand(b, length - inset * 2 - 1.6, height - 0.38, 0.02),
    });
    stoneCornice(b, { w: size.w, d: size.d, y: size.y - 0.05, dentils: storey === floors - 1 });
    size.y += 0.28;
  }
  if (pylons) {
    for (const sx of [-1, 1]) {
      for (const sz of [-1, 1]) {
        const x = sx * (w / 2 - 0.28);
        const z = sz * (d / 2 - 0.28);
        frustum(b, 'M_AUR_StoneWall', { x, z, w: 1.35, d: 1.35, y0: -0.4, y1: size.y + 0.55, top: 0.7 });
        if (b.lod < 2) {
          box(b, 'M_AUR_StoneBlock', [1.12, 0.24, 1.12], [x, size.y + 0.62, z], { bevel: 0.05 });
          frustum(b, 'M_AUR_RoofTile', { x, z, w: 0.95, d: 0.95, y0: size.y + 0.74, y1: size.y + 1.2, top: 0.25 });
        }
      }
    }
  }
  let ridge = size.y;
  if (roof === 'metal') {
    const wide = size.w + 0.3;
    const deep = size.d + 0.3;
    const rise = (Math.tan((pitch * Math.PI) / 180) * Math.min(wide, deep)) / 2;
    b.at({ ry: wide >= deep ? 0 : Math.PI / 2 }, () => hipRoof(b, { material: 'M_AUR_RoofTile', width: Math.max(wide, deep), depth: Math.min(wide, deep), rise, eaveY: size.y - 0.02, step: 3, soffit: false }));
    ridge += rise;
  } else {
    box(b, 'M_AUR_StoneBlock', [size.w - 0.1, 0.12, size.d - 0.1], [0, size.y - 0.06, 0], { bevel: 0 });
  }
  for (const c of chimneys) {
    const y1 = ridge + (c.above ?? 0.9);
    frustum(b, 'M_AUR_StoneWall', { x: c.x, z: c.z ?? 0, w: 1.3, d: 1.3, y0: size.y - 1, y1, top: 0.72, cap: false });
    box(b, 'M_Iron', [1.08, 0.2, 1.08], [c.x, y1 - 0.02, c.z ?? 0], { bevel: 0.03 });
    box(b, 'M_WarmLight', [0.62, 0.04, 0.62], [c.x, y1 + 0.09, c.z ?? 0], { bevel: 0, tint: shade(1) });
  }
  b.collider([w, size.y, d], [0, size.y / 2, 0]);
  return { front: d / 2, eave: size.y, ridge, base, top: size };
}
