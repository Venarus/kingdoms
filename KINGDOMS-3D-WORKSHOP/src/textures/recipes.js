// Every recipe maps (u, v) in 0..1 to { c: linear-ish sRGB colour 0..1, h: height 0..1,
// r: roughness, m: metallic, a: alpha }. +v is "up" on walls and roofs.
// `depth` controls the normal strength.
import { clamp, fbm, hash2, mix, mixColor, scaleColor, smooth, valueNoise, worley } from './noise.js';

// Blocks laid in courses. Row heights and block widths vary, but always tile.
function courseLayout(rows, seed, minBlocks, maxBlocks) {
  const heights = [];
  let total = 0;
  for (let i = 0; i < rows; i += 1) {
    const h = 0.75 + hash2(i, 3, seed) * 0.6;
    heights.push(h);
    total += h;
  }
  const layout = [];
  let v = 0;
  for (let i = 0; i < rows; i += 1) {
    const count = minBlocks + Math.floor(hash2(i, 5, seed) * (maxBlocks - minBlocks + 1));
    const edges = [];
    const offset = hash2(i, 9, seed) / count;
    for (let k = 0; k < count; k += 1) {
      edges.push((k + (hash2(i, 20 + k, seed) - 0.5) * 0.5) / count + offset);
    }
    layout.push({ v0: v, v1: v + heights[i] / total, edges });
    v += heights[i] / total;
  }
  return layout;
}

function sampleCourse(layout, u, v) {
  let row = layout.length - 1;
  for (let i = 0; i < layout.length; i += 1) {
    if (v < layout[i].v1) {
      row = i;
      break;
    }
  }
  const { v0, v1, edges } = layout[row];
  const n = edges.length;
  let left = edges[n - 1] - 1;
  let right = edges[0];
  let block = n - 1;
  let x = u;
  if (x >= edges[n - 1]) {
    left = edges[n - 1];
    right = edges[0] + 1;
  } else {
    for (let k = 0; k < n - 1; k += 1) {
      if (x >= edges[k] && x < edges[k + 1]) {
        left = edges[k];
        right = edges[k + 1];
        block = k;
        break;
      }
    }
  }
  return {
    du: Math.min(x - left, right - x),
    dv: Math.min(v - v0, v1 - v),
    row,
    block,
  };
}

function ashlar({ palette, mortar, seed, rows = 9, min = 4, max = 6, joint = 0.0055 }) {
  const layout = courseLayout(rows, seed, min, max);
  return (u, v) => {
    const warpU = (fbm(u, v, 14, 14, 3, seed + 1) - 0.5) * 0.007;
    const warpV = (fbm(u, v, 14, 14, 3, seed + 2) - 0.5) * 0.007;
    const uu = (u + warpU + 1) % 1;
    const vv = (v + warpV + 1) % 1;
    const cell = sampleCourse(layout, uu, vv);
    const edge = Math.min(cell.du, cell.dv);
    const body = smooth(joint * 0.5, joint * 2.4, edge);
    const id = hash2(cell.row, cell.block, seed + 50);
    const id2 = hash2(cell.row, cell.block, seed + 51);
    const grain = fbm(u, v, 48, 48, 4, seed + 3);
    const stain = fbm(u, v, 3, 5, 4, seed + 4);
    const chips = smooth(0.66, 0.8, fbm(u, v, 22, 22, 3, seed + 5));
    let color = palette[Math.floor(id * palette.length)];
    color = scaleColor(color, 0.86 + id2 * 0.22 + (grain - 0.5) * 0.3);
    color = scaleColor(color, 0.84 + stain * 0.3);
    color = mixColor(scaleColor(mortar, 0.85 + grain * 0.3), color, body);
    return {
      c: color,
      h: body * (0.62 + id2 * 0.25) + (grain - 0.5) * 0.24 - chips * 0.16 * body,
      r: mix(0.96, 0.8 + grain * 0.14, body),
      m: 0,
    };
  };
}

