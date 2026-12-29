// Seats of the four other rulers. Each stands on y = 0 with its gate towards +Z.
import { Vector3 } from 'three';
import { around, banner, buttress, flagPole, lathe, ringParapet, spireFinial } from '../../src/geometry/castle.js';
import { broadleafTree, rock, tube } from '../../src/geometry/nature.js';
import { beam, box, polygonFace, shade, vary, voussoirs, wallPanel, windowUnit } from '../../src/geometry/parts.js';
import { bellRoof, eachSide, eldraethHall, eldraethRound, frustum, lantern, leaningStorey, logWall, PALETTES, stoneCornice, sweptRoof, sweptShape, thalmorHouse, treePost, varkhenHall } from '../../src/geometry/peoples.js';
import { spireRoof } from '../../src/geometry/roofs.js';
import { bigDoors } from '../buildings/aurenhold_work.js';
import { ROCK, varkhenTower } from '../buildings/regions.js';

const budget = [120000, 45000, 14000];

function varkhen(b) {
  const w = 30;
  const d = 25;
  // Curtain wall of granite under a roofed timber walk.
  eachSide(b, w, d, (length, z, side) => {
    const front = side === 'front';
    const gate = { x: 0, y: 0, w: 3.6, h: 4.2, arch: 'segment' };
    wallPanel(b, 'M_AUR_StoneWall', [[-length / 2, -1], [length / 2, -1], [length / 2, 5.2], [-length / 2, 5.2]], front ? [gate] : [], { z, reveal: 1.4 });
    b.at({ ry: Math.PI }, () => wallPanel(b, 'M_AUR_StoneWall', [[-length / 2, -1], [length / 2, -1], [length / 2, 5.2], [-length / 2, 5.2]], front ? [gate] : [], { z: -(z - 1.4), reveal: 0.02 }));
    box(b, 'M_AUR_StoneBlock', [length, 0.3, 1.9], [0, 5.2, z - 0.7], { grain: 'x', bevel: 0.05 });
    if (front) {
      voussoirs(b, gate, { z, band: 0.45, depth: 0.2 });
      for (const s of [-1, 1]) b.at({ x: s * 1.8, z: z - 0.2, ry: s * 0.9 }, () => box(b, 'M_Planks', [1.75, 3.6, 0.14], [-s * 0.9, 1.9, 0], { tint: shade(0.7) }));
    }
    logWall(b, { length: length - 2, y0: 5.35, y1: 6.9, z: z + 0.25, ends: 0, radius: 0.16, openings: b.lod === 0 ? Array.from({ length: 7 }, (_, i) => ({ x: ((i - 3) * length) / 8, y: 6.1, w: 0.5, h: 0.5, arch: null })) : [] });
    if (b.lod < 2) for (let i = -4; i <= 4; i += 1) beam(b, 'M_Timber', [(i * length) / 10, 4.4, z], [(i * length) / 10, 5.3, z + 0.35], 0.2, 0.2, { facing: [1, 0, 0] });
    const run = 2.9;
    for (const [turn, zz] of [[0, z - 0.45], [Math.PI, -(z - 0.45)]]) {
      b.at({ ry: turn }, () => {
        const n = b.lod === 0 ? 5 : 1;
        for (let i = 0; i < n; i += 1) {
          const [a, c] = [i / n, (i + 1) / n];
          b.face('M_AUR_RoofTile', [[-length / 2 + 1, 6.75 + a * 1.35, zz + (1 - a) * 1.45], [length / 2 - 1, 6.75 + a * 1.35, zz + (1 - a) * 1.45], [length / 2 - 1, 6.75 + c * 1.35, zz + (1 - c) * 1.45], [-length / 2 + 1, 6.75 + c * 1.35, zz + (1 - c) * 1.45]], { tint: shade(0.9), uvs: [[0, a * run], [length, a * run], [length, c * run], [0, c * run]] });
        }
      });
    }
    b.collider([length, 5.5, 1.6], [0, 2.7, z - 0.7]);
  });
  for (const [sx, sz, h] of [[-1, 1, 8.5], [1, 1, 8.5], [-1, -1, 11.5], [1, -1, 10]]) b.at({ x: (sx * w) / 2, z: (sz * d) / 2 }, () => varkhenTower(b, { w: 4.6, h, roof: 5.6 }));
  // Granite keep with the king's hall on top.
  b.at({ x: 1.5, z: -4.5 }, () => {
    const kw = 13;
    const kd = 9.4;
    eachSide(b, kw, kd, (length, z, side) => {
      const windows = [];
      for (let i = 0; i < Math.floor(length / 2.7); i += 1) for (const y of [3.6, 6.7]) windows.push({ x: -length / 2 + (length * (i + 0.5)) / Math.floor(length / 2.7), y, w: 0.65, h: 1.35, arch: 'segment' });
      const door = side === 'front' ? [{ x: 0, y: 0.4, w: 2.2, h: 3, arch: 'segment' }] : [];
      const list = [...door, ...windows.filter((o) => !(door.length && Math.abs(o.x) < 1.7 && o.y < 5))];
      wallPanel(b, 'M_AUR_StoneWall', [[-length / 2, -1], [length / 2, -1], [length / 2, 9.2], [-length / 2, 9.2]], list, { z, reveal: 0.45 });
      list.forEach((o) => {
        if (o.w > 2) {
          polygonFace(b, 'M_Planks', [[-1.1, 0.4], [1.1, 0.4], [1.1, 3.4], [-1.1, 3.4]], z - 0.44, shade(0.65));
          voussoirs(b, o, { z, band: 0.35, depth: 0.14 });
        } else windowUnit(b, o, { z, reveal: 0.45, style: 'stone', panes: [2, 3], lit: b.rng.chance(0.45) });
      });
      for (const s of [-1, 1]) buttress(b, { x: s * (length / 2 - 0.5), z, height: 7.6, width: 0.95, depth: 1.1 });
      box(b, 'M_AUR_StoneBlock', [length + 0.5, 0.35, 0.5], [0, 9.1, z + 0.05], { grain: 'x', bevel: 0.05 });
    });
    b.at({ y: 9.1 }, () => varkhenHall(b, { w: 13.2, d: 9.2, h: 2.6, base: 0.35, pitch: 55, lit: 0.6, tier: { w: 6, d: 3.6, h: 1 }, chimneys: [{ x: 4.6, z: -1.8, w: 1.1, d: 1 }], snow: 0.4 }));
    for (const x of [-3.4, 3.4]) banner(b, { x, y: 7.9, z: kd / 2 + 0.3, width: 1.3, height: 3.4 });
    b.collider([kw, 14, kd], [0, 7, 0]);
  });
  b.at({ x: -8.6, z: 2.2, ry: Math.PI / 2 }, () => varkhenHall(b, { w: 10, d: 5.6, h: 2.5, doors: [{ x: 0 }], chimneys: [{ x: 2.6, z: -0.8 }] }));
  box(b, 'M_Cobble', [w - 2, 0.3, d - 2], [0, -0.05, 0], { bevel: 0, skip: ['-y'] });
}

