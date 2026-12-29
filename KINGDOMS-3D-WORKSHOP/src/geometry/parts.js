// Building blocks: beveled boxes, beams, wall panels with openings, windows, doors.
import { Matrix4, ShapeUtils, Vector2, Vector3 } from 'three';
import { cross, sub } from '../core/MeshBuilder.js';

const AXIS = { x: 0, y: 1, z: 2 };
const FACE_KEYS = ['x', 'y', 'z'];

export const shade = (value) => [value, value, value];
export const vary = (b, center = 0.93, spread = 0.07) => shade(center + b.rng.jitter(spread));

// Box with chamfered edges (LOD0) whose normals blend across the chamfer.
// `skip` removes hidden faces, e.g. ['-y'].  `grain` is the axis of the wood or stone grain.
export function box(b, material, size, center, { bevel = 0.012, grain = 'y', tint, skip = [] } = {}) {
  const half = size.map((s) => s / 2);
  const smallest = Math.min(...half);
  const cut = b.lod === 0 ? Math.min(bevel, smallest * 0.45) : 0;
  const group = b.group(material);
  const color = tint ?? vary(b);
  const grainAxis = AXIS[grain];
  const shiftU = b.rng.range(0, group.tile);
  const shiftV = b.rng.range(0, group.tile);
  const hidden = new Set(skip);
  const visible = (axis, sign) => !hidden.has((sign > 0 ? '+' : '-') + FACE_KEYS[axis]);
  const points = new Map();

  const corner = (axis, signs) => {
    const key = axis * 8 + (signs[0] > 0 ? 1 : 0) + (signs[1] > 0 ? 2 : 0) + (signs[2] > 0 ? 4 : 0);
    let entry = points.get(key);
    if (!entry) {
      const local = [0, 1, 2].map((k) => signs[k] * (k === axis ? half[k] : half[k] - cut));
      const p = local.map((value, k) => value + center[k]);
      const n = [0, 0, 0];
      n[axis] = signs[axis];
      const others = [0, 1, 2].filter((k) => k !== axis);
      const vAxis = others.includes(grainAxis) ? grainAxis : others[1];
      const uAxis = others.find((k) => k !== vAxis);
      entry = { p, id: b.vertex(group, p, n, local[uAxis] + shiftU, local[vAxis] + shiftV, color) };
      points.set(key, entry);
    }
    return entry;
  };

  const emit = (list, outward) => {
    const n = cross(sub(list[1].p, list[0].p), sub(list[2].p, list[0].p));
    const facing = n[0] * outward[0] + n[1] * outward[1] + n[2] * outward[2];
    const ordered = facing >= 0 ? list : [...list].reverse();
    for (let i = 1; i < ordered.length - 1; i += 1) {
      group.idx.push(ordered[0].id, ordered[i].id, ordered[i + 1].id);
    }
  };

  for (let axis = 0; axis < 3; axis += 1) {
    const o1 = (axis + 1) % 3;
    const o2 = (axis + 2) % 3;
    for (const sign of [-1, 1]) {
      if (!visible(axis, sign)) continue;
      const signs = (s1, s2) => {
        const out = [0, 0, 0];
        out[axis] = sign;
        out[o1] = s1;
        out[o2] = s2;
        return out;
      };
      const outward = [0, 0, 0];
      outward[axis] = sign;
      emit([corner(axis, signs(-1, -1)), corner(axis, signs(1, -1)), corner(axis, signs(1, 1)), corner(axis, signs(-1, 1))], outward);
    }
  }
  if (cut === 0) return;

  for (let along = 0; along < 3; along += 1) {
    const a = (along + 1) % 3;
    const c = (along + 2) % 3;
    for (const sa of [-1, 1]) {
      for (const sc of [-1, 1]) {
        if (!visible(a, sa) || !visible(c, sc)) continue;
        const signs = (s) => {
          const out = [0, 0, 0];
          out[along] = s;
          out[a] = sa;
          out[c] = sc;
          return out;
        };
        const outward = signs(0);
        emit([corner(a, signs(-1)), corner(a, signs(1)), corner(c, signs(1)), corner(c, signs(-1))], outward);
      }
    }
  }
  for (const sx of [-1, 1]) {
    for (const sy of [-1, 1]) {
      for (const sz of [-1, 1]) {
        if (!visible(0, sx) || !visible(1, sy) || !visible(2, sz)) continue;
        const signs = [sx, sy, sz];
        emit([corner(0, signs), corner(1, signs), corner(2, signs)], signs);
      }
    }
  }
}