function rubble({ palette, mortar, seed, cells = 7 }) {
  return (u, v) => {
    const uu = u + (fbm(u, v, 9, 9, 3, seed) - 0.5) * 0.035;
    const vv = v + (fbm(u, v, 9, 9, 3, seed + 1) - 0.5) * 0.035;
    const cell = worley(uu, vv, cells, Math.round(cells * 1.6), seed + 2, 0.8);
    const body = smooth(0.05, 0.24, cell.border);
    const grain = fbm(u, v, 40, 40, 4, seed + 3);
    let color = palette[Math.floor(cell.id * palette.length)];
    color = scaleColor(color, 0.78 + ((cell.id * 7.13) % 1) * 0.34 + (grain - 0.5) * 0.34);
    color = mixColor(scaleColor(mortar, 0.8 + grain * 0.4), color, body);
    return { c: color, h: body * (0.7 + cell.id * 0.3) + (grain - 0.5) * 0.25, r: 0.88 + grain * 0.1, m: 0 };
  };
}

// Beaver-tail tiles, 8 x 8 per repeat, matching the geometry courses of roofs.js.
function roofTiles({ palette, seed, rounded = 0.32, moss = 0.35 }) {
  return (u, v) => {
    const rows = 8;
    const columns = 8;
    const fv = v * rows;
    let row = Math.floor(fv);
    let y = fv - row;
    const locate = (r) => {
      const shifted = u * columns + (r % 2 ? 0.5 : 0);
      const column = Math.floor(shifted);
      return { column: column % columns, x: shifted - column };
    };
    let tile = locate(row);
    // Rounded lower edge: near the bottom corners we look at the course below.
    const drop = rounded * (1 - Math.sqrt(Math.max(0, 1 - (2 * tile.x - 1) ** 2)));
    let covered = 1;
    if (y < drop) {
      row = (row + rows - 1) % rows;
      tile = locate(row);
      y += 1;
      covered = 0.72;
    }
    const id = hash2(tile.column, row, seed);
    const id2 = hash2(tile.column, row, seed + 1);
    const grain = fbm(u, v, 40, 40, 4, seed + 2);
    const side = smooth(0.0, 0.07, Math.min(tile.x, 1 - tile.x));
    const lichen = smooth(0.6, 0.78, fbm(u, v, 10, 10, 4, seed + 3)) * moss;
    let color = palette[Math.floor(id * palette.length)];
    color = scaleColor(color, (0.78 + id2 * 0.34 + (grain - 0.5) * 0.34) * mix(0.55, 1, side) * covered);
    color = mixColor(color, [0.42, 0.42, 0.24], lichen);
    const camber = 1 - (2 * tile.x - 1) ** 2;
    return {
      c: color,
      h: clamp((1 - y * 0.62) * 0.7 + camber * 0.16) * mix(0.45, 1, side) + (grain - 0.5) * 0.09 + id2 * 0.06,
      r: 0.76 + grain * 0.2,
      m: 0,
    };
  };
}

function woodGrain(u, v, seed, scale = 1) {
  const wave = (fbm(u, v, 4, 2, 3, seed) - 0.5) * 0.12;
  const rings = fbm(u + wave, v, 26 * scale, 2, 4, seed + 1);
  const fibre = valueNoise(u + wave, v, 150 * scale, 6, seed + 2);
  const crack = smooth(0.73, 0.8, fbm(u + wave * 0.6, v, 18 * scale, 1, 4, seed + 3));
  return { rings, fibre, crack };
}

const timber = (u, v) => {
  const { rings, fibre, crack } = woodGrain(u, v, 301);
  const age = fbm(u, v, 3, 3, 3, 309);
  let color = mixColor([0.2, 0.135, 0.085], [0.42, 0.3, 0.2], rings * 0.75 + fibre * 0.3);
  color = scaleColor(color, (0.8 + age * 0.4) * (1 - crack * 0.6));
  return { c: color, h: 0.55 + rings * 0.3 + fibre * 0.15 - crack * 0.55, r: 0.8 + fibre * 0.15, m: 0 };
};

