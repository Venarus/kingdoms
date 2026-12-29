// Checks an exported GLB: Khronos glTF validator plus the KINGDOMS asset rules.
import { existsSync, readFileSync } from 'node:fs';
import path from 'node:path';
import validator from 'gltf-validator';
import { ASSETS, getAsset } from '../core/registry.js';
import { readGlb } from '../export/glb.js';
import { MATERIALS } from '../materials/library.js';
import { TEXTURE_DIR } from './paths.js';

const HEIGHT_LIMITS = {
  building: [3, 26], castle: [6, 42], character: [1.2, 3.4], resource: [0.2, 1.2], flag: [2, 11], siege: [1.5, 6], prop: [0.3, 5.7], vegetation: [0.3, 24], environment: [0.8, 9], terrain: [0, 40],
};
const FOLIAGE = new Set(['M_LeavesOak', 'M_LeavesBirch', 'M_NeedlesPine', 'M_NeedlesSnow', 'M_LeavesGold', 'M_Grass', 'M_Wheat']);
const COMPONENTS = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 };
const ARRAYS = { 5121: Uint8Array, 5123: Uint16Array, 5125: Uint32Array, 5126: Float32Array };

export function readAccessor(json, bin, index) {
  const accessor = json.accessors[index];
  const view = json.bufferViews[accessor.bufferView];
  const Type = ARRAYS[accessor.componentType];
  const width = COMPONENTS[accessor.type];
  const start = bin.byteOffset + (view.byteOffset ?? 0) + (accessor.byteOffset ?? 0);
  const stride = view.byteStride ?? width * Type.BYTES_PER_ELEMENT;
  const out = new Type(accessor.count * width);
  const source = new DataView(bin.buffer);
  const read = { 5121: 'getUint8', 5123: 'getUint16', 5125: 'getUint32', 5126: 'getFloat32' }[accessor.componentType];
  for (let i = 0; i < accessor.count; i += 1) {
    for (let c = 0; c < width; c += 1) out[i * width + c] = source[read](start + i * stride + c * Type.BYTES_PER_ELEMENT, true);
  }
  return out;
}

function inspectMesh(json, bin, mesh) {
  const stats = { triangles: 0, degenerate: 0, flipped: 0, checked: 0, invalid: 0 };
  for (const primitive of mesh.primitives) {
    const position = readAccessor(json, bin, primitive.attributes.POSITION);
    const normal = readAccessor(json, bin, primitive.attributes.NORMAL);
    const index = readAccessor(json, bin, primitive.indices);
    const material = json.materials[primitive.material].name;
    for (const value of position) if (!Number.isFinite(value)) stats.invalid += 1;
    if (primitive.attributes.TEXCOORD_0 === undefined && material !== 'M_Collision') stats.invalid += 1;
    for (let i = 0; i < index.length; i += 3) {
      const [a, b, c] = [index[i] * 3, index[i + 1] * 3, index[i + 2] * 3];
      const u = [0, 1, 2].map((k) => position[b + k] - position[a + k]);
      const v = [0, 1, 2].map((k) => position[c + k] - position[a + k]);
      const n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]];
      const size = Math.hypot(...n);
      stats.triangles += 1;
      if (size < 1e-9) {
        stats.degenerate += 1;
        continue;
      }
      if (FOLIAGE.has(material)) continue;
      stats.checked += 1;
      const facing = [0, 1, 2].reduce((sum, k) => sum + n[k] * (normal[a + k] + normal[b + k] + normal[c + k]), 0) / size;
      if (facing < -0.05) stats.flipped += 1;
    }
  }
  return stats;
}

function sceneNodes(json, scene) {
  const list = [];
  const visit = (id) => {
    const node = json.nodes[id];
    list.push(node);
    (node.children ?? []).forEach(visit);
  };
  (scene.nodes ?? []).forEach(visit);
  return list;
}

