// Alpha-tested foliage cards, painted leaf by leaf into RGBA + height buffers.
import { Rng } from '../core/rng.js';
import { clamp, mix } from './noise.js';

class Card {
  constructor(size, background) {
    this.size = size;
    this.color = new Float32Array(size * size * 3);
    this.alpha = new Float32Array(size * size);
    this.height = new Float32Array(size * size);
    for (let i = 0; i < size * size; i += 1) {
      for (let c = 0; c < 3; c += 1) this.color[i * 3 + c] = background[c];
    }
  }

  // Leaf from (x, y) along `angle`. shape(t) gives the half width at 0..1 of the length.
  leaf(x, y, angle, length, shape, color, shade = 1) {
    const { size } = this;
    const dx = Math.cos(angle);
    const dy = Math.sin(angle);
    const reach = length * 1.05;
    const x0 = Math.max(0, Math.floor((x - reach) * size));
    const x1 = Math.min(size - 1, Math.ceil((x + reach) * size));
    const y0 = Math.max(0, Math.floor((y - reach) * size));
    const y1 = Math.min(size - 1, Math.ceil((y + reach) * size));
    for (let py = y0; py <= y1; py += 1) {
      for (let px = x0; px <= x1; px += 1) {
        const rx = (px + 0.5) / size - x;
        const ry = (py + 0.5) / size - y;
        const t = (rx * dx + ry * dy) / length;
        if (t < 0 || t > 1) continue;
        const across = rx * dy - ry * dx;
        const half = shape(t);
        if (Math.abs(across) > half) continue;
        const i = py * size + px;
        const rib = 1 - clamp(Math.abs(across) / Math.max(half * 0.18, 0.0009));
        const side = across > 0 ? 1.07 : 0.9;
        const light = shade * side * mix(0.8, 1.12, t) * (1 + rib * 0.18);
        for (let c = 0; c < 3; c += 1) this.color[i * 3 + c] = color[c] * light;
        this.alpha[i] = 1;
        this.height[i] = shade * 0.6 + (1 - Math.abs(across) / half) * 0.25 + rib * 0.1;
      }
    }
  }
}

function broadleafCard({ size, seed, palette, leafLength, count, lobed }) {
  const rng = new Rng(seed);
  const card = new Card(size, palette[0]);
  const twig = [0.2, 0.15, 0.1];
  for (let i = 0; i < 9; i += 1) {
    const angle = (i / 9) * Math.PI * 2 + rng.jitter(0.3);
    card.leaf(0.5, 0.5, angle, rng.range(0.26, 0.38), (t) => 0.008 * (1 - t * 0.7), twig, 0.8);
  }
  for (let i = 0; i < count; i += 1) {
    const layer = i / count;
    const radius = Math.sqrt(rng.next()) * 0.36;
    const theta = rng.range(0, Math.PI * 2);
    const x = 0.5 + Math.cos(theta) * radius;
    const y = 0.5 + Math.sin(theta) * radius;
    const length = leafLength * rng.range(0.75, 1.2);
    const lobes = rng.range(3.2, 4.2);
    const shape = lobed
      ? (t) => length * 0.3 * Math.sin(Math.PI * Math.min(t * 0.93 + 0.05, 1)) ** 0.7 * (0.76 + 0.24 * Math.cos(t * Math.PI * 2 * lobes))
      : (t) => length * 0.34 * Math.sin(Math.PI * clamp(t * 0.96 + 0.03)) ** 0.8 * (1 - t * 0.35);
    card.leaf(x, y, theta + rng.jitter(1.1), length, shape, rng.pick(palette), mix(0.55, 1.08, layer) * rng.range(0.9, 1.1));
  }
  return card;
}