const planks = (u, v) => {
  const count = 8;
  const fu = u * count;
  const plank = Math.floor(fu);
  const x = fu - plank;
  const shift = hash2(plank, 1, 411);
  const { rings, fibre, crack } = woodGrain(u, (v + shift) % 1, 401);
  const edge = smooth(0.0, 0.055, Math.min(x, 1 - x));
  const tone = 0.72 + hash2(plank, 2, 411) * 0.45;
  let color = mixColor([0.27, 0.185, 0.115], [0.53, 0.4, 0.27], rings * 0.75 + fibre * 0.3);
  color = scaleColor(color, tone * mix(0.28, 1, edge) * (1 - crack * 0.45));
  let height = edge * (0.6 + hash2(plank, 3, 411) * 0.2) + rings * 0.12 + fibre * 0.08 - crack * 0.25;
  let metal = 0;
  let rough = 0.8 + fibre * 0.14;
  const nail = Math.hypot((x - 0.5) / count, (v * 2) % 1 / 2 - 0.05);
  if (nail < 0.008) {
    color = [0.13, 0.12, 0.11];
    metal = 0.7;
    rough = 0.6;
    height += 0.1;
  }
  return { c: color, h: height, r: rough, m: metal };
};

const thatch = (u, v) => {
  const bend = (fbm(u, v, 5, 3, 3, 501) - 0.5) * 0.08;
  const strands = valueNoise(u + bend, v, 170, 9, 502);
  const bundles = fbm(u + bend, v, 26, 4, 3, 503);
  const layer = (v * 4 + (fbm(u, v, 12, 4, 2, 505) - 0.5) * 0.35 + 4) % 1;
  const lip = smooth(0, 0.16, layer);
  const age = fbm(u, v, 4, 4, 4, 504);
  let color = mixColor([0.33, 0.255, 0.14], [0.68, 0.55, 0.32], strands * 0.55 + bundles * 0.5);
  color = scaleColor(color, (0.72 + age * 0.45) * mix(0.55, 1, lip));
  color = mixColor(color, [0.3, 0.31, 0.17], smooth(0.62, 0.8, fbm(u, v, 7, 7, 3, 506)) * 0.4);
  return { c: color, h: strands * 0.45 + bundles * 0.35 + (1 - layer) * 0.3 * lip, r: 0.95, m: 0 };
};

const plaster = (u, v) => {
  const broad = fbm(u, v, 4, 4, 5, 601);
  const trowel = fbm(u, v, 9, 26, 4, 602);
  const fine = fbm(u, v, 110, 110, 2, 603);
  const web = worley(u + broad * 0.05, v + trowel * 0.05, 5, 5, 604);
  const crack = (1 - smooth(0.004, 0.02, web.border)) * smooth(0.5, 0.68, fbm(u, v, 6, 6, 3, 605));
  const worn = smooth(0.66, 0.76, fbm(u, v, 5, 5, 5, 606));
  let color = mixColor([0.77, 0.69, 0.55], [0.9, 0.84, 0.71], broad * 0.7 + trowel * 0.3);
  color = scaleColor(color, 0.93 + fine * 0.12);
  color = mixColor(color, [0.62, 0.52, 0.38], worn * 0.55);
  color = scaleColor(color, 1 - crack * 0.4);
  return { c: color, h: 0.5 + trowel * 0.22 + fine * 0.08 - worn * 0.14 - crack * 0.3, r: 0.9 + fine * 0.08, m: 0 };
};

