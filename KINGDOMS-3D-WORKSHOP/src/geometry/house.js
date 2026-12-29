// Parametric medieval house: plinth, storeys (stone or timber framed, optional jetty),
// roof, chimneys, dormers. The ridge runs along X; `gableFront` turns a gable to +Z.
import { beam, box, doorUnit, quoins, shade, stoneCourse, timberFrame, vary, wallPanel, windowUnit } from './parts.js';
import { gableRoof, thatchRoof, tiledSlope, slopeMatrix } from './roofs.js';
import { chimney } from './castle.js';

const SIDES = [
  { name: 'front', turn: 0, gable: false },
  { name: 'right', turn: Math.PI / 2, gable: true },
  { name: 'back', turn: Math.PI, gable: false },
  { name: 'left', turn: -Math.PI / 2, gable: true },
];

const WALL_MATERIAL = { stone: 'M_AUR_StoneRubble', ashlar: 'M_AUR_StoneWall', timber: 'M_AUR_Plaster', planks: 'M_Planks' };

function planOpenings(b, spec, side, storey, length, y0, isTop, gable) {
  const { windows, doors } = spec;
  const list = [];
  const storeyDoors = storey === 0 ? doors.filter((d) => d.side === side.name) : [];
  for (const d of storeyDoors) {
    list.push({ kind: 'door', x: d.x ?? 0, y: y0, w: d.w ?? 1.05, h: d.h ?? 2.05, arch: d.arch ?? null });
  }
  const isBack = side.name === 'back';
  const count = Math.floor((length - 0.7) / (windows.pitch ?? 2));
  for (let i = 0; i < count; i += 1) {
    const x = -length / 2 + (length * (i + 0.5)) / count;
    const w = windows.w ?? 0.8;
    const blocked = list.some((o) => Math.abs(o.x - x) < (o.w + w) / 2 + 0.38);
    const blockedByChimney = side.gable && spec.chimneys.some((c) => c.breast && Math.sign(c.x) === (side.name === 'right' ? 1 : -1) && Math.abs(x) < 1);
    if (blocked || blockedByChimney || (isBack && b.rng.chance(0.35))) continue;
    list.push({ kind: 'window', x, y: y0 + (windows.sill ?? 0.95), w, h: windows.h ?? 1.05, arch: windows.arch ?? null });
  }
  if (isTop && side.gable && gable > 2.1) {
    list.push({ kind: 'window', attic: true, x: 0, y: y0 + spec.storeys[storey].h + gable * 0.16, w: 0.55, h: 0.75, arch: null });
  }
  return list;
}

function dormer(b, { x, z, y, pitch, roofMaterial, width = 1.35, height = 1.15 }) {
  const depth = height / Math.tan(pitch) + 1.3;
  b.at({ x, y, z }, () => {
    const o = { x: 0, y: 0.2, w: width - 0.5, h: height - 0.36, arch: null };
    const gable = 0.62;
    wallPanel(b, 'M_AUR_Plaster', [[-width / 2, -0.5], [width / 2, -0.5], [width / 2, height], [0, height + gable], [-width / 2, height]], [o], { z: 0, reveal: 0.1 });
    windowUnit(b, o, { z: 0, reveal: 0.1 });
    for (const side of [-1, 1]) {
      box(b, 'M_Timber', [0.12, height + 0.5, 0.1], [side * (width / 2 - 0.05), height / 2 - 0.25, 0.03], { skip: ['-z'] });
    }
    box(b, 'M_AUR_Plaster', [width - 0.02, height + 0.5, depth], [0, height / 2 - 0.25, -depth / 2 - 0.01], { bevel: 0, skip: ['+z', '-z', '-y', '+y'], tint: shade(0.88) });
    b.at({ z: -depth / 2 + 0.12, ry: Math.PI / 2 }, () => {
      const half = width / 2 + 0.2;
      const rise = half * (gable / (width / 2));
      gableRoof(b, { material: roofMaterial, length: depth + 0.4, halfSpan: half, rise, eaveY: height - (rise - gable) + 0.1, thickness: 0.07, rafters: false });
    });
  });
}

export function house(b, input) {
  const spec = {
    plinth: 0.45,
    windows: {},
    doors: [],
    chimneys: [],
    dormers: [],
    gableFront: false,
    ...input,
  };
  b.at({ ry: spec.gableFront ? -Math.PI / 2 : 0 }, () => drawHouse(b, spec));
}

