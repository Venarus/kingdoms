// Live Three.js materials for the preview, built from the same library as the exporter.
import * as THREE from 'three';
import { MATERIALS, materialDef, textureFiles } from '../materials/library.js';

const loader = new THREE.TextureLoader();
const textures = new Map();
const materials = new Map();
let pending = 0;

export const loadingTextures = () => pending;

function texture(file, colorSpace) {
  if (!textures.has(file)) {
    pending += 1;
    const map = loader.load(`/exports/textures/${file}`, () => { pending -= 1; }, undefined, () => {
      pending -= 1;
      console.error(`Texture missing: ${file}`);
    });
    map.flipY = false;
    map.wrapS = THREE.RepeatWrapping;
    map.wrapT = THREE.RepeatWrapping;
    map.anisotropy = 8;
    map.colorSpace = colorSpace;
    textures.set(file, map);
  }
  return textures.get(file);
}

export function previewMaterial(name) {
  if (materials.has(name)) return materials.get(name);
  const def = materialDef(name);
  const material = new THREE.MeshStandardMaterial({
    name,
    vertexColors: true,
    side: def.doubleSided ? THREE.DoubleSide : THREE.FrontSide,
    shadowSide: THREE.DoubleSide,
    alphaTest: def.mask ? 0.5 : 0,
  });
  const files = textureFiles(def);
  if (files) {
    material.map = texture(files.baseColor, THREE.SRGBColorSpace);
    material.normalMap = texture(files.normal, THREE.NoColorSpace);
    const orm = texture(files.orm, THREE.NoColorSpace);
    material.aoMap = orm;
    material.roughnessMap = orm;
    material.metalnessMap = orm;
  }
  if (def.emissive) material.emissive.setRGB(...def.emissive);
  materials.set(name, material);
  syncMaterial(name);
  return material;
}

// Copies library values into the live material.
export function syncMaterial(name) {
  const def = MATERIALS[name];
  const material = materials.get(name);
  if (!material) return;
  material.color.setRGB(...(def.color ?? [1, 1, 1]));
  material.roughness = def.roughness;
  material.metalness = def.metallic;
  const scale = def.normalScale ?? 1;
  material.normalScale.set(scale, -scale);
}
