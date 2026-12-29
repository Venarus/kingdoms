// npm start   Local preview server (127.0.0.1 only) with export and material endpoints.
import { createReadStream, existsSync, mkdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { getAsset } from '../core/registry.js';
import { exportAsset, exportFiles } from '../export/glb.js';
import { applyOverrides, EDITABLE_KEYS, MATERIALS } from '../materials/library.js';
import { GLB_DIR, OVERRIDES, ROOT } from './paths.js';
import { validateGlb } from './validate.js';

const TYPES = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8',
  '.json': 'application/json', '.png': 'image/png', '.glb': 'model/gltf-binary',
};
const PUBLIC = ['index.html', 'scene.html', 'src', 'assets', 'exports', 'node_modules/three'];

function readOverrides() {
  return existsSync(OVERRIDES) ? JSON.parse(readFileSync(OVERRIDES, 'utf8')) : {};
}

const inRange = (value, max) => typeof value === 'number' && value >= 0 && value <= max;

const api = {
  async '/api/export'({ id }) {
    const asset = getAsset(id);
    applyOverrides(readOverrides());
    mkdirSync(GLB_DIR, { recursive: true });
    let report = null;
    for (const [file, lod] of exportFiles(asset)) {
      const buffer = await exportAsset(id, { lod });
      report = report ?? await validateGlb(id, buffer);
      writeFileSync(path.join(GLB_DIR, `${file}.glb`), new Uint8Array(buffer));
    }
    return report;
  },
  async '/api/materials'({ name, values }) {
    if (!Object.hasOwn(MATERIALS, name)) throw new Error('Unknown material');
    const clean = {};
    for (const key of EDITABLE_KEYS) {
      const value = values?.[key];
      if (value === undefined) continue;
      const valid = key === 'color' ? Array.isArray(value) && value.length === 3 && value.every((v) => inRange(v, 1)) : inRange(value, key === 'normalScale' ? 2 : 1);
      if (!valid) throw new Error(`Invalid value for ${key}`);
      clean[key] = value;
    }
    const all = { ...readOverrides(), [name]: clean };
    writeFileSync(OVERRIDES, `${JSON.stringify(all, null, 2)}\n`);
    return { name, values: clean };
  },
};

export function startServer(port = 5180) {
  const server = http.createServer(async (request, response) => {
    const send = (status, body) => {
      response.writeHead(status, { 'content-type': 'application/json' });
      response.end(JSON.stringify(body));
    };
    const { pathname } = new URL(request.url, 'http://localhost');
    if (request.method === 'POST') {
      const handler = Object.hasOwn(api, pathname) ? api[pathname] : null;
      if (!handler || request.headers['content-type'] !== 'application/json') return send(404, { error: 'Not found' });
      try {
        let text = '';
        for await (const chunk of request) {
          text += chunk;
          if (text.length > 10000) throw new Error('Request too large');
        }
        return send(200, await handler(JSON.parse(text)));
      } catch (error) {
        return send(400, { error: error.message });
      }
    }
    const relative = path.normalize(decodeURIComponent(pathname)).replace(/^[\\/]+/, '') || 'index.html';
    const unified = relative.replaceAll('\\', '/');
    const allowed = PUBLIC.some((entry) => unified === entry || unified.startsWith(`${entry}/`));
    const file = path.join(ROOT, relative);
    if (!allowed || !existsSync(file) || !statSync(file).isFile()) return send(404, { error: 'Not found' });
    response.writeHead(200, { 'content-type': TYPES[path.extname(file)] ?? 'application/octet-stream', 'cache-control': 'no-cache' });
    return createReadStream(file).pipe(response);
  });
  return new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '127.0.0.1', () => resolve(server));
  });
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const server = await startServer(Number(process.env.PORT ?? 5180));
  console.log(`KINGDOMS 3D Workshop: http://localhost:${server.address().port}`);
}
