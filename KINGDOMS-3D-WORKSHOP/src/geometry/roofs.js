// Roofs with real courses. A slope is drawn in its own frame: X along the eave,
// Y up the slope, Z out of the roof.
import { Matrix4, ShapeUtils, Vector2, Vector3 } from 'three';
import { lerp } from '../core/MeshBuilder.js';
import { beam, box, shade, vary } from './parts.js';

const TILE = 0.25;
const COURSE = 0.25;

// halfBottom / halfTop: half width of the slope at the eave and at the top.
export function tiledSlope(b, { material, run, halfBottom, halfTop = halfBottom, step = 1 }) {
  const half = (y) => lerp(halfBottom, halfTop, Math.min(Math.max(y / run, 0), 1));
  if (b.lod >= 2) {
    b.face(material, [[-halfBottom, 0, 0.03], [halfBottom, 0, 0.03], [halfTop, run, 0.03], [-halfTop, run, 0.03]].filter((p, i, list) => {
      const q = list[(i + 1) % list.length];
      return Math.hypot(p[0] - q[0], p[1] - q[1]) > 1e-6;
    }), { normal: [0, 0, 1], tint: shade(0.92) });
    return;
  }
  const rows = Math.ceil(run / COURSE - 0.05);
  for (let row = 0; row < rows; row += 1) {
    const y0 = row * COURSE;
    const y1 = Math.min(y0 + COURSE + 0.012, run);
    if (y1 - y0 < 0.02) continue;
    const width = b.lod === 0 ? TILE * step : halfBottom * 4;
    const shift = row % 2 ? 0.5 * TILE : 0;
    const start = b.lod === 0 ? Math.floor((-half(y0) - shift) / width) : 0;
    const end = b.lod === 0 ? Math.ceil((half(y0) - shift) / width) : 1;
    for (let k = start; k < end; k += 1) {
      const x0 = b.lod === 0 ? k * width + shift : -halfBottom;
      const x1 = b.lod === 0 ? x0 + width : halfBottom;
      const bottom = half(y0);
      const top = half(y1);
      const xb0 = Math.max(x0, -bottom);
      const xb1 = Math.min(x1, bottom);
      if (xb1 - xb0 < 0.012) continue;
      const xt0 = Math.min(Math.max(x0, -top), top);
      const xt1 = Math.max(Math.min(x1, top), -top);
      const lift = 0.05 + (b.lod === 0 ? b.rng.jitter(0.011) : 0);
      const drop = b.lod === 0 ? b.rng.jitter(0.012) : 0;
      const tint = b.lod === 0 ? vary(b, 0.88, 0.12) : shade(0.9);
      const lower = [[xb0, y0 + drop, lift], [xb1, y0 + drop, lift]];
      const points = [...lower, [xt1, y1, 0.012]];
      if (xt1 - xt0 > 0.004) points.push([xt0, y1, 0.012]);
      b.face(material, points, { tint, uvs: points.map((p) => [p[0], p[1] - drop]) });
      b.face(material, [[xb0, y0 + drop, -0.01], [xb1, y0 + drop, -0.01], lower[1], lower[0]], {
        tint: shade(tint[0] * 0.72),
        uvs: [[xb0, y0 + 0.1], [xb1, y0 + 0.1], [xb1, y0 + 0.16], [xb0, y0 + 0.16]],
      });
    }
  }
}

// Frame of a slope that starts at the eave (distance from the ridge axis) and rises inwards.
export function slopeMatrix(distance, y, angle, turn = 0) {
  return new Matrix4()
    .makeRotationY(turn)
    .multiply(new Matrix4().makeTranslation(0, y, distance))
    .multiply(new Matrix4().makeBasis(
      new Vector3(1, 0, 0),
      new Vector3(0, Math.sin(angle), -Math.cos(angle)),
      new Vector3(0, Math.cos(angle), Math.sin(angle)),
    ));
}

