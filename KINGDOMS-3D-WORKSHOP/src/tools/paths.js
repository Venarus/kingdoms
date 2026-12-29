import { fileURLToPath } from 'node:url';
import path from 'node:path';

export const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
export const GLB_DIR = path.join(ROOT, 'exports', 'glb');
export const TEXTURE_DIR = path.join(ROOT, 'exports', 'textures');
export const LAYOUT_DIR = path.join(ROOT, 'exports', 'layout');
export const DOC_DIR = path.join(ROOT, 'documentation');
export const OVERRIDES = path.join(ROOT, 'assets', 'materials.overrides.json');
