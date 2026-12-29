// Modular people and horses on a shared skeleton. Rest pose: standing, arms hanging, facing +Z.
// The right hand is on -X. Clothing colours are vertex tints on neutral materials.
import { AnimationClip, Euler, Matrix4, Quaternion, QuaternionKeyframeTrack, Vector3, VectorKeyframeTrack } from 'three';
import { beam, box } from './parts.js';

export const HUMAN = [
  ['hips', null, [0, 0.95, 0]],
  ['spine', 'hips', [0, 1.1, 0]],
  ['chest', 'spine', [0, 1.28, 0]],
  ['head', 'chest', [0, 1.52, 0]],
  ['armL', 'chest', [0.19, 1.42, 0]],
  ['foreL', 'armL', [0.245, 1.15, 0]],
  ['handL', 'foreL', [0.27, 0.9, 0.02]],
  ['armR', 'chest', [-0.19, 1.42, 0]],
  ['foreR', 'armR', [-0.245, 1.15, 0]],
  ['handR', 'foreR', [-0.27, 0.9, 0.02]],
  ['legL', 'hips', [0.095, 0.92, 0]],
  ['shinL', 'legL', [0.105, 0.5, 0.01]],
  ['footL', 'shinL', [0.11, 0.09, -0.02]],
  ['legR', 'hips', [-0.095, 0.92, 0]],
  ['shinR', 'legR', [-0.105, 0.5, 0.01]],
  ['footR', 'shinR', [-0.11, 0.09, -0.02]],
];

export const HORSE = [
  ['body', null, [0, 1.25, 0]],
  ['neck', 'body', [0, 1.45, 0.62]],
  ['muzzle', 'neck', [0, 2.02, 1.05]],
  ['tail', 'body', [0, 1.42, -0.78]],
  ...['F', 'B'].flatMap((end) => ['L', 'R'].flatMap((side) => {
    const x = side === 'L' ? 0.17 : -0.17;
    const z = end === 'F' ? 0.55 : -0.58;
    return [[`thigh${end}${side}`, 'body', [x, 1.15, z]], [`cannon${end}${side}`, `thigh${end}${side}`, [x, 0.62, z + (end === 'F' ? 0.02 : -0.06)]]];
  })),
];

const smooth = (t) => {
  const c = Math.min(Math.max(t, 0), 1);
  return c * c * (3 - 2 * c);
};

// Draws people. `bones` maps names to indices; offset moves a rider onto the horse.
export class FigureBuilder {
  constructor(b, bones) {
    this.b = b;
    this.bones = bones;
    this.index = new Map(bones.map(([name], i) => [name, i]));
    this.sides = [10, 7, 5][b.lod];
  }

  rigid(name, draw) {
    const id = this.index.get(name);
    this.b.skin = () => [[id, 1]];
    draw();
  }

  // Blends along Y: chain = [[bone, yTop], ...] from top to bottom, soft over +-radius.
  chain(list, radius, draw) {
    const ids = list.map(([name, top]) => [this.index.get(name), top]);
    this.b.skin = (x, y) => {
      for (let i = 1; i < ids.length; i += 1) {
        const [id, top] = ids[i];
        if (y < top - radius) continue;
        const t = smooth((y - (top - radius)) / (radius * 2));
        if (t >= 1) return [[ids[i - 1][0], 1]];
        return [[ids[i - 1][0], t], [id, 1 - t]];
      }
      return [[ids[ids.length - 1][0], 1]];
    };
    draw();
  }

  // Stacked elliptical rings [y, rx, rz, cx = 0, cz = 0] from bottom to top.
  rings(material, sections, tint, { sides = this.sides, arc = null } = {}) {
    const { b } = this;
    const around = Math.max(...sections.map(([, rx, rz]) => rx + rz)) * Math.PI;
    b.surface(material, sides, sections.length - 1, (i, j) => {
      const [y, rx, rz, cx = 0, cz = 0] = sections[j];
      const a = arc ? arc[0] + ((arc[1] - arc[0]) * i) / sides : (i / sides) * Math.PI * 2;
      return [cx + Math.sin(a) * rx, y, cz + Math.cos(a) * rz];
    }, { wrapU: !arc, tint, uv: (i, j) => [(i / sides) * around, sections[j][0]] });
  }
}