// Box whose length runs from one point to another; `facing` is its broad side.
export function beam(b, material, from, to, width, depth, { facing = [0, 0, 1], extend = 0, ...options } = {}) {
  const start = new Vector3(...from);
  const y = new Vector3(...to).sub(start);
  const span = y.length();
  y.normalize();
  const z = new Vector3(...facing);
  z.addScaledVector(y, -z.dot(y));
  if (z.lengthSq() < 1e-6) z.set(1, 0, 0).addScaledVector(y, -y.x);
  z.normalize();
  const x = new Vector3().crossVectors(y, z);
  const middle = start.addScaledVector(y, span / 2);
  const matrix = new Matrix4().makeBasis(x, y, z).setPosition(middle);
  b.withMatrix(matrix, () => box(b, material, [width, span + extend * 2, depth], [0, 0, 0], options));
}

// ---- openings -----------------------------------------------------------
// Opening: { x: centre, y: sill, w, h: total height, arch: null|'round'|'pointed'|'segment' }
const RISE = { round: 0.5, pointed: Math.sqrt(3) / 2, segment: 0.18, chamfer: 0.26 };

export const archRise = (o) => (o.arch ? RISE[o.arch] * o.w : 0);

// Point on the arch from the right springing (t = 0) to the left one (t = 1).
export function archPoint(o, t, offset = 0) {
  const spring = o.y + o.h - archRise(o);
  if (o.arch === 'chamfer') {
    const corners = [[1, 0], [0.48, 1], [-0.48, 1], [-1, 0]];
    const at = Math.min(Math.floor(t * 3), 2);
    const k = t * 3 - at;
    const mixed = (axis) => corners[at][axis] * (1 - k) + corners[at + 1][axis] * k;
    return [o.x + mixed(0) * (o.w / 2 + offset), spring + mixed(1) * (archRise(o) + offset)];
  }
  if (o.arch === 'pointed') {
    const radius = o.w + offset;
    const top = Math.acos(o.w / 2 / radius);
    if (t <= 0.5) {
      const angle = top * t * 2;
      return [o.x - o.w / 2 + Math.cos(angle) * radius, spring + Math.sin(angle) * radius];
    }
    const angle = Math.PI - top * (1 - t) * 2;
    return [o.x + o.w / 2 + Math.cos(angle) * radius, spring + Math.sin(angle) * radius];
  }
  if (o.arch === 'segment') {
    const rise = archRise(o);
    const radius = (o.w * o.w / 4 + rise * rise) / (2 * rise);
    const halfAngle = Math.asin(o.w / 2 / radius);
    const angle = Math.PI / 2 - halfAngle + halfAngle * 2 * t;
    return [o.x + Math.cos(angle) * (radius + offset), spring + rise - radius + Math.sin(angle) * (radius + offset)];
  }
  const angle = Math.PI * t;
  return [o.x + Math.cos(angle) * (o.w / 2 + offset), spring + Math.sin(angle) * (o.w / 2 + offset)];
}

const archSegments = (b, o) => (o.arch === 'chamfer' ? 3 : b.lod === 0 ? 10 : b.lod === 1 ? 6 : 4);

export function openingPath(b, o, grow = 0) {
  const left = o.x - o.w / 2 - grow;
  const right = o.x + o.w / 2 + grow;
  const bottom = o.y - grow;
  if (!o.arch) return [[left, bottom], [right, bottom], [right, o.y + o.h + grow], [left, o.y + o.h + grow]];
  const path = [[left, bottom], [right, bottom]];
  const n = archSegments(b, o);
  for (let i = 0; i <= n; i += 1) path.push(archPoint(o, i / n, grow));
  return path;
}

