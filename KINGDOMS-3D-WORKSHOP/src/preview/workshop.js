import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { createFigure } from '../core/figures.js';
import { ASSETS, assetTriangles, buildAsset, getAsset } from '../core/registry.js';
import { applyOverrides, EDITABLE_KEYS, MATERIALS } from '../materials/library.js';
import { Lighting, PRESETS } from './lighting.js';
import { loadingTextures, previewMaterial, syncMaterial } from './materials.js';

const $ = (id) => document.getElementById(id);
const view = $('view');
const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.5));
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFShadowMap;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
view.prepend(renderer.domElement);

const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(32, 1, 0.1, 2000);
const controls = new OrbitControls(camera, renderer.domElement);
controls.enableDamping = true;
controls.maxPolarAngle = Math.PI * 0.56;
const lighting = new Lighting(renderer, scene, { shadowSpan: 16 });

const floor = new THREE.Mesh(new THREE.CircleGeometry(300, 64), new THREE.MeshStandardMaterial({ color: 0x5c5a48, roughness: 1 }));
floor.rotation.x = -Math.PI / 2;
floor.receiveShadow = true;
floor.position.y = -0.01;
const grid = new THREE.GridHelper(100, 100, 0xb98a4a, 0x4a463a);
grid.material.transparent = true;
grid.material.opacity = 0.35;
const holder = new THREE.Group();
const overlay = new THREE.Group();
scene.add(floor, grid, holder, overlay);

// 1.75 m reference figure
const figure = new THREE.Group();
const cloth = new THREE.MeshStandardMaterial({ color: 0x7d2f28, roughness: 0.9 });
const skin = new THREE.MeshStandardMaterial({ color: 0xb98d6c, roughness: 0.8 });
const body = new THREE.Mesh(new THREE.CapsuleGeometry(0.21, 1.02, 4, 12), cloth);
body.position.y = 0.72;
const head = new THREE.Mesh(new THREE.SphereGeometry(0.13, 16, 12), skin);
head.position.y = 1.62;
figure.add(body, head);
figure.traverse((o) => { o.castShadow = true; });
scene.add(figure);

const params = new URLSearchParams(location.search);
const state = { id: params.get('asset') ?? 'SM_AUR_Castle_A', lod: Number(params.get('lod') ?? 0), measuring: false, points: [] };
const flags = { grid: true, figure: true, wireframe: false, collision: false, bounds: false };

let mixer = null;
let clips = [];

function play(name) {
  if (!mixer) return;
  mixer.stopAllAction();
  const clip = clips.find((c) => c.name === name) ?? clips[0];
  mixer.clipAction(clip).play();
  $('clip').value = clip.name;
}

function assetObject(id, lod) {
  const asset = getAsset(id);
  mixer = null;
  if (asset.figure) {
    const figure = createFigure(id, lod, previewMaterial);
    figure.mesh.castShadow = true;
    figure.mesh.receiveShadow = true;
    figure.mesh.frustumCulled = false;
    const { boundingBox } = buildAsset(id, lod).geometry;
    figure.group.userData.box = boundingBox;
    mixer = new THREE.AnimationMixer(figure.group);
    clips = figure.clips;
    return figure.group;
  }
  const make = (item) => {
    const built = buildAsset(item.asset, lod);
    const mesh = new THREE.Mesh(built.geometry, built.materials.map(previewMaterial));
    mesh.name = item.asset;
    mesh.position.set(item.x ?? 0, item.y ?? 0, item.z ?? 0);
    mesh.rotation.y = item.ry ?? 0;
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  };
  const group = new THREE.Group();
  group.name = `${id}_LOD${lod}`;
  for (const item of asset.compose ? asset.compose() : [{ asset: id }]) group.add(make(item));
  return group;
}

function collisionBoxes(id) {
  const asset = getAsset(id);
  const group = new THREE.Group();
  const material = new THREE.MeshBasicMaterial({ color: 0x59e07a, wireframe: true });
  for (const item of asset.compose ? asset.compose() : [{ asset: id }]) {
    const part = new THREE.Group();
    part.position.set(item.x ?? 0, item.y ?? 0, item.z ?? 0);
    part.rotation.y = item.ry ?? 0;
    for (const { size, center, matrix } of buildAsset(item.asset, 0).colliders) {
      const mesh = new THREE.Mesh(new THREE.BoxGeometry(...size), material);
      mesh.applyMatrix4(matrix.clone().multiply(new THREE.Matrix4().makeTranslation(...center)));
      part.add(mesh);
    }
    group.add(part);
  }
  return group;
}