const iron = (u, v) => {
  const hammer = worley(u, v, 14, 14, 701).f1;
  const grain = fbm(u, v, 40, 40, 3, 702);
  const rust = smooth(0.56, 0.74, fbm(u, v, 7, 7, 5, 703));
  const color = mixColor(scaleColor([0.25, 0.25, 0.26], 0.8 + grain * 0.5), scaleColor([0.36, 0.19, 0.1], 0.7 + grain * 0.6), rust);
  return { c: color, h: 0.5 + hammer * 0.35 + rust * 0.12 + grain * 0.08, r: mix(0.48, 0.92, rust) + grain * 0.06, m: mix(0.95, 0.15, rust) };
};

const canvas = (u, v) => {
  const weave = 0.5 + 0.25 * (Math.sin(u * Math.PI * 256) + Math.sin(v * Math.PI * 256));
  const stripe = Math.floor(u * 4) % 2;
  const dirt = fbm(u, v, 5, 5, 4, 801);
  const base = stripe ? [0.86, 0.79, 0.64] : [0.55, 0.14, 0.11];
  return { c: scaleColor(base, 0.74 + dirt * 0.36 + weave * 0.05), h: weave * 0.4 + dirt * 0.3, r: 0.94, m: 0 };
};

const bark = (u, v) => {
  const warp = (fbm(u, v, 5, 3, 3, 901) - 0.5) * 0.14;
  const ridge = Math.abs(fbm(u + warp, v, 11, 3, 4, 902) - 0.5) * 2;
  const plate = smooth(0.04, 0.3, ridge);
  const grain = fbm(u, v, 50, 20, 3, 903);
  const moss = smooth(0.62, 0.8, fbm(u, v, 5, 5, 4, 904));
  let color = mixColor([0.21, 0.165, 0.125], [0.37, 0.305, 0.24], plate * 0.75 + grain * 0.25);
  color = mixColor(color, [0.25, 0.29, 0.14], moss * 0.45);
  return { c: color, h: plate * 0.8 + grain * 0.2, r: 0.93, m: 0 };
};

const rock = (u, v) => {
  const broad = fbm(u, v, 4, 6, 6, 1001);
  const strata = fbm(u + broad * 0.1, v + broad * 0.12, 3, 22, 4, 1002);
  const web = worley(u + broad * 0.09, v + strata * 0.06, 5, 7, 1003);
  const crack = (1 - smooth(0.0, 0.05, web.border)) * smooth(0.38, 0.62, fbm(u, v, 7, 7, 3, 1006)) * 0.75;
  const grain = fbm(u, v, 70, 70, 3, 1004);
  const lichen = smooth(0.6, 0.74, fbm(u, v, 8, 8, 5, 1005));
  let color = mixColor([0.34, 0.32, 0.29], [0.6, 0.57, 0.51], broad * 0.6 + strata * 0.45);
  color = scaleColor(color, 0.82 + grain * 0.32 - crack * 0.35);
  color = mixColor(color, [0.45, 0.46, 0.29], lichen * 0.35);
  return { c: color, h: broad * 0.5 + strata * 0.3 + grain * 0.12 - crack * 0.35, r: 0.9, m: 0 };
};

const soil = (u, v) => {
  const broad = fbm(u, v, 5, 5, 5, 1101);
  const furrow = 0.5 + 0.5 * Math.sin(u * Math.PI * 2 * 4 + (broad - 0.5) * 1.8);
  const grain = fbm(u, v, 60, 60, 3, 1102);
  const color = scaleColor(mixColor([0.2, 0.135, 0.085], [0.4, 0.29, 0.19], broad * 0.6 + furrow * 0.35), 0.78 + grain * 0.42);
  return { c: color, h: furrow * 0.55 + broad * 0.25 + grain * 0.25, r: 0.96, m: 0 };
};

