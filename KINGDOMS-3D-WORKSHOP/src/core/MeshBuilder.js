// Collects faces per material and turns them into one BufferGeometry whose
// groups become glTF primitives (Unity submeshes).
// Conventions: metres, +Y up, front of an asset faces +Z, counter-clockwise front faces.
import { BufferAttribute, BufferGeometry, Matrix3, Matrix4, Vector3 } from 'three';
import { materialDef } from '../materials/library.js';
import { Rng } from './rng.js';

const _p = new Vector3();
const _n = new Vector3();

export class MeshBuilder {
  constructor({ lod = 0, seed = 1 } = {}) {
    this.lod = lod;
    this.rng = new Rng(seed);
    this.groups = new Map();
    this.matrix = new Matrix4();
    this.normalMatrix = new Matrix3();
    this.stack = [];
    this.colliders = [];
    this.tint = [1, 1, 1];
    // Shared parts name Aurenhold materials; a people's palette replaces them with its own.
    this.palette = {};
    // Skinned meshes: function (x, y, z) => [[bone, weight], ...] for the part being drawn.
    this.skin = null;
    this.skinOffset = [0, 0, 0];
    // Figures give their dyes as sRGB; COLOR_0 is linear.
    this.srgbTint = false;
  }

  // ---- transforms -------------------------------------------------------
  push(matrix) {
    this.stack.push(this.matrix.clone());
    this.matrix.multiply(matrix);
    this.normalMatrix.getNormalMatrix(this.matrix);
  }

  pop() {
    this.matrix.copy(this.stack.pop());
    this.normalMatrix.getNormalMatrix(this.matrix);
  }

  at({ x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0, scale = 1 }, draw) {
    const matrix = new Matrix4().makeTranslation(x, y, z);
    if (ry) matrix.multiply(new Matrix4().makeRotationY(ry));
    if (rx) matrix.multiply(new Matrix4().makeRotationX(rx));
    if (rz) matrix.multiply(new Matrix4().makeRotationZ(rz));
    if (scale !== 1) matrix.multiply(new Matrix4().makeScale(scale, scale, scale));
    this.withMatrix(matrix, draw);
  }

  withMatrix(matrix, draw) {
    this.push(matrix);
    draw();
    this.pop();
  }

  // ---- raw geometry -----------------------------------------------------
  group(name) {
    const material = this.palette[name] ?? name;
    let group = this.groups.get(material);
    if (!group) {
      group = { tile: materialDef(material).tile, pos: [], nor: [], uv: [], col: [], idx: [], bones: [], weights: [] };
      this.groups.set(material, group);
    }
    return group;
  }

  // uv is in metres and is divided by the tile size of the material.
  vertex(group, p, n, u, v, tint = this.tint, rawUv = false) {
    _p.set(p[0], p[1], p[2]).applyMatrix4(this.matrix);
    _n.set(n[0], n[1], n[2]).applyMatrix3(this.normalMatrix).normalize();
    group.pos.push(_p.x, _p.y, _p.z);
    group.nor.push(_n.x, _n.y, _n.z);
    if (rawUv) group.uv.push(u, v);
    else group.uv.push(u / group.tile, v / group.tile);
    if (this.srgbTint) group.col.push(tint[0] ** 2.2, tint[1] ** 2.2, tint[2] ** 2.2);
    else group.col.push(tint[0], tint[1], tint[2]);
    if (this.skin) {
      const list = this.skin(_p.x - this.skinOffset[0], _p.y - this.skinOffset[1], _p.z - this.skinOffset[2]).filter(([, weight]) => weight > 0);
      for (let i = 0; i < 4; i += 1) {
        group.bones.push(list[i] ? list[i][0] : 0);
        group.weights.push(list[i] ? list[i][1] : 0);
      }
    }
    return group.pos.length / 3 - 1;
  }

  // Flat polygon fan. Points must run counter-clockwise seen from outside.
  // `uvs` is a list of [u, v] in metres; without it the face is box-mapped.
  face(material, points, { uvs, tint, rawUv = false, normal, normals } = {}) {
    const group = this.group(material);
    const n = normal ?? faceNormal(points);
    if (!n) return;
    const ids = points.map((p, i) => {
      const uv = uvs ? uvs[i] : boxUv(p, n);
      return this.vertex(group, p, normals ? normals[i] : n, uv[0], uv[1], tint, rawUv);
    });
    for (let i = 1; i < ids.length - 1; i += 1) group.idx.push(ids[0], ids[i], ids[i + 1]);
  }

  // Smooth surface: point(i, j) for i in 0..nu, j in 0..nv, normals from neighbours.
  // Winding: d/du x d/dv points outwards.
  surface(material, nu, nv, point, { uv, tint, wrapU = false, rawUv = false, normalFn } = {}) {
    const group = this.group(material);
    const points = [];
    for (let j = 0; j <= nv; j += 1) {
      for (let i = 0; i <= nu; i += 1) points.push(point(i, j));
    }
    const at = (i, j) => points[j * (nu + 1) + i];
    const base = group.pos.length / 3;
    for (let j = 0; j <= nv; j += 1) {
      for (let i = 0; i <= nu; i += 1) {
        const left = wrapU && i === 0 ? at(nu - 1, j) : at(Math.max(i - 1, 0), j);
        const right = wrapU && i === nu ? at(1, j) : at(Math.min(i + 1, nu), j);
        const down = at(i, Math.max(j - 1, 0));
        const up = at(i, Math.min(j + 1, nv));
        let n = normalFn ? normalFn(i, j, at(i, j)) : cross(sub(right, left), sub(up, down));
        if (length(n) < 1e-9) n = [0, 1, 0];
        const map = uv ? uv(i, j, at(i, j)) : [i, j];
        const color = typeof tint === 'function' ? tint(i, j, at(i, j)) : tint;
        this.vertex(group, at(i, j), n, map[0], map[1], color, rawUv);
      }
    }
    for (let j = 0; j < nv; j += 1) {
      for (let i = 0; i < nu; i += 1) {
        const a = base + j * (nu + 1) + i;
        const b = a + 1;
        const c = a + nu + 1;
        const d = c + 1;
        const pa = at(i, j);
        const pb = at(i + 1, j);
        const pc = at(i, j + 1);
        const pd = at(i + 1, j + 1);
        if (triangleArea(pa, pb, pd) > 1e-8) group.idx.push(a, b, d);
        if (triangleArea(pa, pd, pc) > 1e-8) group.idx.push(a, d, c);
      }
    }
  }