const bounds = new THREE.Box3();

function show(id, lod, { frame = false } = {}) {
  state.id = id;
  state.lod = lod;
  const asset = getAsset(id);
  holder.clear();
  overlay.clear();
  const object = assetObject(id, lod);
  holder.add(object);
  if (object.userData.box) bounds.copy(object.userData.box);
  else bounds.setFromObject(object);
  $('clip').hidden = !mixer;
  if (mixer) {
    const current = $('clip').value;
    $('clip').innerHTML = clips.map((c) => `<option value="${c.name}">Animation: ${c.name}</option>`).join('');
    play(current);
  }
  const size = bounds.getSize(new THREE.Vector3());
  const center = bounds.getCenter(new THREE.Vector3());
  if (flags.collision) overlay.add(collisionBoxes(id));
  if (flags.bounds) overlay.add(new THREE.Box3Helper(bounds, 0xd8ad62));
  figure.position.set(bounds.max.x + 0.8, 0, bounds.max.z * 0.6);
  floor.visible = asset.category !== 'terrain' && !window.workshop?.icons;
  if (frame) {
    const radius = Math.max(size.length() / 2, 0.8);
    lighting.setShadowSpan(Math.ceil(radius * 1.25));
    lighting.follow(center);
    const direction = new THREE.Vector3(0.72, 0.55, 1).normalize();
    controls.target.copy(center).setY(Math.max(center.y * 0.86, 0));
    camera.position.copy(controls.target).addScaledVector(direction, radius * 3.55);
    camera.near = radius / 50;
    camera.far = radius * 60 + 1000;
    camera.updateProjectionMatrix();
  }
  const triangles = [0, 1, 2].map((l) => assetTriangles(id, l));
  $('info').innerHTML = [
    ['Id', id], ['Name', asset.name], ['Region', asset.region],
    ['Size', `${size.x.toFixed(2)} × ${size.y.toFixed(2)} × ${size.z.toFixed(2)} m`],
    ['Triangles', triangles.map((t) => t.toLocaleString('en')).join(' / ')],
    ['Budget', asset.budget.map((t) => t.toLocaleString('en')).join(' / ')],
  ].map(([k, v]) => `<tr><td>${k}</td><td>${v}</td></tr>`).join('');
  const lines = [`${id}`];
  const used = new Set();
  const counts = new Map();
  object.children.filter((c) => c.isMesh).forEach((mesh) => {
    counts.set(mesh.name, (counts.get(mesh.name) ?? 0) + 1);
    [].concat(mesh.material).forEach((m) => used.add(m.name));
  });
  lines.push(`├ LOD${lod}`);
  for (const [name, count] of counts) lines.push(`│ ├ ${name}${count > 1 ? ` × ${count}` : ''}`);
  lines.push('└ materials', ...[...used].map((m) => `  ├ ${m}`));
  $('tree').textContent = lines.join('\n');
  const select = $('material');
  const previous = select.value;
  select.innerHTML = [...used].map((m) => `<option>${m}</option>`).join('');
  if (used.has(previous)) select.value = previous;
  drawEditor();
  drawLods();
  setWireframe();
  document.querySelectorAll('.asset').forEach((el) => el.classList.toggle('on', el.dataset.id === id));
  measureText();
}

function setWireframe() {
  holder.traverse((o) => o.material && [].concat(o.material).forEach((m) => { m.wireframe = flags.wireframe; }));
}

function drawList() {
  const query = $('search').value.toLowerCase();
  const groups = Map.groupBy(ASSETS.filter((a) => `${a.id} ${a.name}`.toLowerCase().includes(query)), (a) => a.category);
  $('assets').innerHTML = [...groups].map(([category, list]) => `<h2>${category[0].toUpperCase()}${category.slice(1)}</h2>${list.map((a) => `<button class="asset" data-id="${a.id}"><span>${a.name}</span></button>`).join('')}`).join('');
  document.querySelectorAll('.asset').forEach((el) => {
    el.onclick = () => show(el.dataset.id, state.lod, { frame: true });
    el.classList.toggle('on', el.dataset.id === state.id);
  });
}