// Flat wall in the XY plane facing +Z with holes. Reveals run back to z - reveal.
export function wallPanel(b, material, outline, openings, { z = 0, reveal = 0.2, revealMaterial, tint } = {}) {
  const contour = outline.map(([x, y]) => new Vector2(x, y));
  const paths = openings.map((o) => openingPath(b, o));
  const holes = paths.map((path) => path.map(([x, y]) => new Vector2(x, y)));
  const triangles = ShapeUtils.triangulateShape(contour, holes);
  const all = [...outline, ...paths.flat()];
  const group = b.group(material);
  const color = tint ?? shade(0.95);
  const ids = all.map(([x, y]) => b.vertex(group, [x, y, z], [0, 0, 1], x, y, color));
  for (const [i, j, k] of triangles) {
    const area = (all[j][0] - all[i][0]) * (all[k][1] - all[i][1]) - (all[k][0] - all[i][0]) * (all[j][1] - all[i][1]);
    if (Math.abs(area) < 1e-9) continue;
    if (area > 0) group.idx.push(ids[i], ids[j], ids[k]);
    else group.idx.push(ids[i], ids[k], ids[j]);
  }
  for (const path of paths) {
    for (let i = 0; i < path.length; i += 1) {
      const p = path[i];
      const q = path[(i + 1) % path.length];
      const width = Math.hypot(q[0] - p[0], q[1] - p[1]);
      if (width < 1e-4) continue;
      b.face(
        revealMaterial ?? material,
        [[p[0], p[1], z], [q[0], q[1], z], [q[0], q[1], z - reveal], [p[0], p[1], z - reveal]],
        { uvs: [[0, 0], [width, 0], [width, reveal], [0, reveal]], tint: shade(0.8) },
      );
    }
  }
}

export function polygonFace(b, material, path, z, tint) {
  b.face(material, path.map(([x, y]) => [x, y, z]), { normal: [0, 0, 1], tint });
}

// Wedge stones around an arched opening.
export function voussoirs(b, o, { material = 'M_AUR_StoneBlock', band = 0.22, z = 0, depth = 0.06, count } = {}) {
  const n = count ?? Math.max(5, Math.round(o.w * 4.5) | 1);
  const stones = b.lod >= 2 ? 3 : n;
  for (let i = 0; i < stones; i += 1) {
    const gap = b.lod === 0 ? 0.004 : 0;
    const t0 = i / stones + gap;
    const t1 = (i + 1) / stones - gap;
    const key = i === (stones - 1) / 2 ? 1.18 : 1;
    const inner0 = archPoint(o, t0);
    const inner1 = archPoint(o, t1);
    const outer0 = archPoint(o, t0, band * key);
    const outer1 = archPoint(o, t1, band * key);
    const front = z + depth * key;
    const tint = vary(b, 0.92, 0.08);
    const at = (p, zz) => [p[0], p[1], zz];
    b.face(material, [at(inner0, front), at(outer0, front), at(outer1, front), at(inner1, front)], { tint });
    b.face(material, [at(outer0, front), at(outer0, z), at(outer1, z), at(outer1, front)], { tint });
    b.face(material, [at(inner0, z - 0.02), at(inner0, front), at(inner1, front), at(inner1, z - 0.02)], { tint });
  }
}

// Stone jambs made of alternating blocks beside an opening.
export function stoneJambs(b, o, { z = 0, width = 0.2, depth = 0.06, block = 0.36 } = {}) {
  const height = o.h - archRise(o);
  const count = b.lod === 0 ? Math.max(2, Math.round(height / block)) : 1;
  for (const side of [-1, 1]) {
    for (let i = 0; i < count; i += 1) {
      const long = count > 1 && i % 2 === 0 ? width * 1.45 : width;
      box(b, 'M_AUR_StoneBlock', [long, height / count - 0.006, depth + 0.04], [
        o.x + side * (o.w / 2 + long / 2), o.y + (i + 0.5) * (height / count), z + depth / 2 - 0.02,
      ], { skip: ['-z'], tint: vary(b, 0.92, 0.08) });
    }
  }
}

function openingFrame(b, o, z, bar) {
  const spring = o.h - archRise(o);
  for (const side of [-1, 1]) {
    box(b, 'M_Timber', [bar, spring, bar], [o.x + side * (o.w / 2 - bar / 2), o.y + spring / 2, z], { skip: ['-z', '-y'] });
  }
  if (o.arch) {
    const n = archSegments(b, o);
    for (let i = 0; i < n; i += 1) {
      const p = archPoint(o, i / n, -bar / 2);
      const q = archPoint(o, (i + 1) / n, -bar / 2);
      beam(b, 'M_Timber', [p[0], p[1], z], [q[0], q[1], z], bar, bar, { extend: 0.01, bevel: 0, skip: ['-z', '-y', '+y'] });
    }
  } else {
    box(b, 'M_Timber', [o.w - bar * 2, bar, bar], [o.x, o.y + o.h - bar / 2, z], { grain: 'x', skip: ['-z', '-x', '+x'] });
  }
}