export function drawPerson(f, look) {
  const { b } = f;
  const skin = look.skin ?? [0.72, 0.5, 0.37];
  const cloth = look.top;
  const legs = look.legs ?? [0.3, 0.25, 0.2];
  const boots = look.boots ?? [0.24, 0.16, 0.1];
  const w = look.build ?? 1;
  const top = look.armour === 'mail' ? 'M_Mail' : look.armour === 'plate' ? 'M_Steel' : 'M_Cloth';
  const topTint = look.armour ? [0.95, 0.95, 0.95] : cloth;

  // Legs and boots
  for (const [side, s] of [['L', 1], ['R', -1]]) {
    const x = 0.1 * s;
    const plate = look.armour === 'plate';
    f.chain([[`leg${side}`, 2], [`shin${side}`, 0.5]], 0.06, () => {
      f.rings(plate ? 'M_Steel' : 'M_Cloth', [[0.28, 0.058 * w, 0.064 * w, x * 1.08], [0.5, 0.062 * w, 0.068 * w, x * 1.05], [0.72, 0.078 * w, 0.088 * w, x], [0.95, 0.092 * w, 0.105 * w, x * 0.92]], plate ? [0.9, 0.9, 0.9] : legs);
      f.rings(plate ? 'M_Steel' : 'M_Leather', [[0.07, 0.052, 0.062, x * 1.1, -0.01], [0.2, 0.054, 0.06, x * 1.09], [0.4, 0.068, 0.072, x * 1.06], [0.415, 0.05, 0.055, x * 1.06]], plate ? [0.9, 0.9, 0.9] : boots);
    });
    f.rigid(`foot${side}`, () => box(b, plate ? 'M_Steel' : 'M_Leather', [0.105, 0.095, 0.27], [x * 1.12, 0.05, 0.045], { bevel: 0.03, tint: plate ? [0.9, 0.9, 0.9] : boots }));
  }

  // Torso, with a skirt that follows hips and thighs
  const hem = look.hem ?? 0.62;
  f.chain([['chest', 3], ['spine', 1.26], ['hips', 1.1]], 0.07, () => {
    f.rings(top, [[0.93, 0.148 * w, 0.112 * w], [1.08, 0.14 * w, 0.102 * w], [1.24, 0.165 * w, 0.115 * w], [1.38, 0.182 * w, 0.115 * w], [1.46, 0.13 * w, 0.09 * w], [1.52, 0.058, 0.058]], topTint);
    if (look.chest) f.rings('M_Leather', [[1.0, 0.152 * w, 0.118 * w], [1.24, 0.175 * w, 0.126 * w], [1.4, 0.19 * w, 0.124 * w], [1.44, 0.14 * w, 0.1 * w]], look.chest);
  });
  const left = f.index.get('legL');
  const right = f.index.get('legR');
  const hips = f.index.get('hips');
  b.skin = (x, y) => {
    const loose = smooth((0.92 - y) / 0.28) * 0.72;
    const side = smooth(x / 0.16 + 0.5);
    return [[hips, 1 - loose], [left, loose * side], [right, loose * (1 - side)]];
  };
  const flare = look.robe ? 0.26 : 0.19 + (0.9 - hem) * 0.1;
  f.rings(look.tabard ? 'M_Cloth' : top, [[hem, flare * w, flare * 0.86 * w], [hem + 0.02, (flare + 0.012) * w, flare * 0.88 * w], [0.8, 0.178 * w, 0.146 * w], [1.0, 0.153 * w, 0.119 * w]], look.tabard ?? topTint, { sides: f.sides + 2 });
  f.rigid('hips', () => {
    f.rings('M_Leather', [[0.985, 0.155 * w, 0.121 * w], [1.035, 0.155 * w, 0.121 * w]], look.belt ?? [0.28, 0.18, 0.1]);
    if (b.lod === 0) {
      box(b, 'M_Iron', [0.05, 0.05, 0.02], [0, 1.01, 0.125 * w], { bevel: 0.008 });
      if (look.pouch !== false) box(b, 'M_Leather', [0.1, 0.11, 0.05], [0.12 * w, 0.95, 0.105 * w], { bevel: 0.02, tint: [0.4, 0.26, 0.15] });
    }
  });
  if (look.tabard) {
    f.chain([['chest', 3], ['spine', 1.26], ['hips', 1.1]], 0.07, () => {
      for (const arc of [[-1.0, 1.0], [Math.PI - 1.0, Math.PI + 1.0]]) {
        f.rings('M_Cloth', [[0.95, 0.162 * w, 0.13 * w], [1.1, 0.153 * w, 0.121 * w], [1.26, 0.178 * w, 0.134 * w], [1.4, 0.188 * w, 0.129 * w], [1.475, 0.12 * w, 0.09 * w]], look.tabard, { arc });
      }
      if (look.emblem && b.lod < 2) box(b, 'M_Gold', [0.1, 0.1, 0.012], [0, 1.3, 0.139 * w], { bevel: 0.02 });
    });
  }
  if (look.apron) {
    b.skin = (x, y) => (y > 0.95 ? [[f.index.get(y > 1.15 ? 'chest' : 'spine'), 1]] : [[hips, 0.5], [left, 0.25], [right, 0.25]]);
    f.rings('M_Leather', [[0.6, 0.24 * w, 0.21 * w], [0.9, 0.175 * w, 0.148 * w], [1.05, 0.158 * w, 0.126 * w], [1.3, 0.12 * w, 0.133 * w]], look.apron, { arc: [-0.95, 0.95] });
  }

  // Arms
  for (const [side, s] of [['L', 1], ['R', -1]]) {
    const upper = `arm${side}`;
    const lower = `fore${side}`;
    const sleeve = look.shortSleeves ? skin : topTint;
    const sleeveMaterial = look.shortSleeves ? 'M_Skin' : top;
    f.chain([[upper, 3], [lower, 1.15]], 0.05, () => {
      f.rings(sleeveMaterial, [[0.93, 0.036, 0.036, 0.267 * s, 0.018], [1.03, 0.042 * w, 0.042 * w, 0.257 * s, 0.01], [1.15, 0.047 * w, 0.049 * w, 0.245 * s], [1.28, 0.055 * w, 0.058 * w, 0.222 * s], [1.4, 0.068 * w, 0.072 * w, 0.186 * s], [1.455, 0.056 * w, 0.062 * w, 0.165 * s], [1.49, 0.03 * w, 0.036 * w, 0.14 * s], [1.497, 0.001, 0.001, 0.13 * s]], sleeve);
      if (look.armour || look.bracers) f.rings(look.armour === 'plate' ? 'M_Steel' : 'M_Leather', [[0.93, 0.043, 0.043, 0.267 * s, 0.018], [1.09, 0.052 * w, 0.053 * w, 0.251 * s, 0.005]], look.armour === 'plate' ? [0.9, 0.9, 0.9] : [0.34, 0.22, 0.13]);
    });
    if (look.armour === 'plate' || look.shoulders) f.rigid(upper, () => f.rings(look.armour === 'plate' ? 'M_Steel' : 'M_Leather', [[1.3, 0.074 * w, 0.08 * w, 0.222 * s], [1.41, 0.088 * w, 0.092 * w, 0.196 * s], [1.485, 0.05 * w, 0.06 * w, 0.165 * s]], look.armour === 'plate' ? [0.95, 0.95, 0.95] : [0.34, 0.22, 0.13]));
    f.rigid(`hand${side}`, () => box(b, look.armour === 'plate' ? 'M_Steel' : 'M_Skin', [0.045, 0.1, 0.075], [0.273 * s, 0.875, 0.025], { bevel: 0.018, tint: look.armour === 'plate' ? [0.85, 0.85, 0.85] : skin }));
  }

  drawHead(f, look, skin);
  if (look.cape) {
    const chest = f.index.get('chest');
    b.skin = (x, y) => {
      const loose = smooth((1.35 - y) / 0.5) * 0.7;
      return [[chest, 1 - loose], [hips, loose]];
    };
    for (const inner of [0, 1]) {
      const rows = [[0.42, 0.29, 0.25, 0, -0.03], [0.9, 0.245, 0.185, 0, -0.01], [1.3, 0.225 * w, 0.15 * w], [1.455, 0.16 * w, 0.115 * w], [1.5, 0.08, 0.08]];
      const nu = f.sides;
      b.surface('M_Cloth', nu, rows.length - 1, (i, j) => {
        const [y, rx, rz, cx = 0, cz = 0] = rows[j];
        const t = inner ? 1 - i / nu : i / nu;
        const a = Math.PI - 1.25 + 2.5 * t;
        const k = inner ? 0.97 : 1;
        return [cx + Math.sin(a) * rx * k, y, cz + Math.cos(a) * rz * k];
      }, { tint: look.cape.map((c) => c * (inner ? 0.6 : 1)), uv: (i, j) => [(i / nu) * 0.6, rows[j][0]] });
    }
  }
}