// Half-round cap tiles between two points.
export function ridgeTiles(b, material, from, to, radius = 0.13) {
  const start = new Vector3(...from);
  const dir = new Vector3(...to).sub(start);
  const span = dir.length();
  dir.normalize();
  const side = new Vector3().crossVectors(new Vector3(0, 1, 0), dir).normalize();
  const up = new Vector3().crossVectors(dir, side);
  const matrix = new Matrix4().makeBasis(side, up, dir).setPosition(start);
  const pieces = b.lod === 0 ? Math.max(1, Math.round(span / 0.42)) : 1;
  const segments = b.lod === 0 ? 6 : 3;
  b.withMatrix(matrix, () => {
    for (let k = 0; k < pieces; k += 1) {
      const z0 = (span * k) / pieces;
      const z1 = (span * (k + 1)) / pieces + (pieces > 1 ? 0.03 : 0);
      const tint = vary(b, 0.85, 0.1);
      b.surface(material, segments, 1, (i, j) => {
        const a = (i / segments) * Math.PI * 1.12 - Math.PI * 0.06;
        const r = radius * (j ? 0.94 : 1.06);
        return [-Math.cos(a) * r, Math.sin(a) * r - radius * 0.25, j ? z0 : z1];
      }, { uv: (i, j) => [i * 0.05 + 0.02, 0.04 + j * 0.18], tint });
    }
  });
}

// Ridge along X. eaveY is the height of the tile surface at the eave edge.
export function gableRoof(b, { material, length, halfSpan, rise, eaveY, thickness = 0.13, step = 1, rafters = true, barge = true, ridge = true }) {
  const angle = Math.atan2(rise, halfSpan);
  const run = Math.hypot(halfSpan, rise);
  for (const turn of [0, Math.PI]) {
    b.withMatrix(slopeMatrix(halfSpan, eaveY, angle, turn), () => {
      tiledSlope(b, { material, run, halfBottom: length / 2, step });
      box(b, 'M_Planks', [length, run, thickness], [0, run / 2, -thickness / 2], { bevel: 0, skip: ['+z', '+y'], tint: shade(0.6) });
      if (b.lod >= 2) return;
      if (barge) {
        for (const side of [-1, 1]) {
          box(b, 'M_Timber', [0.06, run + 0.02, 0.26], [side * (length / 2 + 0.02), run / 2, -0.075], { bevel: 0.01, skip: ['+y'] });
        }
      }
      if (rafters && b.lod === 0) {
        const count = Math.max(2, Math.round(length / 0.75));
        for (let i = 0; i <= count; i += 1) {
          const x = -length / 2 + 0.12 + ((length - 0.24) * i) / count;
          box(b, 'M_Timber', [0.1, 0.62, 0.13], [x, 0.36, -thickness - 0.055], { bevel: 0.01, skip: ['+z', '+y'] });
        }
      }
    });
  }
  if (ridge) ridgeTiles(b, material, [-length / 2, eaveY + rise + 0.02, 0], [length / 2, eaveY + rise + 0.02, 0]);
}

// Hipped roof over a rectangle; ridgeHalf = 0 gives a pyramid. The ridge runs along X.
export function hipRoof(b, { material, width, depth, rise, eaveY, step = 1, soffit = true }) {
  const ridgeHalf = Math.max((width - depth) / 2, 0);
  const faces = [
    { distance: depth / 2, halfBottom: width / 2, halfTop: ridgeHalf, turn: 0 },
    { distance: depth / 2, halfBottom: width / 2, halfTop: ridgeHalf, turn: Math.PI },
    { distance: width / 2, halfBottom: depth / 2, halfTop: 0, turn: Math.PI / 2, inset: ridgeHalf },
    { distance: width / 2, halfBottom: depth / 2, halfTop: 0, turn: -Math.PI / 2, inset: ridgeHalf },
  ];
  for (const { distance, halfBottom, halfTop, turn, inset = 0 } of faces) {
    const horizontal = distance - inset;
    b.withMatrix(slopeMatrix(distance, eaveY, Math.atan2(rise, horizontal), turn), () => {
      tiledSlope(b, { material, run: Math.hypot(horizontal, rise), halfBottom, halfTop, step });
    });
  }
  if (soffit) {
    b.face('M_Planks', [[-width / 2, eaveY - 0.02, -depth / 2], [width / 2, eaveY - 0.02, -depth / 2], [width / 2, eaveY - 0.02, depth / 2], [-width / 2, eaveY - 0.02, depth / 2]], { normal: [0, -1, 0], tint: shade(0.5) });
  }
  if (b.lod >= 2) return;
  const top = eaveY + rise + 0.02;
  if (ridgeHalf > 0) ridgeTiles(b, material, [-ridgeHalf, top, 0], [ridgeHalf, top, 0], 0.16);
  for (const sx of [-1, 1]) {
    for (const sz of [-1, 1]) {
      ridgeTiles(b, material, [sx * width / 2, eaveY + 0.03, sz * depth / 2], [sx * ridgeHalf, top, 0], 0.13);
    }
  }
}