// style: 'stone' (jambs + arch stones), 'timber' (plain frame), shutters optional.
export function windowUnit(b, o, { z = 0, reveal = 0.18, style = 'timber', shutters = false, shutterTint = null, lit = false, panes = [2, 3] } = {}) {
  const back = z - reveal;
  polygonFace(b, lit ? 'M_WarmLight' : 'M_Glass', openingPath(b, o), back, shade(1));
  if (b.lod >= 2) return;
  const bar = 0.055;
  openingFrame(b, o, back + bar / 2, bar);
  if (b.lod === 0) {
    const [nx, ny] = panes;
    for (let i = 1; i < nx; i += 1) {
      const x = o.x - o.w / 2 + (o.w * i) / nx;
      const t = Math.acos(Math.min(Math.max((x - o.x) / (o.w / 2), -1), 1)) / Math.PI;
      const top = o.arch ? archPoint(o, t)[1] : o.y + o.h;
      box(b, 'M_Timber', [0.035, top - o.y - 0.03, 0.035], [x, (top + o.y) / 2, back + 0.02], { bevel: 0, skip: ['-z', '-y', '+y'] });
    }
    const spring = o.h - archRise(o);
    for (let i = 1; i <= ny; i += 1) {
      if (i === ny && !o.arch) break;
      box(b, 'M_Timber', [o.w - bar * 2, 0.03, 0.035], [o.x, o.y + (spring * i) / ny, back + 0.02], { bevel: 0, grain: 'x', skip: ['-z', '-x', '+x'] });
    }
  }
  if (style === 'stone') {
    stoneJambs(b, o, { z });
    if (o.arch) voussoirs(b, o, { z });
    else box(b, 'M_AUR_StoneBlock', [o.w + 0.56, 0.24, 0.14], [o.x, o.y + o.h + 0.12, z + 0.03], { grain: 'x', skip: ['-z'] });
    box(b, 'M_AUR_StoneBlock', [o.w + 0.5, 0.13, 0.26], [o.x, o.y - 0.065, z + 0.06], { grain: 'x', skip: ['-z'] });
  } else if (style !== 'elven') {
    box(b, 'M_Timber', [o.w + 0.26, 0.08, 0.2], [o.x, o.y - 0.04, z + 0.05], { grain: 'x', skip: ['-z'] });
    box(b, 'M_Timber', [o.w + 0.22, 0.12, 0.09], [o.x, o.y + o.h + 0.06, z + 0.02], { grain: 'x', skip: ['-z'] });
  }
  if (shutters) {
    for (const side of [-1, 1]) {
      const leaf = o.w / 2;
      b.at({ x: o.x + side * (o.w / 2 + 0.02), y: o.y, z: z + 0.05, ry: side * -b.rng.range(0.1, 0.42) }, () => {
        box(b, 'M_Planks', [leaf, o.h, 0.045], [side * leaf / 2, o.h / 2, 0], { bevel: 0.008, tint: shutterTint ?? vary(b, 0.72, 0.1) });
        if (b.lod === 0) {
          for (const f of [0.2, 0.8]) {
            box(b, 'M_Timber', [leaf * 0.92, 0.09, 0.03], [side * leaf / 2, o.h * f, 0.035], { grain: 'x', bevel: 0.005, skip: ['-z'] });
          }
        }
      });
    }
  }
}

