// All assets of the workshop and the function that turns one into geometry.
import { castleParts, castles } from '../../assets/architecture/castle_aurenhold.js';
import { buildings } from '../../assets/buildings/aurenhold.js';
import { environment } from '../../assets/environment/milestone_terrain.js';
import { props } from '../../assets/props/village.js';
import { vegetation } from '../../assets/vegetation/temperate.js';
import { MeshBuilder } from './MeshBuilder.js';

export const LOD_COUNT = 3;
export const ASSETS = [...castles, ...castleParts, ...buildings, ...props, ...vegetation, ...environment];

const byId = new Map(ASSETS.map((asset) => [asset.id, asset]));

export function getAsset(id) {
  const asset = byId.get(id);
  if (!asset) throw new Error(`Unknown asset: ${id}`);
  return asset;
}

const cache = new Map();

// { geometry, materials: [name], colliders, triangles } for a single-mesh asset.
export function buildAsset(id, lod = 0) {
  const key = `${id}|${lod}`;
  if (cache.has(key)) return cache.get(key);
  const asset = getAsset(id);
  if (asset.compose) throw new Error(`${id} is assembled from other assets`);
  const builder = new MeshBuilder({ lod, seed: id });
  asset.build(builder);
  const grime = asset.grime ?? 0.34;
  if (grime > 0) builder.applyGrime({ strength: grime, height: asset.category === 'castle' ? 2.6 : 1.1 });
  const { geometry, materials } = builder.build();
  const result = { geometry, materials, colliders: builder.colliders, triangles: geometry.index.count / 3 };
  cache.set(key, result);
  return result;
}

export function assetTriangles(id, lod = 0) {
  const asset = getAsset(id);
  if (!asset.compose) return buildAsset(id, lod).triangles;
  return asset.compose().reduce((sum, item) => sum + buildAsset(item.asset, lod).triangles, 0);
}