// Many-sided spire. profile = [[radius, y], ...] from the eave to the tip (apothem radii).
export function spireRoof(b, { material, profile, sides = 16, step = 1, soffitRadius = 0 }) {
  const count = b.lod === 0 ? sides : b.lod === 1 ? Math.min(sides, 12) : Math.min(sides, 8);
  const tan = Math.tan(Math.PI / count);
  for (let i = 1; i < profile.length; i += 1) {
    const [r0, y0] = profile[i - 1];
    const [r1, y1] = profile[i];
    const angle = Math.atan2(y1 - y0, r0 - r1);
    const run = Math.hypot(r0 - r1, y1 - y0);
    for (let k = 0; k < count; k += 1) {
      b.withMatrix(slopeMatrix(r0, y0, angle, (k / count) * Math.PI * 2), () => {
        tiledSlope(b, { material, run, halfBottom: r0 * tan, halfTop: r1 * tan, step });
      });
    }
  }
  // Dark core behind the facets, so no light shows through their joints.
  const corner = 1 / Math.cos(Math.PI / count);
  for (let i = 1; i < profile.length; i += 1) {
    b.surface('M_Planks', count, 1, (k, j) => {
      const a = ((k + 0.5) / count) * Math.PI * 2;
      const [r, h] = profile[i - 1 + j];
      return [Math.sin(a) * r * corner, h - 0.004, Math.cos(a) * r * corner];
    }, { wrapU: true, uv: (k, j, p) => [p[0], p[1]], tint: shade(0.35) });
    if (b.lod === 0 && count <= 8) {
      for (let k = 0; k < count; k += 1) {
        const a = ((k + 0.5) / count) * Math.PI * 2;
        const at = ([r, h]) => [Math.sin(a) * r * corner, h + 0.015, Math.cos(a) * r * corner];
        ridgeTiles(b, material, at(profile[i - 1]), at(profile[i]), 0.1);
      }
    }
  }
  const [eave, y] = profile[0];
  const outer = eave / Math.cos(Math.PI / count);
  b.surface('M_Planks', count, 1, (i, j) => {
    const a = ((i + 0.5) / count) * Math.PI * 2;
    const r = j ? outer : soffitRadius;
    return [Math.sin(a) * r, y - 0.02, Math.cos(a) * r];
  }, { uv: (i, j, p) => [p[0], p[2]], normalFn: () => [0, -1, 0], tint: shade(0.5) });
}