function needleCard({ size, seed, palette }) {
  const rng = new Rng(seed);
  const card = new Card(size, palette[0]);
  // A flat spray: main twig along +v with side twigs, all covered in needles.
  const twigs = [[0.5, 0.02, Math.PI / 2, 0.94]];
  for (let i = 0; i < 15; i += 1) {
    const t = i / 15;
    const reach = 0.44 * Math.sin(Math.PI * (0.16 + t * 0.8)) ** 0.8;
    twigs.push([0.5, 0.05 + t * 0.82, Math.PI / 2 - 1.0 + rng.jitter(0.1), reach]);
    twigs.push([0.5, 0.05 + t * 0.82, Math.PI / 2 + 1.0 + rng.jitter(0.1), reach]);
  }
  for (const [x, y, angle, length] of twigs) {
    card.leaf(x, y, angle, length, (t) => 0.007 * (1 - t * 0.7), [0.24, 0.17, 0.11], 0.8);
    const steps = Math.round(length * 85);
    for (let k = 0; k < steps; k += 1) {
      const t = k / steps;
      const px = x + Math.cos(angle) * length * t;
      const py = y + Math.sin(angle) * length * t;
      for (const side of [-1, 1]) {
        const needle = rng.range(0.04, 0.062);
        card.leaf(px, py, angle + side * rng.range(0.55, 0.95), needle, (s) => 0.0052 * Math.sin(Math.PI * clamp(s * 0.9 + 0.08)), rng.pick(palette), rng.range(0.72, 1.16));
      }
    }
  }
  return card;
}

function bladeCard({ size, seed, palette, count, ears }) {
  const rng = new Rng(seed);
  const card = new Card(size, palette[0]);
  for (let i = 0; i < count; i += 1) {
    const depth = i / count;
    const x = rng.range(0.06, 0.94);
    const lean = rng.jitter(0.24);
    const length = rng.range(0.45, ears ? 0.72 : 0.94);
    const angle = Math.PI / 2 + lean;
    const width = ears ? 0.008 : rng.range(0.012, 0.02);
    const color = rng.pick(palette);
    const shade = mix(0.62, 1.1, depth);
    card.leaf(x, 0, angle, length, (t) => width * (1 - t * (ears ? 0.3 : 0.94)), color, shade);
    if (ears) {
      const tipX = x + Math.cos(angle) * length;
      const tipY = Math.sin(angle) * length;
      card.leaf(tipX, tipY - 0.01, angle + rng.jitter(0.15), 0.2, (t) => 0.027 * Math.sin(Math.PI * clamp(t * 0.93 + 0.05)) * (0.76 + 0.24 * Math.cos(t * 44)), [0.86, 0.66, 0.3], shade);
    }
  }
  return card;
}

export const FOLIAGE = {
  LeavesOak: () => broadleafCard({
    size: 512, seed: 21, leafLength: 0.17, count: 190, lobed: true,
    palette: [[0.27, 0.38, 0.13], [0.33, 0.44, 0.15], [0.38, 0.48, 0.18], [0.43, 0.49, 0.2]],
  }),
  LeavesBirch: () => broadleafCard({
    size: 512, seed: 22, leafLength: 0.095, count: 420, lobed: false,
    palette: [[0.36, 0.45, 0.14], [0.44, 0.52, 0.17], [0.5, 0.55, 0.2], [0.58, 0.55, 0.19]],
  }),
  NeedlesPine: () => needleCard({
    size: 512, seed: 23,
    palette: [[0.17, 0.28, 0.14], [0.2, 0.33, 0.16], [0.25, 0.37, 0.17], [0.3, 0.41, 0.2]],
  }),
  NeedlesSnow: () => needleCard({
    size: 512, seed: 26,
    palette: [[0.2, 0.28, 0.21], [0.78, 0.82, 0.88], [0.86, 0.89, 0.93], [0.36, 0.44, 0.4], [0.9, 0.92, 0.95]],
  }),
  LeavesGold: () => broadleafCard({
    size: 512, seed: 27, leafLength: 0.13, count: 300, lobed: false,
    palette: [[0.48, 0.5, 0.16], [0.6, 0.55, 0.18], [0.7, 0.58, 0.2], [0.4, 0.47, 0.17]],
  }),
  Grass: () => bladeCard({
    size: 256, seed: 24, count: 46,
    palette: [[0.45, 0.53, 0.2], [0.51, 0.58, 0.23], [0.57, 0.61, 0.27], [0.64, 0.62, 0.32]],
  }),
  Wheat: () => bladeCard({
    size: 512, seed: 25, count: 52, ears: true,
    palette: [[0.68, 0.54, 0.25], [0.76, 0.6, 0.28], [0.6, 0.5, 0.24]],
  }),
};
