// Trees, shrubs, grasses and rocks.
import { IcosahedronGeometry, Quaternion, Vector3 } from 'three';
import { boxUv, cross, lerp, sub } from '../core/MeshBuilder.js';
import { hash2 } from '../textures/noise.js';
import { shade } from './parts.js';

const UP = new Vector3(0, 1, 0);

// Tapered tube through points [{ p: Vector3, r }].
export function tube(b, material, path, sides, tint) {
  const frames = path.map((item, i) => {
    const before = path[Math.max(i - 1, 0)].p;
    const after = path[Math.min(i + 1, path.length - 1)].p;
    const dir = after.clone().sub(before).normalize();
    const side = Math.abs(dir.y) > 0.95 ? new Vector3(1, 0, 0) : new Vector3().crossVectors(UP, dir).normalize();
    side.addScaledVector(dir, -side.dot(dir)).normalize();
    return { side, other: new Vector3().crossVectors(dir, side) };
  });
  let along = 0;
  const lengths = path.map((item, i) => {
    if (i > 0) along += item.p.distanceTo(path[i - 1].p);
    return along;
  });
  b.surface(material, sides, path.length - 1, (i, j) => {
    const a = (i / sides) * Math.PI * 2;
    const { side, other } = frames[j];
    const p = path[j].p.clone()
      .addScaledVector(side, Math.cos(a) * path[j].r)
      .addScaledVector(other, Math.sin(a) * path[j].r);
    return [p.x, p.y, p.z];
  }, { wrapU: true, tint, uv: (i, j) => [(i / sides) * 1.2, lengths[j]] });
}

// Two-sided textured card. `toNormal(p)` gives the shading normal, so foliage reads as a volume.
export function card(b, material, corners, uvs, toNormal, toTint) {
  const group = b.group(material);
  const ids = corners.map((p, i) => b.vertex(group, p, toNormal(p), uvs[i][0], uvs[i][1], toTint(p), true));
  for (const [i, j, k] of [[0, 1, 2], [0, 2, 3]]) {
    group.idx.push(ids[i], ids[j], ids[k]);
  }
  const back = corners.map((p, i) => b.vertex(group, p, toNormal(p), uvs[i][0], uvs[i][1], toTint(p), true));
  for (const [i, j, k] of [[0, 2, 1], [0, 3, 2]]) {
    group.idx.push(back[i], back[j], back[k]);
  }
}

const FULL = [[0, 0], [1, 0], [1, 1], [0, 1]];

function leafCluster(b, material, center, size, crown) {
  const count = b.lod === 0 ? 3 : 2;
  const q = new Quaternion().setFromAxisAngle(
    new Vector3(b.rng.jitter(1), b.rng.jitter(1), b.rng.jitter(1)).normalize(),
    b.rng.range(0, Math.PI),
  );
  const normal = (p) => {
    const n = new Vector3(p[0] - crown.x, (p[1] - crown.y) * 1.1 + crown.height * 0.18, p[2] - crown.z);
    return n.lengthSq() < 1e-6 ? [0, 1, 0] : n.normalize().toArray();
  };
  const bright = b.rng.range(0.86, 1.02);
  const tint = (p) => {
    const depth = Math.hypot((p[0] - crown.x) / crown.radius, (p[1] - crown.y) / (crown.height / 2), (p[2] - crown.z) / crown.radius);
    const top = (p[1] - crown.y) / crown.height + 0.5;
    return shade(Math.min(1, Math.max(0.34, 0.38 + depth * 0.4 + top * 0.24)) * bright);
  };
  for (let i = 0; i < count; i += 1) {
    const turn = new Quaternion().setFromAxisAngle(new Vector3(i === 2 ? 1 : 0, i === 2 ? 0 : 1, 0), i === 2 ? Math.PI / 2 : (i * Math.PI) / count);
    const u = new Vector3(size / 2, 0, 0).applyQuaternion(turn).applyQuaternion(q);
    const v = new Vector3(0, size / 2, 0).applyQuaternion(turn).applyQuaternion(q);
    const at = (su, sv) => center.clone().addScaledVector(u, su).addScaledVector(v, sv).toArray();
    card(b, material, [at(-1, -1), at(1, -1), at(1, 1), at(-1, 1)], FULL, normal, tint);
  }
}

