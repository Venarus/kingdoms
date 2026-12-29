import assert from 'node:assert/strict';
import { test } from 'node:test';
import { MeshBuilder } from '../src/core/MeshBuilder.js';
import { ASSETS, assetTriangles, buildAsset } from '../src/core/registry.js';
import { Rng } from '../src/core/rng.js';
import { exportAsset, readGlb, writeGlb } from '../src/export/glb.js';
import { box, wallPanel } from '../src/geometry/parts.js';
import { MATERIALS } from '../src/materials/library.js';
import { heightToNormal } from '../src/textures/bake.js';
import { fbm, worley } from '../src/textures/noise.js';
import { decodePng, encodePng } from '../src/textures/png.js';
import { RECIPES } from '../src/textures/recipes.js';
import { validateGlb } from '../src/tools/validate.js';
import { buildLayout, CASTLE, heightAt, riverZ, WATER_LEVEL } from '../assets/scenes/milestone_village.js';

function signedVolume({ geometry }) {
  const p = geometry.getAttribute('position');
  const index = geometry.index;
  let volume = 0;
  for (let i = 0; i < index.count; i += 3) {
    const [a, b, c] = [0, 1, 2].map((k) => {
      const v = index.getX(i + k);
      return [p.getX(v), p.getY(v), p.getZ(v)];
    });
    volume += (a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0])) / 6;
  }
  return volume;
}

test('random numbers are deterministic', () => {
  const a = new Rng('house');
  const b = new Rng('house');
  assert.deepEqual([a.next(), a.next(), a.int(1, 9)], [b.next(), b.next(), b.int(1, 9)]);
  assert.notEqual(new Rng('house').next(), new Rng('tower').next());
});

test('PNG files survive a round trip', () => {
  const pixels = Uint8Array.from({ length: 7 * 5 * 4 }, (_, i) => (i * 37) % 256);
  const decoded = decodePng(encodePng(7, 5, 4, pixels));
  assert.equal(decoded.width, 7);
  assert.equal(decoded.height, 5);
  assert.deepEqual(decoded.pixels, pixels);
});

test('noise tiles at the border', () => {
  for (const y of [0.13, 0.5, 0.91]) {
    assert.ok(Math.abs(fbm(0, y, 6, 6, 4, 3) - fbm(1, y, 6, 6, 4, 3)) < 1e-9);
    assert.ok(Math.abs(worley(0, y, 6, 6, 3).f1 - worley(1, y, 6, 6, 3).f1) < 1e-9);
  }
});

test('surface textures tile without a seam', () => {
  for (const name of ['AUR_StoneWall', 'AUR_RoofTile', 'Planks', 'Thatch']) {
    const { sample } = RECIPES[name];
    let across = 0;
    let inside = 0;
    for (let i = 0; i < 200; i += 1) {
      const t = (i + 0.5) / 200;
      across += Math.abs(sample(0.0002, t).h - sample(0.9998, t).h);
      inside += Math.abs(sample(0.3, t).h - sample(0.3004, t).h);
    }
    assert.ok(across < inside * 4 + 6, `${name}: seam ${across.toFixed(2)} against ${inside.toFixed(2)}`);
  }
});

test('a flat height map gives a flat normal map', () => {
  const normal = heightToNormal(new Float32Array(16).fill(0.4), 4, 4, 8);
  assert.deepEqual([...normal.subarray(0, 3)], [128, 128, 255]);
});

test('beveled boxes are closed and face outwards', () => {
  for (const lod of [0, 1]) {
    const b = new MeshBuilder({ lod });
    box(b, 'M_Timber', [2, 1, 0.5], [3, 4, 5], { bevel: 0.05 });
    const built = b.build();
    const volume = signedVolume(built);
    assert.ok(volume > 0.96 && volume <= 1.0001, `volume ${volume}`);
    assert.equal(built.geometry.index.count / 3, lod === 0 ? 44 : 12);
  }
});

test('wall panels leave the opening free', () => {
  const b = new MeshBuilder({ lod: 1 });
  wallPanel(b, 'M_AUR_Plaster', [[0, 0], [4, 0], [4, 3], [0, 3]], [{ x: 2, y: 1, w: 1, h: 1, arch: null }], { reveal: 0 });
  const { geometry } = b.build();
  const p = geometry.getAttribute('position');
  let area = 0;
  for (let i = 0; i < geometry.index.count; i += 3) {
    const [a, c, d] = [0, 1, 2].map((k) => geometry.index.getX(i + k));
    area += ((p.getX(c) - p.getX(a)) * (p.getY(d) - p.getY(a)) - (p.getX(d) - p.getX(a)) * (p.getY(c) - p.getY(a))) / 2;
  }
  assert.ok(Math.abs(area - 11) < 1e-6, `area ${area}`);
});