export async function validateGlb(id, buffer) {
  const asset = getAsset(id);
  const errors = [];
  const warnings = [];
  let json;
  let bin;
  try {
    ({ json, bin } = readGlb(buffer));
  } catch (error) {
    return { id, ok: false, errors: [error.message], warnings, triangles: [], materials: [] };
  }

  const report = await validator.validateBytes(new Uint8Array(buffer), {
    uri: `${id}.glb`,
    maxIssues: 50,
    // Tangents are computed by the importer (MikkTSpace in Unity and Blender) to keep files small.
    ignoredIssues: ['UNUSED_OBJECT', 'NODE_EMPTY', 'MESH_PRIMITIVE_GENERATED_TANGENT_SPACE', 'NODE_SKINNED_MESH_NON_ROOT'],
    externalResourceFunction: (uri) => new Promise((resolve, reject) => {
      const file = path.join(TEXTURE_DIR, path.basename(decodeURIComponent(uri)));
      if (existsSync(file)) resolve(new Uint8Array(readFileSync(file)));
      else reject(new Error(`missing ${uri}`));
    }),
  });
  for (const issue of report.issues.messages) {
    const text = `glTF ${issue.code}: ${issue.message} (${issue.pointer ?? ''})`;
    if (issue.severity === 0) errors.push(text);
    else if (issue.severity === 1) warnings.push(text);
  }

  for (const material of json.materials ?? []) {
    if (material.name === 'M_Collision') continue;
    if (!MATERIALS[material.name]) errors.push(`Material not in the library: ${material.name || '(unnamed)'}`);
    else if (MATERIALS[material.name].texture && !material.pbrMetallicRoughness?.baseColorTexture) errors.push(`Material without textures: ${material.name}`);
  }
  for (const image of json.images ?? []) {
    if (image.uri && !existsSync(path.join(TEXTURE_DIR, path.basename(image.uri)))) errors.push(`Missing texture: ${image.uri}`);
  }

  const inspected = new Map();
  const triangles = [];
  for (let lod = 0; lod < (asset.figure ? 1 : 3); lod += 1) {
    const scene = json.scenes.find((s) => s.name === `LOD${lod}`);
    if (!scene) {
      errors.push(`Missing LOD${lod}`);
      continue;
    }
    let count = 0;
    for (const node of sceneNodes(json, scene)) {
      if (node.mesh === undefined) continue;
      if (!inspected.has(node.mesh)) inspected.set(node.mesh, inspectMesh(json, bin, json.meshes[node.mesh]));
      count += inspected.get(node.mesh).triangles;
    }
    triangles.push(count);
    if (count === 0) errors.push(`LOD${lod} is empty`);
    if (count > asset.budget[lod]) errors.push(`LOD${lod} has ${count} triangles, budget ${asset.budget[lod]}`);
    if (lod > 0 && count > triangles[lod - 1]) errors.push(`LOD${lod} is heavier than LOD${lod - 1}`);
  }
  for (const [index, stats] of inspected) {
    const name = json.meshes[index].name || `mesh ${index}`;
    if (stats.invalid > 0) errors.push(`${name}: ${stats.invalid} invalid values or missing UVs`);
    if (stats.degenerate > stats.triangles * 0.005) errors.push(`${name}: ${stats.degenerate} degenerate triangles`);
    if (stats.flipped > stats.checked * 0.004) errors.push(`${name}: ${stats.flipped} of ${stats.checked} triangles face against their normals`);
  }

  const root = json.nodes[json.scenes[0].nodes[0]];
  if (json.scenes[0].nodes.length !== 1) errors.push('LOD0 must have exactly one root node');
  if (root.translation || root.rotation || root.scale || root.matrix) errors.push('Root node has a transform');
  if (root.name !== `${id}_LOD0`) errors.push(`Root node is named ${root.name}`);

  if (asset.figure) {
    const names = (json.animations ?? []).map((a) => a.name);
    for (const clip of asset.figure.clips()) if (!names.includes(clip.name)) errors.push(`Missing animation: ${clip.name}`);
    if ((json.skins ?? []).length !== 1 || json.skins[0].joints.length !== asset.figure.bones.length) errors.push('Skeleton is incomplete');
    for (const primitive of json.meshes[0].primitives) {
      const weights = readAccessor(json, bin, primitive.attributes.WEIGHTS_0);
      for (let i = 0; i < weights.length; i += 4) {
        if (Math.abs(weights[i] + weights[i + 1] + weights[i + 2] + weights[i + 3] - 1) > 0.01) {
          errors.push('Skin weights do not add up to 1');
          break;
        }
      }
    }
  }
  const sized = asset.figure ? 0 : root.mesh;
  if (!asset.compose && sized !== undefined) {
    const { min, max } = json.accessors[json.meshes[sized].primitives[0].attributes.POSITION];
    const [low, high] = HEIGHT_LIMITS[asset.category];
    const height = max[1] - Math.max(min[1], asset.origin === 'free' ? min[1] : 0);
    if (height < low - 1e-6 || height > high) errors.push(`Height ${height.toFixed(2)} m is outside ${low}..${high} m for ${asset.category}`);
    if (!asset.origin && (min[1] < -1.3 || min[1] > 0.06)) errors.push(`Origin is not on the ground: lowest point ${min[1].toFixed(2)} m`);
    // A flag hangs to one side of its pole.
    if (asset.origin !== 'free' && asset.origin !== 'pole') {
      for (const axis of [0, 2]) {
        const offset = Math.abs(max[axis] + min[axis]) / 2;
        // Weapons and packs reach out to one side.
        if (offset > (max[axis] - min[axis]) * (asset.figure ? 0.45 : 0.3)) errors.push(`Origin is off centre by ${offset.toFixed(2)} m on ${'xyz'[axis]}`);
      }
    }
  }
  if (['building', 'castle'].includes(asset.category) && !json.scenes.some((s) => s.name === 'COL')) errors.push('Missing collision scene');

  return {
    id,
    ok: errors.length === 0,
    errors,
    warnings,
    triangles,
    materials: (json.materials ?? []).map((m) => m.name).filter((n) => n !== 'M_Collision'),
    megabytes: buffer.byteLength / 1e6,
  };
}

export const allIds = () => ASSETS.map((asset) => asset.id);