export function broadleafTree(b, { height, trunk, crownRadius, crownBase, material, clusters, clusterSize, bark = shade(0.95), lean = 0.35, spread = 1 }) {
  const crown = { x: 0, y: (crownBase + height) / 2, z: 0, height: height - crownBase, radius: crownRadius };
  const top = new Vector3(b.rng.jitter(lean), lerp(crownBase, height, 0.62), b.rng.jitter(lean));
  const bend = new Vector3(b.rng.jitter(lean * 0.7), 0, b.rng.jitter(lean * 0.7));
  const steps = b.lod === 0 ? 7 : 3;
  const path = [];
  for (let i = 0; i <= steps; i += 1) {
    const t = i / steps;
    const p = new Vector3().lerpVectors(new Vector3(0, -0.35, 0), top, t).addScaledVector(bend, Math.sin(t * Math.PI));
    const flare = 1 + 0.75 * Math.exp(-t * 11);
    path.push({ p, r: trunk * flare * lerp(1, 0.32, t) });
  }
  tube(b, 'M_Bark', path, b.lod === 0 ? 10 : b.lod === 1 ? 6 : 4, bark);
  if (b.lod < 2) {
    const limbs = b.lod === 0 ? 9 : 5;
    for (let i = 0; i < limbs; i += 1) {
      const t = lerp(0.42, 0.95, i / limbs);
      const root = path[Math.round(t * steps)];
      const a = i * 2.4 + b.rng.jitter(0.4);
      const reach = crownRadius * b.rng.range(0.55, 0.85) * spread;
      const end = root.p.clone().add(new Vector3(Math.cos(a) * reach, b.rng.range(0.25, 0.6) * crown.height * 0.5, Math.sin(a) * reach));
      const mid = root.p.clone().lerp(end, 0.5).add(new Vector3(0, -reach * 0.1, 0));
      tube(b, 'M_Bark', [{ p: root.p.clone(), r: root.r * 0.55 }, { p: mid, r: root.r * 0.34 }, { p: end, r: 0.025 }], b.lod === 0 ? 5 : 3, bark);
    }
  }
  const count = Math.round(clusters * [1, 0.42, 0.16][b.lod]);
  const size = clusterSize * [1, 1.45, 2.1][b.lod];
  // Fibonacci shell plus an inner layer gives an even, lobed crown.
  for (let i = 0; i < count; i += 1) {
    const y = 1 - (2 * (i + 0.5)) / count;
    const a = i * 2.39996;
    const r = Math.sqrt(1 - y * y);
    const lobe = 0.8 + 0.28 * Math.sin(a * 3 + y * 5 + trunk * 31) * r;
    const inner = i % 4 === 0 ? 0.55 : 0.9;
    const k = inner * lobe * b.rng.range(0.88, 1.08);
    const lower = y < 0 ? 0.78 : 1;
    const center = new Vector3(Math.cos(a) * r * crownRadius * k, crown.y + y * (crown.height / 2) * k * lower, Math.sin(a) * r * crownRadius * k);
    leafCluster(b, material, center, size * b.rng.range(0.82, 1.18), crown);
  }
}

export function pineTree(b, { height, trunk, radius, whorls = 15, bare = 0.16, material = 'M_NeedlesPine' }) {
  tube(b, 'M_Bark', [
    { p: new Vector3(0, -0.35, 0), r: trunk * 1.5 },
    { p: new Vector3(0, 0.35, 0), r: trunk },
    { p: new Vector3(b.rng.jitter(0.1), height * 0.55, b.rng.jitter(0.1)), r: trunk * 0.55 },
    { p: new Vector3(0, height * 0.98, 0), r: 0.02 },
  ], b.lod === 0 ? 8 : 4, shade(0.8));
  const levels = Math.round(whorls * [1, 0.72, 0.4][b.lod]);
  for (let i = 0; i < levels; i += 1) {
    const t = i / (levels - 1);
    const y = height * lerp(bare, 0.965, t);
    const reach = radius * (1 - t) ** 0.82 + 0.28;
    const arms = Math.max(4, Math.round(lerp(10, 5, t) * [1, 0.8, 0.6][b.lod]));
    for (let k = 0; k < arms; k += 1) {
      const a = (k / arms) * Math.PI * 2 + i * 0.7 + b.rng.jitter(0.16);
      const size = reach * b.rng.range(0.7, 1.18);
      const width = size * 0.42 + 0.2;
      const level = y + b.rng.jitter((height / levels) * 0.42) * (1 - t * 0.6);
      const droop = lerp(0.42, -0.25, t) * size + b.rng.jitter(0.06);
      const dir = [Math.cos(a), 0, Math.sin(a)];
      const side = [-Math.sin(a), 0, Math.cos(a)];
      const at = (along, across, fall) => [
        dir[0] * size * along + side[0] * across * width,
        level - droop * fall + (across === 0 ? 0 : -0.14 * size),
        dir[2] * size * along + side[2] * across * width,
      ];
      const normal = (p) => new Vector3(p[0] * 0.55, 1.1 + radius * 0.25, p[2] * 0.55).normalize().toArray();
      const tint = (p) => {
        const out = Math.min(1, Math.hypot(p[0], p[2]) / (reach + 0.01));
        return shade(Math.min(1, (0.5 + out * 0.5) * lerp(0.92, 1.1, t)));
      };
      if (b.lod === 0) {
        // Roofed spray: two halves folded along the twig for volume.
        card(b, material, [at(0, 0, 0), at(1, 0, 1), at(1, 1, 1), at(0, 1, 0)], [[0.5, 0], [0.5, 1], [0, 1], [0, 0]], normal, tint);
        card(b, material, [at(0, -1, 0), at(1, -1, 1), at(1, 0, 1), at(0, 0, 0)], [[1, 0], [1, 1], [0.5, 1], [0.5, 0]], normal, tint);
      } else {
        card(b, material, [at(0, -1, 0), at(1, -1, 1), at(1, 1, 1), at(0, 1, 0)], [[1, 0], [1, 1], [0, 1], [0, 0]], normal, tint);
      }
    }
  }
}

