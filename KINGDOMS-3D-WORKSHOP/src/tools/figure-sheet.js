// node src/tools/figure-sheet.js <id> ...   Clips of figures at several moments in .cache/sheet.
import { mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { openPage } from './browser.js';
import { ROOT } from './paths.js';
import { startServer } from './server.js';

const folder = path.join(ROOT, '.cache', 'sheet');
mkdirSync(folder, { recursive: true });
const server = await startServer(0);
const page = await openPage({ width: 1050, height: 560 });
try {
  await page.open(`http://127.0.0.1:${server.address().port}/index.html?asset=SM_Barrel_A`);
  await page.evaluate("document.querySelector('[data-flag=figure]').click()");
  for (const job of process.argv.slice(2)) {
    const [id, clip, ...moments] = job.split(':');
    await page.evaluate(`window.workshop.show('${id}', 0, { frame: true })`);
    for (const t of moments) {
      await page.evaluate(`window.workshop.pose('${clip}', ${t})`);
      await page.sleep(160);
      const data = await page.evaluate("window.workshop.renderer.domElement.toDataURL('image/jpeg', 0.92)");
      writeFileSync(path.join(folder, `${id}_${clip}_${t}.jpg`), Buffer.from(data.split(',')[1], 'base64'));
    }
  }
  console.log([...new Set(page.problems)].join('\n') || 'no browser messages');
} finally {
  await page.close();
  server.close();
}
