// node src/tools/build-icons.js   Transparent icons for the interface, rendered from the models.
import { mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { ASSETS } from '../core/registry.js';
import { openPage } from './browser.js';
import { ROOT } from './paths.js';
import { startServer } from './server.js';

const folder = path.join(ROOT, 'exports', 'icons');
mkdirSync(folder, { recursive: true });
const server = await startServer(0);
const page = await openPage({ width: 900, height: 700 });
try {
  await page.open(`http://127.0.0.1:${server.address().port}/index.html?asset=SM_Barrel_A`);
  await page.evaluate('window.workshop.iconMode(256)');
  const wanted = ASSETS.filter((a) => ['resource', 'building', 'character', 'siege'].includes(a.category) || a.id === 'SM_AUR_Castle_Tower_B' || a.id.includes('Stronghold'));
  for (const asset of wanted) {
    await page.evaluate(`window.workshop.show('${asset.id}', 0, { frame: true })`);
    if (asset.figure) await page.evaluate("window.workshop.pose('Idle', 0.1)");
    await page.waitFor('window.workshop.loadingTextures() === 0');
    await page.sleep(140);
    const data = await page.evaluate("window.workshop.renderer.domElement.toDataURL('image/png')");
    writeFileSync(path.join(folder, `${asset.id}.png`), Buffer.from(data.split(',')[1], 'base64'));
  }
  console.log(`${wanted.length} icons`, [...new Set(page.problems)].join('\n'));
} finally {
  await page.close();
  server.close();
}
