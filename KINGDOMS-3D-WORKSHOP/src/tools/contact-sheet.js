// node src/tools/contact-sheet.js   One picture per asset in .cache/sheet for visual review.
import { mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { ASSETS } from '../core/registry.js';
import { openPage } from './browser.js';
import { ROOT } from './paths.js';
import { startServer } from './server.js';

const folder = path.join(ROOT, '.cache', 'sheet');
mkdirSync(folder, { recursive: true });
const server = await startServer(0);
const page = await openPage({ width: 1050, height: 480 });
try {
  await page.open(`http://127.0.0.1:${server.address().port}/index.html?asset=SM_Barrel_A`);
  for (const lod of [0, 1, 2]) {
    for (const asset of ASSETS) {
      if (process.argv.length > 2 && !process.argv.slice(2).some((part) => asset.id.includes(part))) continue;
      if (asset.category === 'terrain') continue;
      await page.evaluate(`window.workshop.show('${asset.id}', ${lod}, { frame: true })`);
      await page.sleep(180);
      const data = await page.evaluate("window.workshop.renderer.domElement.toDataURL('image/jpeg', 0.9)");
      writeFileSync(path.join(folder, `${asset.id}_${lod}.jpg`), Buffer.from(data.split(',')[1], 'base64'));
    }
  }
  console.log([...new Set(page.problems)].join('\n') || 'no browser messages');
} finally {
  await page.close();
  server.close();
}