function drawHead(f, look, skin) {
  const { b } = f;
  const hair = look.hair ?? [0.2, 0.12, 0.07];
  f.rigid('head', () => {
    f.rings('M_Skin', [[1.49, 0.05, 0.052], [1.545, 0.052, 0.056], [1.565, 0.062, 0.075, 0, 0.012], [1.61, 0.074, 0.09, 0, 0.008], [1.67, 0.079, 0.093, 0, 0.002], [1.73, 0.072, 0.084, 0, -0.003], [1.765, 0.045, 0.052, 0, -0.005], [1.775, 0.001, 0.001, 0, -0.005]], skin);
    if (b.lod === 0) {
      beam(b, 'M_Skin', [0, 1.632, 0.108], [0, 1.672, 0.092], 0.022, 0.026, { bevel: 0.006, tint: skin });
      for (const s of [-1, 1]) {
        box(b, 'M_Hair', [0.017, 0.012, 0.008], [s * 0.03, 1.674, 0.091], { bevel: 0, tint: [0.05, 0.04, 0.035] });
        box(b, 'M_Hair', [0.032, 0.008, 0.01], [s * 0.031, 1.692, 0.09], { bevel: 0, tint: hair.map((c) => c * 0.8) });
        box(b, 'M_Skin', [0.012, 0.035, 0.024], [s * 0.081, 1.66, 0.0], { bevel: 0.004, tint: skin });
      }
    }
    if (look.beard) f.rings('M_Hair', [[1.5, 0.018, 0.02, 0, 0.075], [1.545, 0.05, 0.052, 0, 0.045], [1.6, 0.077, 0.078, 0, 0.028], [1.64, 0.08, 0.07, 0, 0.012]], hair, { arc: [-1.35, 1.35] });
    const kind = look.headgear;
    if (!kind || kind === 'long' || kind === 'band') {
      f.rings('M_Hair', [[kind === 'long' ? 1.47 : 1.6, 0.078, 0.085, 0, -0.03], [1.66, 0.086, 0.098, 0, -0.012], [1.73, 0.084, 0.096, 0, -0.006]], hair, { arc: [Math.PI - 1.95, Math.PI + 1.95] });
      f.rings('M_Hair', [[1.72, 0.083, 0.096, 0, -0.002], [1.765, 0.066, 0.075, 0, -0.006], [1.792, 0.001, 0.001, 0, -0.008]], hair);
      if (kind === 'band') f.rings('M_Gold', [[1.715, 0.088, 0.101, 0, -0.002], [1.74, 0.087, 0.1, 0, -0.002]], [1, 1, 1]);
    } else if (kind === 'straw') {
      f.rings('M_Straw', [[1.715, 0.23, 0.23], [1.73, 0.09, 0.1], [1.8, 0.078, 0.085], [1.815, 0.001, 0.001]], [1, 1, 1], { sides: f.sides + 2 });
      f.rings('M_Straw', [[1.735, 0.09, 0.1], [1.708, 0.23, 0.23]], [0.6, 0.6, 0.6], { sides: f.sides + 2 });
    } else if (kind === 'cap') {
      f.rings('M_Cloth', [[1.685, 0.09, 0.104], [1.74, 0.096, 0.108], [1.79, 0.075, 0.08, 0, -0.01], [1.805, 0.001, 0.001, 0, -0.01]], look.hat ?? [0.35, 0.2, 0.12]);
      f.rings('M_Hair', [[1.61, 0.08, 0.088, 0, -0.026], [1.7, 0.084, 0.096, 0, -0.012]], hair, { arc: [Math.PI - 1.8, Math.PI + 1.8] });
    } else if (kind === 'scarf' || kind === 'hood') {
      const tint = look.hat ?? [0.8, 0.74, 0.62];
      f.rings('M_Cloth', [[1.44, 0.15, 0.13, 0, -0.015], [1.55, 0.09, 0.098, 0, -0.018], [1.64, 0.095, 0.105, 0, -0.012], [1.73, 0.09, 0.103, 0, -0.008], [1.785, 0.055, 0.066, 0, -0.012], [1.803, 0.001, 0.001, 0, -0.02]], tint, { arc: [Math.PI - 2.35, Math.PI + 2.35] });
      f.rings('M_Cloth', [[1.42, 0.17, 0.14], [1.5, 0.11, 0.1], [1.535, 0.075, 0.08]], tint);
      f.rings('M_Cloth', [[1.722, 0.091, 0.106, 0, -0.004], [1.785, 0.058, 0.068, 0, -0.012], [1.803, 0.001, 0.001, 0, -0.02]], tint);
    } else if (kind === 'nasal' || kind === 'kettle' || kind === 'dome') {
      f.rings('M_Mail', [[1.43, 0.165, 0.135], [1.52, 0.095, 0.098], [1.6, 0.088, 0.1, 0, -0.012], [1.72, 0.09, 0.105, 0, -0.004]], [1, 1, 1], { arc: [Math.PI - 2.3, Math.PI + 2.3] });
      f.rings('M_Mail', [[1.42, 0.17, 0.14], [1.52, 0.082, 0.086]], [1, 1, 1]);
      f.rings('M_Steel', [[1.69, 0.093, 0.107], [1.75, 0.089, 0.102], [1.81, 0.06, 0.067], [kind === 'nasal' ? 1.865 : 1.84, 0.001, 0.001]], look.metal ?? [1, 1, 1]);
      f.rings(look.trim ?? 'M_Iron', [[1.685, 0.097, 0.111], [1.712, 0.096, 0.11]], [1, 1, 1]);
      if (kind === 'kettle') {
        f.rings('M_Steel', [[1.675, 0.178, 0.19], [1.715, 0.094, 0.108]], look.metal ?? [1, 1, 1], { sides: f.sides + 2 });
        f.rings('M_Steel', [[1.712, 0.094, 0.108], [1.67, 0.178, 0.19]], [0.6, 0.6, 0.6], { sides: f.sides + 2 });
      }
      if (kind === 'nasal') box(b, 'M_Steel', [0.022, 0.09, 0.012], [0, 1.66, 0.114], { bevel: 0.004, tint: look.metal });
    } else if (kind === 'great') {
      f.rings('M_Steel', [[1.5, 0.098, 0.108, 0, 0.004], [1.6, 0.104, 0.122, 0, 0.006], [1.7, 0.1, 0.114], [1.79, 0.085, 0.094], [1.805, 0.001, 0.001]], look.metal ?? [1, 1, 1]);
      box(b, 'M_Dark', [0.13, 0.013, 0.012], [0, 1.682, 0.112], { bevel: 0, tint: [1, 1, 1] });
      box(b, look.trim ?? 'M_Gold', [0.018, 0.2, 0.01], [0, 1.62, 0.124], { bevel: 0.003, tint: [1, 1, 1] });
      if (b.lod === 0) for (const s of [-1, 1]) for (let i = 0; i < 3; i += 1) box(b, 'M_Dark', [0.01, 0.01, 0.01], [s * 0.045, 1.57 + i * 0.022, 0.113], { bevel: 0, tint: [1, 1, 1] });
      if (look.plume) f.rings('M_Cloth', [[1.79, 0.012, 0.03], [1.86, 0.026, 0.07, 0, -0.03], [1.92, 0.022, 0.09, 0, -0.08], [1.9, 0.001, 0.001, 0, -0.17]], look.plume);
    }
  });
}

