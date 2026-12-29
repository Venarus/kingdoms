// Every building the player can raise, in the manner of Varkhen, Thalmor, Eldraeth and Drakhmar.
// Asset ids differ from the Aurenhold ones only in the people's code, so the game can exchange them.
import { Vector3 } from 'three';
import { around, banner, chimney, lathe, ringParapet, spireFinial } from '../../src/geometry/castle.js';
import { hangingSign, leanToRoof } from '../../src/geometry/house.js';
import { rock, tube } from '../../src/geometry/nature.js';
import { beam, box, openingPath, polygonFace, ring, shade, vary, voussoirs, wallPanel, windowUnit } from '../../src/geometry/parts.js';
import {
  bellRoof, drakhmarHall, eachSide, eldraethHall, eldraethRound, frustum, lantern, leaningStorey, logWall, PALETTES, ridgeSnow, sail, stoneCornice, thalmorHouse, treePost, varkhenHall,
} from '../../src/geometry/peoples.js';
import { gableRoof, hipRoof, spireRoof } from '../../src/geometry/roofs.js';
import { barrel, crate, firewood } from '../props/village.js';
import { bigDoors, log, logPile, sack } from './aurenhold_work.js';

const small = [22000, 9000, 2600];
const medium = [34000, 14000, 3800];
const large = [52000, 22000, 5600];
const NAMES = { VAR: 'Varkhen', THA: 'Thalmor', ELD: 'Eldraeth', DRA: 'Drakhmar' };

const each = (list, draw) => list.forEach((item, i) => draw(...item, i));

// ---- shared pieces, shaped by the people ------------------------------------
// Open shed: high edge at z = 0, falling towards +Z.
function shed(b, code, { length, depth, yHigh, yLow, back = false }) {
  if (code === 'THA') {
    const n = b.lod === 0 ? 8 : 3;
    for (const sign of [1, -1]) {
      b.surface('M_Cloth', n, 4, (i, j) => {
        const u = (sign > 0 ? i : n - i) / n;
        const t = 1 - j / 4;
        return [(u - 0.5) * length, yLow + (yHigh - yLow) * (1 - t) - Math.sin(u * Math.PI) * Math.sin(t * Math.PI) * 0.22 - (sign < 0 ? 0.015 : 0), t * depth];
      }, { tint: (i) => (Math.floor(i / 2) % 2 ? [0.94, 0.9, 0.78] : [0.24, 0.55, 0.58]), uv: (i, j, p) => [p[0], p[2]] });
    }
  } else {
    leanToRoof(b, { material: 'M_AUR_RoofTile', length, depth, yHigh, yLow });
  }
  each([[-1, 0.12, yHigh], [1, 0.12, yHigh], [-1, depth - 0.25, yLow], [1, depth - 0.25, yLow]], (side, z, top) => {
    const x = side * (length / 2 - 0.2);
    if (code === 'ELD') treePost(b, { x, z, y1: top - 0.04, r: 0.1, spread: 0.4, forks: b.lod < 2 ? 2 : 0 });
    else if (code === 'VAR') b.at({ x, z }, () => lathe(b, 'M_VAR_Log', [[0.17, -0.2], [0.15, top - 0.05]], { segments: [8, 6, 4][b.lod] }));
    else if (code === 'DRA') frustum(b, 'M_AUR_StoneWall', { x, z, w: 0.55, d: 0.55, y0: -0.2, y1: top - 0.02, top: 0.62 });
    else box(b, 'M_Timber', [0.13, top + 0.15, 0.13], [x, top / 2 - 0.05, z]);
  });
  if (back) wallPanel(b, 'M_Planks', [[-length / 2 + 0.1, -0.2], [length / 2 - 0.1, -0.2], [length / 2 - 0.1, yHigh - 0.12], [-length / 2 + 0.1, yHigh - 0.12]], [], { z: 0.03 });
}

function anvil(b, { x, z }) {
  b.at({ x, z }, () => {
    lathe(b, 'M_Bark', [[0.27, -0.05], [0.24, 0.6], [0, 0.6]], { segments: b.lod === 0 ? 10 : 6 });
    box(b, 'M_Iron', [0.2, 0.12, 0.34], [0, 0.66, 0], { bevel: 0.02 });
    box(b, 'M_Iron', [0.2, 0.15, 0.62], [0, 0.8, 0], { bevel: 0.03, grain: 'z' });
  });
}

const MOUTH = { VAR: null, THA: 'round', ELD: 'pointed', DRA: 'chamfer' };

function fireMouth(b, code, { x = 0, y, z, w, h }) {
  const mouth = { x, y, w, h, arch: MOUTH[code] };
  polygonFace(b, 'M_WarmLight', openingPath(b, mouth), z + 0.02, shade(1));
  if (mouth.arch) voussoirs(b, mouth, { z, band: 0.2, depth: 0.12, count: code === 'DRA' ? 9 : undefined });
  else {
    box(b, 'M_AUR_StoneBlock', [w + 0.6, 0.28, 0.3], [x, y + h + 0.14, z + 0.05], { grain: 'x', bevel: 0.04 });
    for (const side of [-1, 1]) box(b, 'M_AUR_StoneBlock', [0.26, h, 0.26], [x + side * (w / 2 + 0.13), y + h / 2, z + 0.04], { bevel: 0.04 });
  }
}

function oven(b, code, { x, z }) {
  const n = b.lod === 0 ? 16 : 8;
  b.at({ x, z }, () => {
    if (code === 'THA') {
      lathe(b, 'M_AUR_StoneRubble', [[1.15, -0.3], [1.15, 0.85]], { segments: n });
      lathe(b, 'M_AUR_Plaster', [[1.2, 0.85], [1.12, 1.35], [0.85, 1.85], [0.45, 2.15], [0, 2.25]], { segments: n });
      box(b, 'M_AUR_StoneRubble', [1.3, 1, 0.5], [0, 0.45, 1.05], { bevel: 0.04 });
      fireMouth(b, code, { y: 0.95, z: 1.2, w: 0.75, h: 0.55 });
      box(b, 'M_AUR_Plaster', [1.15, 0.9, 0.35], [0, 1.3, 1], { bevel: 0.05 });
    } else if (code === 'ELD') {
      lathe(b, 'M_AUR_StoneRubble', [[1.05, -0.3], [0.95, 0.8], [1.1, 1.3], [0.85, 1.9], [0.4, 2.5], [0.22, 3.4], [0.3, 3.7]], { segments: n });
      box(b, 'M_AUR_StoneRubble', [1.1, 1.4, 0.5], [0, 0.5, 0.95], { bevel: 0.05 });
      fireMouth(b, code, { y: 0.55, z: 1.2, w: 0.6, h: 0.75 });
    } else if (code === 'DRA') {
      frustum(b, 'M_AUR_StoneWall', { w: 2.4, d: 2.4, y0: -0.3, y1: 2, top: 0.72 });
      frustum(b, 'M_AUR_StoneWall', { w: 1.1, d: 1.1, y0: 2, y1: 4, top: 0.75, cap: false });
      box(b, 'M_Iron', [1, 0.16, 1], [0, 3.95, 0], { bevel: 0.03 });
      box(b, 'M_AUR_StoneBlock', [1.6, 1.7, 0.4], [0, 0.6, 1.05], { bevel: 0.05 });
      fireMouth(b, code, { y: 0.6, z: 1.25, w: 0.8, h: 0.6 });
    } else {
      box(b, 'M_AUR_StoneRubble', [2.1, 2.1, 2.1], [0, 0.75, 0], { bevel: 0.06 });
      frustum(b, 'M_AUR_StoneRubble', { w: 2, d: 2, y0: 1.8, y1: 3.4, top: 0.4 });
      chimney(b, { x: 0, z: 0, y0: 3.2, y1: 4.9, w: 0.75, d: 0.7 });
      fireMouth(b, code, { y: 0.6, z: 1.06, w: 0.85, h: 0.55 });
    }
  });
}

