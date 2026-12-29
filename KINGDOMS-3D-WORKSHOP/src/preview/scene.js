// Milestone scene: loads the exported layout, instances the assets and adds the strategy camera.
import * as THREE from 'three';
import { heightAt } from '../../assets/scenes/milestone_village.js';
import { assetTriangles, buildAsset, getAsset } from '../core/registry.js';
import { applyOverrides } from '../materials/library.js';
import { IsoCamera } from './IsoCamera.js';
import { Lighting, PRESETS } from './lighting.js';
import { loadingTextures, previewMaterial } from './materials.js';

const $ = (id) => document.getElementById(id);
const params = new URLSearchParams(location.search);
if (params.has('clean')) document.body.classList.add('clean');
const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance', preserveDrawingBuffer: params.has('clean') });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.25));
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFShadowMap;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
document.body.prepend(renderer.domElement);

const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(30, 1, 2, 1600);
const lighting = new Lighting(renderer, scene);
lighting.fog = true;
const rig = new IsoCamera(camera, renderer.domElement, { groundAt: (x, z) => Math.max(heightAt(x, z), 0) });

applyOverrides(await fetch('/assets/materials.overrides.json').then((r) => (r.ok ? r.json() : {})).catch(() => ({})));
const layout = await fetch('/exports/layout/milestone_village.json').then((r) => r.json());
for (const id of layout.terrain) {
  const built = buildAsset(id, 0);
  const mesh = new THREE.Mesh(built.geometry, built.materials.map(previewMaterial));
  mesh.receiveShadow = true;
  mesh.name = id;
  scene.add(mesh);
}

// One InstancedMesh per asset, LOD and map cell; cells switch LOD by camera distance.
const CELL = 55;
const LOD_RANGE = {
  castle: [170, 330], village: [120, 260], props: [80, 170], fields: [90, 180], trees: [95, 190], rocks: [80, 170], grass: [75, 120],
};
const cells = new Map();
layout.instances.forEach((item, index) => {
  const key = `${item.asset}|${item.group}|${Math.floor(item.position[0] / CELL)}|${Math.floor(item.position[2] / CELL)}`;
  if (!cells.has(key)) cells.set(key, { asset: item.asset, group: item.group, items: [] });
  cells.get(key).items.push({ ...item, index });
});
const matrix = new THREE.Matrix4();
const up = new THREE.Vector3(0, 1, 0);
for (const cell of cells.values()) {
  cell.center = cell.items.reduce((sum, i) => sum.add(new THREE.Vector3(...i.position)), new THREE.Vector3()).divideScalar(cell.items.length);
  cell.meshes = [0, 1, 2].map((lod) => {
    const built = buildAsset(cell.asset, lod);
    const mesh = new THREE.InstancedMesh(built.geometry, built.materials.map(previewMaterial), cell.items.length);
    cell.items.forEach((item, i) => {
      matrix.compose(new THREE.Vector3(...item.position), new THREE.Quaternion().setFromAxisAngle(up, item.rotationY), new THREE.Vector3().setScalar(item.scale));
      mesh.setMatrixAt(i, matrix);
    });
    mesh.castShadow = cell.group !== 'grass';
    mesh.receiveShadow = true;
    mesh.computeBoundingSphere();
    mesh.visible = false;
    mesh.userData.cell = cell;
    scene.add(mesh);
    return mesh;
  });
}

function updateLods() {
  for (const cell of cells.values()) {
    const distance = camera.position.distanceTo(cell.center);
    const [near, far] = LOD_RANGE[cell.group];
    const lod = distance < near ? 0 : distance < far ? 1 : 2;
    cell.meshes.forEach((mesh, i) => { mesh.visible = i === lod && !(cell.group === 'grass' && distance > 190); });
  }
}

// ---- selection ------------------------------------------------------------
const rings = new THREE.Group();
scene.add(rings);
const ringMaterial = new THREE.MeshBasicMaterial({ color: 0xffcf6b, transparent: true, opacity: 0.9, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 });
let selection = [];

function select(items) {
  selection = items;
  rings.clear();
  for (const item of items) {
    const { min, max } = buildAsset(item.asset, 0).geometry.boundingBox;
    const radius = (Math.hypot(max.x - min.x, max.z - min.z) / 2) * item.scale;
    const [x, , z] = item.position;
    const n = 64;
    const points = [];
    const index = [];
    for (let i = 0; i <= n; i += 1) {
      const a = (i / n) * Math.PI * 2;
      for (const r of [radius, radius + 0.16 + radius * 0.025]) {
        const px = x + Math.cos(a) * r;
        const pz = z + Math.sin(a) * r;
        points.push(px, Math.max(heightAt(px, pz), layout.waterLevel) + 0.14, pz);
      }
      if (i < n) index.push(i * 2, i * 2 + 3, i * 2 + 1, i * 2, i * 2 + 2, i * 2 + 3);
    }
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(points, 3));
    geometry.setIndex(index);
    const ring = new THREE.Mesh(geometry, ringMaterial);
    ring.material.side = THREE.DoubleSide;
    rings.add(ring);
  }
  if (items.length === 0) $('picked').innerHTML = '<p>Nothing selected.</p>';
  else if (items.length === 1) $('picked').innerHTML = `<strong>${getAsset(items[0].asset).name}</strong><p>${items[0].asset}<br>${assetTriangles(items[0].asset, 0).toLocaleString('en')} triangles</p>`;
  else $('picked').innerHTML = `<strong>${items.length} buildings selected</strong>`;
}