// ---- equipment: drawn at the hands in the rest pose ----------------------
export function sword(f, { long = 0.78, hand = 'R' } = {}) {
  const x = hand === 'R' ? -0.273 : 0.273;
  f.rigid(`hand${hand}`, () => {
    const { b } = f;
    beam(b, 'M_Leather', [x, 0.875, -0.03], [x, 0.875, 0.1], 0.028, 0.028, { bevel: 0.008, tint: [0.25, 0.16, 0.1] });
    box(b, 'M_Gold', [0.045, 0.045, 0.045], [x, 0.875, -0.045], { bevel: 0.015, tint: [1, 1, 1] });
    box(b, 'M_Gold', [0.025, 0.2, 0.028], [x, 0.875, 0.11], { bevel: 0.008, tint: [1, 1, 1] });
    beam(b, 'M_Steel', [x, 0.875, 0.12], [x, 0.875, 0.12 + long], 0.05, 0.012, { facing: [1, 0, 0], bevel: 0.005 });
    beam(b, 'M_Steel', [x, 0.875, 0.12 + long], [x, 0.875, 0.19 + long], 0.028, 0.01, { facing: [1, 0, 0], bevel: 0.004 });
  });
}

// Long axe with a broad blade on one side and a spike on the other.
export function battleaxe(f, { long = 1.15 } = {}) {
  f.rigid('handR', () => {
    const { b } = f;
    const x = -0.273;
    const y = 0.875;
    beam(b, 'M_Timber', [x, y, -0.32], [x, y, long], 0.036, 0.036, { bevel: 0.009 });
    box(b, 'M_Iron', [0.05, 0.09, 0.12], [x, y, long - 0.12], { bevel: 0.012 });
    // The blade widens towards its edge.
    for (const [drop, wide, thick] of [[0.09, 0.15, 0.03], [0.16, 0.24, 0.022], [0.22, 0.34, 0.012]]) box(b, 'M_Steel', [thick, 0.08, wide], [x, y - drop, long - 0.12], { bevel: 0.004 });
    beam(b, 'M_Steel', [x, y + 0.04, long - 0.12], [x, y + 0.2, long - 0.12], 0.05, 0.02, { facing: [1, 0, 0], bevel: 0.005 });
    for (const z of [0.05, 0.3]) box(b, 'M_Leather', [0.044, 0.044, 0.12], [x, y, z], { bevel: 0.006, tint: [0.3, 0.18, 0.1] });
  });
}

// Heavy hammer of the smiths: a block of steel with golden bands.
export function warhammer(f, { long = 0.98 } = {}) {
  f.rigid('handR', () => {
    const { b } = f;
    const x = -0.273;
    const y = 0.875;
    beam(b, 'M_Iron', [x, y, -0.28], [x, y, long], 0.04, 0.04, { bevel: 0.01 });
    box(b, 'M_Steel', [0.15, 0.36, 0.17], [x, y, long], { bevel: 0.03 });
    for (const side of [-0.12, 0.12]) box(b, 'M_Gold', [0.165, 0.035, 0.185], [x, y + side, long], { bevel: 0.008, tint: [1, 1, 1] });
    box(b, 'M_Gold', [0.06, 0.06, 0.05], [x, y, -0.3], { bevel: 0.015, tint: [1, 1, 1] });
  });
}

export function trident(f, { length = 2.25 } = {}) {
  f.rigid('handR', () => {
    const { b } = f;
    const x = -0.273;
    const y = 0.875;
    const end = length - 0.75;
    beam(b, 'M_Timber', [x, y, -0.75], [x, y, end - 0.3], 0.03, 0.03, { bevel: 0.008 });
    beam(b, 'M_Gold', [x, y - 0.13, end - 0.3], [x, y + 0.13, end - 0.3], 0.035, 0.03, { bevel: 0.008, tint: [1, 1, 1] });
    for (const [side, reach] of [[-0.12, 0], [0, 0.08], [0.12, 0]]) beam(b, 'M_Steel', [x, y + side, end - 0.3], [x, y + side, end + reach], 0.03, 0.014, { facing: [1, 0, 0], bevel: 0.005 });
  });
}