test('every asset builds, stays in budget and gets lighter per LOD', () => {
  for (const asset of ASSETS) {
    const counts = [0, 1, 2].map((lod) => assetTriangles(asset.id, lod));
    counts.forEach((count, lod) => assert.ok(count > 0 && count <= asset.budget[lod], `${asset.id} LOD${lod}: ${count}`));
    assert.ok(counts[1] <= counts[0] && counts[2] <= counts[1], `${asset.id}: ${counts}`);
    if (asset.compose) continue;
    for (const name of buildAsset(asset.id, 0).materials) assert.ok(MATERIALS[name], name);
  }
});

test('generation is reproducible', async () => {
  const first = new Uint8Array(await exportAsset('SM_AUR_House_Small_A'));
  const second = new Uint8Array(await exportAsset('SM_AUR_House_Small_A'));
  assert.deepEqual(first, second);
});

test('exported GLB has LOD and collision scenes and shared textures', async () => {
  const { json } = readGlb(await exportAsset('SM_AUR_House_Medium_A'));
  assert.deepEqual(json.scenes.map((s) => s.name), ['LOD0', 'LOD1', 'LOD2', 'COL']);
  assert.ok(json.images.every((image) => image.uri.startsWith('../textures/T_')));
  assert.equal(json.nodes[json.scenes[0].nodes[0]].extras.kingdoms.id, 'SM_AUR_House_Medium_A');
});

test('the assembled castle reuses its wall mesh', async () => {
  const { json } = readGlb(await exportAsset('SM_AUR_Castle_A'));
  const walls = json.nodes.filter((n) => n.name.startsWith('SM_AUR_Castle_Wall_4m') && n.mesh !== undefined && !n.name.includes('COL'));
  assert.ok(walls.length > 60);
  assert.equal(new Set(walls.map((n) => n.mesh)).size, 3);
});

test('the validator accepts a good asset and names injected faults', async () => {
  const good = await exportAsset('SM_Barrel_A');
  assert.deepEqual((await validateGlb('SM_Barrel_A', good)).errors, []);
  const damage = async (change) => {
    const { json, bin } = readGlb(good.slice(0));
    const copy = bin.slice();
    change(json, copy);
    return (await validateGlb('SM_Barrel_A', writeGlb(json, copy))).errors.join('\n');
  };
  assert.match(await damage((json) => { json.materials[0].name = 'Default'; }), /not in the library/);
  assert.match(await damage((json) => { json.images[0].uri = '../textures/T_None_BC.png'; }), /Missing texture/);
  assert.match(await damage((json) => { json.scenes.splice(1, 1); }), /Missing LOD1/);
  assert.match(await damage((json) => { json.nodes[json.scenes[0].nodes[0]].translation = [0, 2, 0]; }), /transform/);
  assert.match(await damage((json, bin) => {
    const primitive = json.meshes[json.nodes[json.scenes[0].nodes[0]].mesh].primitives[0];
    const accessor = json.accessors[primitive.indices];
    const start = (json.bufferViews[accessor.bufferView].byteOffset ?? 0) + (accessor.byteOffset ?? 0);
    const index = new Uint16Array(bin.buffer, start, accessor.count);
    for (let i = 0; i < index.length; i += 3) [index[i], index[i + 1]] = [index[i + 1], index[i]];
  }), /face against their normals/);
  assert.match((await validateGlb('SM_Barrel_A', new ArrayBuffer(64))).errors[0], /Not a GLB/);
});

test('scene layout: castle on its plateau, nothing in the river, no overlapping houses', () => {
  const layout = buildLayout();
  assert.ok(Math.abs(heightAt(CASTLE.x, CASTLE.z) - CASTLE.height) < 0.05);
  assert.ok(heightAt(40, riverZ(40)) < WATER_LEVEL - 1);
  const houses = layout.filter((i) => i.group === 'village' && !/Bridge|Well/.test(i.asset));
  assert.ok(houses.length >= 15);
  for (const [i, a] of houses.entries()) {
    assert.ok(Math.abs(a.z - riverZ(a.x)) > 10 && a.y > WATER_LEVEL, `${a.asset} stands in the river`);
    for (const c of houses.slice(i + 1)) assert.ok(Math.hypot(a.x - c.x, a.z - c.z) > 8, `${a.asset} touches ${c.asset}`);
  }
  assert.ok(new Set(houses.map((h) => h.asset)).size >= 10);
  assert.ok(layout.filter((i) => i.group === 'trees' && i.asset.includes('Tree')).length > 150);
});
