import { lathe } from '../../src/geometry/castle.js';
import { beam, box, shade } from '../../src/geometry/parts.js';
import { gableRoof } from '../../src/geometry/roofs.js';

function discWheel(b, x, z, radius) {
  b.at({ x, y: radius, z, rz: -Math.PI / 2 }, () => {
    const n = b.lod === 0 ? 16 : 8;
    lathe(b, 'M_Planks', [[0, -0.07], [radius, -0.07], [radius, 0.07], [0, 0.07]], { segments: n, tint: shade(0.8) });
    lathe(b, 'M_Iron', [[radius, -0.08], [radius + 0.025, -0.08], [radius + 0.025, 0.08], [radius, 0.08]], { segments: n });
    lathe(b, 'M_Iron', [[0, -0.13], [0.11, -0.13], [0.11, 0.13], [0, 0.13]], { segments: 8 });
  });
}

const siegeEngine = (id, name, budget, build) => ({ id, name, category: 'siege', region: 'Aurenhold', budget, build });

export const siege = [
  siegeEngine('SM_AUR_Siege_Ram', 'Covered battering ram', [14000, 5000, 1400], (b) => {
    for (const x of [-1.05, 1.05]) {
      box(b, 'M_Timber', [0.24, 0.26, 4.6], [x, 0.62, 0], { grain: 'z' });
      for (const z of [-1.7, 0, 1.7]) {
        discWheel(b, x * 1.22, z, 0.48);
        beam(b, 'M_Timber', [x, 0.7, z], [x * 0.9, 2.25, z], 0.18, 0.18);
      }
      box(b, 'M_Timber', [0.18, 0.2, 4.6], [x * 0.9, 2.25, 0], { grain: 'z' });
      box(b, 'M_Planks', [0.06, 0.85, 4.3], [x * 1.0, 1.75, 0], { grain: 'y', tint: shade(0.8) });
    }
    for (const z of [-2.1, 2.1]) box(b, 'M_Timber', [2.3, 0.2, 0.22], [0, 0.62, z], { grain: 'x' });
    b.at({ ry: Math.PI / 2 }, () => gableRoof(b, { material: 'M_AUR_Slate', length: 4.9, halfSpan: 1.35, rise: 1.15, eaveY: 2.25, thickness: 0.08, rafters: false }));
    b.at({ y: 1.25, z: 0.5, rx: Math.PI / 2 }, () => {
      lathe(b, 'M_Bark', [[0, -2.6], [0.2, -2.6], [0.23, 2.1]], { segments: b.lod === 0 ? 12 : 7 });
      lathe(b, 'M_Iron', [[0.24, 1.95], [0.3, 2.05], [0.31, 2.5], [0.2, 2.7], [0, 2.78]], { segments: b.lod === 0 ? 12 : 7 });
      if (b.lod < 2) for (const y of [-1.8, -0.2, 1.4]) lathe(b, 'M_Iron', [[0.235, y], [0.255, y], [0.255, y + 0.12], [0.235, y + 0.12]], { segments: 12 });
    });
    for (const z of [-1.2, 1.4]) for (const s of [-1, 1]) beam(b, 'M_Straw', [s * 0.2, 1.3, z], [s * 0.5, 2.6, z], 0.045, 0.045);
    b.collider([2.6, 3, 5], [0, 1.5, 0]);
  }),
  siegeEngine('SM_AUR_Siege_Catapult', 'Mangonel', [12000, 4200, 1400], (b) => {
    for (const x of [-0.8, 0.8]) {
      box(b, 'M_Timber', [0.26, 0.3, 3.8], [x, 0.6, 0], { grain: 'z' });
      for (const z of [-1.4, 1.4]) discWheel(b, x * 1.45, z, 0.5);
      beam(b, 'M_Timber', [x, 0.7, 0.9], [x, 2.1, 0.15], 0.2, 0.2, { facing: [1, 0, 0] });
      beam(b, 'M_Timber', [x, 0.7, -0.6], [x, 2.1, 0.05], 0.2, 0.2, { facing: [1, 0, 0] });
    }
    for (const z of [-1.7, 1.7]) box(b, 'M_Timber', [1.8, 0.24, 0.24], [0, 0.6, z], { grain: 'x' });
    box(b, 'M_Timber', [2, 0.26, 0.28], [0, 2.1, 0.1], { grain: 'x' });
    box(b, 'M_Straw', [1.5, 0.34, 0.34], [0, 0.85, -0.1], { grain: 'x', bevel: 0.1 });
    beam(b, 'M_Timber', [0, 0.85, -0.1], [0, 1.35, -2.9], 0.2, 0.2, { facing: [0, 1, 0] });
    b.at({ y: 1.42, z: -2.95 }, () => {
      lathe(b, 'M_Planks', [[0.1, 0], [0.4, 0.2], [0.4, 0.28], [0.3, 0.26], [0, 0.1]], { segments: 12 });
      box(b, 'M_Rock', [0.42, 0.36, 0.42], [0, 0.32, 0], { bevel: 0.11 });
    });
    b.collider([2.4, 2.2, 4], [0, 1.1, 0]);
  }),
];