function drawHouse(b, spec) {
  const { roof, storeys } = spec;
  const pitch = (roof.pitch * Math.PI) / 180;
  const tan = Math.tan(pitch);
  let { w, d } = spec;
  let y = spec.plinth;

  for (const side of SIDES) {
    const length = side.gable ? d : w;
    const distance = (side.gable ? w : d) / 2;
    b.at({ ry: side.turn }, () => {
      const gaps = spec.doors.filter((door) => door.side === side.name);
      const spans = [];
      let cursor = -length / 2 - 0.08;
      for (const door of [...gaps].sort((p, q) => (p.x ?? 0) - (q.x ?? 0))) {
        const half = (door.w ?? 1.05) / 2 + 0.1;
        spans.push([cursor, (door.x ?? 0) - half]);
        cursor = (door.x ?? 0) + half;
      }
      spans.push([cursor, length / 2 + 0.08]);
      box(b, 'M_AUR_StoneRubble', [length, 0.7 + spec.plinth, 0.1], [0, (spec.plinth - 0.7) / 2, distance - 0.06], { bevel: 0, skip: ['-z', '-y'], tint: shade(0.75) });
      for (const [from, to] of spans) {
        const courses = b.lod === 0 ? Math.max(1, Math.round((spec.plinth + 0.15) / 0.3)) : 1;
        const height = (spec.plinth + 0.15) / courses;
        for (let c = 0; c < courses; c += 1) {
          stoneCourse(b, { from, to, y: -0.15 + c * height, height, z: distance + 0.09, depth: 0.18 });
        }
      }
    });
  }

  storeys.forEach((storey, index) => {
    const isTop = index === storeys.length - 1;
    const jetty = storey.jetty ?? 0;
    if (jetty > 0) {
      const old = { w, d };
      w += jetty * 2;
      d += jetty * 2;
      b.face('M_Planks', [[-w / 2, y, -d / 2], [w / 2, y, -d / 2], [w / 2, y, d / 2], [-w / 2, y, d / 2]], { normal: [0, -1, 0], tint: shade(0.45) });
      if (b.lod === 0) {
        for (const side of SIDES) {
          const length = side.gable ? old.d : old.w;
          const distance = (side.gable ? old.w : old.d) / 2;
          b.at({ ry: side.turn }, () => {
            const count = Math.round(length / 0.62);
            for (let i = 0; i <= count; i += 1) {
              const x = -length / 2 + 0.1 + ((length - 0.2) * i) / count;
              box(b, 'M_Timber', [0.15, 0.17, jetty + 0.1], [x, y - 0.09, distance + jetty / 2 + 0.03], { grain: 'z', skip: ['-z'] });
            }
          });
        }
      }
    }
    const y1 = y + storey.h;
    const gable = isTop && roof.kind !== 'hip' ? (tan * d) / 2 : 0;
    const material = WALL_MATERIAL[storey.wall];
    const masonry = storey.wall === 'stone' || storey.wall === 'ashlar';
    for (const side of SIDES) {
      const length = side.gable ? d : w;
      const distance = (side.gable ? w : d) / 2;
      const peak = side.gable ? gable : 0;
      b.at({ ry: side.turn }, () => {
        const openings = planOpenings(b, spec, side, index, length, y, isTop, gable);
        const outline = [[-length / 2, y], [length / 2, y], [length / 2, y1]];
        if (peak > 0) outline.push([0, y1 + peak]);
        outline.push([-length / 2, y1]);
        wallPanel(b, material, outline, openings, { z: distance });
        for (const o of openings) {
          const style = masonry && !spec.windows.plain ? 'stone' : 'timber';
          if (o.kind === 'door') doorUnit(b, o, { z: distance, style });
          else windowUnit(b, o, { z: distance, style, shutters: !!spec.windows.shutters && !o.attic, lit: b.rng.chance(spec.windows.lit ?? 0.12), panes: o.attic ? [2, 1] : [2, 3] });
        }
        if (storey.wall === 'timber' || storey.wall === 'planks') {
          timberFrame(b, { length, y0: y, y1, openings, z: distance, gable: peak, braces: storey.wall === 'planks' ? 0.9 : 0.62, spacing: storey.spacing ?? 1.25 });
        }
        if (masonry && !isTop && b.lod < 2) {
          box(b, 'M_AUR_StoneBlock', [length + 0.16, 0.16, 0.16], [0, y1 - 0.02, distance + 0.02], { grain: 'x', skip: ['-z'] });
        }
      });
    }
    if (masonry && b.lod < 2) {
      for (const sx of [-1, 1]) {
        for (const sz of [-1, 1]) quoins(b, { x: (sx * w) / 2, z: (sz * d) / 2, sx, sz, y0: y, y1: y1 - 0.02 });
      }
    }
    y = y1;
  });

  const overhang = roof.overhang ?? 0.5;
  const verge = roof.verge ?? 0.35;
  const halfSpan = d / 2 + overhang;
  const rise = tan * halfSpan;
  const base = y - tan * overhang;
  const length = w + verge * 2;
  const material = { tile: 'M_AUR_RoofTile', slate: 'M_AUR_Slate' }[roof.kind];
  const lift = 0.13 / Math.cos(pitch);
  if (roof.kind === 'thatch') thatchRoof(b, { length, halfSpan, rise, eaveY: base, thickness: 0.34 });
  else gableRoof(b, { material, length, halfSpan, rise, eaveY: base + lift, thickness: 0.13, step: roof.step ?? 1 });

  for (const c of spec.chimneys) {
    const topY = base + rise + (c.above ?? 0.95);
    chimney(b, { x: c.x, z: c.z ?? 0, y0: c.breast ? -0.4 : y - 0.3, y1: topY, w: c.w, d: c.d });
    if (c.breast && b.lod < 2) {
      const out = Math.sign(c.x);
      box(b, 'M_AUR_StoneRubble', [0.7, y * 0.75 + 0.5, 1.5], [c.x - out * 0.02, (y * 0.75 - 0.5) / 2, c.z ?? 0], { bevel: 0.04, tint: shade(0.9), skip: ['-y'] });
      box(b, 'M_AUR_StoneBlock', [0.8, 0.14, 1.6], [c.x - out * 0.02, y * 0.75 + 0.05, c.z ?? 0], { bevel: 0.04, grain: 'x' });
    }
  }
  if (b.lod < 2) {
    for (const item of spec.dormers) {
      const z = d / 2 - (item.inset ?? 0.55);
      const surface = y + tan * (d / 2 - z) + lift;
      b.at({ ry: item.side === 'back' ? Math.PI : 0 }, () => dormer(b, { x: item.x, z, y: surface - 0.15, pitch, roofMaterial: material ?? 'M_AUR_RoofTile' }));
    }
  }
  b.collider([w, y + 0.4, d], [0, (y - 0.4) / 2, 0]);
  b.collider([w, rise * 0.55, d * 0.62], [0, y + rise * 0.27, 0]);
}