export function bush(b, { radius, height, material = 'M_LeavesOak', clusters = 16 }) {
  const crown = { x: 0, y: height * 0.45, z: 0, height, radius };
  const count = Math.round(clusters * [1, 0.5, 0.25][b.lod]);
  for (let i = 0; i < count; i += 1) {
    const a = i * 2.39996;
    const r = Math.sqrt((i + 0.5) / count);
    const y = height * (0.3 + 0.42 * (1 - r) + b.rng.jitter(0.06));
    leafCluster(b, material, new Vector3(Math.cos(a) * r * radius * 0.72, y, Math.sin(a) * r * radius * 0.72), radius * [0.95, 1.2, 1.6][b.lod], crown);
  }
}

export function crossedBlades(b, material, { count, radius, width, height, tint = 1 }) {
  for (let i = 0; i < count; i += 1) {
    const a = b.rng.range(0, Math.PI);
    const r = Math.sqrt(b.rng.next()) * radius;
    const t = b.rng.range(0, Math.PI * 2);
    blade(b, material, Math.cos(t) * r, Math.sin(t) * r, a, width * b.rng.range(0.8, 1.2), height * b.rng.range(0.75, 1.15), tint);
  }
}

export function blade(b, material, x, z, angle, width, height, tint = 1) {
  const dx = (Math.cos(angle) * width) / 2;
  const dz = (Math.sin(angle) * width) / 2;
  const lx = b.rng.jitter(0.1) * height;
  const lz = b.rng.jitter(0.1) * height;
  card(b, material, [
    [x - dx, -0.02, z - dz], [x + dx, -0.02, z + dz],
    [x + dx + lx, height, z + dz + lz], [x - dx + lx, height, z - dz + lz],
  ], FULL, () => [0, 1, 0], (p) => shade((p[1] > 0 ? 1 : 0.72) * tint));
}

// Fractured boulder: icosphere cut by random planes, then roughened.
export function rock(b, { size, cuts = 13, roughness = 0.07, sink = 0.22, seed = 1, material = 'M_Rock', tint = shade(0.95) }) {
  const detail = [9, 4, 1][b.lod];
  const source = new IcosahedronGeometry(1, detail);
  const position = source.getAttribute('position');
  const planes = [];
  for (let i = 0; i < cuts; i += 1) {
    const y = hash2(i, 1, seed) * 1.7 - 0.7;
    const a = hash2(i, 2, seed) * Math.PI * 2;
    const r = Math.sqrt(Math.max(0, 1 - y * y));
    planes.push({ n: new Vector3(Math.cos(a) * r, y, Math.sin(a) * r).normalize(), d: 0.62 + hash2(i, 3, seed) * 0.3 });
  }
  const wave = (x, y, z, f, s) => Math.sin(x * f + s) * Math.sin(y * f * 1.13 + s * 2.1) * Math.sin(z * f * 0.91 + s * 0.7);
  const displaced = [];
  const sums = new Map();
  const key = (p) => p.map((v) => Math.round(v * 1e4)).join(',');
  for (let i = 0; i < position.count; i += 1) {
    const dir = new Vector3().fromBufferAttribute(position, i).normalize();
    let radius = 1;
    for (const plane of planes) {
      const facing = dir.dot(plane.n);
      if (facing > 0.01) radius = Math.min(radius, plane.d / facing);
    }
    radius += roughness * (wave(dir.x, dir.y, dir.z, 5, seed) + 0.5 * wave(dir.x, dir.y, dir.z, 11, seed * 1.7) + 0.3 * wave(dir.x, dir.y, dir.z, 23, seed * 2.3));
    displaced.push([dir.x * radius * size[0] / 2, (dir.y * radius * 0.5 + 0.5 - sink) * size[1], dir.z * radius * size[2] / 2]);
  }
  for (let i = 0; i < displaced.length; i += 3) {
    const n = cross(sub(displaced[i + 1], displaced[i]), sub(displaced[i + 2], displaced[i]));
    for (let k = 0; k < 3; k += 1) {
      const id = key(displaced[i + k]);
      const sum = sums.get(id) ?? [0, 0, 0];
      sums.set(id, [sum[0] + n[0], sum[1] + n[1], sum[2] + n[2]]);
    }
  }
  for (let i = 0; i < displaced.length; i += 3) {
    const points = [displaced[i], displaced[i + 1], displaced[i + 2]];
    const normals = points.map((p) => new Vector3(...sums.get(key(p))).normalize().toArray());
    const flat = cross(sub(points[1], points[0]), sub(points[2], points[0]));
    b.face(material, points, { normals, uvs: points.map((p) => boxUv(p, flat)), tint });
  }
  b.collider([size[0] * 0.8, size[1] * 0.8, size[2] * 0.8], [0, size[1] * (0.42 - sink), 0]);
}