export function spear(f, { length = 2.3 } = {}) {
  f.rigid('handR', () => {
    const { b } = f;
    const x = -0.273;
    beam(b, 'M_Timber', [x, 0.875, -0.75], [x, 0.875, length - 0.75], 0.03, 0.03, { bevel: 0.008 });
    beam(b, 'M_Steel', [x, 0.875, length - 0.78], [x, 0.875, length - 0.52], 0.07, 0.014, { facing: [1, 0, 0], bevel: 0.006 });
    beam(b, 'M_Steel', [x, 0.875, length - 0.52], [x, 0.875, length - 0.42], 0.034, 0.01, { facing: [1, 0, 0], bevel: 0.004 });
  });
}

// Shield on the outside of the left forearm; its face looks along +X at rest.
export function shield(f, { shape = 'round', color = [0.47, 0.055, 0.06], trim = 'M_Iron', size = 0.36 }) {
  f.rigid('foreL', () => {
    const { b } = f;
    // The long axis follows +Z at rest, so it stands upright once the forearm is raised.
    const matrix = new Matrix4().makeBasis(new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 0)).setPosition(0.325, 1.03, 0.02);
    b.withMatrix(matrix, () => {
      const n = b.lod === 0 ? 16 : 9;
      const outline = (a) => {
        if (shape === 'round') return [Math.sin(a) * size, Math.cos(a) * size];
        const x = Math.sin(a);
        const y = Math.cos(a);
        const kite = shape === 'kite' ? 1.75 : 1.25;
        return [x * size * 0.74 * (y < 0 ? 1 - (y * y) * 0.62 : 1), y > 0 ? y * size * 0.62 : y * size * kite];
      };
      for (const [r0, r1, dome0, dome1, material, tint] of [[0, 0.5, 0.07, 0.055, 'M_Cloth', color], [0.5, 0.92, 0.055, 0.012, 'M_Cloth', color], [0.92, 1, 0.024, 0.008, trim, [1, 1, 1]]]) {
        b.surface(material, n, 1, (i, j) => {
          // Counter-clockwise from the outer edge inwards, so the face looks outwards.
          const [x, y] = outline(-(i / n) * Math.PI * 2);
          const r = j ? r0 : r1;
          return [x * r, y * r, j ? dome0 : dome1];
        }, { wrapU: true, tint, uv: (i, j, p) => [p[0], p[1]] });
      }
      b.surface('M_Planks', n, 1, (i, j) => {
        const [x, y] = outline((i / n) * Math.PI * 2);
        return [x * (j ? 0 : 1), y * (j ? 0 : 1), 0];
      }, { wrapU: true, uv: (i, j, p) => [p[0], p[1]], tint: [0.6, 0.6, 0.6] });
      if (shape === 'round') b.surface('M_Steel', n, 2, (i, j) => {
        const a = -(i / n) * Math.PI * 2;
        const r = [0.1, 0.07, 0.001][j];
        return [Math.sin(a) * r, Math.cos(a) * r, [0.06, 0.1, 0.115][j]];
      }, { wrapU: true });
      else box(b, 'M_Gold', [size * 0.16, size * 0.9, 0.012], [0, -size * 0.1, 0.062], { bevel: 0.004, tint: [1, 1, 1] });
    });
  });
}

export function bow(f) {
  f.rigid('handL', () => {
    const { b } = f;
    const n = b.lod === 0 ? 8 : 4;
    const at = (t) => [0.273, 0.875 + 0.24 * t * t - 0.0, 0.025 + t * 0.78];
    for (let i = 0; i < n; i += 1) {
      const t0 = -1 + (2 * i) / n;
      const t1 = -1 + (2 * (i + 1)) / n;
      beam(b, 'M_Timber', at(t0), at(t1), 0.032 - Math.abs(t0 + t1) * 0.007, 0.024, { facing: [1, 0, 0], bevel: 0.006, extend: 0.004 });
    }
    beam(b, 'M_Cloth', at(-1), at(1), 0.006, 0.006, { bevel: 0, tint: [0.9, 0.86, 0.75] });
  });
  f.rigid('chest', () => {
    const { b } = f;
    b.at({ x: -0.09, y: 1.22, z: -0.17, rz: -0.35 }, () => {
      f.rings('M_Leather', [[-0.26, 0.045, 0.04], [0.2, 0.06, 0.05]], [0.36, 0.22, 0.12], { sides: 7 });
      for (let i = 0; i < 5; i += 1) box(b, 'M_Cloth', [0.02, 0.12, 0.02], [-0.03 + i * 0.015, 0.25, (i % 2) * 0.03 - 0.015], { bevel: 0, tint: [0.85, 0.8, 0.7] });
    });
  });
}

export function tool(f, kind) {
  f.rigid('handR', () => {
    const { b } = f;
    const x = -0.273;
    const long = kind === 'hammer' ? 0.42 : kind === 'axe' ? 0.75 : 1.35;
    beam(b, 'M_Timber', [x, 0.875, -0.12 - (long > 1 ? 0.35 : 0)], [x, 0.875, long - (long > 1 ? 0.35 : 0.1)], 0.03, 0.03, { bevel: 0.008 });
    const end = long - (long > 1 ? 0.36 : 0.12);
    if (kind === 'hammer') box(b, 'M_Iron', [0.07, 0.17, 0.08], [x, 0.875, end], { bevel: 0.012 });
    if (kind === 'axe') box(b, 'M_Iron', [0.025, 0.19, 0.13], [x, 0.81, end - 0.02], { bevel: 0.008 });
    if (kind === 'hoe') box(b, 'M_Iron', [0.17, 0.2, 0.02], [x, 0.79, end], { bevel: 0.006 });
    if (kind === 'pick') beam(b, 'M_Iron', [x, 0.6, end - 0.06], [x, 1.12, end - 0.06], 0.04, 0.045, { bevel: 0.012 });
  });
}

