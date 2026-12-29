// Fortification parts: lathe drums, crenellation, corbels, slits, banners, chimneys.
import { beam, box, ring, shade, vary, wallPanel } from './parts.js';
import { spireRoof } from './roofs.js';

export const drumSegments = (b, sides = 24) => (b.lod === 0 ? sides : b.lod === 1 ? 14 : 8);

// Revolved profile [[radius, y], ...]; each profile segment keeps a crisp edge.
export function lathe(b, material, profile, { segments = drumSegments(b), tint, from = 0, sweep = Math.PI * 2 } = {}) {
  const radius = Math.max(...profile.map(([r]) => r));
  const { tile } = b.group(material);
  const around = Math.max(1, Math.round((sweep * radius) / tile)) * tile;
  for (let k = 1; k < profile.length; k += 1) {
    const [r0, y0] = profile[k - 1];
    const [r1, y1] = profile[k];
    const flat = Math.abs(y1 - y0) < 1e-6;
    b.surface(material, segments, 1, (i, j) => {
      const a = from + (i / segments) * sweep;
      const r = j ? r1 : r0;
      return [Math.sin(a) * r, j ? y1 : y0, Math.cos(a) * r];
    }, {
      wrapU: sweep > 6.28,
      tint: tint ?? shade(0.95),
      uv: (i, j, p) => (flat ? [p[0], p[2]] : [(i / segments) * around, j ? y1 : y0]),
    });
  }
}

export function around(count, draw, offset = 0) {
  for (let i = 0; i < count; i += 1) draw(((i + offset) / count) * Math.PI * 2, i);
}

function merlon(b, width, height, depth, { slit = false } = {}) {
  box(b, 'M_AUR_StoneWall', [width, height, depth], [0, height / 2, 0], { skip: ['-y', '+y'], bevel: 0.02, tint: vary(b, 0.94, 0.04) });
  box(b, 'M_AUR_StoneBlock', [width + 0.1, 0.13, depth + 0.12], [0, height + 0.065, 0], { grain: 'x', bevel: 0.03, skip: ['-y'], tint: vary(b, 0.9, 0.08) });
  if (slit && b.lod === 0) {
    for (const side of [-1, 1]) {
      box(b, 'M_Dark', [0.09, height * 0.55, 0.012], [0, height * 0.5, side * (depth / 2 + 0.002)], { bevel: 0, tint: shade(1), skip: ['+x', '-x', '+y', '-y', side > 0 ? '-z' : '+z'] });
    }
  }
}

// Parapet with merlons along X, standing on y, centred on z.
export function parapet(b, { length, y, z, depth = 0.46, base = 0.85, height = 0.85, pitch = 1.34 }) {
  box(b, 'M_AUR_StoneWall', [length, base, depth], [0, y + base / 2, z], { bevel: 0, skip: ['-y', '-x', '+x'], tint: shade(0.95) });
  const count = Math.max(1, Math.round(length / pitch));
  const slot = length / count;
  for (let i = 0; i < count; i += 1) {
    b.at({ x: -length / 2 + slot * (i + 0.5), y: y + base, z }, () => merlon(b, slot * 0.6, height, depth, { slit: i % 2 === 0 }));
  }
}

export function ringParapet(b, { radius, y, base = 0.8, height = 0.8, depth = 0.42, count }) {
  const n = count ?? Math.max(6, Math.round((radius * Math.PI * 2) / 1.35));
  lathe(b, 'M_AUR_StoneWall', [[radius, y], [radius, y + base], [radius - depth, y + base], [radius - depth, y]]);
  const width = ((radius * Math.PI * 2) / n) * 0.58;
  around(n, (a, i) => {
    b.at({ ry: a }, () => b.at({ y: y + base, z: radius - depth / 2 }, () => merlon(b, width, height, depth * 0.98, { slit: i % 2 === 0 })));
  });
}