// Lifting gear at the origin, load hanging over -X.
function crane(b, code) {
  const rope = (x, z, y0, y1) => box(b, code === 'DRA' ? 'M_Iron' : 'M_Straw', [0.05, y1 - y0, 0.05], [x, (y0 + y1) / 2, z], { bevel: 0 });
  if (code === 'VAR') {
    for (const side of [-1, 1]) beam(b, 'M_Timber', [1.2, 0, side * 1.1], [-0.75, 4.7, side * 0.08], 0.2, 0.2, { facing: [0, 0, 1] });
    beam(b, 'M_Timber', [2.5, 0, 0], [-0.75, 4.6, 0], 0.07, 0.07);
    b.at({ x: 0.75, y: 1.05, rx: Math.PI / 2 }, () => lathe(b, 'M_VAR_Log', [[0, -0.95], [0.2, -0.95], [0.2, 0.95], [0, 0.95]], { segments: 8 }));
    rope(-0.8, 0, 1.5, 4.6);
    box(b, 'M_AUR_StoneBlock', [1, 0.7, 0.8], [-0.8, 1.15, 0], { bevel: 0.05 });
  } else if (code === 'THA') {
    lathe(b, 'M_Timber', [[0.2, -0.3], [0.13, 6.2]], { segments: 8 });
    beam(b, 'M_Timber', [0, 1.4, 0], [-2.7, 5.3, 0], 0.16, 0.16);
    beam(b, 'M_Straw', [0, 6.1, 0], [-2.7, 5.3, 0], 0.045, 0.045);
    for (const side of [-1, 1]) beam(b, 'M_Straw', [0, 6, 0], [1.9, 0, side * 1.5], 0.04, 0.04);
    rope(-2.6, 0, 1.6, 5.2);
    box(b, 'M_AUR_StoneBlock', [1.1, 0.6, 0.7], [-2.6, 1.3, 0], { bevel: 0.04 });
  } else if (code === 'ELD') {
    const path = [[0, -0.2, 0.26], [0.35, 1.6, 0.2], [0.2, 3.4, 0.17], [-0.7, 4.7, 0.13], [-2, 5.1, 0.09], [-2.8, 4.6, 0.05]].map(([x, y, r]) => ({ p: new Vector3(x, y, 0), r }));
    tube(b, 'M_ELD_Wood', path, [9, 6, 4][b.lod], shade(0.9));
    tube(b, 'M_ELD_Wood', [{ p: new Vector3(0.9, -0.1, 0), r: 0.14 }, { p: new Vector3(0.45, 1.8, 0), r: 0.08 }], 6, shade(0.85));
    rope(-2.3, 0, 1.6, 5);
    box(b, 'M_AUR_StoneBlock', [0.9, 0.6, 0.65], [-2.3, 1.3, 0], { bevel: 0.06 });
    lantern(b, { x: -0.5, y: 4.15, z: 0, size: 0.16 });
  } else {
    for (const x of [-2.6, 0.9]) {
      for (const side of [-1, 1]) beam(b, 'M_Iron', [x, -0.1, side * 1.25], [x, 4.4, side * 0.55], 0.22, 0.2, { facing: [1, 0, 0] });
      box(b, 'M_Iron', [0.26, 0.26, 1.6], [x, 4.4, 0], { grain: 'z' });
    }
    box(b, 'M_Iron', [4.4, 0.32, 0.3], [-0.85, 4.65, 0], { grain: 'x', bevel: 0.03 });
    for (const x of [-1.9, -1.5]) b.at({ x, y: 4.95, rx: Math.PI / 2 }, () => lathe(b, 'M_Iron', [[0, -0.22], [0.22, -0.22], [0.22, 0.22], [0, 0.22]], { segments: 10 }));
    rope(-1.7, 0, 1.7, 4.5);
    box(b, 'M_AUR_StoneBlock', [1.3, 0.8, 0.9], [-1.7, 1.3, 0], { bevel: 0.05 });
  }
}

// Entrance of a mine at z = 0, dark inside.
function portal(b, code) {
  polygonFace(b, 'M_Dark', [[-1.1, 0], [1.1, 0], [1.1, 2.3], [-1.1, 2.3]], 0.05, shade(1));
  if (code === 'VAR') {
    for (const z of [0.2, 1.1, 2]) {
      for (const side of [-1, 1]) b.at({ x: side * 1.2, z, rz: side * 0.07 }, () => lathe(b, 'M_VAR_Log', [[0.2, -0.2], [0.18, 2.6]], { segments: [9, 6, 4][b.lod] }));
      b.at({ y: 2.7, z, rz: Math.PI / 2 }, () => lathe(b, 'M_VAR_Log', [[0, -1.65], [0.19, -1.65], [0.19, 1.65], [0, 1.65]], { segments: [9, 6, 4][b.lod] }));
    }
    b.at({ y: 2.95, z: 1.1 }, () => {
      const roof = { length: 2.7, halfSpan: 1.75, rise: 1.7, eaveY: 0 };
      b.at({ ry: Math.PI / 2 }, () => {
        gableRoof(b, { material: 'M_AUR_RoofTile', ...roof });
        ridgeSnow(b, roof);
      });
    });
  } else if (code === 'THA') {
    const mouth = { x: 0, y: 0, w: 2.1, h: 2.5, arch: 'round' };
    wallPanel(b, 'M_AUR_Plaster', [[-2.3, -0.2], [2.3, -0.2], [2.3, 3.6], [-2.3, 3.6]], [mouth], { z: 1, reveal: 0.9 });
    voussoirs(b, mouth, { z: 1, band: 0.32, depth: 0.14 });
    box(b, 'M_AUR_StoneBlock', [4.9, 0.24, 1.2], [0, 3.65, 0.5], { grain: 'x', bevel: 0.04 });
    for (const side of [-1, 1]) b.at({ ry: (side * Math.PI) / 2 }, () => wallPanel(b, 'M_AUR_Plaster', [[side > 0 ? -1 : 0, -0.2], [side > 0 ? 0 : 1, -0.2], [side > 0 ? 0 : 1, 3.6], [side > 0 ? -1 : 0, 3.6]], [], { z: 2.3 }));
  } else if (code === 'ELD') {
    const arch = (z, w, h, r) => {
      for (const side of [-1, 1]) {
        const path = [[1.25, -0.3, 1.8], [1.2, 0.8, 1.1], [1.05, 1.8, 0.9], [0.55, 2.7, 0.75], [-0.12, 3.25, 0.5]].map(([x, y, k]) => ({ p: new Vector3(side * x * w, y * h, z), r: r * k }));
        tube(b, 'M_ELD_Wood', path, [8, 5, 3][b.lod], shade(0.85));
      }
    };
    arch(1.9, 1.05, 1.05, 0.2);
    arch(1.1, 1, 0.98, 0.17);
    arch(0.3, 0.95, 0.92, 0.16);
    for (const side of [-1, 1]) {
      lantern(b, { x: side * 0.95, y: 1.9, z: 2, size: 0.16 });
      for (let i = 0; i < 4; i += 1) b.at({ x: side * (1.75 + b.rng.range(0, 0.5)), z: 1.2 + i * 0.3, rz: b.rng.jitter(0.4), rx: b.rng.jitter(0.4) }, () => lathe(b, 'M_Aether', [[0.09, -0.1], [0.11, 0.35], [0, 0.35 + b.rng.range(0.2, 0.5)]], { segments: 5, tint: shade(1) }));
    }
  } else {
    const door = { x: 0, y: 0, w: 2.2, h: 2.7, arch: 'chamfer' };
    b.at({ z: 1.4 }, () => {
      wallPanel(b, 'M_AUR_StoneWall', [[-2.6, -0.3], [2.6, -0.3], [2.1, 4.4], [-2.1, 4.4]], [door], { z: 0, reveal: 1.2 });
      voussoirs(b, door, { z: 0, band: 0.4, depth: 0.2, count: 9 });
      box(b, 'M_AUR_StoneBlock', [4.6, 0.4, 0.8], [0, 4.5, -0.1], { grain: 'x', bevel: 0.06 });
      for (const side of [-1, 1]) frustum(b, 'M_AUR_StoneWall', { x: side * 2.5, z: -0.2, w: 1.2, d: 1.4, y0: -0.4, y1: 5, top: 0.66 });
      b.at({ y: 3.6, z: 0.05, rz: Math.PI / 4 }, () => box(b, 'M_Gold', [0.5, 0.5, 0.08], [0, 0, 0], { bevel: 0.05, tint: shade(1) }));
    });
  }
  for (const side of [-1, 1]) box(b, 'M_Iron', [0.07, 0.08, 4], [side * 0.42, 0.1, 2.1], { grain: 'z' });
  for (let i = 0; i < 6; i += 1) box(b, 'M_Planks', [1.25, 0.09, 0.18], [0, 0.03, 0.3 + i * 0.66], { grain: 'x' });
  b.at({ z: 3.2, y: 0.14 }, () => {
    box(b, 'M_Planks', [0.95, 0.6, 1.3], [0, 0.6, 0], { grain: 'z', tint: shade(0.8) });
    for (const z of [-0.45, 0.45]) for (const side of [-1, 1]) b.at({ x: side * 0.42, y: 0.18, z, rz: -Math.PI / 2 }, () => lathe(b, 'M_Iron', [[0, -0.05], [0.2, -0.05], [0.2, 0.05], [0, 0.05]], { segments: 8 }));
    for (let i = 0; i < 6; i += 1) box(b, 'M_Rock', [0.3, 0.24, 0.3], [b.rng.jitter(0.28), 0.95 + b.rng.jitter(0.05), b.rng.jitter(0.42)], { bevel: 0.06, tint: [0.62, 0.45, 0.38] });
  });
}