export function doorUnit(b, o, { z = 0, reveal = 0.2, style = 'timber', step = true, ground = 0 } = {}) {
  const back = z - reveal;
  polygonFace(b, 'M_Planks', openingPath(b, o), back, vary(b, 0.72, 0.08));
  if (b.lod < 2) {
    const spring = o.h - archRise(o);
    for (const f of [0.2, 0.82]) {
      box(b, 'M_Iron', [o.w * 0.86, 0.075, 0.025], [o.x, o.y + spring * f, back + 0.012], { grain: 'x', bevel: 0.006, skip: ['-z'] });
    }
    if (b.lod === 0) {
      ring(b, 'M_Iron', [o.x + o.w * 0.28, o.y + spring * 0.52, back + 0.03], 0.075, 0.014);
      openingFrame(b, o, back + 0.06, 0.09);
    }
  }
  if (style === 'stone') {
    stoneJambs(b, o, { z, width: 0.26 });
    if (o.arch) voussoirs(b, o, { z, band: 0.28 });
    else box(b, 'M_AUR_StoneBlock', [o.w + 0.7, 0.3, 0.16], [o.x, o.y + o.h + 0.15, z + 0.03], { grain: 'x', skip: ['-z'] });
  } else if (!o.arch) {
    for (const side of [-1, 1]) {
      box(b, 'M_Timber', [0.17, o.h + 0.05, 0.14], [o.x + side * (o.w / 2 + 0.085), o.y + o.h / 2, z + 0.03], { skip: ['-z', '-y'] });
    }
    box(b, 'M_Timber', [o.w + 0.5, 0.2, 0.18], [o.x, o.y + o.h + 0.1, z + 0.04], { grain: 'x', skip: ['-z'] });
  }
  if (step) {
    const rise = Math.max(o.y - ground, 0.1);
    const count = Math.max(1, Math.round(rise / 0.19));
    for (let i = 0; i < count; i += 1) {
      const height = (rise * (count - i)) / count;
      const run = 0.34;
      box(b, 'M_AUR_StoneBlock', [o.w + 0.5 + i * 0.14, height + 0.3, run + 0.02], [o.x, ground - 0.15 + height / 2, z + run * (i + 0.5)], {
        grain: 'x', bevel: 0.025, skip: ['-y', '-z'],
      });
    }
  }
}

export function ring(b, material, [x, y, z], radius, tube, { facing = 'z', segments = 14 } = {}) {
  b.at({ x, y, z, ry: facing === 'x' ? Math.PI / 2 : 0, rx: facing === 'y' ? Math.PI / 2 : 0 }, () => {
    b.surface(material, segments, 6, (i, j) => {
      const a = (i / segments) * Math.PI * 2;
      const c = (j / 6) * Math.PI * 2;
      const r = radius + Math.cos(c) * tube;
      return [Math.cos(a) * r, Math.sin(a) * r, Math.sin(c) * tube];
    }, {
      uv: (i, j) => [i * 0.03, j * 0.01],
      normalFn: (i, j) => {
        const a = (i / segments) * Math.PI * 2;
        const c = (j / 6) * Math.PI * 2;
        return [Math.cos(a) * Math.cos(c), Math.sin(a) * Math.cos(c), Math.sin(c)];
      },
    });
  });
}

// ---- masonry and framing ------------------------------------------------
// A course of irregular blocks along X, front face at z.
export function stoneCourse(b, { from, to, y, height, z, depth = 0.16, material = 'M_AUR_StoneBlock', block = [0.38, 0.85] }) {
  if (b.lod >= 1) {
    box(b, 'M_AUR_StoneRubble', [to - from, height, depth], [(from + to) / 2, y + height / 2, z - depth / 2], { grain: 'y', skip: ['-z', '-y'] });
    return;
  }
  let x = from;
  while (x < to - 0.02) {
    let width = b.rng.range(...block);
    if (to - x - width < block[0]) width = to - x;
    const out = b.rng.range(0, 0.035);
    box(b, material, [width - 0.012, height - 0.01, depth + out], [x + width / 2, y + height / 2, z - depth / 2 + out / 2], {
      bevel: 0.024, grain: 'x', tint: vary(b, 0.86, 0.12), skip: ['-z'],
    });
    x += width;
  }
}

// Alternating corner stones (quoins) for the corner at (x, z); sx, sz point outwards.
export function quoins(b, { x, z, sx, sz, y0, y1, block = 0.38 }) {
  const count = b.lod === 0 ? Math.max(2, Math.round((y1 - y0) / block)) : 1;
  const height = (y1 - y0) / count;
  for (let i = 0; i < count; i += 1) {
    const long = i % 2 === 0;
    const w = long ? 0.56 : 0.32;
    const d = long ? 0.32 : 0.56;
    box(b, 'M_AUR_StoneBlock', [w, height - 0.01, d], [x - sx * (w / 2 - 0.035), y0 + (i + 0.5) * height, z - sz * (d / 2 - 0.035)], {
      bevel: 0.02, grain: 'x', tint: vary(b, 0.92, 0.08), skip: [sx > 0 ? '-x' : '+x', sz > 0 ? '-z' : '+z'],
    });
  }
}