function corbel(b, size, reach) {
  box(b, 'M_AUR_StoneBlock', [size, 0.24, reach], [0, -0.12, reach / 2], { bevel: 0.03, skip: ['-z', '+y'] });
  if (b.lod === 0) box(b, 'M_AUR_StoneBlock', [size * 0.92, 0.22, reach * 0.55], [0, -0.35, reach * 0.275], { bevel: 0.03, skip: ['-z', '+y'] });
}

export function corbelRow(b, { length, y, z, reach = 0.32, pitch = 0.67, size = 0.26 }) {
  if (b.lod >= 2) return;
  const count = Math.max(1, Math.round(length / pitch));
  for (let i = 0; i < count; i += 1) {
    b.at({ x: -length / 2 + (length / count) * (i + 0.5), y, z }, () => corbel(b, size, reach));
  }
}

export function corbelRing(b, { radius, y, reach = 0.32, pitch = 0.7, size = 0.24 }) {
  if (b.lod >= 2) return;
  const count = Math.round((radius * Math.PI * 2) / pitch);
  around(count, (a) => b.at({ ry: a }, () => b.at({ y, z: radius - 0.02 }, () => corbel(b, size, reach))));
}

// Arrow loop with a dressed stone surround on the surface at local z = 0.
export function arrowSlit(b, { x = 0, y, z = 0, height = 1.1 }) {
  box(b, 'M_Dark', [0.13, height, 0.02], [x, y, z + 0.045], { bevel: 0, tint: shade(1), skip: ['-z'] });
  if (b.lod >= 2) return;
  for (const side of [-1, 1]) {
    box(b, 'M_AUR_StoneBlock', [0.17, height + 0.1, 0.16], [x + side * 0.15, y, z], { skip: ['-z'] });
  }
  box(b, 'M_AUR_StoneBlock', [0.52, 0.17, 0.17], [x, y + height / 2 + 0.085, z], { grain: 'x', skip: ['-z'] });
  box(b, 'M_AUR_StoneBlock', [0.52, 0.14, 0.2], [x, y - height / 2 - 0.07, z], { grain: 'x', skip: ['-z'] });
}

// Cloth with the Aurenhold arms, hanging from a pole, front to +Z, top at y.
export function banner(b, { x, y, z, width = 1, height = 2.2, sway = 0.09 }) {
  const nu = b.lod === 0 ? 8 : 2;
  const nv = b.lod === 0 ? 12 : 2;
  b.surface('M_AUR_Banner', nu, nv, (i, j) => {
    const u = i / nu;
    const v = j / nv;
    const loose = 1 - v;
    const fold = Math.sin(u * Math.PI * 3 + v * 2.2) * sway * loose * 0.55 + Math.sin(v * 5 + u) * sway * 0.4 * loose;
    return [x + (u - 0.5) * width, y - (1 - v) * height, z + 0.08 + fold];
  }, { rawUv: true, uv: (i, j) => [i / nu, j / nv], tint: shade(1) });
  if (b.lod < 2) beam(b, 'M_Timber', [x - width / 2 - 0.12, y + 0.02, z + 0.08], [x + width / 2 + 0.12, y + 0.02, z + 0.08], 0.06, 0.06);
}

export function flagPole(b, { x = 0, y, z = 0, height = 2.6, width = 1.1, drop = 1.7, seed = 0 }) {
  b.at({ x, y, z }, () => {
    lathe(b, 'M_Timber', [[0.05, 0], [0.032, height]], { segments: b.lod === 0 ? 8 : 4 });
    if (b.lod < 2) lathe(b, 'M_Gold', [[0, height - 0.02], [0.08, height + 0.06], [0.035, height + 0.16], [0, height + 0.34]], { segments: b.lod === 0 ? 8 : 5, tint: shade(1) });
    const nu = b.lod === 0 ? 10 : 2;
    const nv = b.lod === 0 ? 8 : 1;
    b.at({ ry: seed * 0.7 }, () => {
      b.surface('M_AUR_Banner', nu, nv, (i, j) => {
        const u = i / nu;
        const wave = Math.sin(u * 5.2 + seed + j * 0.25) * 0.15 * u;
        return [0.04 + u * width, height - 0.1 - (1 - j / nv) * drop - u * 0.16, wave];
      }, { rawUv: true, uv: (i, j) => [i / nu, j / nv], tint: shade(1) });
    });
  });
}