export const ROCK = { VAR: [0.42, 0.5, 0.62], THA: [1, 0.97, 0.9], ELD: [0.62, 0.74, 0.5], DRA: [0.13, 0.12, 0.125] };

function outcrop(b, code, list) {
  for (const [x, z, size, seed] of list) b.at({ x, z }, () => rock(b, { size, seed, cuts: 18, sink: 0.13, roughness: 0.06, tint: ROCK[code] }));
  b.colliders.length = 0;
}

// Sails turning at the origin around Z.
function sails(b, { arms, reach, draw }) {
  b.at({ rx: Math.PI / 2 }, () => lathe(b, 'M_Timber', [[0.22, -1], [0.22, 0.75], [0.34, 0.8], [0.34, 1.15], [0, 1.25]], { segments: 10 }));
  for (let i = 0; i < arms; i += 1) b.at({ z: 0.98, rz: (i / arms) * Math.PI * 2 + 0.3 }, () => draw(reach, i));
}

// ---- one hall per people for the plain buildings ----------------------------
function hall(b, code, o) {
  if (code === 'VAR') return varkhenHall(b, { h: 2.4, ...o, ...o.VAR });
  if (code === 'THA') return thalmorHouse(b, { floors: 1, ...o, ...o.THA });
  if (code === 'ELD') return eldraethHall(b, { ...o, ...o.ELD });
  return drakhmarHall(b, { ...o, ...o.DRA });
}

export function varkhenTower(b, { w = 4.4, h = 8, roof = 5.2 } = {}) {
  eachSide(b, w, w, (length, z, side) => {
    const openings = [{ kind: 'window', x: 0, y: h * 0.52, w: 0.5, h: 1, arch: null }];
    if (side === 'front') openings.push({ kind: 'door', x: 0, y: 0.35, w: 1.15, h: 2.1, arch: null });
    wallPanel(b, 'M_AUR_StoneWall', [[-length / 2, -0.4], [length / 2, -0.4], [length / 2, h], [-length / 2, h]], openings, { z, reveal: 0.35 });
    for (const o of openings) if (o.kind === 'window') windowUnit(b, o, { z, reveal: 0.35, style: 'stone', panes: [1, 2], lit: side !== 'back' });
    if (side === 'front') box(b, 'M_Planks', [1.15, 2.1, 0.08], [0, 1.4, z - 0.25], { tint: shade(0.7) });
    box(b, 'M_AUR_StoneBlock', [length + 0.5, 0.9, 0.35], [0, 0.05, z + 0.12], { bevel: 0.05, grain: 'x' });
  });
  const loft = w + 1.5;
  eachSide(b, loft, loft, (length, z, side) => {
    if (b.lod < 2) for (let i = 0; i < 4; i += 1) beam(b, 'M_Timber', [(i / 3 - 0.5) * (w - 0.4), h - 1.1, w / 2], [(i / 3 - 0.5) * (w - 0.4), h - 0.1, z - 0.05], 0.2, 0.2, { facing: [1, 0, 0] });
    const slots = [-0.27, 0, 0.27].map((x) => ({ x: x * loft, y: h + 1.1, w: 0.5, h: 0.7, arch: null }));
    logWall(b, { length, y0: h + 0.1, y1: h + 2.1, z, ends: 0.25, shift: side === 'left' || side === 'right' ? 0.5 : 0, openings: slots });
  });
  box(b, 'M_Planks', [loft + 0.2, 0.2, loft + 0.2], [0, h, 0], { grain: 'x', tint: shade(0.7) });
  const eave = loft + 1.3;
  hipRoof(b, { material: 'M_AUR_RoofTile', width: eave, depth: eave - 0.01, rise: roof, eaveY: h + 2 });
  if (b.lod < 2) lathe(b, 'M_Snow', [[eave * 0.2, h + 2.05 + roof * 0.73], [eave * 0.16, h + 2 + roof * 0.78], [0.06, h + 2.1 + roof]], { segments: 4, from: Math.PI / 4, tint: shade(1) });
  b.collider([w, h + 2, w], [0, h / 2 + 1, 0]);
}