const selectable = new Set(['castle', 'village']);
const raycaster = new THREE.Raycaster();
const toNdc = (x, y) => new THREE.Vector2((x / window.innerWidth) * 2 - 1, 1 - (y / window.innerHeight) * 2);
let drag = null;
renderer.domElement.addEventListener('pointerdown', (e) => { if (e.button === 0) drag = { x: e.clientX, y: e.clientY }; });
window.addEventListener('pointermove', (e) => {
  if (!drag) return;
  const box = $('box');
  if (Math.hypot(e.clientX - drag.x, e.clientY - drag.y) > 6) {
    Object.assign(box.style, {
      display: 'block', left: `${Math.min(drag.x, e.clientX)}px`, top: `${Math.min(drag.y, e.clientY)}px`,
      width: `${Math.abs(e.clientX - drag.x)}px`, height: `${Math.abs(e.clientY - drag.y)}px`,
    });
  }
});
window.addEventListener('pointerup', (e) => {
  if (!drag || e.button !== 0) return;
  const start = drag;
  drag = null;
  $('box').style.display = 'none';
  if (Math.hypot(e.clientX - start.x, e.clientY - start.y) <= 6) {
    raycaster.setFromCamera(toNdc(e.clientX, e.clientY), camera);
    const meshes = [...cells.values()].filter((c) => selectable.has(c.group)).flatMap((c) => c.meshes.filter((m) => m.visible));
    const hit = raycaster.intersectObjects(meshes, false)[0];
    const item = hit?.object.userData.cell.items[hit.instanceId];
    if (e.shiftKey && item) select(selection.includes(item) ? selection.filter((i) => i !== item) : [...selection, item]);
    else select(item ? [item] : []);
    return;
  }
  const [x0, x1] = [Math.min(start.x, e.clientX), Math.max(start.x, e.clientX)];
  const [y0, y1] = [Math.min(start.y, e.clientY), Math.max(start.y, e.clientY)];
  select([...cells.values()].filter((c) => c.group === 'village').flatMap((c) => c.items).filter((item) => {
    const p = new THREE.Vector3(...item.position).setY(item.position[1] + 1.5).project(camera);
    const sx = ((p.x + 1) / 2) * window.innerWidth;
    const sy = ((1 - p.y) / 2) * window.innerHeight;
    return p.z < 1 && sx >= x0 && sx <= x1 && sy >= y0 && sy <= y1;
  }));
});

// ---- views, loop -----------------------------------------------------------
const VIEWS = {
  overview: { x: 2, z: 0, yaw: 0.42, distance: 200 },
  castle: { x: 1, z: -40, yaw: 0.52, distance: 108 },
  village: { x: -1, z: 45, yaw: 0.7, distance: 66 },
  street: { x: -37, z: 42, yaw: 0.5, distance: 36 },
  square: { x: 1, z: 47, yaw: 0.25, distance: 30 },
  bridge: { x: 4, z: 80, yaw: 0.85, distance: 42 },
  mill: { x: 66, z: 24, yaw: 0.8, distance: 60 },
};
rig.set(VIEWS[params.get('view')] ?? VIEWS.overview);
rig.place();
$('lighting').innerHTML = Object.keys(PRESETS).map((p) => `<option value="${p}">Lighting: ${p}</option>`).join('');
$('lighting').value = params.get('light') ?? 'day';
$('lighting').onchange = () => lighting.apply($('lighting').value);
lighting.apply($('lighting').value);
select([]);

function resize() {
  renderer.setSize(window.innerWidth, window.innerHeight);
  camera.aspect = window.innerWidth / window.innerHeight;
  camera.updateProjectionMatrix();
}
window.addEventListener('resize', resize);
resize();

const focus = new THREE.Vector3();
const timer = new THREE.Timer();
let frames = 0;
let counted = 0;
let clock = 0;
renderer.setAnimationLoop((time) => {
  timer.update(time);
  const dt = Math.min(timer.getDelta(), 0.1);
  rig.update(dt);
  updateLods();
  lighting.setShadowSpan(Math.ceil(THREE.MathUtils.clamp(rig.now.distance * 0.62, 18, 125) / 6) * 6);
  focus.set(rig.now.x, rig.ground, rig.now.z);
  lighting.follow(focus);
  renderer.render(scene, camera);
  counted += 1;
  clock += dt;
  if (clock > 0.5) {
    const stats = { fps: Math.round(counted / clock), triangles: renderer.info.render.triangles, calls: renderer.info.render.calls };
    window.sceneStats = stats;
    $('stats').textContent = `${stats.fps} fps, ${(stats.triangles / 1e6).toFixed(2)} M triangles, ${stats.calls} draw calls`;
    counted = 0;
    clock = 0;
  }
  frames = loadingTextures() === 0 ? frames + 1 : 0;
  if (frames === 8) window.workshopReady = true;
});
window.kingdoms = { rig, camera, renderer, scene, VIEWS, getSelection: () => selection };