export function backpack(f, tint = [0.72, 0.62, 0.45]) {
  f.rigid('chest', () => f.rings('M_Cloth', [[0.98, 0.09, 0.07, 0, -0.2], [1.06, 0.19, 0.14, 0, -0.24], [1.28, 0.2, 0.15, 0, -0.25], [1.45, 0.1, 0.09, 0, -0.21], [1.5, 0.05, 0.05, 0, -0.2], [1.53, 0.08, 0.07, 0, -0.2]], tint));
}

// ---- horse -----------------------------------------------------------------
export function drawHorse(f, { coat = [0.33, 0.2, 0.12], mane = [0.1, 0.07, 0.05], cloth = null }) {
  const { b } = f;
  const far = b.lod === 2;
  const sides = far ? f.sides + 1 : f.sides + 2;
  // Barrel as rings along Z, from front to back.
  const loft = (material, rows, tint, options = {}) => {
    b.surface(material, sides, rows.length - 1, (i, j) => {
      const [z, cy, rx, ry] = rows[j];
      const a = (i / sides) * Math.PI * 2;
      return [Math.sin(a) * rx, cy + Math.cos(a) * ry, z];
    }, { wrapU: true, tint, uv: (i, j) => [(i / sides) * 1.4, rows[j][0]], ...options });
  };
  f.rigid('body', () => {
    loft('M_Coat', [[0.86, 1.3, 0.001, 0.001], [0.82, 1.3, 0.15, 0.2], [0.62, 1.28, 0.23, 0.31], [0.25, 1.24, 0.26, 0.3], [-0.2, 1.23, 0.27, 0.3], [-0.58, 1.29, 0.27, 0.31], [-0.8, 1.32, 0.18, 0.24], [-0.88, 1.33, 0.001, 0.001]], coat);
    box(b, 'M_Leather', [0.36, 0.09, 0.5], [0, 1.57, 0.02], { bevel: 0.03, tint: [0.3, 0.17, 0.09] });
    for (const z of [-0.22, 0.27]) box(b, 'M_Leather', [0.3, 0.13, 0.07], [0, 1.64, z], { bevel: 0.03, tint: [0.3, 0.17, 0.09] });
    if (cloth) {
      const [across, along] = far ? [6, 1] : [10, 3];
      b.surface('M_Cloth', across, along, (i, j) => {
        const a = -1.75 + (3.5 * i) / across;
        const z = 0.42 - (j * 1.26) / along;
        const drop = Math.max(0, Math.abs(a) - 1.2) * 0.42;
        return [Math.sin(a) * 0.3, 1.27 + Math.cos(a) * 0.315 - drop, z];
      }, { tint: cloth, uv: (i, j) => [(i * 1.2) / across, (j * 1.05) / along] });
      if (!far) for (const s of [-1, 1]) box(b, 'M_Gold', [0.012, 0.16, 0.16], [s * 0.3, 1.14, -0.1], { bevel: 0.02, tint: [1, 1, 1] });
    }
  });
  const body = f.index.get('body');
  const neck = f.index.get('neck');
  b.skin = (x, y) => {
    const t = smooth((y - 1.36) / 0.3);
    return [[neck, t], [body, 1 - t]];
  };
  f.rings('M_Coat', [[1.18, 0.15, 0.2, 0, 0.6], [1.5, 0.125, 0.19, 0, 0.76], [1.8, 0.09, 0.14, 0, 0.92], [2.02, 0.075, 0.11, 0, 1.03], [2.12, 0.05, 0.07, 0, 1.05], [2.14, 0.001, 0.001, 0, 1.05]], coat);
  for (let i = 0; i < (b.lod === 0 ? 7 : 3); i += 1) {
    const t = i / (b.lod === 0 ? 6 : 2);
    box(b, 'M_Hair', [0.045, 0.2, 0.17], [0.015, 1.52 + t * 0.6, 0.58 + t * 0.4], { bevel: 0.015, tint: mane });
  }
  f.rigid('muzzle', () => {
    b.at({ y: 2.02, z: 1.05, rx: 0.62 }, () => {
      b.surface('M_Coat', sides, 5, (i, j) => {
        const [z, r, h, cy] = [[0.52, 0.001, 0.001, -0.02], [0.5, 0.05, 0.06, -0.02], [0.4, 0.062, 0.068, -0.01], [0.2, 0.072, 0.1, 0], [0.02, 0.085, 0.13, 0], [-0.12, 0.001, 0.001, 0.02]][j];
        const a = (i / sides) * Math.PI * 2;
        return [Math.sin(a) * r, cy + Math.cos(a) * h, z];
      }, { wrapU: true, tint: coat.map((c) => c * 0.9), uv: (i, j) => [i * 0.05, j * 0.1] });
      for (const s of [-1, 1]) {
        beam(b, 'M_Coat', [s * 0.045, 0.1, -0.03], [s * 0.06, 0.23, -0.05], 0.045, 0.025, { bevel: 0.01, tint: coat });
        if (!far) box(b, 'M_Dark', [0.012, 0.022, 0.03], [s * 0.078, 0.05, 0.1], { bevel: 0.004, tint: [1, 1, 1] });
      }
      if (!far) for (const z of [0.3, 0.08]) box(b, 'M_Leather', [0.165, 0.2 - z * 0.2, 0.022], [0, 0, z], { bevel: 0.004, tint: [0.2, 0.12, 0.07] });
    });
  });
  f.rigid('tail', () => f.rings('M_Hair', [[0.62, 0.02, 0.02, 0, -1.02], [0.85, 0.07, 0.06, 0, -1.02], [1.2, 0.06, 0.055, 0, -0.97], [1.44, 0.035, 0.05, 0, -0.84]], mane));
  for (const end of ['F', 'B']) {
    for (const [side, s] of [['L', 1], ['R', -1]]) {
      const x = 0.17 * s;
      const z = end === 'F' ? 0.55 : -0.58;
      const back = end === 'B';
      f.chain([[`thigh${end}${side}`, 3], [`cannon${end}${side}`, 0.62]], 0.07, () => {
        f.rings('M_Coat', [[0.1, 0.042, 0.048, x, z + (back ? -0.02 : 0.02)], [0.36, 0.036, 0.042, x, z + (back ? -0.05 : 0.02)], [0.6, 0.052, 0.062, x, z + (back ? -0.07 : 0.02)], [0.85, 0.085, back ? 0.13 : 0.1, x, z - (back ? 0.02 : 0)], [1.2, 0.11, back ? 0.2 : 0.14, x * 0.75, z]], coat);
        f.rings('M_Hair', [[0, 0.066, 0.075, x, z + (back ? 0 : 0.04)], [0.1, 0.048, 0.055, x, z + (back ? -0.015 : 0.025)]], [0.09, 0.07, 0.06]);
      });
    }
  }
}