export function spireFinial(b, y, scale = 1) {
  lathe(b, 'M_Gold', [[0, y - 0.1], [0.13 * scale, y + 0.08], [0.05 * scale, y + 0.28 * scale], [0.1 * scale, y + 0.42 * scale], [0, y + 1.05 * scale]], { segments: b.lod === 0 ? 10 : 5, tint: shade(1) });
}

// Complete round tower. `cap`: 'spire' puts a roofed drum behind the battlements, 'open' leaves a platform.
export function roundTower(b, { radius, height, cap = 'spire', slits = 3, roof = 'M_AUR_Slate', spire = 1.9, facing = 0, flag = false, batter = 0.45, sides = 24 }) {
  const segments = drumSegments(b, sides);
  const top = radius * 0.96;
  lathe(b, 'M_AUR_StoneWall', [[radius + batter, -0.8], [radius + batter * 0.12, 1.7], [radius, 1.7], [top, height]], { segments });
  if (b.lod < 2) {
    lathe(b, 'M_AUR_StoneBlock', [[radius, 1.62], [radius + 0.12, 1.7], [radius + 0.12, 1.86], [radius, 1.95]], { segments });
    const mid = height * 0.58;
    lathe(b, 'M_AUR_StoneBlock', [[radius * 0.97, mid - 0.06], [radius + 0.08, mid], [radius + 0.08, mid + 0.15], [radius * 0.97, mid + 0.22]], { segments });
  }
  const reach = 0.34;
  corbelRing(b, { radius: top, y: height, reach });
  const crown = top + reach;
  lathe(b, 'M_AUR_StoneWall', [[top, height - 0.02], [crown, height]], { segments });
  ringParapet(b, { radius: crown, y: height, count: undefined });
  lathe(b, 'M_Cobble', [[crown - 0.4, height + 0.12], [0, height + 0.12]], { segments });
  for (let i = 0; i < slits; i += 1) {
    const a = facing + (i - (slits - 1) / 2) * 1.05;
    const y = height * (i % 2 ? 0.74 : 0.36);
    const surface = radius + (top - radius) * ((y - 1.7) / (height - 1.7));
    b.at({ ry: a }, () => arrowSlit(b, { y, z: surface - 0.03 }));
  }
  if (cap === 'spire') {
    const drum = radius * 0.68;
    const drumTop = height + 2.6;
    lathe(b, 'M_AUR_StoneWall', [[drum, height], [drum, drumTop]], { segments });
    if (b.lod < 2) lathe(b, 'M_AUR_StoneBlock', [[drum, drumTop - 0.24], [drum + 0.16, drumTop - 0.12], [drum + 0.16, drumTop]], { segments });
    around(4, (a) => b.at({ ry: a + facing + 0.4 }, () => arrowSlit(b, { y: height + 1.62, z: drum - 0.04, height: 0.85 })));
    const eave = drum + 0.52;
    const tip = drumTop + radius * spire;
    spireRoof(b, {
      material: roof,
      sides: Math.min(sides, 16),
      soffitRadius: drum - 0.1,
      profile: [[eave, drumTop - 0.14], [drum * 0.86, drumTop + drum * 0.52], [0.04, tip]],
    });
    spireFinial(b, tip - 0.05, 0.85);
  }
  if (flag) flagPole(b, { y: cap === 'spire' ? height + 2.6 + radius * spire + 0.5 : height + 0.1, height: cap === 'spire' ? 2.5 : 4.2, seed: radius });
  b.collider([radius * 2, height + 2, radius * 2], [0, (height + 2) / 2 - 0.4, 0]);
}

