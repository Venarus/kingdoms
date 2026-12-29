// GLB export. Three.js' GLTFExporter writes geometry, hierarchy and material factors;
// texture references are added afterwards, so all assets share exports/textures.
//
// Layout of a file: scene 0 = LOD0 (default), LOD1, LOD2, COL (collision boxes).
import { BoxGeometry, DoubleSide, FrontSide, Group, Matrix4, Mesh, MeshStandardMaterial, Scene } from 'three';
import { GLTFExporter } from 'three/examples/jsm/exporters/GLTFExporter.js';
import { createFigure } from '../core/figures.js';
import { buildAsset, getAsset, LOD_COUNT, assetTriangles } from '../core/registry.js';
import { materialDef, textureFiles } from '../materials/library.js';

// GLTFExporter needs FileReader, which Node does not have.
if (typeof globalThis.FileReader === 'undefined') {
  globalThis.FileReader = class {
    readAsArrayBuffer(blob) {
      blob.arrayBuffer().then((buffer) => {
        this.result = buffer;
        this.onloadend?.();
      });
    }
  };
}

function exportMaterial(name, cache) {
  if (cache.has(name)) return cache.get(name);
  const def = materialDef(name);
  const material = new MeshStandardMaterial({
    name,
    roughness: def.roughness,
    metalness: def.metallic,
    side: def.doubleSided ? DoubleSide : FrontSide,
    alphaTest: def.mask ? 0.5 : 0,
  });
  if (def.color) material.color.setRGB(...def.color);
  if (def.emissive) material.emissive.setRGB(...def.emissive);
  cache.set(name, material);
  return material;
}

export function assetScenes(id) {
  const asset = getAsset(id);
  const materials = new Map();
  const scenes = [];
  const partMesh = (assetId, lod, name) => {
    const built = buildAsset(assetId, lod);
    const list = built.materials.map((m) => exportMaterial(m, materials));
    const mesh = new Mesh(built.geometry, list.length === 1 ? list[0] : list);
    mesh.name = name;
    return mesh;
  };
  const collisionMaterial = new MeshStandardMaterial({ name: 'M_Collision', color: 0x33ff66 });
  const collisionMeshes = (assetId, prefix) => buildAsset(assetId, 0).colliders.map((box, i) => {
    const mesh = new Mesh(new BoxGeometry(...box.size), collisionMaterial);
    mesh.name = `${prefix}_COL_${i}`;
    new Matrix4().copy(box.matrix).multiply(new Matrix4().makeTranslation(...box.center))
      .decompose(mesh.position, mesh.quaternion, mesh.scale);
    return mesh;
  });

  for (let lod = 0; lod < LOD_COUNT; lod += 1) {
    const scene = new Scene();
    scene.name = `LOD${lod}`;
    if (asset.compose) {
      const root = new Group();
      root.name = `${id}_LOD${lod}`;
      asset.compose().forEach((item, index) => {
        const node = partMesh(item.asset, lod, `${item.asset}_${String(index).padStart(2, '0')}`);
        node.position.set(item.x, item.y ?? 0, item.z);
        node.rotation.y = item.ry ?? 0;
        root.add(node);
      });
      scene.add(root);
    } else {
      scene.add(partMesh(id, lod, `${id}_LOD${lod}`));
    }
    scenes.push(scene);
  }
  scenes[0].children[0].userData = {
    kingdoms: { id, name: asset.name, category: asset.category, region: asset.region, triangles: [0, 1, 2].map((lod) => assetTriangles(id, lod)) },
  };

  const collision = new Scene();
  collision.name = 'COL';
  if (asset.compose) {
    asset.compose().forEach((item, index) => {
      const holder = new Group();
      holder.name = `${item.asset}_${String(index).padStart(2, '0')}_COL`;
      holder.position.set(item.x, item.y ?? 0, item.z);
      holder.rotation.y = item.ry ?? 0;
      holder.add(...collisionMeshes(item.asset, holder.name));
      collision.add(holder);
    });
  } else {
    const boxes = collisionMeshes(id, id);
    if (boxes.length > 0) collision.add(...boxes);
  }
  if (collision.children.length > 0) scenes.push(collision);
  return scenes;
}

export function readGlb(buffer) {
  const view = new DataView(buffer);
  if (view.getUint32(0, true) !== 0x46546c67) throw new Error('Not a GLB file');
  const jsonLength = view.getUint32(12, true);
  const json = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, 20, jsonLength)));
  const binStart = 20 + jsonLength + 8;
  const bin = binStart <= buffer.byteLength ? new Uint8Array(buffer, binStart, view.getUint32(20 + jsonLength, true)) : new Uint8Array(0);
  return { json, bin };
}

