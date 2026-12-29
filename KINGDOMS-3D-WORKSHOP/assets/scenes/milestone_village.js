// First visual milestone: castle on its hill, village, river, fields, forest.
// One set of functions drives the terrain mesh, its texture and all placements.
import { Rng } from '../../src/core/rng.js';
import { clamp, fbm, mix, mixColor, scaleColor, smooth, valueNoise } from '../../src/textures/noise.js';
import { castleLayout } from '../architecture/castle_aurenhold.js';

export const SIZE = 220;
export const WATER_LEVEL = -0.95;
export const CASTLE = { x: 0, z: -40, height: 11 };
const BRIDGE_X = 3;

const toUnit = (v) => (v + SIZE / 2) / SIZE;
const noise = (x, z, cells, octaves, seed) => fbm(clamp(toUnit(x), 0, 0.9999), clamp(toUnit(z), 0, 0.9999), cells, cells, octaves, seed);

export const riverZ = (x) => 87.5 - 3.5 * Math.cos((x - BRIDGE_X) * 0.046);

// Catmull-Rom roads sampled into short segments. h: fixed height, null = follow terrain.
function sampleRoad(points, width, kind) {
  const samples = [];
  for (let i = 0; i < points.length - 1; i += 1) {
    const p0 = points[Math.max(i - 1, 0)];
    const p1 = points[i];
    const p2 = points[i + 1];
    const p3 = points[Math.min(i + 2, points.length - 1)];
    for (let k = 0; k < 14; k += 1) {
      const t = k / 14;
      const at = (c) => 0.5 * (2 * p1[c] + (p2[c] - p0[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t * t + (3 * p1[c] - p0[c] - 3 * p2[c] + p3[c]) * t * t * t);
      samples.push([at(0), at(1)]);
    }
  }
  samples.push(points[points.length - 1]);
  return { samples, width, kind };
}

export const ROADS = [
  sampleRoad([[3, 110], [3, 96], [3, 84], [3, 70], [0, 56], [0, 44]], 2.1, 'dirt'),
  sampleRoad([[0, 44], [9, 34], [21, 25], [24, 11], [13, 1], [2, -7], [0, -16], [0, -24], [0, -31]], 2.1, 'castle'),
  sampleRoad([[0, 44], [-14, 47], [-30, 43], [-47, 45], [-66, 39], [-88, 42], [-110, 38]], 1.8, 'dirt'),
  sampleRoad([[0, 44], [15, 49], [32, 46], [50, 50], [66, 42], [70, 26]], 1.7, 'dirt'),
];

function nearestOnRoad(road, x, z) {
  let best = 1e9;
  let along = 0;
  const { samples } = road;
  for (let i = 1; i < samples.length; i += 1) {
    const [ax, az] = samples[i - 1];
    const [bx, bz] = samples[i];
    const dx = bx - ax;
    const dz = bz - az;
    const t = clamp(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz));
    const d = Math.hypot(x - ax - dx * t, z - az - dz * t);
    if (d < best) {
      best = d;
      along = (i - 1 + t) / (samples.length - 1);
    }
  }
  return { distance: best, along };
}

export function roadDistance(x, z) {
  let best = 1e9;
  for (const road of ROADS) best = Math.min(best, nearestOnRoad(road, x, z).distance - road.width);
  return best;
}

const castleBlend = (x, z) => smooth(54, 28.5, Math.hypot((x - CASTLE.x) * 0.98, z - CASTLE.z));

export function heightAt(x, z) {
  const flat = smooth(26, 62, Math.hypot(x * 0.55, z - 46));
  let h = (noise(x, z, 6, 4, 11) - 0.5) * 3.2 * mix(0.12, 1, flat);
  h += smooth(70, 112, Math.max(Math.abs(x), -z)) * (4 + 9 * noise(x, z, 5, 4, 12));
  h += 2.6 * smooth(20, 4, Math.hypot(x - 78, z - 14));
  const hill = castleBlend(x, z);
  const crag = (noise(x, z, 22, 4, 13) - 0.5) * 2.4 * hill * (1 - hill) * 4;
  h = mix(h, CASTLE.height, hill) + crag;
  const climb = nearestOnRoad(ROADS[1], x, z);
  const grade = CASTLE.height * clamp((climb.along - 0.1) / 0.68);
  h = mix(grade, h, smooth(2.4, 8, climb.distance));
  for (const road of [ROADS[0], ROADS[2], ROADS[3]]) {
    const near = nearestOnRoad(road, x, z).distance;
    h = mix(h * 0.72 - 0.05, h, smooth(1.4, 5, near));
  }
  const river = Math.abs(z - riverZ(x));
  if (river < 17) {
    const bed = -2.7 + (noise(x, z, 30, 3, 14) - 0.5) * 0.5;
    const bank = mix(Math.min(h, 0.9), h, smooth(9, 17, river));
    h = mix(bed, bank, smooth(2.2, 7.4, river));
  }
  return h;
}

// Values sampled on a grid once and read back with bilinear filtering.
function sampledField(cells, evaluate) {
  const n = cells + 1;
  const data = new Float32Array(n * n);
  for (let j = 0; j < n; j += 1) {
    for (let i = 0; i < n; i += 1) data[j * n + i] = evaluate((i / cells - 0.5) * SIZE, (j / cells - 0.5) * SIZE);
  }
  return (x, z) => {
    const fx = clamp(toUnit(x)) * cells;
    const fz = clamp(toUnit(z)) * cells;
    const i = Math.min(Math.floor(fx), cells - 1);
    const j = Math.min(Math.floor(fz), cells - 1);
    const a = mix(data[j * n + i], data[j * n + i + 1], fx - i);
    const c = mix(data[(j + 1) * n + i], data[(j + 1) * n + i + 1], fx - i);
    return mix(a, c, fz - j);
  };
}

// Trodden earth around houses, stalls and the barnyard.
function yardAmount(x, z) {
  let amount = 0;
  for (const [asset, hx, hz, target, radius] of HOUSES) {
    const strength = /Inn|Wealthy|Chapel/.test(asset) ? 1 : 0.46;
    const reach = radius * 0.95;
    const dx = target[0] - hx;
    const dz = target[1] - hz;
    const size = Math.hypot(dx, dz);
    const d = Math.hypot(x - hx - (dx / size) * radius * 0.45, z - hz - (dz / size) * radius * 0.45);
    amount = Math.max(amount, strength * smooth(reach + 1.6, reach - 1.8, d));
  }
  return amount;
}

// Returns the function (u, v) -> colour, height detail and roughness of the ground texture.
export function createTerrainSampler() {
  const heights = sampledField(440, heightAt);
  const roads = sampledField(880, roadDistance);
  const yards = sampledField(440, yardAmount);
  return (u, v) => terrainSample(u, v, heights, roads, yards);
}

function terrainSample(u, v, heightField, roadField, yardField) {
  const x = u * SIZE - SIZE / 2;
  const z = v * SIZE - SIZE / 2;
  const h = heightField(x, z);
  const e = 0.8;
  const slope = Math.hypot(heightField(x + e, z) - h, heightField(x, z + e) - h) / e;
  const roadAt = roadField(x, z);
  const broad = fbm(u, v, 14, 14, 4, 71);
  const patch = fbm(u, v, 46, 46, 3, 72);
  const fine = fbm(u, v, 420, 420, 4, 73);
  let grass = mixColor([0.27, 0.34, 0.135], [0.44, 0.46, 0.2], broad * 0.75 + patch * 0.3);
  grass = mixColor(grass, [0.52, 0.47, 0.24], smooth(0.56, 0.72, fbm(u, v, 24, 24, 3, 74)) * 0.55);
  let color = scaleColor(grass, 0.74 + fine * 0.5);
  let height = 0.4 + fine * 0.35 + patch * 0.2;
  let rough = 0.95;

  const rockAmount = smooth(0.42, 0.72, slope + (patch - 0.5) * 0.32) * smooth(2.4, 6, roadAt + 2.4);
  const strata = fbm(u, v, 60, 190, 4, 75);
  const rockColor = scaleColor(mixColor([0.36, 0.33, 0.29], [0.6, 0.56, 0.48], strata), 0.7 + fine * 0.55);
  color = mixColor(color, rockColor, rockAmount);
  height = mix(height, 0.3 + strata * 0.7, rockAmount);

  const river = Math.abs(z - riverZ(x));
  const mud = smooth(9.6, 6.6, river + (patch - 0.5) * 3);
  color = mixColor(color, scaleColor([0.45, 0.38, 0.27], 0.72 + fine * 0.5), mud);

  const yardNoise = (patch - 0.5) * 3.4 + (fine - 0.5) * 1.6 + (broad - 0.5) * 3;
  const road = roadAt;
  const yard = smooth(0.32, 0.78, yardField(x, z) + (patch - 0.5) * 0.7 + (fine - 0.5) * 0.35) * 0.85;
  const dirt = Math.max(smooth(1.5, -0.7, road + yardNoise * 0.6), yard);
  const rut = smooth(0.35, 0, Math.abs(Math.abs(road + 1.2) - 0.05));
  const dirtColor = scaleColor(mixColor([0.4, 0.31, 0.21], [0.56, 0.46, 0.33], broad * 0.5 + patch * 0.5), (0.74 + fine * 0.48) * (1 - rut * 0.14));
  color = mixColor(color, dirtColor, dirt);
  height = mix(height, 0.35 + fine * 0.35 - rut * 0.12, dirt);

  const square = smooth(13, 9.6, Math.hypot(x, (z - 44) * 1.12) + yardNoise * 1.5);
  const court = smooth(23.5, 20.5, Math.hypot(x - CASTLE.x, (z - CASTLE.z) * 1.08) + yardNoise * 1.1);
  const paved = Math.max(square, court);
  if (paved > 0) {
    const cell = 0.62;
    const row = Math.floor(z / cell);
    const cx = x / cell + (row % 2 ? 0.5 : 0) + (valueNoise(u, v, 200, 200, 76) - 0.5) * 0.35;
    const fx = Math.abs(cx - Math.floor(cx) - 0.5) * 2;
    const fz = Math.abs(z / cell - row - 0.5) * 2;
    const joint = smooth(1, 0.68, Math.max(fx, fz));
    const id = valueNoise(Math.floor(cx) / 997 + 0.5, row / 997 + 0.5, 991, 991, 77);
    const cobble = scaleColor(mixColor([0.41, 0.37, 0.31], [0.58, 0.53, 0.45], id * 0.7 + broad * 0.3), (0.76 + fine * 0.4) * mix(0.58, 1, joint));
    color = mixColor(color, cobble, paved);
    height = mix(height, joint * 0.7 + fine * 0.2, paved);
  }
  return { c: color, h: height, r: rough, m: 0 };
}

// ---- placements ----------------------------------------------------------
const FIELDS = [
  { x: -62, z: 60, nx: 5, nz: 2, asset: 'SM_WheatField_6m' },
  { x: 42, z: 64, nx: 4, nz: 2, asset: 'SM_WheatField_6m' },
  { x: -36, z: 62, nx: 3, nz: 2, asset: 'SM_Furrows_6m' },
  { x: 48, z: 32, nx: 3, nz: 2, asset: 'SM_Furrows_6m' },
];

// [asset, x, z, target the front looks at, footprint radius]
const HOUSES = [
  ['SM_AUR_Inn_A', -13.5, 33, [-7, 44], 7],
  ['SM_AUR_House_Wealthy_A', 15.5, 59, [9, 46], 6.4],
  ['SM_AUR_Chapel_A', -17, 61, [-10, 47], 8.5],
  ['SM_AUR_House_Medium_A', 2, 31.5, [-1, 44], 4.8],
  ['SM_AUR_House_Medium_B', -27, 33.5, [-28, 43], 5.2],
  ['SM_AUR_House_Medium_C', -40, 34.5, [-40, 44], 6.2],
  ['SM_AUR_House_Small_A', -31, 53, [-31, 43], 4.4],
  ['SM_AUR_House_Small_B', -44, 54.5, [-45, 45], 4],
  ['SM_AUR_House_Medium_A', -55, 33.5, [-55, 42], 4.8],
  ['SM_AUR_House_Small_A', -69, 49.5, [-67, 39], 4.4],
  ['SM_AUR_Barn_A', -74, 30, [-68, 39], 7],
  ['SM_AUR_Blacksmith_A', 30, 56.5, [30, 46], 5.6],
  ['SM_AUR_House_Medium_B', 27, 36, [26, 47], 5.2],
  ['SM_AUR_House_Small_B', 38.5, 38, [38, 47], 4],
  ['SM_AUR_House_Small_A', 60, 55.5, [58, 47], 4.4],
  ['SM_AUR_House_Medium_C', 11.5, 72, [3, 70], 6.2],
  ['SM_AUR_House_Small_A', -6.5, 71.5, [3, 71.5], 4.4],
  ['SM_AUR_Windmill_A', 78, 14, [68, 30], 5],
];

export function buildLayout() {
  const rng = new Rng('milestone_village');
  const items = [];
  const blocked = [];
  const put = (asset, x, z, ry = 0, { y, scale = 1, group = 'props' } = {}) => {
    items.push({ asset, x, y: y ?? heightAt(x, z), z, ry, scale, group });
  };

  for (const item of castleLayout()) {
    put(item.asset, CASTLE.x + item.x, CASTLE.z + item.z, item.ry, { y: CASTLE.height, group: 'castle' });
  }
  blocked.push([CASTLE.x, CASTLE.z, 31]);

  for (const [asset, x, z, target, radius] of HOUSES) {
    const ry = Math.atan2(target[0] - x, target[1] - z);
    let ground = 0;
    for (const [ox, oz] of [[0, 0], [0.6, 0.6], [-0.6, 0.6], [0.6, -0.6], [-0.6, -0.6]]) ground += heightAt(x + ox * radius, z + oz * radius) / 5;
    put(asset, x, z, ry, { y: ground, group: 'village' });
    blocked.push([x, z, radius + 1.6]);
  }

  put('SM_Bridge_Stone_A', BRIDGE_X, 84, Math.PI / 2, { y: 0.05, group: 'village' });
  blocked.push([BRIDGE_X, 84, 8]);

  // Market square
  put('SM_Well_A', 0.5, 45.5, 0.3, { group: 'village' });
  for (const [x, z, ry] of [[-7.6, 46.4, 1.75], [-6.8, 51.2, 2.3], [6.6, 39.6, -0.85], [7.8, 44.6, -1.6]]) put('SM_MarketStall_A', x, z, ry);
  put('SM_Cart_A', -3.6, 39, 2.5);
  put('SM_Cart_A', -66, 33.5, -0.8);
  put('SM_Cart_A', 22.5, 52.5, 0.7);
  for (const [x, z] of [[-9, 50.5], [-9.6, 49.8], [8.8, 41.6], [24.4, 55.5], [-71, 36.5]]) put('SM_Barrel_A', x, z, rng.range(0, 6));
  for (const [x, z] of [[-9.8, 48.7], [9.2, 40.8], [35.6, 54.4], [-62.8, 32.6]]) put('SM_Crate_A', x, z, rng.range(0, 1.5));
  for (const [x, z] of [[-64, 27], [-61, 30], [-82, 36], [66, 60.5], [69, 63.5]]) put('SM_Haystack_A', x, z, rng.range(0, 6), { scale: rng.range(0.9, 1.15) });

  for (const field of FIELDS) {
    const width = field.nx * 6;
    const depth = field.nz * 6;
    let ground = 0;
    for (let i = 0; i < field.nx; i += 1) {
      for (let k = 0; k < field.nz; k += 1) ground = Math.max(ground, heightAt(field.x + i * 6 + 3, field.z + k * 6 + 3));
    }
    for (let i = 0; i < field.nx; i += 1) {
      for (let k = 0; k < field.nz; k += 1) put(field.asset, field.x + i * 6 + 3, field.z + k * 6 + 3, 0, { y: heightAt(field.x + i * 6 + 3, field.z + k * 6 + 3) + 0.12, group: 'fields' });
    }
    const wheat = field.asset.includes('Wheat');
    for (let i = 0; i < width / 3; i += 1) {
      for (const z of [field.z - 0.7, field.z + depth + 0.7]) {
        const x = field.x + 1.5 + i * 3;
        if (roadDistance(x, z) > 0.8) put(wheat ? 'SM_Fence_3m' : 'SM_FieldWall_3m', x, z, 0, { group: 'fields' });
      }
    }
    for (let k = 0; k < depth / 3; k += 1) {
      for (const x of [field.x - 0.7, field.x + width + 0.7]) {
        if (k === 1 && x > field.x) continue;
        const z = field.z + 1.5 + k * 3;
        if (roadDistance(x, z) > 0.8) put(wheat ? 'SM_Fence_3m' : 'SM_FieldWall_3m', x, z, Math.PI / 2, { group: 'fields' });
      }
    }
    void ground;
    blocked.push([field.x + width / 2, field.z + depth / 2, Math.hypot(width, depth) / 2 + 0.5]);
  }

  const free = (x, z, margin) => blocked.every(([bx, bz, r]) => Math.hypot(x - bx, z - bz) > r + margin)
    && roadDistance(x, z) > margin * 0.8 + 0.6
    && Math.abs(z - riverZ(x)) > 7.6 + margin * 0.5;
  blocked.push([0, 44, 11.5]);
  const inVillage = (x, z) => Math.hypot(x * 0.55, z - 47) < 30;

  // Trees: spruce forest north and on high ground, broadleaf in the valley.
  const trees = [];
  for (let attempt = 0; attempt < 6000 && trees.length < 380; attempt += 1) {
    const x = rng.range(-106, 106);
    const z = rng.range(-106, 106);
    const density = noise(x, z, 9, 3, 31);
    const edge = smooth(52, 96, Math.max(Math.abs(x), -z));
    const village = inVillage(x, z);
    const chance = village ? 0.09 : clamp((density - 0.44) * 3.2 + edge * 0.62);
    if (!rng.chance(chance) || !free(x, z, 1.6)) continue;
    if (Math.hypot(x - CASTLE.x, z - CASTLE.z) < 40 && rng.chance(0.75)) continue;
    const spacing = village ? 5 : 3.3;
    if (trees.some(([tx, tz]) => Math.hypot(tx - x, tz - z) < spacing)) continue;
    trees.push([x, z]);
    const conifer = !village && rng.chance(clamp((-z + 18) / 70 + heightAt(x, z) * 0.04, 0.06, 0.94));
    const asset = conifer ? rng.pick(['SM_Tree_Pine_A', 'SM_Tree_Pine_A', 'SM_Tree_Pine_B']) : rng.pick(['SM_Tree_Oak_A', 'SM_Tree_Oak_B', 'SM_Tree_Linden_A']);
    put(asset, x, z, rng.range(0, 6.28), { scale: rng.range(0.78, 1.18), group: 'trees' });
  }
  // Woods outside the map edge hide the horizon of the playable area.
  for (let i = 0; i < 900; i += 1) {
    const x = rng.range(-250, 250);
    const z = rng.range(-250, 230);
    const outside = Math.max(Math.abs(x), Math.abs(z)) - 108;
    if (outside < 0 || Math.abs(z - riverZ(x)) < 13 || roadDistance(x, z) < 4 || valueNoise((x + 300) / 600, (z + 300) / 600, 14, 14, 61) < 0.36) continue;
    const conifer = z < 20 || rng.chance(0.35);
    put(conifer ? rng.pick(['SM_Tree_Pine_A', 'SM_Tree_Pine_B']) : rng.pick(['SM_Tree_Oak_A', 'SM_Tree_Linden_A']), x, z, rng.range(0, 6.28), { scale: rng.range(0.9, 1.35), group: 'trees' });
  }
  for (let i = 0; i < 900; i += 1) {
    const x = rng.range(-100, 100);
    const z = rng.range(-90, 104);
    if (noise(x, z, 16, 3, 41) < 0.55 || !free(x, z, 0.4)) continue;
    put('SM_Bush_A', x, z, rng.range(0, 6.28), { scale: rng.range(0.55, 1.15), group: 'trees' });
  }
  // Rocks where the castle hill is steep, and along the river
  for (let i = 0; i < 1500; i += 1) {
    const x = rng.range(-64, 64);
    const z = rng.range(-96, 16);
    const slope = Math.hypot(heightAt(x + 1, z) - heightAt(x, z), heightAt(x, z + 1) - heightAt(x, z));
    if (slope < 0.36 || !free(x, z, 0.7) || !rng.chance(0.3)) continue;
    const big = rng.chance(0.2);
    put(big ? 'SM_Rock_Cliff_A' : rng.pick(['SM_Rock_A', 'SM_Rock_B']), x, z, rng.range(0, 6.28), { scale: big ? rng.range(0.35, 0.62) : rng.range(0.5, 1.2), group: 'rocks' });
  }
  for (let i = 0; i < 130; i += 1) {
    const x = rng.range(-105, 105);
    if (Math.abs(x - BRIDGE_X) < 7) continue;
    const z = riverZ(x) + (rng.chance(0.5) ? 1 : -1) * rng.range(5.2, 7.6);
    put(rng.pick(['SM_Rock_A', 'SM_Rock_B']), x, z, rng.range(0, 6.28), { scale: rng.range(0.22, 0.6), group: 'rocks' });
  }
  for (let i = 0; i < 7000; i += 1) {
    const x = rng.range(-105, 105);
    const z = rng.range(-100, 106);
    if (!free(x, z, 0.1) || noise(x, z, 30, 2, 51) < 0.42) continue;
    if (Math.hypot(x, z - 44) < 13.5 || yardAmount(x, z) > 0.2) continue;
    put('SM_Grass_A', x, z, rng.range(0, 6.28), { scale: rng.range(0.7, 1.35), group: 'grass' });
  }
  return items;
}