// ---- animation --------------------------------------------------------------
const euler = new Euler();
const HALF = Math.PI / 2;
const wave = (t, phase = 0) => Math.sin((t + phase) * Math.PI * 2);

// Pose values are Euler angles (x: forward swing is negative, y: turn, z: tilt).
function guard(stance) {
  if (stance === 'sword') return { armL: [-0.45, 0, 0.1], foreL: [-1.35, -1.15, 0, 'YXZ'], armR: [0.1, 0, -0.18], foreR: [-1.25, 0.15, 0] };
  if (stance === 'spear') return { armL: [-0.45, 0, 0.1], foreL: [-1.35, -1.15, 0, 'YXZ'], armR: [-0.15, 0, -0.22], foreR: [-1.42, 0, 0] };
  if (stance === 'bow') return { armL: [-0.15, 0, 0.12], foreL: [-0.4, 0, 0], armR: [0, 0, -0.08], foreR: [-0.25, 0, 0] };
  if (stance === 'tool') return { armL: [0, 0, 0.08], foreL: [-0.15, 0, 0], armR: [0.05, 0, -0.1], foreR: [-1.3, 0, 0] };
  return { armL: [0, 0, 0.06], foreL: [-0.12, 0, 0], armR: [0, 0, -0.06], foreR: [-0.12, 0, 0] };
}

const add = (a = [0, 0, 0], c = [0, 0, 0]) => [a[0] + c[0], a[1] + c[1], a[2] + c[2], a[3] ?? c[3]];

const HUMAN_CLIPS = {
  Idle: { length: 2.4, pose: (t, base) => ({
    ...base,
    chest: [0.015 * wave(t), 0.03 * wave(t, 0.2), 0],
    head: [0, 0.09 * wave(t, 0.4), 0],
    armR: add(base.armR, [0.02 * wave(t), 0, 0]),
    armL: add(base.armL, [0.02 * wave(t, 0.3), 0, 0]),
    offset: [0, -0.004 + 0.004 * wave(t), 0],
  }) },
  Walk: { length: 0.95, pose: (t, base, stance) => {
    const swing = stance === 'civil' ? 0.5 : 0.12;
    return {
      ...base,
      hips: [0.03, 0.07 * wave(t), 0],
      chest: [0.03, -0.12 * wave(t), 0],
      legL: [-0.5 * wave(t), 0, 0],
      legR: [0.5 * wave(t), 0, 0],
      shinL: [0.12 + 0.75 * Math.max(0, wave(t, 0.3)), 0, 0],
      shinR: [0.12 + 0.75 * Math.max(0, wave(t, 0.8)), 0, 0],
      footL: [-0.2 * wave(t, 0.1), 0, 0],
      footR: [0.2 * wave(t, 0.1), 0, 0],
      armL: add(base.armL, [swing * wave(t), 0, 0]),
      armR: add(base.armR, [-swing * wave(t), 0, 0]),
      offset: [0, -0.025 + 0.02 * Math.cos(t * Math.PI * 4), 0],
    };
  } },
  Work: { length: 1.3, pose: (t) => {
    const lift = t < 0.55 ? smooth(t / 0.55) : 1 - smooth((t - 0.55) / 0.2);
    return {
      chest: [0.42 - lift * 0.4, 0.1, 0],
      spine: [0.18 - lift * 0.15, 0, 0],
      head: [-0.12, 0, 0],
      armR: [-0.75 - lift * 1.5, 0, -0.1],
      foreR: [-0.35 - lift * 0.7, 0, 0],
      armL: [-0.8 - lift * 1.1, -0.35, 0],
      foreL: [-0.6 - lift * 0.6, -0.4, 0],
      legL: [-0.32, 0, 0.08],
      shinL: [0.35, 0, 0],
      legR: [0.2, 0, -0.08],
      shinR: [0.15, 0, 0],
      offset: [0, -0.035, 0],
    };
  } },
  Attack: { length: 1.05, pose: (t, base, stance) => {
    const strike = t < 0.42 ? -smooth(t / 0.42) : t < 0.62 ? -1 + 2 * smooth((t - 0.42) / 0.2) : 1 - smooth((t - 0.62) / 0.38);
    const back = Math.max(0, -strike);
    const hit = Math.max(0, strike);
    const legs = { legL: [-0.3 - hit * 0.22, 0, 0], shinL: [0.3 + hit * 0.15, 0, 0], legR: [0.24 + hit * 0.2, 0, 0], shinR: [0.14, 0, 0], offset: [0, -0.03 - hit * 0.03, hit * 0.1] };
    if (stance === 'spear') return { ...base, ...legs, chest: [0.08 + hit * 0.15, -0.35 * back + 0.35 * hit, 0], armR: [0.45 * back - 1.0 * hit - 0.1, 0, -0.2], foreR: [-0.45 - back * 0.9 + 0.35 * hit, 0, 0] };
    if (stance === 'bow') return HUMAN_CLIPS.Shoot.pose(t, base, stance);
    return { ...base, ...legs, chest: [-0.1 * back + 0.25 * hit, -0.3 * back + 0.35 * hit, 0], armR: [-0.4 - back * 2.2 - hit * 0.7, 0, -0.25], foreR: [-0.55 - back * 1.0 + hit * 0.35, 0, 0] };
  } },
  Shoot: { length: 2.2, pose: (t) => {
    const draw = t < 0.55 ? smooth((t - 0.12) / 0.43) : t < 0.7 ? 1 : 1 - smooth((t - 0.7) / 0.06);
    const raise = t < 0.2 ? smooth(t / 0.2) : t > 0.85 ? 1 - smooth((t - 0.85) / 0.15) : 1;
    return {
      hips: [0, -0.75 * raise, 0],
      chest: [0, -0.35 * raise, 0],
      head: [0, 1.05 * raise, 0],
      armL: [-HALF * 0.95 * raise - 0.1, 1.15 * raise, 0.1, 'YXZ'],
      foreL: [-0.1, 0, 0],
      armR: [-HALF * raise, 0.95 * raise - 0.95 * draw * raise, -0.1 - 0.35 * draw, 'YXZ'],
      foreR: [-0.35 - 1.95 * draw * raise, 0, 0],
      legL: [-0.14, 0, 0.12],
      legR: [0.14, 0, -0.12],
      offset: [0, -0.012, 0],
    };
  } },
  Die: { length: 1.4, once: true, pose: (t, base) => {
    const fall = smooth((t - 0.15) / 0.6);
    const buckle = smooth(t / 0.3);
    return {
      ...base,
      hips: [-HALF * 0.97 * fall, 0.2 * fall, 0],
      chest: [-0.15 * buckle * (1 - fall), 0, 0],
      head: [0.25 * (1 - fall), 0.4 * fall, 0],
      legL: [-0.9 * buckle * (1 - fall) - 0.15 * fall, 0, 0.1],
      legR: [-0.7 * buckle * (1 - fall), 0, -0.14],
      shinL: [1.3 * buckle * (1 - fall) + 0.35 * fall, 0, 0],
      shinR: [1.2 * buckle * (1 - fall), 0, 0],
      armL: [-0.4 * fall, 0, 1.1 * fall],
      armR: [-0.4 * fall, 0, -1.2 * fall],
      foreL: [-0.3, 0, 0],
      foreR: [-0.3, 0, 0],
      offset: [0, -0.2 * buckle * (1 - fall) - 0.81 * fall, -0.25 * fall],
    };
  } },
};