// Thick straw roof with rounded eaves and a sewn ridge.
export function thatchRoof(b, { length, halfSpan, rise, eaveY, thickness = 0.34 }) {
  const angle = Math.atan2(rise, halfSpan);
  const run = Math.hypot(halfSpan, rise);
  const nx = -Math.sin(angle);
  const steps = b.lod === 0 ? 9 : b.lod === 1 ? 4 : 1;
  const front = [];
  // Underside tip, rounded eave, then up the slope. s = distance from the eave.
  const onSlope = (s, out) => [
    halfSpan - Math.cos(angle) * s - nx * out,
    eaveY + Math.sin(angle) * s + Math.cos(angle) * out,
  ];
  front.push({ p: onSlope(0.34, 0), s: -0.35 });
  front.push({ p: onSlope(0.02, 0.0), s: -0.2 });
  if (b.lod < 2) front.push({ p: onSlope(-0.09, thickness * 0.4), s: -0.1 });
  front.push({ p: onSlope(0.02, thickness * 0.92), s: 0 });
  for (let i = 1; i <= steps; i += 1) {
    const s = (run - 0.3) * (i / steps);
    front.push({ p: onSlope(s, thickness), s });
  }
  const top = { p: [0, eaveY + rise + thickness * 0.98 / Math.cos(angle) * 0.86], s: run };
  const profile = [...front, top, ...[...front].reverse().map(({ p, s }) => ({ p: [-p[0], p[1]], s }))];
  const count = profile.length - 1;
  const segments = b.lod === 0 ? Math.max(4, Math.round(length / 0.45)) : b.lod === 1 ? 4 : 1;
  const bumps = new Map();
  const bump = (i, j) => {
    const key = i * 1000 + j;
    if (!bumps.has(key)) bumps.set(key, b.lod === 0 ? b.rng.jitter(0.035) : 0);
    return bumps.get(key);
  };
  const point = (i, j) => {
    const { p } = profile[i];
    const sag = -0.05 * Math.sin((j / segments) * Math.PI) * (i > 2 && i < count - 2 ? 1 : 0.4);
    return [length / 2 - (length * j) / segments, p[1] + bump(i, j) + sag, p[0]];
  };
  const coat = {
    uv: (i, j, p) => [p[0], profile[i].s],
    tint: (i) => shade(i < 2 || i > count - 2 ? 0.45 : 0.95),
  };
  if (b.lod === 0) {
    b.surface('M_Thatch', count, segments, point, coat);
  } else {
    // Few profile points: shade each strip on its own, or normals would bend past the eave.
    for (let k = 0; k < count; k += 1) {
      b.surface('M_Thatch', 1, segments, (i, j) => point(k + i, j), {
        uv: (i, j, p) => coat.uv(k + i, j, p),
        tint: (i) => coat.tint(k + i),
      });
    }
  }
  for (const side of [1, -1]) {
    const j = side > 0 ? 0 : segments;
    const contour = profile.map((_, i) => point(i, j));
    contour.push([side * (length / 2), eaveY + rise, 0]);
    const flat = contour.map(([, y, z]) => new Vector2(z, y));
    for (const triangle of ShapeUtils.triangulateShape(flat, [])) {
      const points = triangle.map((i) => contour[i]);
      const area = (points[1][2] - points[0][2]) * (points[2][1] - points[0][1]) - (points[2][2] - points[0][2]) * (points[1][1] - points[0][1]);
      if (Math.abs(area) < 1e-7) continue;
      // In the ZY plane a positive area faces -X.
      const ordered = area * side < 0 ? points : [...points].reverse();
      b.face('M_Thatch', ordered, { normal: [side, 0, 0], tint: shade(0.8), uvs: ordered.map((p) => [p[1], p[2]]) });
    }
    // Underside
    const [z0, y0] = profile[0].p;
    b.face('M_Thatch', [
      [side * (length / 2), y0, side * z0], [-side * (length / 2), y0, side * z0], [-side * (length / 2), eaveY + rise, 0], [side * (length / 2), eaveY + rise, 0],
    ], { tint: shade(0.4) });
  }
  const angleDrop = 0.62;
  if (b.lod < 2) {
    const ridgeY = top.p[1] + 0.06;
    const cap = [];
    for (let i = 0; i <= 6; i += 1) {
      const t = i / 6 - 0.5;
      const s = Math.abs(t) * 2 * angleDrop;
      cap.push([Math.sign(t) * -s * Math.cos(angle), ridgeY - s * Math.sin(angle) * (0.55 + 0.45 * Math.abs(t) * 2) + 0.02]);
    }
    const span = length + 0.05;
    const ridgeSegments = b.lod === 0 ? Math.max(8, Math.round(length / 0.22)) : 2;
    b.surface('M_Thatch', 6, ridgeSegments, (i, j) => {
      const scallop = (i === 0 || i === 6) && b.lod === 0 ? (j % 2 ? 0.09 : -0.05) : 0;
      return [span / 2 - (span * j) / ridgeSegments, cap[i][1] - scallop, cap[i][0] + Math.sign(cap[i][0]) * scallop * 0.8];
    }, { uv: (i, j, p) => [p[0], i * 0.2], tint: shade(0.82) });
    if (b.lod === 0) {
      for (const side of [-1, 1]) {
        const z = side * (0.4 * Math.cos(angle));
        const y = ridgeY - 0.4 * Math.sin(angle) * 0.84 + 0.045;
        beam(b, 'M_Timber', [-span / 2, y, z], [span / 2, y, z], 0.035, 0.035, { bevel: 0 });
      }
    }
  }
}