function thalmorRoundTower(b, { radius, height, roof = 3.4, lit = 0.6 }) {
  const seg = [22, 14, 8][b.lod];
  lathe(b, 'M_AUR_StoneRubble', [[radius + 0.35, -1], [radius + 0.15, 2.2], [radius + 0.28, 2.3], [radius + 0.28, 2.5], [radius, 2.55]], { segments: seg });
  lathe(b, 'M_AUR_Plaster', [[radius, 2.5], [radius * 0.94, height], [radius + 0.25, height + 0.25], [radius + 0.25, height + 0.5]], { segments: seg });
  spireRoof(b, { material: 'M_AUR_RoofTile', sides: 16, soffitRadius: radius - 0.1, profile: [[radius + 0.6, height + 0.35], [radius * 0.72, height + roof * 0.42], [0.05, height + roof]] });
  spireFinial(b, height + roof - 0.05, 0.8);
  for (const a of [0, 1.9, -1.9]) {
    b.at({ ry: a }, () => {
      const y = height * 0.66;
      box(b, 'M_AUR_StoneBlock', [1.05, 1.6, 0.4], [0, y + 0.65, radius * 0.96 - 0.18], { bevel: 0.03, skip: ['-z'] });
      windowUnit(b, { x: 0, y, w: 0.65, h: 1.25, arch: 'round' }, { z: radius * 0.96 + 0.05, reveal: 0.02, style: 'stone', lit: b.rng.chance(lit) });
    });
  }
  b.collider([radius * 1.9, height, radius * 1.9], [0, height / 2, 0]);
}