const stoneBlock = (u, v) => {
  const broad = fbm(u, v, 4, 4, 5, 1201);
  const grain = fbm(u, v, 40, 40, 4, 1202);
  const tool = valueNoise(u + v * 0.35, v, 60, 5, 1203);
  const pit = smooth(0.68, 0.8, fbm(u, v, 26, 26, 3, 1204));
  const color = scaleColor(mixColor([0.59, 0.52, 0.41], [0.8, 0.73, 0.6], broad * 0.7 + grain * 0.3), 0.86 + grain * 0.26 - pit * 0.2);
  return { c: color, h: 0.5 + broad * 0.2 + tool * 0.14 + grain * 0.16 - pit * 0.3, r: 0.88 + grain * 0.1, m: 0 };
};

// Heraldry of Aurenhold: a gold sun above a wheat sheaf on crimson, gold border.
// Mapped once (u: left to right, v: bottom to top).
const banner = (u, v) => {
  const weave = 0.5 + 0.25 * (Math.sin(u * 700) + Math.sin(v * 1400));
  const dirt = fbm(u, v, 3, 5, 4, 1301);
  const x = (u - 0.5) * 1;
  const y = v * 2;
  let gold = 0;
  const border = Math.min(u, 1 - u, v * 2, (1 - v) * 2);
  if (border > 0.045 && border < 0.085) gold = 1;
  const sy = y - 1.36;
  const radius = Math.hypot(x, sy);
  const angle = Math.atan2(sy, x);
  const ray = 0.5 + 0.5 * Math.cos(angle * 12);
  if (radius < 0.125) gold = 1;
  if (radius > 0.15 && radius < 0.17 + ray ** 2 * 0.13) gold = Math.max(gold, smooth(0.35, 0.5, ray + (0.2 - radius)));
  for (let k = -2; k <= 2; k += 1) {
    const t = clamp((y - 0.36) / 0.62);
    const spread = k * (0.018 + 0.085 * Math.abs(t - 0.28) ** 1.15 * 1.6);
    const stalk = Math.abs(x - spread);
    if (y > 0.36 && y < 0.98) {
      if (stalk < 0.008) gold = 1;
      const ear = clamp((y - 0.72) / 0.26);
      if (y > 0.72 && stalk < 0.028 * Math.sin(Math.PI * clamp(ear * 0.92 + 0.08)) * (0.72 + 0.28 * Math.cos(y * 150))) gold = 1;
    }
  }
  if (Math.abs(y - 0.55) < 0.022 && Math.abs(x) < 0.085) gold = 1;
  const cloth = scaleColor([0.47, 0.055, 0.06], 0.72 + dirt * 0.5 + weave * 0.08);
  const thread = scaleColor([0.86, 0.62, 0.22], 0.76 + dirt * 0.35 + weave * 0.1);
  return { c: mixColor(cloth, thread, gold), h: weave * 0.35 + gold * 0.4, r: mix(0.92, 0.62, gold), m: gold * 0.3 };
};

// Neutral weave, hide and mail for clothing; the vertex colour of the model dyes them.
const cloth = (u, v) => {
  const weave = 0.5 + 0.25 * (Math.sin(u * Math.PI * 2 * 42) + Math.sin(v * Math.PI * 2 * 42));
  const fold = fbm(u, v, 4, 3, 4, 1501);
  const value = 0.8 + weave * 0.1 + fold * 0.16;
  return { c: [value, value, value * 0.98], h: weave * 0.3 + fold * 0.6, r: 0.93, m: 0 };
};

const leather = (u, v) => {
  const cells = worley(u, v, 22, 22, 1601);
  const wear = fbm(u, v, 5, 5, 5, 1602);
  const value = 0.66 + smooth(0, 0.25, cells.border) * 0.16 + wear * 0.24;
  return { c: [value, value * 0.97, value * 0.93], h: smooth(0, 0.3, cells.border) * 0.5 + wear * 0.4, r: 0.62 + wear * 0.2, m: 0 };
};

const mail = (u, v) => {
  const rows = 8;
  const row = Math.floor(v * rows);
  const x = (u * rows + (row % 2) * 0.5) % 1 - 0.5;
  const y = (v * rows) % 1 - 0.5;
  const d = Math.hypot(x, y * 1.05);
  const ringShape = smooth(0.16, 0.05, Math.abs(d - 0.36));
  const value = 0.16 + ringShape * 0.5;
  return { c: [value, value, value * 1.03], h: ringShape, r: 0.46, m: 0.25 + ringShape * 0.7 };
};

