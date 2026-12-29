// node src/tools/screenshots.js [name=url-path ...]   Saves documentation/screenshots/<name>.png
import { mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { openPage } from './browser.js';
import { DOC_DIR } from './paths.js';
import { startServer } from './server.js';

const DEFAULTS = [
  'milestone_overview=scene.html?clean&view=overview',
  'milestone_castle=scene.html?clean&view=castle',
  'milestone_village=scene.html?clean&view=village',
  'milestone_street=scene.html?clean&view=street',
  'milestone_square=scene.html?clean&view=square&light=evening',
  'workshop=index.html?asset=SM_AUR_House_Medium_A',
];
const jobs = process.argv.length > 2 ? process.argv.slice(2) : DEFAULTS;
const folder = path.join(DOC_DIR, 'screenshots');
mkdirSync(folder, { recursive: true });
const server = await startServer(0);
const page = await openPage();
try {
  for (const job of jobs) {
    const [name, url] = [job.slice(0, job.indexOf('=')), job.slice(job.indexOf('=') + 1)];
    await page.open(`http://127.0.0.1:${server.address().port}/${url}`);
    await page.sleep(500);
    writeFileSync(path.join(folder, `${name}.png`), await page.screenshot());
    console.log(name, JSON.stringify(await page.evaluate('window.sceneStats ?? null')));
  }
  if (page.problems.length > 0) console.log('Browser messages:\n', [...new Set(page.problems)].join('\n '));
} finally {
  await page.close();
  server.close();
}