function thalmor(b) {
  const w = 31;
  const d = 24;
  eachSide(b, w, d, (length, z, side) => {
    const front = side === 'front';
    const gate = { x: 0, y: 0, w: 3.6, h: 4.3, arch: 'round' };
    const outline = [[-length / 2, -1], [length / 2, -1], [length / 2, 4.6], [-length / 2, 4.6]];
    wallPanel(b, 'M_AUR_Plaster', outline, front ? [gate] : [], { z, reveal: 1.1 });
    b.at({ ry: Math.PI }, () => wallPanel(b, 'M_AUR_Plaster', outline, front ? [gate] : [], { z: -(z - 1.1), reveal: 0.02 }));
    const plinth = front ? [[-length / 2 - 0.1, -2.3], [2.3, length / 2 + 0.1]] : [[-length / 2 - 0.1, length / 2 + 0.1]];
    for (const [from, to] of plinth) box(b, 'M_AUR_StoneRubble', [to - from, 1.9, 0.3], [(from + to) / 2, 0, z + 0.05], { bevel: 0.03, tint: shade(0.95) });
    box(b, 'M_AUR_StoneBlock', [length, 0.22, 1.5], [0, 4.65, z - 0.55], { grain: 'x', bevel: 0.05 });
    if (b.lod < 2) {
      const count = Math.round(length / 1.5);
      for (let i = 0; i < count; i += 1) lathe2(b, -length / 2 + (length * (i + 0.5)) / count, 4.75, z - 0.2);
    }
    if (front) voussoirs(b, gate, { z: z + 0.2, band: 0.5, depth: 0.16 });
    b.collider([length, 5, 1.2], [0, 2.4, z - 0.5]);
  });
  for (const [x, z, h] of [[-15.5, 12, 7], [15.5, 12, 7], [15.5, -12, 8.5], [-3.4, 12.3, 7.6], [3.4, 12.3, 7.6]]) b.at({ x, z }, () => thalmorRoundTower(b, { radius: Math.abs(x) < 5 ? 1.7 : 2.2, height: h }));
  // Palace: tall middle, two lower wings, arcade towards the court.
  b.at({ x: 2.5, z: -4.6 }, () => {
    b.at({ z: -1 }, () => thalmorHouse(b, { w: 11, d: 8, floors: 3, h: 3.1, lit: 0.5, pitch: 30, doors: [{ x: 0, w: 1.8, h: 2.6 }], chimneys: [{ x: 3, z: -1 }] }));
    for (const s of [-1, 1]) b.at({ x: s * 8.4, z: 0.4 }, () => thalmorHouse(b, { w: 6, d: 6.6, floors: 2, h: 3, lit: 0.45, pitch: 28 }));
    const bays = 5;
    const arches = Array.from({ length: bays }, (_, i) => ({ x: (i - (bays - 1) / 2) * 2.15, y: 0.1, w: 1.55, h: 2.7, arch: 'round' }));
    b.at({ z: 5.2 }, () => {
      const outline = [[-5.6, -0.6], [5.6, -0.6], [5.6, 3.7], [-5.6, 3.7]];
      wallPanel(b, 'M_AUR_Plaster', outline, arches, { z: 0, reveal: 0.5 });
      b.at({ ry: Math.PI }, () => wallPanel(b, 'M_AUR_Plaster', outline, arches, { z: 0.5, reveal: 0.02 }));
      if (b.lod < 2) for (const o of arches) voussoirs(b, o, { z: 0, band: 0.2, depth: 0.07 });
      box(b, 'M_Cobble', [11.4, 0.2, 2.6], [0, 3.75, -1.1], { bevel: 0.03 });
      box(b, 'M_AUR_StoneBlock', [11.4, 0.7, 0.24], [0, 4.2, 0], { grain: 'x', bevel: 0.04 });
    });
    for (const x of [-3.3, 3.3]) banner(b, { x, y: 9, z: 3.1, width: 1.1, height: 2.6 });
  });
  // The great light over the harbour.
  b.at({ x: -11.2, z: -7.6 }, () => {
    const seg = [26, 16, 9][b.lod];
    lathe(b, 'M_AUR_StoneRubble', [[4.2, -1], [3.9, 2.4], [4.1, 2.5], [4.1, 2.8], [3.4, 2.9]], { segments: seg });
    lathe(b, 'M_AUR_Plaster', [[3.35, 2.9], [2.45, 16]], { segments: seg });
    for (const y of [6.5, 10, 13.5]) lathe(b, 'M_THA_Tile', [[3.42 - (y - 2.9) * 0.0687, y], [3.47 - (y - 2.9) * 0.0687, y + 0.05], [3.4 - (y - 2.2) * 0.0687, y + 0.75], [3.3 - (y - 2.2) * 0.0687, y + 0.8]], { segments: seg });
    lathe(b, 'M_AUR_StoneBlock', [[2.45, 15.7], [3.5, 16.2], [3.5, 16.5], [1.2, 16.5]], { segments: seg });
    if (b.lod < 2) ringParapet(b, { radius: 3.4, y: 16.4, base: 0.5, height: 0.5, depth: 0.3 });
    lathe(b, 'M_Glass', [[1.6, 16.5], [1.6, 19.4]], { segments: 8 });
    lathe(b, 'M_WarmLight', [[0, 17], [0.7, 17.4], [0.7, 18.6], [0, 19]], { segments: 8, tint: shade(1) });
    around(8, (a) => b.at({ ry: a + Math.PI / 8 }, () => box(b, 'M_Iron', [0.12, 3, 0.14], [0, 18, 1.66])));
    lathe(b, 'M_THA_Tile', [[2.2, 19.3], [2, 20], [1.25, 20.9], [0, 21.4]], { segments: seg });
    spireFinial(b, 21.3, 1.2);
    b.collider([6.4, 17, 6.4], [0, 8.5, 0]);
  });
  box(b, 'M_Cobble', [w - 1.5, 0.3, d - 1.5], [0, -0.05, 0], { bevel: 0, skip: ['-y'] });
}