export function writeGlb(json, bin) {
  const text = new TextEncoder().encode(JSON.stringify(json));
  const jsonSize = Math.ceil(text.length / 4) * 4;
  const binSize = Math.ceil(bin.length / 4) * 4;
  const out = new Uint8Array(12 + 8 + jsonSize + 8 + binSize);
  const view = new DataView(out.buffer);
  view.setUint32(0, 0x46546c67, true);
  view.setUint32(4, 2, true);
  view.setUint32(8, out.length, true);
  view.setUint32(12, jsonSize, true);
  view.setUint32(16, 0x4e4f534a, true);
  out.fill(0x20, 20, 20 + jsonSize);
  out.set(text, 20);
  view.setUint32(20 + jsonSize, binSize, true);
  view.setUint32(24 + jsonSize, 0x004e4942, true);
  out.set(bin, 28 + jsonSize);
  return out.buffer;
}

// Adds texture references. With `embed(fileName) -> Uint8Array` images go into the file.
export function attachTextures(json, bin, { prefix = '../textures/', embed = null } = {}) {
  const images = new Map();
  const chunks = [bin];
  let size = bin.length;
  json.images = [];
  json.textures = [];
  json.samplers = [{ magFilter: 9729, minFilter: 9987, wrapS: 10497, wrapT: 10497 }];
  const texture = (file) => {
    if (images.has(file)) return images.get(file);
    const image = { name: file.replace('.png', ''), mimeType: 'image/png' };
    if (embed) {
      const data = embed(file);
      const pad = (4 - (size % 4)) % 4;
      chunks.push(new Uint8Array(pad), data);
      size += pad;
      json.bufferViews.push({ buffer: 0, byteOffset: size, byteLength: data.length });
      size += data.length;
      image.bufferView = json.bufferViews.length - 1;
    } else {
      image.uri = prefix + file;
    }
    json.images.push(image);
    json.textures.push({ name: image.name, sampler: 0, source: json.images.length - 1 });
    images.set(file, json.textures.length - 1);
    return images.get(file);
  };
  for (const material of json.materials ?? []) {
    if (material.name === 'M_Collision') continue;
    const def = materialDef(material.name);
    const files = textureFiles(def);
    if (!files) continue;
    const pbr = material.pbrMetallicRoughness ?? (material.pbrMetallicRoughness = {});
    pbr.metallicFactor = def.metallic;
    pbr.roughnessFactor = def.roughness;
    pbr.baseColorTexture = { index: texture(files.baseColor) };
    const orm = texture(files.orm);
    pbr.metallicRoughnessTexture = { index: orm };
    material.occlusionTexture = { index: orm };
    material.normalTexture = { index: texture(files.normal), scale: def.normalScale };
  }
  if (json.images.length === 0) {
    delete json.images;
    delete json.textures;
    delete json.samplers;
  }
  if (embed) {
    const merged = new Uint8Array(size);
    let offset = 0;
    for (const chunk of chunks) {
      merged.set(chunk, offset);
      offset += chunk.length;
    }
    json.buffers[0].byteLength = size;
    return merged;
  }
  return bin;
}

// Figures: one skeleton per file, so every LOD is a file of its own (<id>.glb, <id>_LOD1.glb).
function figureScene(id, lod) {
  const asset = getAsset(id);
  const materials = new Map();
  const { group, clips } = createFigure(id, lod, (name) => exportMaterial(name, materials));
  group.userData = {
    kingdoms: { id, name: asset.name, category: asset.category, region: asset.region, triangles: [0, 1].map((l) => assetTriangles(id, l)), clips: clips.map((c) => c.name) },
  };
  const scene = new Scene();
  scene.name = `LOD${lod}`;
  scene.add(group);
  return { scene, clips };
}

export const exportFiles = (asset) => (asset.figure ? [[asset.id, 0], [`${asset.id}_LOD1`, 1]] : [[asset.id, 0]]);

export async function exportAsset(id, { lod = 0, ...options } = {}) {
  const exporter = new GLTFExporter();
  let input;
  let animations = [];
  if (getAsset(id).figure) {
    const figure = figureScene(id, lod);
    input = figure.scene;
    animations = figure.clips;
  } else {
    input = assetScenes(id);
  }
  const raw = await exporter.parseAsync(input, { binary: true, onlyVisible: false, animations });
  const { json, bin } = readGlb(raw);
  json.scene = 0;
  json.asset.generator = 'KINGDOMS 3D Workshop (THREE.GLTFExporter)';
  const data = attachTextures(json, bin, options);
  return writeGlb(json, data);
}