function drawLods() {
  $('lods').innerHTML = [0, 1, 2].map((l) => `<button class="${l === state.lod ? 'on' : ''}" data-lod="${l}">LOD ${l}</button>`).join('');
  $('lods').querySelectorAll('button').forEach((el) => { el.onclick = () => show(state.id, Number(el.dataset.lod)); });
}

function drawToggles() {
  const names = { grid: 'Grid', figure: 'Figure 1.75 m', wireframe: 'Wireframe', collision: 'Collision', bounds: 'Bounds', measure: 'Measure' };
  $('toggles').innerHTML = Object.entries(names).map(([k, label]) => `<button data-flag="${k}" class="${(k === 'measure' ? state.measuring : flags[k]) ? 'on' : ''}">${label}</button>`).join('');
  $('toggles').querySelectorAll('button').forEach((el) => {
    el.onclick = () => {
      const key = el.dataset.flag;
      if (key === 'measure') {
        state.measuring = !state.measuring;
        state.points = [];
      } else {
        flags[key] = !flags[key];
      }
      grid.visible = flags.grid;
      figure.visible = flags.figure;
      show(state.id, state.lod);
      drawToggles();
    };
  });
}

const originals = structuredClone(MATERIALS);
const toHex = (c) => `#${new THREE.Color().setRGB(...(c ?? [1, 1, 1])).getHexString()}`;

function drawEditor() {
  const name = $('material').value;
  if (!name) return;
  const def = MATERIALS[name];
  $('editor').innerHTML = `
    <label class="slider">Tint<input type="color" data-key="color" value="${toHex(def.color)}"><output></output></label>
    ${[['roughness', 0, 1], ['metallic', 0, 1], ['normalScale', 0, 2]].map(([key, min, max]) => `<label class="slider">${key === 'normalScale' ? 'Relief' : key}<input type="range" data-key="${key}" min="${min}" max="${max}" step="0.01" value="${def[key] ?? 1}"><output>${(def[key] ?? 1).toFixed(2)}</output></label>`).join('')}`;
  $('editor').querySelectorAll('input').forEach((input) => {
    input.oninput = () => {
      const key = input.dataset.key;
      if (key === 'color') {
        const c = new THREE.Color(input.value);
        def.color = [c.r, c.g, c.b];
      } else {
        def[key] = Number(input.value);
        input.nextElementSibling.textContent = def[key].toFixed(2);
      }
      syncMaterial(name);
    };
  });
}

async function post(url, data) {
  const response = await fetch(url, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(data) });
  const result = await response.json();
  if (!response.ok) throw new Error(result.error);
  return result;
}

$('saveMaterial').onclick = async () => {
  const name = $('material').value;
  const values = Object.fromEntries(EDITABLE_KEYS.filter((k) => MATERIALS[name][k] !== undefined).map((k) => [k, MATERIALS[name][k]]));
  try {
    await post('/api/materials', { name, values });
    $('report').innerHTML = `<span class="good">${name} saved. The next export uses it.</span>`;
  } catch (error) {
    $('report').innerHTML = `<span class="bad">Not saved: ${error.message}</span>`;
  }
};
$('resetMaterial').onclick = () => {
  const name = $('material').value;
  for (const key of EDITABLE_KEYS) {
    if (originals[name][key] === undefined) delete MATERIALS[name][key];
    else MATERIALS[name][key] = originals[name][key];
  }
  syncMaterial(name);
  drawEditor();
};
$('export').onclick = async () => {
  $('report').textContent = 'Exporting…';
  try {
    const r = await post('/api/export', { id: state.id });
    $('report').innerHTML = `<span class="${r.ok ? 'good' : 'bad'}">${r.ok ? 'Passed' : 'Failed'}: exports/glb/${r.id}.glb, ${r.megabytes.toFixed(2)} MB</span>\n${[...r.errors, ...r.warnings].join('\n')}`;
  } catch (error) {
    $('report').innerHTML = `<span class="bad">Export failed: ${error.message}</span>`;
  }
};

