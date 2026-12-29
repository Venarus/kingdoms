// All assets of the workshop and the function that turns one into geometry.
import { castleParts, castles } from '../../assets/architecture/castle_aurenhold.js';
import { strongholds } from '../../assets/architecture/strongholds.js';
import { buildings } from '../../assets/buildings/aurenhold.js';
import { workplaces } from '../../assets/buildings/aurenhold_work.js';
import { regionalBuildings } from '../../assets/buildings/regions.js';
import { armies, citizens } from '../../assets/characters/people.js';
import { environment } from '../../assets/environment/milestone_terrain.js';
import { siege } from '../../assets/military/siege.js';
import { fieldAssets } from '../../assets/props/battlefield.js';
import { resources } from '../../assets/props/resources.js';
import { props } from '../../assets/props/village.js';
import { wilds } from '../../assets/vegetation/regional.js';
import { vegetation } from '../../assets/vegetation/temperate.js';
import { FigureBuilder } from '../geometry/character.js';
import { MeshBuilder } from './MeshBuilder.js';

export const LOD_COUNT = 3;
export const ASSETS = [...castles, ...castleParts, ...strongholds, ...buildings, ...workplaces, ...regionalBuildings, ...fieldAssets, ...props, ...resources, ...citizens, ...armies, ...siege, ...vegetation, ...wilds, ...environment];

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
  if (asset.figure) {
    builder.srgbTint = true;
    asset.figure.draw(new FigureBuilder(builder, asset.figure.bones));
    if (!builder.skin) throw new Error(`${id} has no skin weights`);
  } else {
    asset.build(builder);
  }
  const grime = asset.grime ?? 0.34;
  if (grime > 0) builder.applyGrime({ strength: grime, height: asset.category === 'castle' ? 2.6 : 1.1 });
  const { geometry, materials } = builder.build();
  if (asset.figure) geometry.scale(...asset.figure.scale);
  const result = { geometry, materials, colliders: builder.colliders, triangles: geometry.index.count / 3 };
  cache.set(key, result);
  return result;
}

export function assetTriangles(id, lod = 0) {
  const asset = getAsset(id);
  if (!asset.compose) return buildAsset(id, lod).triangles;
  return asset.compose().reduce((sum, item) => sum + buildAsset(item.asset, lod).triangles, 0);
}