// Exposed framing on a wall of the given length centred on x = 0.
export function timberFrame(b, { length, y0, y1, openings = [], z = 0, gable = 0, spacing = 1.25, braces = 0.6, post = 0.19 }) {
  const depth = 0.09;
  const zc = z + depth / 2 - 0.02;
  const height = y1 - y0;
  const rail = (x0, x1, y, size = 0.17) => {
    if (x1 - x0 < 0.05) return;
    box(b, 'M_Timber', [x1 - x0, size, depth], [(x0 + x1) / 2, y, zc], { grain: 'x', bevel: 0.014, skip: ['-z'] });
  };
  const stud = (x, a, c, size = post) => {
    box(b, 'M_Timber', [size, c - a, depth + 0.012], [x, (a + c) / 2, zc], { bevel: 0.014, skip: ['-z'] });
  };
  rail(-length / 2, length / 2, y0 + 0.09, 0.2);
  rail(-length / 2, length / 2, y1 - 0.09, 0.2);
  const ends = [-length / 2 + post / 2, length / 2 - post / 2];
  for (const x of ends) stud(x, y0, y1, post);
  if (b.lod >= 2) return;

  const marks = [...ends];
  for (const o of openings) {
    marks.push(o.x - o.w / 2 - 0.1, o.x + o.w / 2 + 0.1);
  }
  marks.sort((p, q) => p - q);
  const posts = [marks[0]];
  const inOpening = (x) => openings.some((o) => Math.abs(x - o.x) < o.w / 2 + 0.05);
  for (let i = 1; i < marks.length; i += 1) {
    const gap = marks[i] - posts[posts.length - 1];
    if (gap < 0.22) continue;
    const start = posts[posts.length - 1];
    if (!inOpening((start + marks[i]) / 2)) {
      const parts = Math.max(1, Math.round(gap / spacing));
      for (let k = 1; k < parts; k += 1) posts.push(start + (gap * k) / parts);
    }
    posts.push(marks[i]);
  }
  for (const x of posts) {
    if (!ends.includes(x)) stud(x, y0 + 0.18, y1 - 0.18, 0.15);
  }
  const middle = y0 + height * 0.5;
  for (let i = 1; i < posts.length; i += 1) {
    const x0 = posts[i - 1] + 0.07;
    const x1 = posts[i] - 0.07;
    const center = (x0 + x1) / 2;
    if (inOpening(center)) {
      const o = openings.find((item) => Math.abs(center - item.x) < item.w / 2 + 0.05);
      if (o.y - y0 > 0.5) stud(center, y0 + 0.18, o.y - 0.08, 0.12);
      continue;
    }
    if (x1 - x0 > 0.5 && b.rng.chance(braces)) {
      const flip = b.rng.chance(0.5) ? 1 : -1;
      const cross2 = b.rng.chance(0.3);
      const a = flip > 0 ? x0 : x1;
      const c = flip > 0 ? x1 : x0;
      beam(b, 'M_Timber', [a, y0 + 0.2, zc - 0.012], [c, y1 - 0.2, zc - 0.012], 0.13, depth - 0.02, { bevel: 0.01, skip: ['-z', '-y', '+y'] });
      if (cross2) beam(b, 'M_Timber', [c, y0 + 0.2, zc - 0.016], [a, y1 - 0.2, zc - 0.016], 0.13, depth - 0.02, { bevel: 0.01, skip: ['-z', '-y', '+y'] });
    } else {
      rail(x0, x1, middle, 0.13);
    }
  }
  if (gable > 0) {
    const slope = gable / (length / 2);
    const collar = y1 + gable * 0.45;
    const half = (y1 + gable - collar) / slope;
    rail(-half, half, collar, 0.15);
    const count = Math.max(1, Math.round(length / 1.3));
    for (let i = 0; i <= count; i += 1) {
      const x = -length / 2 + (length * i) / count;
      const top = y1 + gable - Math.abs(x) * slope - 0.1;
      const attic = openings.find((o) => o.attic && Math.abs(o.x - x) < o.w / 2 + 0.12);
      if (top - y1 > 0.35 && !attic) stud(x, y1, top, 0.14);
    }
    for (const side of [-1, 1]) {
      beam(b, 'M_Timber', [side * (length / 2 - 0.05), y1 + 0.02, zc], [0, y1 + gable - 0.1, zc], 0.18, depth, { skip: ['-z'], bevel: 0.012 });
    }
  }
}