const KINDS = [
  ['House_Small_A', 'cottage', small, (b, code) => {
    if (code === 'ELD') eldraethRound(b, { radius: 2.35, rise: 3.1 });
    else if (code === 'THA') {
      b.at({ x: -0.75 }, () => thalmorHouse(b, { w: 4, d: 4.4, floors: 1, h: 2.6, doors: [{ x: 0.5 }], chimneys: [{ x: -0.9, z: -0.6 }], stoneGround: false, terrace: { w: 1.9, d: 3.4, h: 2.2, pergola: true } }));
    } else hall(b, code, { w: 5, d: 4.2, doors: [{ x: -0.7, h: 1.85 }], chimneys: [{ x: 1.4, z: -0.5 }], VAR: { h: 2.05 }, DRA: { h: 2.6, pylons: false, w: 5.4, d: 4.6 } });
    if (code !== 'ELD') b.at({ x: 1.7, z: 2.95 }, () => firewood(b, { length: 1.2, height: 0.7 }));
    else lantern(b, { x: 1.05, y: 2.2, z: 2.75, size: 0.17 });
  }],
  ['House_Medium_A', 'townhouse', medium, (b, code) => {
    if (code === 'ELD') {
      eldraethRound(b, { radius: 2.7, rise: 3.6, floors: 2, h: 2.6 });
      b.at({ x: 2.3, z: -0.6 }, () => eldraethRound(b, { radius: 1.35, rise: 2.2, h: 2.5, door: false, sides: 8, overhang: 0.5 }));
    } else {
      hall(b, code, {
        w: 6.2, d: 5.2, floors: 2, doors: [{ x: 1.3 }], chimneys: [{ x: -1.7, z: -0.7 }],
        THA: { balcony: true, stairs: true, w: 5.4 }, VAR: { h: 2.2, w: 5.8, d: 4.8 }, DRA: { h: 2.6, w: 6.4, d: 5.6 },
      });
    }
  }],
  ['Warehouse_A', 'warehouse', large, (b, code) => {
    const h = code === 'DRA' ? 4 : 3.7;
    const body = hall(b, code, {
      w: 11, d: 7, gate: { w: 3.2, h: 3.1 }, chimneys: [],
      VAR: { h: 3.4, base: 0.55, w: 10.2, d: 6.4 }, THA: { h, floors: 1, w: 10.6, terrace: null, pitch: 30 }, ELD: { h: 3.6, d: 6.2, w: 10 }, DRA: { h, w: 11.6, d: 7.6 },
    });
    bigDoors(b, { z: body.front + 0.1, w: 2.9, h: 2.75, y: 0.1, open: 0.7 });
    b.at({ x: -3.6, z: body.front + 0.85 }, () => crate(b, 0.95));
    b.at({ x: -4.6, z: body.front + 0.95, ry: 0.3 }, () => crate(b, 0.75));
    each([[3.1, 0.75], [3.9, 0.85], [3.5, 1.4]], (x, z) => b.at({ x, z: body.front + z }, () => barrel(b)));
    each([[4.7, 0.7], [2.45, 0.6]], (x, z) => sack(b, { x, z: body.front + z, s: 0.55 }));
    if (code === 'THA') {
      box(b, 'M_Planks', [11, 0.16, 1.9], [0, 0.06, body.front + 1], { grain: 'x', tint: shade(0.92) });
      b.at({ x: 5.4, z: body.front + 0.6, scale: 0.72 }, () => crane(b, 'THA'));
    }
  }],
  ['Barn_A', 'farm barn', medium, (b, code) => {
    const body = hall(b, code, {
      w: 10, d: 6.4, gate: { w: 3, h: 2.6 }, lit: 0.05,
      VAR: { h: 2.7, base: 0.45, d: 5.8 }, THA: { h: 3, w: 8.4, terrace: { w: 3, d: 5, h: 2.7, pergola: true }, pitch: 24 }, ELD: { h: 2.8, w: 9, d: 5.4, lift: 1.1 }, DRA: { h: 3.1, d: 6.8, roof: 'terrace', w: 10.6 },
    });
    bigDoors(b, { z: body.front + 0.08, w: 2.7, h: 2.35, y: 0.1, open: 0.9 });
    if (code === 'DRA') {
      // Flat roof under soil: dwarves farm in terraces.
      box(b, 'M_Soil', [body.top.w - 0.9, 0.3, body.top.d - 0.9], [0, body.eave + 0.12, 0], { bevel: 0.04 });
      for (let i = 0; i < (b.lod === 2 ? 3 : 7); i += 1) box(b, 'M_Straw', [body.top.w - 1.4, 0.45, 0.3], [0, body.eave + 0.42, -body.top.d / 2 + 0.95 + (i * (body.top.d - 1.9)) / (b.lod === 2 ? 2 : 6)], { grain: 'y', bevel: 0.1, tint: vary(b, 0.9, 0.08) });
    }
    each([[-3.3, 1.2], [-4.4, 0.8]], (x, z) => b.at({ x, z: body.front + z }, () => {
      lathe(b, 'M_Straw', [[0.62, 0], [0.78, 0.6], [0.6, 1.15], [0, 1.6]], { segments: [12, 8, 5][b.lod] });
    }));
    each([[2.6, 0.7], [3.1, 1], [3.6, 0.7]], (x, z) => sack(b, { x, z: body.front + z, s: 0.5 }));
  }],
  ['Bakery_A', 'bakery', medium, (b, code) => {
    b.at({ x: -1 }, () => {
      if (code === 'ELD') eldraethRound(b, { radius: 2.55, rise: 3.3, h: 2.7 });
      else hall(b, code, { w: 5.4, d: 5, doors: [{ x: -1.1 }], lit: 0.5, VAR: { h: 2.5 }, THA: { h: 2.9 }, DRA: { h: 2.9, pylons: false } });
    });
    oven(b, code, { x: 3, z: 0.1 });
    each([[1.4, 3], [1.9, 2.8]], (x, z) => sack(b, { x, z }));
    b.at({ x: 3.2, z: 2.6 }, () => firewood(b, { length: 1.5, height: 0.8 }));
    hangingSign(b, { x: 0.6, y: 2.7, z: code === 'ELD' ? 2.5 : 2.6 });
  }],
  ['Woodcutter_A', 'woodcutter yard', medium, (b, code) => {
    b.at({ x: -2, z: -1 }, () => {
      if (code === 'ELD') eldraethRound(b, { radius: 1.65, rise: 2.5, h: 2.3, sides: 8, overhang: 0.6 });
      else hall(b, code, { w: 3.6, d: 3.4, doors: [{ x: 0.3, h: 1.85, w: 0.95 }], VAR: { h: 2, base: 0.4 }, THA: { h: 2.4, stoneGround: false }, DRA: { h: 2.4, pylons: false } });
    });
    b.at({ x: 1.9, z: -2.7 }, () => {
      shed(b, code, { length: 3.6, depth: 2.7, yHigh: 2.9, yLow: 2.1, back: code !== 'THA' });
      b.at({ z: 0.8 }, () => firewood(b, { length: 2.9, height: 1.4 }));
    });
    logPile(b, { x: 1.9, z: 2, length: 3.3, rows: 3, radius: 0.21 });
    for (const x of [-3.2, -2.3]) for (const s of [-1, 1]) beam(b, 'M_Timber', [x, 0, 2.4 + s * 0.4], [x, 0.95, 2.4 - s * 0.3], 0.09, 0.09, { facing: [1, 0, 0] });
    log(b, { x: -2.75, y: 0.82, z: 2.4, length: 1.8, radius: 0.14 });
    b.at({ x: -1.1, z: 2.5 }, () => {
      lathe(b, 'M_Bark', [[0.36, -0.05], [0.3, 0.5]], { segments: 9 });
      lathe(b, 'M_Planks', [[0.3, 0.5], [0, 0.5]], { segments: 9 });
    });
  }],
  ['Quarry_A', 'quarry', medium, (b, code) => {
    const seed = { VAR: 120, THA: 240, ELD: 360, DRA: 480 }[code];
    outcrop(b, code, [[-2.4, -2.9, [4.6, 4.8, 3.2], seed + 1], [1.1, -3.2, [4.4, 3.6, 2.9], seed + 2], [3.5, -1.7, [2.7, 2.8, 3], seed + 3]]);
    each([[-3.1, 0.35, 1.5, 1.3, 0.9], [-1.8, 0.35, 1.7, 1.2, 0.9], [-2.4, 1.05, 1.6, 1.3, 0.85], [-3, 0.3, 3, 1, 0.8], [0.5, 0.3, -0.8, 1.3, 0.8]], (x, y, z, w, d) => box(b, 'M_AUR_StoneBlock', [w, 0.68, d], [x, y, z], { bevel: 0.04, grain: 'x', tint: vary(b, 0.92, 0.07) }));
    b.at({ x: 2.3, z: 1.6 }, () => crane(b, code));
    b.collider([9, 3, 4], [0, 1.5, -2.5]);
  }],
  ['IronMine_A', 'iron mine', medium, (b, code) => {
    const seed = { VAR: 520, THA: 640, ELD: 760, DRA: 880 }[code];
    outcrop(b, code, [[0, -1.7, [8.8, 6.6, 5.4], seed + 1], [-3.4, -0.2, [4.2, 4.4, 3.8], seed + 2], [3.5, -0.7, [3.7, 3.8, 4], seed + 3]]);
    b.at({ z: 0.75 }, () => portal(b, code));
    each([[2.8, 3], [3.3, 2.5], [2.5, 3.5]], (x, z) => box(b, 'M_Rock', [0.7, 0.55, 0.6], [x, 0.2, z], { bevel: 0.13, tint: [0.62, 0.45, 0.38] }));
    b.collider([8.4, 4, 5], [0, 2, -1.4]);
  }],
  ['Smelter_A', 'smelter', medium, (b, code) => {
    const seg = b.lod === 0 ? 14 : 8;
    b.at({ x: -1.6, z: -0.5 }, () => {
      if (code === 'VAR') {
        for (const [x, s] of [[-0.75, 1], [1, 0.82]]) {
          b.at({ x, scale: s }, () => {
            lathe(b, 'M_AUR_StoneRubble', [[1.05, -0.3], [1.05, 1.2], [0.75, 2.6], [0.85, 2.75], [0.5, 2.75]], { segments: seg });
            box(b, 'M_AUR_StoneBlock', [1.2, 1.25, 0.4], [0, 0.45, 0.9], { bevel: 0.05 });
            fireMouth(b, code, { y: 0.15, z: 1.1, w: 0.6, h: 0.6 });
          });
        }
        const roof = { length: 4.6, halfSpan: 2, rise: 2.3, eaveY: 3.1 };
        each([[-2, -1.4], [2.1, -1.4], [-2, 1.4], [2.1, 1.4]], (x, z) => b.at({ x, z }, () => lathe(b, 'M_VAR_Log', [[0.16, -0.2], [0.14, 3.5]], { segments: 7 })));
        for (const s of [-1.35, 1.35]) b.at({ y: 3.5, z: s, rz: Math.PI / 2 }, () => lathe(b, 'M_VAR_Log', [[0, -2.3], [0.14, -2.3], [0.14, 2.3], [0, 2.3]], { segments: 7 }));
        gableRoof(b, { material: 'M_AUR_RoofTile', ...roof });
        ridgeSnow(b, roof);
      } else if (code === 'THA') {
        lathe(b, 'M_AUR_StoneRubble', [[1.75, -0.3], [1.7, 0.7]], { segments: seg });
        lathe(b, 'M_AUR_Plaster', [[1.7, 0.7], [1.65, 1.6], [1.35, 2.5], [0.8, 3.1], [0.55, 3.3], [0.45, 5.2], [0.58, 5.3], [0.5, 5.5]], { segments: seg });
        lathe(b, 'M_AUR_StoneBlock', [[0.6, 3.2], [0.72, 3.3], [0.68, 3.45], [0.52, 3.5]], { segments: seg });
        box(b, 'M_AUR_StoneRubble', [1.7, 1.5, 0.5], [0, 0.6, 1.5], { bevel: 0.04 });
        fireMouth(b, code, { y: 0.2, z: 1.76, w: 0.95, h: 0.95 });
      } else if (code === 'ELD') {
        lathe(b, 'M_AUR_StoneRubble', [[1.4, -0.3], [1.1, 0.9], [1.25, 1.9], [0.95, 3.1], [0.5, 4.3], [0.42, 5], [0.62, 5.3]], { segments: seg });
        around(5, (a) => b.at({ ry: a + 0.3 }, () => treePost(b, { x: 0, z: 1.75, y1: 3.4, r: 0.1, spread: 0.5 })));
        bellRoof(b, { radius: 2.35, y: 3.3, rise: 1.7, finial: false });
        around(5, (a) => b.at({ ry: a + 0.9 }, () => lantern(b, { x: 0, y: 2.5, z: 1.5, size: 0.13 })));
        box(b, 'M_AUR_StoneRubble', [1.2, 1.5, 0.5], [0, 0.55, 1.1], { bevel: 0.05 });
        fireMouth(b, code, { y: 0.15, z: 1.36, w: 0.7, h: 0.95 });
      } else {
        const low = leaningStorey(b, { w: 3.9, d: 3.9, y0: -0.2, y1: 2.6, lean: 0.16 });
        stoneCornice(b, { w: low.w, d: low.d, y: 2.5, height: 0.3 });
        leaningStorey(b, { w: 2.6, d: 2.6, y0: 2.75, y1: 5.4, lean: 0.13 });
        box(b, 'M_Iron', [2.15, 0.3, 2.15], [0, 5.4, 0], { bevel: 0.05 });
        box(b, 'M_Lava', [1.4, 0.05, 1.4], [0, 5.57, 0], { bevel: 0, tint: shade(1) });
        box(b, 'M_AUR_StoneBlock', [2.2, 2.1, 0.7], [0, 0.85, 1.75], { bevel: 0.06 });
        fireMouth(b, code, { y: 0.2, z: 2.1, w: 1.1, h: 1.15 });
        box(b, 'M_Lava', [0.34, 0.05, 1.5], [0, 0.07, 2.9], { bevel: 0, tint: shade(1) });
        for (const side of [-1, 1]) box(b, 'M_AUR_StoneBlock', [0.2, 0.2, 1.6], [side * 0.3, 0.07, 2.9], { grain: 'z', bevel: 0.03 });
      }
    });
    b.at({ x: 2.2, z: -2.9 }, () => {
      shed(b, code, { length: 3.4, depth: 3.1, yHigh: 3.2, yLow: 2.2, back: true });
      for (let i = 0; i < 9; i += 1) box(b, 'M_Iron', [0.7, 0.12, 0.2], [-0.7 + (i % 3) * 0.05, 0.1 + Math.floor(i / 3) * 0.13, 0.9 + (i % 3) * 0.24], { grain: 'x', bevel: 0.025, tint: shade(1) });
      b.at({ x: 0.8, z: 1.2 }, () => crate(b, 0.75));
    });
    lathe(b, 'M_Dark', [[0.95, -0.05], [0.7, 0.35], [0.25, 0.62], [0, 0.66]].map(([r, y]) => [r, y]), { segments: b.lod === 0 ? 11 : 6, tint: shade(1) });
    b.at({ x: 2.3, z: 2.3 }, () => firewood(b, { length: 1.9, height: 0.9 }));
    b.collider([3.2, 4.6, 3.2], [-1.6, 2.3, -0.6]);
  }],
  ['Blacksmith_A', 'smithy', medium, (b, code) => {
    b.at({ x: -2 }, () => {
      if (code === 'ELD') eldraethRound(b, { radius: 2.3, rise: 3, h: 2.7 });
      else hall(b, code, { w: 4.8, d: 4.6, doors: [{ x: 0.6 }], VAR: { h: 2.4 }, THA: { h: 2.8 }, DRA: { h: 2.9, pylons: false, w: 5, d: 5 } });
    });
    b.at({ x: 2.6, z: -2.6 }, () => shed(b, code, { length: 4, depth: 4.9, yHigh: 3.5, yLow: 2.4 }));
    box(b, 'M_Cobble', [3.9, 0.4, 5], [2.6, -0.14, -0.1], { bevel: 0.03, skip: ['-y'], tint: shade(0.85) });
    b.at({ x: 2.6, z: -1.6 }, () => {
      if (code === 'DRA') frustum(b, 'M_AUR_StoneWall', { w: 2, d: 1.7, y0: 0, y1: 5.2, top: 0.5 });
      else if (code === 'ELD' || code === 'THA') lathe(b, code === 'THA' ? 'M_AUR_Plaster' : 'M_AUR_StoneRubble', [[0.95, 0], [0.9, 1.7], [0.42, 2.7], [0.36, 5], [0.48, 5.15]], { segments: b.lod === 0 ? 12 : 7 });
      else chimney(b, { x: 0, z: 0, y0: 0, y1: 5.4, w: 1.6, d: 1.3 });
      box(b, 'M_AUR_StoneBlock', [1.5, 0.9, 1], [0, 0.5, 1.1], { bevel: 0.05 });
      box(b, 'M_Dark', [1.3, 0.06, 0.8], [0, 0.94, 1.1], { bevel: 0, tint: shade(1) });
      box(b, 'M_WarmLight', [1.1, 0.05, 0.62], [0, 0.97, 1.1], { bevel: 0, tint: shade(1) });
    });
    anvil(b, { x: 2.3, z: 1.1 });
    b.at({ x: 3.9, z: 1.5 }, () => barrel(b));
    hangingSign(b, { x: -3.5, y: 2.8, z: code === 'ELD' ? 1.7 : 2.4, material: 'M_Iron' });
    b.collider([3.6, 2.4, 5], [2.6, 1.2, 0]);
  }],
  ['Barracks_A', 'barracks', large, (b, code) => {
    const body = hall(b, code, {
      w: 12, d: 6.6, doors: [{ x: 0, w: 1.7, h: 2.5 }], chimneys: [{ x: 4, z: -1 }, { x: -4, z: -1 }],
      VAR: { h: 3, base: 1.1, pitch: 54, tier: { w: 4.6, d: 2.6, h: 0.7 } }, THA: { floors: 2, h: 2.8, w: 9.6, stairs: false, terrace: { w: 3, d: 5.6, h: 3.1, arch: true } },
      ELD: { h: 3.5, d: 6, w: 11, lift: 1.4, porch: true, chimneys: [] }, DRA: { h: 3.9, w: 12.4, d: 7.2 },
    });
    const y = code === 'VAR' ? 3.7 : code === 'ELD' ? 3.3 : code === 'DRA' ? 3.6 : 5.1;
    for (const x of [-2.7, 2.7]) banner(b, { x, y, z: body.front + (code === 'DRA' ? -0.2 : 0.26), width: 0.85, height: 1.8 });
    b.at({ x: 4.5, z: body.front + 0.95 }, () => {
      for (const x of [-0.9, 0.9]) box(b, 'M_Timber', [0.1, 1.3, 0.1], [x, 0.65, 0]);
      for (const yy of [0.45, 1.15]) box(b, 'M_Timber', [1.9, 0.09, 0.09], [0, yy, 0.05], { grain: 'x' });
      for (let i = 0; i < 5; i += 1) {
        const x = -0.7 + i * 0.35;
        beam(b, 'M_Planks', [x, 0, 0.35], [x, 2.05, -0.02], 0.045, 0.045);
        box(b, 'M_Iron', [0.09, 0.32, 0.03], [x, 2.15, -0.04], { bevel: 0.012 });
      }
    });
    b.at({ x: -4.3, z: body.front + 1 }, () => {
      box(b, 'M_Planks', [0.17, 1.9, 0.17], [0, 0.9, 0]);
      box(b, 'M_Planks', [1.3, 0.13, 0.13], [0, 1.35, 0], { grain: 'x' });
      lathe(b, 'M_Straw', [[0.2, 0.75], [0.3, 1.1], [0.27, 1.5], [0.1, 1.6]], { segments: 9 });
    });
  }],
  ['Windmill_A', 'mill', large, (b, code) => {
    const seg = [18, 12, 8][b.lod];
    if (code === 'VAR') {
      // Post mill: the whole timber house turns on a trestle.
      outcrop(b, code, [[0, 0, [5.4, 1.5, 5.2], 77]]);
      for (let i = 0; i < 4; i += 1) b.at({ ry: (i * Math.PI) / 2 + Math.PI / 4 }, () => beam(b, 'M_Timber', [0, 0.2, 2.5], [0, 3.2, 0.25], 0.3, 0.3, { facing: [1, 0, 0] }));
      lathe(b, 'M_VAR_Log', [[0.4, 0.3], [0.36, 3.6]], { segments: 10 });
      b.at({ y: 3.2 }, () => {
        box(b, 'M_Timber', [3.3, 0.3, 3.9], [0, 0, 0], { grain: 'z' });
        eachSide(b, 3, 3.6, (length, z, side) => {
          logWall(b, { length, y0: 0.15, y1: 4, z, radius: 0.15, ends: 0.18, shift: side === 'left' || side === 'right' ? 0.5 : 0 });
          if (side === 'front' || side === 'back') wallPanel(b, 'M_Planks', [[-length / 2, 4], [length / 2, 4], [0, 6.2]], [], { z: z + 0.03, tint: shade(0.72) });
          if (side !== 'front' && b.lod < 2) windowUnit(b, { x: 0, y: 1.9, w: 0.55, h: 0.7, arch: null }, { z: z + 0.16, reveal: 0.03, panes: [2, 2] });
        });
        const roof = { length: 4.5, halfSpan: 2, rise: 2.95, eaveY: 3.55 };
        b.at({ ry: Math.PI / 2 }, () => {
          gableRoof(b, { material: 'M_AUR_RoofTile', ...roof });
          ridgeSnow(b, roof);
        });
        for (let i = 0; i < 9; i += 1) box(b, 'M_Planks', [0.95, 0.07, 0.3], [0, -0.1 - i * 0.36, -2 - i * 0.24], { grain: 'x' });
      });
      b.at({ y: 6.3, z: 1.85, rx: -0.07 }, () => sails(b, {
        arms: 4, reach: 4.9, draw: (reach) => {
          box(b, 'M_Timber', [0.17, reach, 0.14], [0, reach / 2, 0]);
          for (let k = 0; k <= 10; k += 1) box(b, 'M_Planks', [1.5, 0.06, 0.05], [0, 0.9 + (k * (reach - 1)) / 10, 0.09], { grain: 'x', bevel: 0.01 });
          for (const x of [-0.72, 0.72]) box(b, 'M_Planks', [0.06, reach - 0.9, 0.05], [x, (reach + 0.9) / 2, 0.1]);
        },
      }));
      b.collider([3.6, 9, 4.2], [0, 4.5, 0]);
    } else if (code === 'THA') {
      lathe(b, 'M_AUR_StoneRubble', [[2.85, -0.4], [2.75, 1]], { segments: seg });
      lathe(b, 'M_AUR_Plaster', [[2.7, 1], [2.45, 6.4], [2.6, 6.5], [2.6, 6.7]], { segments: seg });
      spireRoof(b, { material: 'M_AUR_RoofTile', sides: 16, soffitRadius: 2.3, profile: [[2.95, 6.6], [0.05, 9]] });
      spireFinial(b, 8.95, 0.6);
      each([[0, 0.4, 1.1, 2.1], [1.6, 3.6, 0.65, 0.95], [-1.6, 3.6, 0.65, 0.95], [2.6, 3.6, 0.65, 0.95]], (a, y, w, h) => b.at({ ry: a }, () => {
        const r = 2.72 - y * 0.045;
        const o = { x: 0, y, w, h, arch: 'round' };
        box(b, 'M_AUR_StoneBlock', [w + 0.4, h + 0.25, 0.4], [0, y + h / 2, r - 0.2], { bevel: 0.03, skip: ['-z'] });
        windowUnit(b, o, { z: r + 0.04, reveal: 0.02, style: 'stone' });
      }));
      b.at({ y: 7.1, z: 1.9 }, () => sails(b, {
        arms: 8, reach: 4.2, draw: (reach, i) => {
          beam(b, 'M_Timber', [0, 0, 0], [0, reach, 0], 0.09, 0.09);
          beam(b, 'M_Straw', [0, reach - 0.05, 0], [Math.sin(-Math.PI / 4) * reach, Math.cos(Math.PI / 4) * reach, 0], 0.03, 0.03);
          const n = b.lod === 0 ? 6 : 2;
          for (const sign of [1, -1]) {
            b.surface('M_Cloth', n, n, (u, v) => {
              const s = (sign > 0 ? u : n - u) / n;
              const t = v / n;
              const width = 1.75 * t;
              return [0.06 + s * width, 0.6 + t * (reach - 0.75) - s * width * 0.28, 0.05 + Math.sin(s * Math.PI) * 0.16 * t + (sign < 0 ? -0.012 : 0)];
            }, { tint: i % 2 ? [0.93, 0.89, 0.78] : [0.3, 0.6, 0.63], uv: (u, v, p) => [p[0], p[1]] });
          }
        },
      }));
      b.collider([5, 6.6, 5], [0, 3.3, 0]);
    } else if (code === 'ELD') {
      eldraethRound(b, { radius: 2.35, h: 2.7, floors: 2, rise: 0.8, overhang: 0.9 });
      lathe(b, 'M_ELD_Wood', [[1.7, 5.5], [1.45, 8.6]], { segments: seg });
      around(6, (a) => b.at({ ry: a }, () => treePost(b, { x: 0, z: 1.75, y0: 5.4, y1: 8.7, r: 0.09, spread: 0.5 })));
      bellRoof(b, { radius: 2.35, y: 8.45, rise: 3 });
      b.at({ y: 7.3, z: 1.7 }, () => sails(b, {
        arms: 5, reach: 4.4, draw: (reach) => {
          const nv = [12, 6, 3][b.lod];
          for (const sign of [1, -1]) {
            b.surface('M_ELD_Leaf', 4, nv, (u, v) => {
              const s = (sign > 0 ? u : 4 - u) / 4 - 0.5;
              const t = v / nv;
              const half = 0.85 * Math.sin(Math.PI * Math.min(t ** 0.75, 1)) + 0.03;
              return [s * 2 * half, 0.5 + t * (reach - 0.5), 0.06 + (0.25 - s * s) * 0.35 + s * 0.35 + (sign < 0 ? -0.02 : 0)];
            }, { tint: shade(1), uv: (u, v, p) => [p[0], p[1]] });
          }
          tube(b, 'M_ELD_Wood', [{ p: new Vector3(0, 0, 0.1), r: 0.1 }, { p: new Vector3(0, reach * 0.6, 0.2), r: 0.06 }, { p: new Vector3(0, reach + 0.15, 0.1), r: 0.02 }], 5, shade(0.8));
        },
      }));
    } else {
      const low = leaningStorey(b, { w: 6, d: 6, y0: -0.3, y1: 5, lean: 0.12, plan: (side) => (side === 'front' ? [{ kind: 'door', x: 0, y: 0.3, w: 1.2, h: 2.2, arch: 'chamfer' }] : [{ kind: 'window', x: 0, y: 2.4, w: 0.6, h: 0.9, arch: 'chamfer' }]) });
      stoneCornice(b, { w: low.w, d: low.d, y: 4.9 });
      const up = leaningStorey(b, { w: 3.9, d: 3.9, y0: 5.2, y1: 8.2, lean: 0.08 });
      stoneCornice(b, { w: up.w, d: up.d, y: 8.1, height: 0.3 });
      hipRoof(b, { material: 'M_AUR_RoofTile', width: up.w + 0.3, depth: up.d + 0.29, rise: 1.3, eaveY: 8.38, step: 3, soffit: false });
      b.at({ y: 6.9, z: 1.75 }, () => sails(b, {
        arms: 12, reach: 3.7, draw: (reach) => {
          beam(b, 'M_Iron', [0, 0.2, 0], [0, reach, 0], 0.07, 0.07);
          b.at({ y: reach - 1.35, ry: 0.55 }, () => box(b, 'M_DRA_Metal', [0.95, 2.5, 0.04], [0, 0, 0.02], { bevel: 0.01, tint: vary(b, 0.95, 0.05) }));
        },
      }));
      b.at({ y: 6.9, z: 2.75 }, () => ring(b, 'M_Iron', [0, 0, 0], 2.6, 0.06, { segments: b.lod === 0 ? 28 : 12 }));
      b.at({ x: 3, z: 1.4, y: 1.6, rx: 0 }, () => {
        b.at({ ry: Math.PI / 2 }, () => {
          ring(b, 'M_Iron', [0, 0, 0], 0.95, 0.12, { segments: b.lod === 0 ? 20 : 10 });
          around(b.lod === 2 ? 6 : 14, (a) => box(b, 'M_Iron', [0.16, 0.22, 0.16], [Math.sin(a) * 1.08, Math.cos(a) * 1.08, 0], { bevel: 0.02 }));
          for (let i = 0; i < 3; i += 1) b.at({ rz: (i * Math.PI) / 3 }, () => box(b, 'M_Iron', [0.11, 1.9, 0.1], [0, 0, 0]));
        });
      });
      b.collider([6, 8, 6], [0, 4, 0]);
    }
  }],
  ['Castle_Tower_B', 'watchtower', large, (b, code) => {
    if (code === 'VAR') {
      varkhenTower(b);
    } else if (code === 'THA') {
      const seg = [22, 14, 8][b.lod];
      lathe(b, 'M_AUR_StoneRubble', [[3, -0.4], [2.75, 1.4], [2.9, 1.45], [2.9, 1.65], [2.45, 1.7]], { segments: seg });
      lathe(b, 'M_AUR_Plaster', [[2.4, 1.7], [1.75, 9.6]], { segments: seg });
      for (const y of [4.3, 6.9]) lathe(b, 'M_THA_Tile', [[2.42 - (y - 1.7) * 0.082, y], [2.46 - (y - 1.7) * 0.082, y + 0.03], [2.42 - (y + 0.55 - 1.7) * 0.082, y + 0.55], [2.36 - (y + 0.55 - 1.7) * 0.082, y + 0.58]], { segments: seg });
      lathe(b, 'M_AUR_StoneBlock', [[1.75, 9.4], [2.6, 9.75], [2.6, 9.95], [1, 9.95]], { segments: seg });
      if (b.lod < 2) {
        around(b.lod === 0 ? 14 : 8, (a) => b.at({ ry: a }, () => box(b, 'M_Iron', [0.05, 0.95, 0.05], [0, 10.4, 2.48], { bevel: 0.01 })));
        for (const y of [10.4, 10.87]) b.at({ y }, () => ring(b, 'M_Iron', [0, 0, 0], 2.48, 0.035, { facing: 'y', segments: seg }));
      }
      lathe(b, 'M_Glass', [[1.15, 9.95], [1.15, 11.9]], { segments: 8 });
      lathe(b, 'M_WarmLight', [[0, 10.3], [0.42, 10.5], [0.42, 11.4], [0, 11.7]], { segments: 8, tint: shade(1) });
      around(8, (a) => b.at({ ry: a + Math.PI / 8 }, () => box(b, 'M_Iron', [0.08, 2, 0.1], [0, 10.9, 1.2])));
      lathe(b, 'M_THA_Tile', [[1.55, 11.85], [1.4, 12.35], [0.85, 12.95], [0, 13.25]], { segments: seg });
      spireFinial(b, 13.2, 0.8);
      each([[0, 2.2, 1, 2.1], [0.5, 5.2, 0.6, 0.95], [-0.8, 7.8, 0.55, 0.9], [2.4, 5.6, 0.6, 0.95]], (a, y, w, h, i) => b.at({ ry: a }, () => {
        const r = 2.44 - (y - 1.7) * 0.082;
        box(b, 'M_AUR_StoneBlock', [w + 0.35, h + 0.2, 0.45], [0, y + h / 2, r - 0.22], { bevel: 0.03, skip: ['-z'] });
        windowUnit(b, { x: 0, y, w, h, arch: 'round' }, { z: r + 0.04, reveal: 0.02, style: 'stone', lit: i > 0 });
      }));
      for (let i = 0; i < 6; i += 1) box(b, 'M_AUR_StoneBlock', [1.5, 0.34 * (6 - i), 0.34], [0, 0.17 * (6 - i) - 0.1, 2.75 + i * 0.32], { grain: 'x' });
      b.collider([4.6, 11, 4.6], [0, 5.5, 0]);
    } else if (code === 'ELD') {
      const sides = [11, 7, 5][b.lod];
      const trunk = [[0, -0.4, 1.7], [0.1, 0.8, 1.05], [0.2, 3.5, 0.85], [0, 7, 0.78], [-0.15, 10.4, 0.65], [0, 12.6, 0.5]];
      tube(b, 'M_Bark', trunk.map(([x, y, r]) => ({ p: new Vector3(x, y, 0), r })), sides, shade(0.95));
      around(5, (a) => b.at({ ry: a }, () => tube(b, 'M_Bark', [{ p: new Vector3(0, 1.4, 0.7), r: 0.4 }, { p: new Vector3(0, 0.35, 1.5), r: 0.3 }, { p: new Vector3(0, -0.3, 2.6), r: 0.12 }], sides - 2, shade(0.9))));
      each([[5.2, 2.6], [10.6, 2.3]], (y, r) => {
        lathe(b, 'M_ELD_Wood', [[0.8, y - 0.14], [r, y - 0.1], [r, y + 0.06], [0.7, y + 0.06]], { segments: [18, 10, 7][b.lod] });
        around(6, (a) => b.at({ ry: a }, () => tube(b, 'M_ELD_Wood', [{ p: new Vector3(0, y - 1.9, 0.7), r: 0.15 }, { p: new Vector3(0, y - 0.9, 1.25), r: 0.12 }, { p: new Vector3(0, y - 0.1, r - 0.25), r: 0.08 }], sides - 4 > 2 ? sides - 4 : 3, shade(0.9))));
        if (b.lod < 2) {
          around(b.lod === 0 ? 12 : 6, (a) => b.at({ ry: a }, () => tube(b, 'M_ELD_Wood', [{ p: new Vector3(0, y, r - 0.1), r: 0.05 }, { p: new Vector3(0, y + 0.5, r + 0.02), r: 0.04 }, { p: new Vector3(0, y + 0.95, r - 0.1), r: 0.04 }], 4, shade(0.95))));
          b.at({ y: y + 0.97 }, () => ring(b, 'M_ELD_Wood', [0, 0, 0], r - 0.1, 0.05, { facing: 'y', segments: 20 }));
        }
      });
      // Winding stair.
      const steps = [34, 17, 0][b.lod];
      for (let i = 0; i < steps; i += 1) b.at({ ry: i * (b.lod === 0 ? 0.3 : 0.6), y: 0.2 + (i * 10.2) / steps }, () => box(b, 'M_ELD_Wood', [0.34, 0.08, 1.2], [0, 0, 1.25], { grain: 'z' }));
      b.at({ y: 10.6 }, () => {
        around(8, (a) => b.at({ ry: a }, () => treePost(b, { x: 0, z: 1.55, y0: 0, y1: 2.35, r: 0.07, spread: 0.45 })));
        bellRoof(b, { radius: 2.5, y: 2.2, rise: 3.4 });
        around(4, (a) => b.at({ ry: a + 0.4 }, () => lantern(b, { x: 0, y: 1.7, z: 1.6, size: 0.17 })));
      });
      b.collider([2.4, 12, 2.4], [0, 6, 0]);
    } else {
      const fill = { lit: 1 };
      const low = leaningStorey(b, { w: 5.8, d: 5.8, y0: -0.4, y1: 4.2, lean: 0.12, fill, plan: (side) => (side === 'front' ? [{ kind: 'door', x: 0, y: 0.4, w: 1.2, h: 2.2, arch: 'chamfer' }] : []) });
      stoneCornice(b, { w: low.w, d: low.d, y: 4.1 });
      const middle = leaningStorey(b, { w: 4.3, d: 4.3, y0: 4.4, y1: 8.8, lean: 0.09, fill, plan: () => [{ kind: 'window', x: 0, y: 1.7, w: 0.55, h: 1.2, arch: 'chamfer' }] });
      stoneCornice(b, { w: middle.w, d: middle.d, y: 8.7, reach: 0.5, height: 0.5 });
      for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
        frustum(b, 'M_AUR_StoneWall', { x: sx * 1.85, z: sz * 1.85, w: 0.95, d: 0.95, y0: 9.2, y1: 11.2, top: 0.72 });
        frustum(b, 'M_AUR_RoofTile', { x: sx * 1.85, z: sz * 1.85, w: 0.8, d: 0.8, y0: 11.2, y1: 11.8, top: 0.2 });
      }
      eachSide(b, 4.3, 4.3, (length, z) => box(b, 'M_AUR_StoneBlock', [2.6, 0.85, 0.35], [0, 9.6, z - 0.2], { grain: 'x', bevel: 0.05 }));
      lathe(b, 'M_Iron', [[0.25, 9.2], [0.3, 10.1], [0.95, 10.6], [1.05, 10.95], [0.9, 10.95], [0.8, 10.7]], { segments: 12 });
      lathe(b, 'M_Lava', [[0.85, 10.75], [0.6, 11.25], [0.25, 11.6], [0, 12.1]], { segments: b.lod === 0 ? 9 : 5, tint: shade(1) });
      b.collider([5.4, 10, 5.4], [0, 5, 0]);
    }
  }],
];

export const regionalBuildings = Object.keys(NAMES).flatMap((code) => KINDS.map(([kind, title, budget, build]) => ({
  id: `SM_${code}_${kind}`,
  name: `${NAMES[code]} ${title}`,
  category: 'building',
  region: NAMES[code],
  budget,
  build: (b) => {
    b.palette = PALETTES[code];
    build(b, code);
  },
})));