export function chimney(b, { x, z, y0, y1, w = 0.72, d = 0.62, material = 'M_AUR_StoneRubble' }) {
  const h = y1 - y0;
  box(b, material, [w, h, d], [x, y0 + h / 2, z], { bevel: 0.03, skip: ['-y'], tint: shade(0.9) });
  if (b.lod >= 2) return;
  box(b, 'M_AUR_StoneBlock', [w + 0.16, 0.13, d + 0.16], [x, y1 - 0.24, z], { bevel: 0.03, grain: 'x' });
  box(b, 'M_AUR_StoneBlock', [w + 0.1, 0.11, d + 0.1], [x, y1 + 0.05, z], { bevel: 0.03, grain: 'x' });
  if (b.lod === 0) {
    b.at({ x, z }, () => lathe(b, 'M_AUR_RoofTile', [[0.17, y1 + 0.1], [0.13, y1 + 0.46], [0.16, y1 + 0.5], [0.1, y1 + 0.5], [0.09, y1 + 0.3]], { segments: 10, tint: shade(0.8) }));
  }
}

export function buttress(b, { x, z, height, width = 0.7, depth = 0.9, turn = 0 }) {
  b.at({ x, z, ry: turn }, () => {
    const stages = b.lod >= 2 ? 1 : 2;
    let y = -0.5;
    for (let i = 0; i < stages; i += 1) {
      const top = stages === 1 ? height : height * (i === 0 ? 0.52 : 1);
      const reach = depth * (i === 0 ? 1 : 0.62);
      box(b, 'M_AUR_StoneWall', [width, top - y, reach], [0, (top + y) / 2, reach / 2], { skip: ['-z', '-y', '+y'], bevel: 0.02, tint: shade(0.95) });
      const next = depth * (i === stages - 1 ? 0 : 0.62);
      const slope = (reach - next) * 1.25;
      const w = width / 2 + 0.05;
      const out = reach + 0.06;
      b.face('M_AUR_StoneBlock', [[-w, top, out], [w, top, out], [w, top + slope, next], [-w, top + slope, next]], { tint: shade(0.92) });
      b.face('M_AUR_StoneBlock', [[w, top, out], [w, top, next], [w, top + slope, next]], { tint: shade(0.88) });
      b.face('M_AUR_StoneBlock', [[-w, top, next], [-w, top, out], [-w, top + slope, next]], { tint: shade(0.88) });
      b.face('M_AUR_StoneBlock', [[-w, top - 0.08, out], [w, top - 0.08, out], [w, top, out], [-w, top, out]], { tint: shade(0.8) });
      y = top;
    }
  });
}

// Portcullis grid between y0 and y1.
export function portcullis(b, { width, y0, y1, z }) {
  const pitch = 0.34;
  const count = Math.round(width / pitch);
  for (let i = 0; i <= count; i += 1) {
    const x = -width / 2 + (width * i) / count;
    box(b, 'M_Iron', [0.07, y1 - y0, 0.07], [x, (y0 + y1) / 2, z], { bevel: 0.008, tint: shade(0.8) });
  }
  const rows = Math.max(1, Math.round((y1 - y0) / pitch));
  for (let i = 0; i < rows; i += 1) {
    box(b, 'M_Iron', [width, 0.07, 0.05], [0, y0 + 0.2 + i * pitch, z + 0.03], { bevel: 0.008, grain: 'x', tint: shade(0.8) });
  }
}

// Row of blind arches between two heights, used on inner wall faces.
export function blindArcade(b, { length, y0, y1, z, bays = 2, recess = 0.4 }) {
  const bay = length / bays;
  const openings = [];
  for (let i = 0; i < bays; i += 1) {
    openings.push({ x: -length / 2 + bay * (i + 0.5), y: 0.35, w: bay * 0.7, h: (y1 - y0) * 0.72, arch: 'round' });
  }
  const outline = [[-length / 2, y0], [length / 2, y0], [length / 2, y1], [-length / 2, y1]];
  wallPanel(b, 'M_AUR_StoneWall', outline, b.lod >= 2 ? [] : openings, { z, reveal: recess });
  if (b.lod < 2) {
    b.face('M_AUR_StoneWall', [[-length / 2, y0, z - recess], [length / 2, y0, z - recess], [length / 2, y1, z - recess], [-length / 2, y1, z - recess]], { tint: shade(0.72) });
  }
  return openings;
}

export { ring };
