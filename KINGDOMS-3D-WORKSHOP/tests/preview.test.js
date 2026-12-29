// Runs both preview pages in an installed Chrome or Edge and uses them like a person would.
import assert from 'node:assert/strict';
import { after, before, test } from 'node:test';
import { findBrowser, openPage } from '../src/tools/browser.js';
import { startServer } from '../src/tools/server.js';

const skip = findBrowser() ? false : 'no Chrome or Edge found';
let server;
let page;
let base;

before(async () => {
  if (skip) return;
  server = await startServer(0);
  base = `http://127.0.0.1:${server.address().port}`;
  page = await openPage({ width: 1280, height: 720 });
});
after(async () => {
  await page?.close();
  server?.close();
});

const goal = () => page.evaluate('({ ...window.kingdoms.rig.goal })');
const screenOf = (asset) => page.evaluate(`(() => {
  const { rig, scene, camera } = window.kingdoms;
  let out = null;
  scene.traverse((o) => {
    const item = o.userData.cell?.items.find((i) => i.asset === '${asset}');
    if (item && o.visible) {
      const p = rig.camera.position.clone().set(item.position[0], item.position[1] + 2, item.position[2]).project(camera);
      out = [(p.x + 1) / 2 * innerWidth, (1 - p.y) / 2 * innerHeight];
    }
  });
  return out;
})()`);

test('scene camera pans, rotates, zooms and respects its limits', { skip }, async () => {
  await page.open(`${base}/scene.html?view=village`);
  await page.mouse('mouseMoved', 640, 360);
  const start = await goal();
  await page.key('KeyW', 'w', 400);
  const moved = await goal();
  assert.ok(Math.hypot(moved.x - start.x, moved.z - start.z) > 3, 'W moves the camera');
  await page.key('KeyE', 'e', 300);
  assert.ok((await goal()).yaw > moved.yaw + 0.2, 'E rotates');
  await page.mouse('mouseWheel', 640, 360, { deltaX: 0, deltaY: -600 });
  await page.sleep(150);
  assert.ok((await goal()).distance < moved.distance * 0.7, 'the wheel zooms in');
  await page.mouse('mouseWheel', 640, 360, { deltaX: 0, deltaY: 90000 });
  await page.waitFor('window.kingdoms.rig.goal.distance === 210', 5000);
  await page.evaluate('void (window.kingdoms.rig.goal.x = 900)');
  await page.waitFor('window.kingdoms.rig.goal.x === 96', 5000);
});

test('moving the pointer to the screen edge scrolls', { skip }, async () => {
  await page.evaluate("window.kingdoms.rig.set(window.kingdoms.VIEWS.village)");
  const start = await goal();
  await page.mouse('mouseMoved', 1277, 360);
  await page.sleep(400);
  await page.mouse('mouseMoved', 640, 360);
  const end = await goal();
  assert.ok(Math.hypot(end.x - start.x, end.z - start.z) > 3);
});

test('click selects one building, a dragged box selects several, empty ground clears', { skip }, async () => {
  await page.evaluate("window.kingdoms.rig.set(window.kingdoms.VIEWS.village)");
  await page.sleep(300);
  const [x, y] = await screenOf('SM_AUR_Inn_A');
  await page.mouse('mousePressed', x, y, { button: 'left', clickCount: 1 });
  await page.mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  assert.deepEqual(await page.evaluate('window.kingdoms.getSelection().map((i) => i.asset)'), ['SM_AUR_Inn_A']);
  await page.mouse('mousePressed', 320, 60, { button: 'left', clickCount: 1 });
  await page.mouse('mouseMoved', 600, 400, { button: 'left', buttons: 1 });
  await page.mouse('mouseMoved', 1240, 690, { button: 'left', buttons: 1 });
  await page.mouse('mouseReleased', 1240, 690, { button: 'left', clickCount: 1 });
  assert.ok(await page.evaluate('window.kingdoms.getSelection().length') >= 3);
  await page.evaluate("window.kingdoms.rig.set({ x: -80, z: -80, yaw: 0.6, distance: 40 })");
  await page.sleep(300);
  await page.mouse('mousePressed', 640, 360, { button: 'left', clickCount: 1 });
  await page.mouse('mouseReleased', 640, 360, { button: 'left', clickCount: 1 });
  assert.equal(await page.evaluate('window.kingdoms.getSelection().length'), 0);
});

test('workshop page switches LOD, measures and exports a validated GLB', { skip }, async () => {
  await page.open(`${base}/index.html?asset=SM_Barrel_A`);
  await page.evaluate("document.querySelector('[data-lod=\"2\"]').click()");
  assert.equal(await page.evaluate('window.workshop.state.lod'), 2);
  await page.evaluate("document.querySelector('[data-flag=measure]').click()");
  for (const x of [560, 700]) {
    await page.mouse('mousePressed', x, 560, { button: 'left', clickCount: 1 });
    await page.mouse('mouseReleased', x, 560, { button: 'left', clickCount: 1 });
  }
  assert.match(await page.evaluate("document.getElementById('measure').textContent"), /Distance \d+\.\d\d m/);
  await page.evaluate("document.getElementById('export').click()");
  await page.waitFor("/Passed|ailed/.test(document.getElementById('report').textContent)");
  assert.match(await page.evaluate("document.getElementById('report').textContent"), /^Passed: exports\/glb\/SM_Barrel_A\.glb/);
});

test('the server only serves workshop files and rejects bad requests', { skip }, async () => {
  for (const path of ['/package.json', '/..%2f..%2fREADME.md', '/src/..%2f..%2f.gitignore', '/tests/workshop.test.js']) {
    assert.equal((await fetch(base + path)).status, 404, path);
  }
  const post = (path, body) => fetch(base + path, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) });
  assert.equal((await post('/api/export', { id: '../../evil' })).status, 400);
  assert.equal((await post('/api/materials', { name: 'M_Timber', values: { roughness: 7 } })).status, 400);
});

test('no page logged an error', { skip }, () => {
  assert.deepEqual([...new Set(page.problems)], []);
});