// Rounded merlon of the coast.
function lathe2(b, x, y, z) {
  box(b, 'M_AUR_Plaster', [0.8, 0.75, 0.5], [x, y + 0.37, z], { bevel: 0.16, skip: ['-y'] });
}

function eldraeth(b) {
  // The First Tree carries the court; its trunk is hollow and lit.
  const sides = [16, 9, 6][b.lod];
  tube(b, 'M_Bark', [[0, -1, 5], [0, 1, 3.6], [0.3, 5, 2.7], [0, 11, 2.3], [-0.4, 16, 1.7]].map(([x, y, r]) => ({ p: new Vector3(x, y, -4), r })), sides, shade(0.95));
  b.at({ z: -4 }, () => {
    around(8, (a, i) => b.at({ ry: a + 0.2 }, () => {
      if (i === 0) return;
      tube(b, 'M_Bark', [{ p: new Vector3(0, 3.4, 2), r: 1.05 }, { p: new Vector3(0.4, 1.3, 4), r: 0.85 }, { p: new Vector3(0.2, 0.2, 6.2), r: 0.55 }, { p: new Vector3(-0.3, -0.7, 8.4), r: 0.2 }], sides - 3, shade(0.9));
    }));
    b.at({ y: 11.5 }, () => broadleafTree(b, { height: 17, trunk: 1.6, crownRadius: 11.5, crownBase: 3.6, material: 'M_LeavesGold', clusters: 430, clusterSize: 3.6, lean: 0.4 }));
    for (const [y, r] of [[6.4, 6], [12.2, 5]]) {
      lathe(b, 'M_ELD_Wood', [[2, y - 0.3], [r, y - 0.18], [r, y + 0.1], [1.6, y + 0.1]], { segments: [28, 16, 9][b.lod] });
      around(9, (a) => b.at({ ry: a }, () => tube(b, 'M_ELD_Wood', [{ p: new Vector3(0, y - 4, 2.3), r: 0.34 }, { p: new Vector3(0, y - 1.9, 3.2), r: 0.26 }, { p: new Vector3(0, y - 0.2, r - 0.7), r: 0.15 }], [8, 5, 3][b.lod], shade(0.9))));
      if (b.lod < 2) {
        around(b.lod === 0 ? 26 : 13, (a) => b.at({ ry: a }, () => tube(b, 'M_ELD_Wood', [{ p: new Vector3(0, y, r - 0.15), r: 0.06 }, { p: new Vector3(0, y + 0.6, r + 0.05), r: 0.05 }, { p: new Vector3(0, y + 1.1, r - 0.15), r: 0.05 }], 4, shade(0.95))));
        b.at({ y: y + 1.12 }, () => tube(b, 'M_ELD_Wood', Array.from({ length: 29 }, (_, i) => ({ p: new Vector3(Math.sin((i / 28) * 6.2832) * (r - 0.15), 0, Math.cos((i / 28) * 6.2832) * (r - 0.15)), r: 0.07 })), 5, shade(0.95)));
      }
    }
    for (const [a, y, r, s] of [[0.75, 6.5, 4.3, 1.55], [-0.75, 6.5, 4.3, 1.55], [2.4, 6.5, 4.3, 1.5], [0, 12.3, 3.5, 1.5], [2.1, 12.3, 3.4, 1.35], [-2.1, 12.3, 3.4, 1.35]]) {
      b.at({ ry: a }, () => b.at({ y: y - 0.3, z: r }, () => eldraethRound(b, { radius: s, h: 2.2, rise: 2.5, sides: 8, overhang: 0.55, lit: 0.8, base: 0.4 })));
    }
    const steps = [46, 23, 0][b.lod];
    for (let i = 0; i < steps; i += 1) b.at({ ry: 0.5 + (i / steps) * 5.2, y: 0.3 + (i * 12) / steps }, () => box(b, 'M_ELD_Wood', [0.6, 0.1, 1.5], [0, 0, 3.2 - (i / steps) * 0.7], { grain: 'z' }));
    b.collider([6, 16, 6], [0, 8, 0]);
  });
  for (const s of [-1, 1]) {
    b.at({ x: s * 11, z: -1.5, ry: -s * (Math.PI / 2 - 0.25) }, () => eldraethHall(b, { w: 11, d: 5.8, h: 3.3, lift: 1.5, doors: [{ x: 0, w: 1.4, h: 2.6 }], porch: true, lit: 0.6 }));
    b.at({ x: s * 7.6, z: 8.2 }, () => eldraethRound(b, { radius: 2.4, h: 3.2, rise: 4.2, floors: 1, lit: 0.7, overhang: 0.8 }));
    banner(b, { x: s * 2.5, y: 5, z: 10.9, width: 1, height: 2.6 });
  }
  // Gate of grown wood.
  for (const s of [-1, 1]) {
    tube(b, 'M_ELD_Wood', [[3.6, -0.8, 0.75], [3.5, 1.5, 0.48], [3, 4, 0.38], [1.7, 6, 0.32], [-0.2, 7.2, 0.22], [-1.6, 7.5, 0.06]].map(([x, y, r]) => ({ p: new Vector3(s * x, y, 10.8 + s * 0.12), r })), [11, 7, 4][b.lod], shade(0.88));
    lantern(b, { x: s * 2.6, y: 3.6, z: 11.1, size: 0.34 });
  }
  const arch = sweptShape({ length: 7.6, halfSpan: 1.3, eaveY: 6.9, rise: 1.7, lift: 1 });
  sweptRoof(b, arch);
  if (b.lod < 2) for (const [x, z] of [[-4.6, 3], [4.6, 3], [-3, 6.6], [3, 6.6]]) {
    treePost(b, { x, z, y1: 2.9, r: 0.09, spread: 0.3 });
    lantern(b, { x, y: 2.5, z: z + 0.25, size: 0.2 });
  }
}