// Distant meadows around the playable map.
const grassFar = (u, v) => {
  const broad = fbm(u, v, 4, 4, 5, 1401);
  const patch = fbm(u, v, 14, 14, 4, 1402);
  const fine = fbm(u, v, 160, 160, 3, 1403);
  let color = mixColor([0.27, 0.34, 0.135], [0.44, 0.46, 0.2], broad * 0.75 + patch * 0.3);
  color = mixColor(color, [0.52, 0.47, 0.24], smooth(0.56, 0.72, fbm(u, v, 9, 9, 3, 1404)) * 0.55);
  return { c: scaleColor(color, 0.74 + fine * 0.5), h: 0.4 + fine * 0.35, r: 0.95, m: 0 };
};

export const RECIPES = {
  AUR_StoneWall: {
    size: 1024,
    depth: 9,
    sample: ashlar({
      palette: [[0.72, 0.63, 0.48], [0.78, 0.7, 0.55], [0.66, 0.58, 0.46], [0.74, 0.65, 0.52], [0.63, 0.57, 0.48]],
      mortar: [0.55, 0.49, 0.4],
      seed: 101,
    }),
  },
  AUR_StoneRubble: {
    size: 1024,
    depth: 9,
    sample: rubble({
      palette: [[0.62, 0.55, 0.44], [0.7, 0.62, 0.49], [0.52, 0.48, 0.42], [0.58, 0.5, 0.39], [0.66, 0.6, 0.52]],
      mortar: [0.44, 0.38, 0.3],
      seed: 151,
    }),
  },
  Cobble: {
    size: 1024,
    depth: 9,
    sample: rubble({
      palette: [[0.45, 0.42, 0.37], [0.52, 0.48, 0.42], [0.39, 0.37, 0.34], [0.49, 0.44, 0.36]],
      mortar: [0.27, 0.22, 0.16],
      seed: 171,
      cells: 9,
    }),
  },
  AUR_StoneBlock: { size: 512, depth: 5, sample: stoneBlock },
  AUR_Plaster: { size: 1024, depth: 4, sample: plaster },
  AUR_RoofTile: {
    size: 1024,
    depth: 9,
    sample: roofTiles({
      palette: [[0.58, 0.31, 0.21], [0.64, 0.37, 0.25], [0.52, 0.28, 0.19], [0.6, 0.36, 0.26], [0.47, 0.28, 0.21]],
      seed: 201,
    }),
  },
  AUR_Slate: {
    size: 1024,
    depth: 8,
    sample: roofTiles({
      palette: [[0.33, 0.355, 0.385], [0.385, 0.405, 0.43], [0.295, 0.315, 0.35], [0.4, 0.4, 0.41]],
      seed: 231,
      rounded: 0.16,
      moss: 0.22,
    }),
  },
  Cloth: { size: 512, depth: 2.5, sample: cloth },
  Leather: { size: 512, depth: 3, sample: leather },
  Mail: { size: 256, depth: 6, sample: mail },
  GrassFar: { size: 1024, depth: 2, sample: grassFar },
  AUR_Banner: { size: 512, height: 1024, depth: 2, sample: banner },
  Timber: { size: 512, depth: 5, sample: timber },
  Planks: { size: 1024, depth: 6, sample: planks },
  Thatch: { size: 1024, depth: 7, sample: thatch },
  Iron: { size: 512, depth: 3, sample: iron },
  Canvas: { size: 512, depth: 2, sample: canvas },
  Bark: { size: 512, depth: 7, sample: bark },
  Rock: { size: 1024, depth: 8, sample: rock },
  Soil: { size: 512, depth: 6, sample: soil },
};