  // Box collider in the current transform; exported as the COL scene of the GLB.
  collider(size, center) {
    this.colliders.push({ size, center, matrix: this.matrix.clone() });
  }

  // ---- output -----------------------------------------------------------
  get triangleCount() {
    let count = 0;
    for (const group of this.groups.values()) count += group.idx.length / 3;
    return count;
  }

  // Darkens vertices near the ground: cheap contact grime, stored in COLOR_0.
  applyGrime({ height = 1.1, strength = 0.34 } = {}) {
    for (const group of this.groups.values()) {
      for (let i = 0; i < group.pos.length / 3; i += 1) {
        const t = Math.min(Math.max(group.pos[i * 3 + 1] / height, 0), 1);
        const shade = 1 - strength * (1 - t) * (1 - t);
        group.col[i * 3] *= shade;
        group.col[i * 3 + 1] *= shade;
        group.col[i * 3 + 2] *= shade * (0.94 + 0.06 * t);
      }
    }
  }

  build() {
    const materials = [];
    const geometry = new BufferGeometry();
    let vertexCount = 0;
    let indexCount = 0;
    for (const group of this.groups.values()) {
      vertexCount += group.pos.length / 3;
      indexCount += group.idx.length;
    }
    const pos = new Float32Array(vertexCount * 3);
    const nor = new Float32Array(vertexCount * 3);
    const uv = new Float32Array(vertexCount * 2);
    const col = new Uint8Array(vertexCount * 4);
    const idx = vertexCount > 65535 ? new Uint32Array(indexCount) : new Uint16Array(indexCount);
    let vertexOffset = 0;
    let indexOffset = 0;
    for (const [name, group] of this.groups) {
      if (group.idx.length === 0) continue;
      pos.set(group.pos, vertexOffset * 3);
      nor.set(group.nor, vertexOffset * 3);
      uv.set(group.uv, vertexOffset * 2);
      const count = group.pos.length / 3;
      for (let i = 0; i < count; i += 1) {
        for (let c = 0; c < 3; c += 1) {
          const value = Math.min(Math.max(group.col[i * 3 + c], 0), 1);
          col[(vertexOffset + i) * 4 + c] = Math.round(value * 255);
        }
        col[(vertexOffset + i) * 4 + 3] = 255;
      }
      for (let i = 0; i < group.idx.length; i += 1) idx[indexOffset + i] = group.idx[i] + vertexOffset;
      geometry.addGroup(indexOffset, group.idx.length, materials.length);
      materials.push(name);
      vertexOffset += count;
      indexOffset += group.idx.length;
    }
    geometry.setAttribute('position', new BufferAttribute(pos, 3));
    geometry.setAttribute('normal', new BufferAttribute(nor, 3));
    geometry.setAttribute('uv', new BufferAttribute(uv, 2));
    geometry.setAttribute('color', new BufferAttribute(col, 4, true));
    if (this.skin) {
      const groups = [...this.groups.values()].filter((g) => g.idx.length > 0);
      geometry.setAttribute('skinIndex', new BufferAttribute(new Uint8Array(groups.flatMap((g) => g.bones)), 4));
      geometry.setAttribute('skinWeight', new BufferAttribute(new Float32Array(groups.flatMap((g) => g.weights)), 4));
    }
    geometry.setIndex(new BufferAttribute(idx, 1));
    geometry.computeBoundingBox();
    geometry.computeBoundingSphere();
    return { geometry, materials };
  }
}

// ---- small vector helpers ----------------------------------------------
export const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
export const cross = (a, b) => [
  a[1] * b[2] - a[2] * b[1],
  a[2] * b[0] - a[0] * b[2],
  a[0] * b[1] - a[1] * b[0],
];
export const length = (a) => Math.hypot(a[0], a[1], a[2]);
export const lerp = (a, b, t) => a + (b - a) * t;

export function triangleArea(a, b, c) {
  return length(cross(sub(b, a), sub(c, a))) / 2;
}

export function faceNormal(points) {
  let n = [0, 0, 0];
  for (let i = 1; i < points.length - 1; i += 1) {
    const c = cross(sub(points[i], points[0]), sub(points[i + 1], points[0]));
    n = [n[0] + c[0], n[1] + c[1], n[2] + c[2]];
  }
  const size = length(n);
  return size < 1e-10 ? null : [n[0] / size, n[1] / size, n[2] / size];
}

// Texture grain runs along V, which is the local Y axis on vertical faces.
export function boxUv(p, n) {
  const ax = Math.abs(n[0]);
  const ay = Math.abs(n[1]);
  const az = Math.abs(n[2]);
  if (ay >= ax && ay >= az) return [p[0], p[2]];
  if (ax >= az) return [p[2], p[1]];
  return [p[0], p[1]];
}