function drakhmar(b) {
  // Mountain the hall is cut into.
  for (const [x, z, size, seed] of [[0, -9, [38, 32, 18], 901], [-14, -5, [16, 19, 16], 902], [14.5, -5.5, [16, 22, 15], 903]]) b.at({ x, z }, () => rock(b, { size, seed, cuts: 22, sink: 0.13, roughness: 0.07, tint: ROCK.DRA }));
  b.colliders.length = 0;
  const tiers = [
    { w: 27, d: 14, y0: -1, y1: 7, z: 1 },
    { w: 21, d: 11, y0: 7.4, y1: 12.6, z: 0.2 },
    { w: 14, d: 8, y0: 13, y1: 17, z: -0.6 },
  ];
  tiers.forEach(({ w, d, y0, y1, z }, level) => b.at({ z }, () => {
    const top = leaningStorey(b, {
      w, d, y0, y1, lean: 0.1, fill: { lit: 0.85 }, reveal: 0.5,
      plan: (side, length) => {
        if (level === 0 && side === 'front') return [{ kind: 'gate', x: 0, y: 1, w: 5, h: 6, arch: 'chamfer' }, ...[-9.4, -6.6, 6.6, 9.4].map((x) => ({ kind: 'window', x, y: 3.2, w: 1, h: 2.2, arch: 'chamfer' }))];
        const count = Math.floor(length / 3.2);
        return Array.from({ length: count }, (_, i) => ({ kind: 'window', x: -length / 2 + (length * (i + 0.5)) / count, y: level ? 1.3 : 3.2, w: 0.85, h: 1.9, arch: 'chamfer' }));
      },
    });
    stoneCornice(b, { w: top.w, d: top.d, y: y1 - 0.1, reach: 0.4, height: 0.55 });
    const pier = level === 0 ? 2.6 : 1.9;
    for (const s of [-1, 1]) {
      frustum(b, 'M_AUR_StoneWall', { x: s * (w / 2 - 0.4), z: d / 2 - 0.4, w: pier, d: pier, y0: y0 - 0.4, y1: y1 + 1.7, top: 0.66 });
      frustum(b, 'M_AUR_RoofTile', { x: s * (w / 2 - 0.4), z: d / 2 - 0.4, w: pier * 0.8, d: pier * 0.8, y0: y1 + 1.7, y1: y1 + 2.7, top: 0.15 });
    }
    b.collider([w, y1 - y0, d], [0, (y1 + y0) / 2, 0]);
  }));
  // Great gate: glow behind iron-bound leaves.
  b.at({ z: 8 }, () => {
    const gate = { x: 0, y: 0, w: 5, h: 6, arch: 'chamfer' };
    voussoirs(b, gate, { z: 0.05, band: 0.8, depth: 0.45, count: 9 });
    for (const s of [-1, 1]) {
      box(b, 'M_AUR_StoneBlock', [0.95, 4.6, 0.7], [s * 2.95, 2.3, 0.1], { bevel: 0.08 });
      b.at({ x: s * 2.45, z: -0.35, ry: s * 0.75 }, () => {
        box(b, 'M_Iron', [2.4, 5.4, 0.22], [-s * 1.2, 2.7, 0], { bevel: 0.03, tint: shade(0.9) });
        for (const y of [1, 2.7, 4.4]) box(b, 'M_Gold', [2.2, 0.16, 0.28], [-s * 1.2, y, 0], { grain: 'x', bevel: 0.03, tint: shade(0.8) });
      });
      frustum(b, 'M_AUR_StoneWall', { x: s * 5.4, z: 1.6, w: 2.4, d: 2.4, y0: -1, y1: 9.5, top: 0.62 });
      lathe3(b, s * 5.4, 9.5, 1.6);
      banner(b, { x: s * 8.4, y: 6.4, z: -0.35, width: 1.5, height: 3.6 });
    }
    polygonFace(b, 'M_WarmLight', [[-2.4, 0], [2.4, 0], [2.4, 4.7], [1.2, 5.9], [-1.2, 5.9], [-2.4, 4.7]], -0.95, shade(1));
    b.at({ y: 8.3, z: 0.1, rz: Math.PI / 4 }, () => {
      box(b, 'M_Gold', [1.5, 1.5, 0.3], [0, 0, -0.35], { bevel: 0.1, tint: shade(1) });
      box(b, 'M_Lava', [0.7, 0.7, 0.2], [0, 0, -0.18], { bevel: 0.05, tint: shade(1) });
    });
    for (let i = 0; i < 5; i += 1) box(b, 'M_AUR_StoneBlock', [9 - i * 0.7, 0.32, 5 - i * 0.7], [0, -0.75 + i * 0.2, 1.2], { grain: 'x', bevel: 0.05 });
    // Fire channels beside the ramp.
    for (const s of [-1, 1]) {
      box(b, 'M_Lava', [0.7, 0.1, 5], [s * 7.6, 0.16, 2.4], { bevel: 0, tint: shade(1) });
      for (const t of [-1, 1]) box(b, 'M_AUR_StoneBlock', [0.35, 0.5, 5.3], [s * 7.6 + t * 0.52, 0.12, 2.4], { grain: 'z', bevel: 0.05 });
    }
  });
  // Smoking stacks and side forges.
  for (const [x, z, h] of [[-6.5, -4, 21], [6.8, -4.4, 23]]) {
    frustum(b, 'M_AUR_StoneWall', { x, z, w: 3, d: 3, y0: 8, y1: h, top: 0.6, cap: false });
    box(b, 'M_Iron', [2.1, 0.5, 2.1], [x, h, z], { bevel: 0.06 });
    box(b, 'M_Lava', [1.2, 0.08, 1.2], [x, h + 0.27, z], { bevel: 0, tint: shade(1) });
  }
}

function lathe3(b, x, y, z) {
  b.at({ x, y, z }, () => {
    lathe(b, 'M_Iron', [[0.4, 0], [0.45, 0.6], [1.1, 1], [1.2, 1.4], [1, 1.4], [0.9, 1.1]], { segments: 12 });
    lathe(b, 'M_Lava', [[0.95, 1.2], [0.7, 1.8], [0.3, 2.2], [0, 2.8]], { segments: b.lod === 0 ? 9 : 5, tint: shade(1) });
  });
}

const define = (code, region, name, build, extra = {}) => ({
  id: `SM_${code}_Stronghold_A`, name, category: 'castle', region, budget, grime: 0.2, origin: 'embedded', ...extra,
  build: (b) => {
    b.palette = PALETTES[code];
    build(b);
  },
});

export const strongholds = [
  define('VAR', 'Varkhen', 'Frostgard, seat of Varkhen', varkhen),
  define('THA', 'Thalmor', 'Harbour palace of Thalmor', thalmor),
  define('ELD', 'Eldraeth', 'The First Tree of Eldraeth', eldraeth),
  define('DRA', 'Drakhmar', 'The Ember Gate of Drakhmar', drakhmar),
];