const raycaster = new THREE.Raycaster();
let down = null;
renderer.domElement.addEventListener('pointerdown', (e) => { down = [e.clientX, e.clientY]; });
renderer.domElement.addEventListener('pointerup', (e) => {
  if (!state.measuring || !down || Math.hypot(e.clientX - down[0], e.clientY - down[1]) > 4) return;
  const rect = renderer.domElement.getBoundingClientRect();
  raycaster.setFromCamera(new THREE.Vector2(((e.clientX - rect.left) / rect.width) * 2 - 1, 1 - ((e.clientY - rect.top) / rect.height) * 2), camera);
  const hit = raycaster.intersectObjects([holder, floor], true)[0];
  if (!hit) return;
  if (state.points.length === 2) state.points = [];
  state.points.push(hit.point);
  show(state.id, state.lod);
  const dot = new THREE.MeshBasicMaterial({ color: 0xffd37a, depthTest: false });
  const radius = bounds.getSize(new THREE.Vector3()).length() * 0.006;
  for (const p of state.points) {
    const marker = new THREE.Mesh(new THREE.SphereGeometry(radius, 12, 8), dot);
    marker.position.copy(p);
    overlay.add(marker);
  }
  if (state.points.length === 2) overlay.add(new THREE.Line(new THREE.BufferGeometry().setFromPoints(state.points), new THREE.LineBasicMaterial({ color: 0xffd37a, depthTest: false })));
  measureText();
});

function measureText() {
  const el = $('measure');
  if (!state.measuring) el.textContent = 'Drag to orbit, right-drag to pan, wheel to zoom. Grid 1 m.';
  else if (state.points.length < 2) el.textContent = state.points.length ? 'Click the second point.' : 'Click two points to measure.';
  else {
    const [a, b] = state.points;
    el.textContent = `Distance ${a.distanceTo(b).toFixed(2)} m, horizontal ${Math.hypot(a.x - b.x, a.z - b.z).toFixed(2)} m, height ${Math.abs(a.y - b.y).toFixed(2)} m`;
  }
}

$('clip').onchange = () => play($('clip').value);
$('search').oninput = drawList;
$('material').onchange = drawEditor;
$('lighting').innerHTML = Object.keys(PRESETS).map((p) => `<option value="${p}">Lighting: ${p}</option>`).join('');
function applyLighting() {
  lighting.apply($('lighting').value);
  $('exposure').value = renderer.toneMappingExposure;
  const [x, , z] = lighting.preset.sun;
  $('sun').value = (THREE.MathUtils.radToDeg(Math.atan2(x, z)) + 360) % 360;
}
$('lighting').onchange = applyLighting;
$('exposure').oninput = () => { renderer.toneMappingExposure = Number($('exposure').value); };
$('sun').oninput = () => {
  const [x, y, z] = lighting.preset.sun;
  const flat = Math.hypot(x, z);
  const a = THREE.MathUtils.degToRad(Number($('sun').value));
  lighting.preset.sun = [Math.sin(a) * flat, y, Math.cos(a) * flat];
  lighting.follow(lighting.center);
};

function resize() {
  const { clientWidth: w, clientHeight: h } = view;
  renderer.setSize(w, h);
  camera.aspect = w / h;
  camera.updateProjectionMatrix();
}
window.addEventListener('resize', resize);

const saved = await fetch('/assets/materials.overrides.json').then((r) => (r.ok ? r.json() : {})).catch(() => ({}));
applyOverrides(saved);
drawList();
drawToggles();
resize();
applyLighting();
show(state.id, state.lod, { frame: true });
let frames = 0;
let last = performance.now();
renderer.setAnimationLoop((now) => {
  if (mixer && !window.workshop.frozen) mixer.update(Math.min((now - last) / 1000, 0.1));
  last = now;
  controls.update();
  renderer.render(scene, camera);
  frames = loadingTextures() === 0 ? frames + 1 : 0;
  if (frames === 5) window.workshopReady = true;
});
window.workshop = {
  // Square transparent pictures without floor and sky.
  iconMode(size) {
    Object.assign(flags, { grid: false, figure: false });
    grid.visible = false;
    figure.visible = false;
    lighting.dome.visible = false;
    renderer.setClearColor(0, 0);
    renderer.setPixelRatio(1);
    renderer.setSize(size, size);
    camera.aspect = 1;
    camera.fov = 26;
    camera.updateProjectionMatrix();
    window.removeEventListener('resize', resize);
    this.icons = true;
  },
  show, camera, controls, renderer, state, play, loadingTextures, frozen: false,
  // Shows one moment of a clip, for contact sheets.
  pose(name, t) {
    this.frozen = true;
    play(name);
    mixer.setTime(clips.find((c) => c.name === name).duration * t);
  },
};