// Single-pitch roof leaning against a wall at z = 0 and falling towards +Z.
export function leanToRoof(b, { material, length, depth, yHigh, yLow }) {
  const rise = yHigh - yLow;
  const run = Math.hypot(depth, rise);
  b.withMatrix(slopeMatrix(depth, yLow, Math.atan2(rise, depth)), () => {
    tiledSlope(b, { material, run, halfBottom: length / 2 });
    box(b, 'M_Planks', [length, run, 0.09], [0, run / 2, -0.045], { bevel: 0, skip: ['+z', '+y'], tint: shade(0.6) });
    if (b.lod < 2) {
      for (const side of [-1, 1]) box(b, 'M_Timber', [0.06, run, 0.2], [side * (length / 2 + 0.02), run / 2, -0.05], { bevel: 0.01, skip: ['+y'] });
    }
  });
}

export function hangingSign(b, { x, y, z, material = 'M_Planks' }) {
  b.at({ x, y, z }, () => {
    box(b, 'M_Iron', [0.05, 0.05, 1.15], [0, 0, 0.55], { grain: 'z', bevel: 0.01 });
    beam(b, 'M_Iron', [0, -0.55, 0.02], [0, -0.03, 0.62], 0.035, 0.035, { facing: [1, 0, 0], bevel: 0.006 });
    for (const zz of [0.42, 0.98]) box(b, 'M_Iron', [0.025, 0.2, 0.025], [0, -0.12, zz], { bevel: 0 });
    box(b, material, [0.06, 0.62, 0.8], [0, -0.52, 0.7], { bevel: 0.015, tint: vary(b, 0.8, 0.05) });
    box(b, 'M_Gold', [0.075, 0.2, 0.32], [0, -0.52, 0.7], { bevel: 0.03, tint: shade(1) });
  });
}
