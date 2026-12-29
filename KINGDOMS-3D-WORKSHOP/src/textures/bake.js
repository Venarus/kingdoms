// Turns recipes into base colour, normal and ORM images.
import { clamp } from './noise.js';

const byte = (v) => Math.round(clamp(v) * 255);

// glTF normal maps: green points towards decreasing V, so G follows +dh/dv.
export function heightToNormal(height, width, rows, depth, wrapEdges = true) {
  const out = new Uint8Array(width * rows * 3);
  const strength = depth * (width / 512);
  for (let y = 0; y < rows; y += 1) {
    const up = wrapEdges ? (y + rows - 1) % rows : Math.max(y - 1, 0);
    const down = wrapEdges ? (y + 1) % rows : Math.min(y + 1, rows - 1);
    for (let x = 0; x < width; x += 1) {
      const left = wrapEdges ? (x + width - 1) % width : Math.max(x - 1, 0);
      const right = wrapEdges ? (x + 1) % width : Math.min(x + 1, width - 1);
      const dx = (height[y * width + right] - height[y * width + left]) * strength * 0.5;
      const dy = (height[down * width + x] - height[up * width + x]) * strength * 0.5;
      const size = Math.hypot(dx, dy, 1);
      const i = (y * width + x) * 3;
      out[i] = byte(-dx / size * 0.5 + 0.5);
      out[i + 1] = byte(dy / size * 0.5 + 0.5);
      out[i + 2] = byte(1 / size * 0.5 + 0.5);
    }
  }
  return out;
}

function blur(source, width, rows, radius) {
  const pass = (input, horizontal) => {
    const output = new Float32Array(input.length);
    const span = horizontal ? width : rows;
    const lines = horizontal ? rows : width;
    const index = horizontal ? (l, i) => l * width + i : (l, i) => i * width + l;
    for (let l = 0; l < lines; l += 1) {
      let sum = 0;
      for (let k = -radius; k <= radius; k += 1) sum += input[index(l, (k + span) % span)];
      for (let i = 0; i < span; i += 1) {
        output[index(l, i)] = sum / (radius * 2 + 1);
        sum += input[index(l, (i + radius + 1) % span)] - input[index(l, (i - radius + span) % span)];
      }
    }
    return output;
  };
  return pass(pass(source, true), false);
}

// Cavity occlusion: pixels lower than their neighbourhood are darker.
export function heightToOcclusion(height, width, rows, strength = 1.5) {
  const wide = blur(height, width, rows, Math.max(2, Math.round(width / 64)));
  const out = new Float32Array(height.length);
  for (let i = 0; i < height.length; i += 1) {
    out[i] = clamp(1 - Math.max(0, wide[i] - height[i]) * strength, 0.25, 1);
  }
  return out;
}

export function bakeSurface({ size, height: rowsOption, depth, sample }) {
  const width = size;
  const rows = rowsOption ?? size;
  const count = width * rows;
  const color = new Uint8Array(count * 3);
  const orm = new Uint8Array(count * 3);
  const heights = new Float32Array(count);
  const rough = new Float32Array(count);
  const metal = new Float32Array(count);
  for (let y = 0; y < rows; y += 1) {
    for (let x = 0; x < width; x += 1) {
      const i = y * width + x;
      const s = sample((x + 0.5) / width, (y + 0.5) / rows);
      color[i * 3] = byte(s.c[0]);
      color[i * 3 + 1] = byte(s.c[1]);
      color[i * 3 + 2] = byte(s.c[2]);
      heights[i] = s.h;
      rough[i] = s.r;
      metal[i] = s.m;
    }
  }
  const occlusion = heightToOcclusion(heights, width, rows);
  for (let i = 0; i < count; i += 1) {
    orm[i * 3] = byte(occlusion[i]);
    orm[i * 3 + 1] = byte(rough[i]);
    orm[i * 3 + 2] = byte(metal[i]);
  }
  return {
    width,
    height: rows,
    baseColor: { channels: 3, pixels: color },
    normal: { channels: 3, pixels: heightToNormal(heights, width, rows, depth) },
    orm: { channels: 3, pixels: orm },
  };
}

export function bakeCard(card) {
  const { size } = card;
  const count = size * size;
  const color = new Uint8Array(count * 4);
  const orm = new Uint8Array(count * 3);
  for (let i = 0; i < count; i += 1) {
    for (let c = 0; c < 3; c += 1) color[i * 4 + c] = byte(card.color[i * 3 + c]);
    color[i * 4 + 3] = byte(card.alpha[i]);
    orm[i * 3] = byte(card.alpha[i] ? 0.55 + card.height[i] * 0.5 : 1);
    orm[i * 3 + 1] = byte(0.72);
    orm[i * 3 + 2] = 0;
  }
  return {
    width: size,
    height: size,
    baseColor: { channels: 4, pixels: color },
    normal: { channels: 3, pixels: heightToNormal(card.height, size, size, 2, false) },
    orm: { channels: 3, pixels: orm },
  };
}
