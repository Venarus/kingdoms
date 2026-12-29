// Tileable noise. Coordinates are 0..1 and every function repeats at 1.

const imul = Math.imul;

export function hash2(x, y, seed) {
  let h = imul(x, 374761393) ^ imul(y, 668265263) ^ imul(seed, 1274126177);
  h = imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}

export const clamp = (v, a = 0, b = 1) => (v < a ? a : v > b ? b : v);
export const mix = (a, b, t) => a + (b - a) * t;
export const smooth = (a, b, v) => {
  const t = clamp((v - a) / (b - a));
  return t * t * (3 - 2 * t);
};
export const mixColor = (a, b, t) => [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)];
export const scaleColor = (c, s) => [c[0] * s, c[1] * s, c[2] * s];

const wrap = (v, n) => ((v % n) + n) % n;

export function valueNoise(x, y, px, py, seed) {
  const fx = x * px;
  const fy = y * py;
  const ix = Math.floor(fx);
  const iy = Math.floor(fy);
  const tx = fx - ix;
  const ty = fy - iy;
  const ux = tx * tx * (3 - 2 * tx);
  const uy = ty * ty * (3 - 2 * ty);
  const x0 = wrap(ix, px);
  const x1 = wrap(ix + 1, px);
  const y0 = wrap(iy, py);
  const y1 = wrap(iy + 1, py);
  return mix(
    mix(hash2(x0, y0, seed), hash2(x1, y0, seed), ux),
    mix(hash2(x0, y1, seed), hash2(x1, y1, seed), ux),
    uy,
  );
}

export function fbm(x, y, px, py, octaves, seed) {
  let sum = 0;
  let amplitude = 0.5;
  let total = 0;
  for (let i = 0; i < octaves; i += 1) {
    sum += amplitude * valueNoise(x, y, px, py, seed + i * 17);
    total += amplitude;
    amplitude *= 0.5;
    px *= 2;
    py *= 2;
  }
  return sum / total;
}

// Returns distance to nearest cell, distance to the cell border and a cell id.
export function worley(x, y, px, py, seed, jitter = 0.85) {
  const fx = x * px;
  const fy = y * py;
  const ix = Math.floor(fx);
  const iy = Math.floor(fy);
  let f1 = 9;
  let f2 = 9;
  let id = 0;
  for (let j = -1; j <= 1; j += 1) {
    for (let i = -1; i <= 1; i += 1) {
      const cx = wrap(ix + i, px);
      const cy = wrap(iy + j, py);
      const ox = 0.5 + (hash2(cx, cy, seed) - 0.5) * jitter;
      const oy = 0.5 + (hash2(cx, cy, seed + 7) - 0.5) * jitter;
      const d = Math.hypot(ix + i + ox - fx, iy + j + oy - fy);
      if (d < f1) {
        f2 = f1;
        f1 = d;
        id = hash2(cx, cy, seed + 13);
      } else if (d < f2) {
        f2 = d;
      }
    }
  }
  return { f1, border: f2 - f1, id };
}