// Rider sits; the horse carries all motion of the legs.
const SEAT = { legL: [-1.25, 0, 0.42], legR: [-1.25, 0, -0.42], shinL: [1.35, 0, 0], shinR: [1.35, 0, 0] };

const HORSE_CLIPS = {
  Idle: (t) => ({ neck: [0.05 * wave(t), 0.04 * wave(t, 0.3), 0], tail: [0.05, 0.12 * wave(t * 2), 0], offset: [0, 0, 0] }),
  Walk: (t) => {
    const legs = {};
    for (const [name, phase] of [['FL', 0], ['BR', 0.06], ['FR', 0.5], ['BL', 0.56]]) {
      legs[`thigh${name}`] = [-0.62 * wave(t, phase), 0, 0];
      const bend = Math.max(0, wave(t, phase + 0.3));
      legs[`cannon${name}`] = [(name[0] === 'F' ? 1.1 : 0.9) * bend, 0, 0];
    }
    return { ...legs, neck: [0.09 * wave(t * 2), 0, 0], tail: [0.35, 0.1 * wave(t), 0], body: [0.03 * wave(t * 2, 0.2), 0, 0], offset: [0, 0.035 * wave(t * 2), 0] };
  },
  Attack: (t) => ({ neck: [-0.15 * wave(t), 0, 0], body: [-0.05 * Math.max(0, wave(t)), 0, 0], thighFR: [-0.4 * Math.max(0, wave(t)), 0, 0], cannonFR: [0.7 * Math.max(0, wave(t)), 0, 0], offset: [0, 0, 0] }),
  Die: (t) => {
    const fall = smooth((t - 0.1) / 0.7);
    return { body: [0, 0, 1.45 * fall], neck: [0.5 * fall, 0, 0], offset: [0.1 * fall, -0.92 * fall, 0] };
  },
};

function track(name, frames, times) {
  const values = [];
  for (const value of frames) {
    const [x, y, z, order] = value ?? [0, 0, 0];
    values.push(...new Quaternion().setFromEuler(euler.set(x, y, z, order ?? 'XYZ')).toArray());
  }
  return new QuaternionKeyframeTrack(`${name}.quaternion`, times, values);
}

// Builds the clips of a figure. `mounted` puts the person on a horse skeleton.
export function figureClips({ stance = 'civil', clips, bones, mounted = false }) {
  const base = guard(stance);
  const names = bones.map(([name]) => name);
  const rest = new Map(bones.map(([name, parent, p]) => {
    const origin = parent ? bones.find(([other]) => other === parent)[2] : [0, 0, 0];
    return [name, new Vector3(p[0] - origin[0], p[1] - origin[1], p[2] - origin[2])];
  }));
  return clips.map((clipName) => {
    const source = HUMAN_CLIPS[clipName];
    const length = mounted && clipName === 'Walk' ? 0.62 : source.length;
    const steps = Math.max(8, Math.round(length * 16));
    const times = Array.from({ length: steps + 1 }, (_, i) => (i / steps) * length);
    const poses = times.map((time) => {
      const t = time / length;
      const human = source.pose(t, base, stance);
      if (!mounted) return human;
      const seat = { ...human, ...SEAT, hips: [clipName === 'Walk' ? 0.12 : 0, 0, 0] };
      delete seat.offset;
      const horse = HORSE_CLIPS[clipName](t);
      return { ...seat, ...horse };
    });
    const tracks = names.filter((name) => poses.some((p) => p[name])).map((name) => track(name, poses.map((p) => p[name]), times));
    const root = mounted ? 'body' : 'hips';
    const origin = rest.get(root);
    if (poses.some((p) => p.offset)) {
      tracks.push(new VectorKeyframeTrack(`${root}.position`, times, poses.flatMap((p) => {
        const [x, y, z] = p.offset ?? [0, 0, 0];
        return [origin.x + x, origin.y + y, origin.z + z];
      })));
    }
    return new AnimationClip(clipName, length, tracks);
  });
}
