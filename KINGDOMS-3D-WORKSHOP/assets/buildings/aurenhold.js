// Aurenhold: warm stone, dark timber, clay tiles and thatch.
import { banner, buttress, chimney, lathe, spireFinial, around } from '../../src/geometry/castle.js';
import { hangingSign, house, leanToRoof } from '../../src/geometry/house.js';
import { beam, box, doorUnit, polygonFace, quoins, ring, shade, stoneCourse, timberFrame, vary, wallPanel, windowUnit } from '../../src/geometry/parts.js';
import { gableRoof, spireRoof, thatchRoof } from '../../src/geometry/roofs.js';
import { barrel, crate, firewood } from '../props/village.js';

const small = [16000, 6000, 1800];
const medium = [30000, 11000, 3000];
const large = [48000, 18000, 4500];

function defineBuilding(id, name, budget, build, extra = {}) {
  return { id, name, category: 'building', region: 'Aurenhold', budget, build, ...extra };
}

export const buildings = [
  defineBuilding('SM_AUR_House_Small_A', 'Peasant cottage, thatched', small, (b) => {
    house(b, {
      w: 6.4, d: 4.6,
      storeys: [{ h: 2.3, wall: 'timber' }],
      roof: { kind: 'thatch', pitch: 50, overhang: 0.5, verge: 0.4 },
      doors: [{ side: 'front', x: -0.9, h: 1.9 }],
      windows: { w: 0.7, h: 0.8, shutters: true, sill: 0.9 },
      chimneys: [{ x: 3.3, breast: true, above: 0.75 }],
    });
    b.at({ x: -2.2, z: 2.62 }, () => firewood(b, { length: 1.3, height: 0.8 }));
  }),

  defineBuilding('SM_AUR_House_Small_B', 'Peasant cottage, rubble stone', small, (b) => {
    house(b, {
      w: 5.6, d: 4.4,
      storeys: [{ h: 2.35, wall: 'stone' }],
      roof: { kind: 'thatch', pitch: 47, overhang: 0.45, verge: 0.3 },
      doors: [{ side: 'front', x: 0.2, h: 1.9 }],
      windows: { w: 0.62, h: 0.75, plain: true, shutters: true, pitch: 1.9 },
      chimneys: [{ x: -1.6, z: 0, above: 0.7, w: 0.66 }],
    });
    b.at({ x: 2.1, z: 2.75 }, () => barrel(b));
  }),

  defineBuilding('SM_AUR_House_Medium_A', 'Townhouse with jettied upper floor', medium, (b) => {
    house(b, {
      w: 6.6, d: 5.8,
      storeys: [{ h: 2.7, wall: 'stone' }, { h: 2.5, wall: 'timber', jetty: 0.38 }],
      roof: { kind: 'tile', pitch: 52, overhang: 0.45, verge: 0.35 },
      doors: [{ side: 'front', x: 1.7, h: 2.1, arch: 'segment' }],
      windows: { w: 0.85, h: 1.15, shutters: true },
      chimneys: [{ x: 2.2, z: -0.9 }],
      dormers: [{ x: -1.1 }],
    });
  }),

  defineBuilding('SM_AUR_House_Medium_B', 'Gable-fronted craftsman house', medium, (b) => {
    house(b, {
      w: 8.2, d: 5.2, gableFront: true,
      storeys: [{ h: 2.7, wall: 'timber' }, { h: 2.4, wall: 'timber', jetty: 0.3 }],
      roof: { kind: 'tile', pitch: 56, overhang: 0.4, verge: 0.45 },
      doors: [{ side: 'right', x: -1.2, h: 2.1 }],
      windows: { w: 0.8, h: 1.1, shutters: false, pitch: 1.9 },
      chimneys: [{ x: -2.4, z: 0.8 }],
    });
    b.at({ x: 1.6, z: 4.55 }, () => crate(b, 0.7));
  }),

  defineBuilding('SM_AUR_House_Medium_C', 'L-shaped farmhouse', medium, (b) => {
    house(b, {
      w: 8.4, d: 5,
      storeys: [{ h: 2.7, wall: 'stone' }],
      roof: { kind: 'tile', pitch: 48, overhang: 0.45, verge: 0.3 },
      doors: [{ side: 'front', x: 1.9, h: 2.05 }],
      windows: { w: 0.8, h: 1, shutters: true, pitch: 2.1 },
      chimneys: [{ x: 4.3, breast: true }],
      dormers: [{ x: 2 }],
    });
    b.at({ x: -2.3, z: 3.1 }, () => house(b, {
      w: 4.6, d: 4.2, gableFront: true,
      storeys: [{ h: 2.55, wall: 'timber' }],
      roof: { kind: 'tile', pitch: 50, overhang: 0.35, verge: 0.35 },
      windows: { w: 0.8, h: 1, pitch: 1.9 },
    }));
  }),

  defineBuilding('SM_AUR_House_Wealthy_A', 'Merchant house, three storeys', large, (b) => {
    house(b, {
      w: 9, d: 7,
      plinth: 0.6,
      storeys: [{ h: 3.2, wall: 'ashlar' }, { h: 2.8, wall: 'timber', jetty: 0.4, spacing: 1.05 }, { h: 2.6, wall: 'timber', jetty: 0.28, spacing: 1.05 }],
      roof: { kind: 'tile', pitch: 54, overhang: 0.45, verge: 0.4 },
      doors: [{ side: 'front', x: 0, w: 1.4, h: 2.5, arch: 'round' }],
      windows: { w: 0.95, h: 1.45, arch: null, shutters: false, pitch: 1.9, sill: 0.85, lit: 0.2 },
      chimneys: [{ x: 3.1, z: -1.3 }, { x: -3.1, z: -1.3 }],
      dormers: [{ x: -2.3 }, { x: 0 }, { x: 2.3 }],
    });
    for (const x of [-1.75, 1.75]) banner(b, { x, y: 6.35, z: 4.05, width: 0.8, height: 1.7 });
  }),

  defineBuilding('SM_AUR_Inn_A', 'The Golden Sheaf inn', large, (b) => {
    house(b, {
      w: 11, d: 7,
      storeys: [{ h: 3, wall: 'stone' }, { h: 2.6, wall: 'timber', jetty: 0.4 }],
      roof: { kind: 'tile', pitch: 50, overhang: 0.5, verge: 0.4 },
      doors: [{ side: 'front', x: -1.1, w: 1.3, h: 2.25, arch: 'segment' }],
      windows: { w: 0.95, h: 1.2, shutters: true, pitch: 2.1, lit: 0.5 },
      chimneys: [{ x: 5.7, breast: true, w: 0.95, d: 0.8 }, { x: -3.2, z: -1.2 }],
      dormers: [{ x: -3 }, { x: 0.2 }, { x: 3.2 }],
    });
    hangingSign(b, { x: 0.4, y: 3.1, z: 3.5 });
    for (const x of [2.2, 3]) b.at({ x, z: 4.15 }, () => barrel(b));
    b.at({ x: -4, z: 4.3 }, () => {
      box(b, 'M_Planks', [1.9, 0.07, 0.4], [0, 0.46, 0], { grain: 'x' });
      for (const x of [-0.75, 0.75]) box(b, 'M_Timber', [0.1, 0.45, 0.34], [x, 0.21, 0]);
    });
  }),

  defineBuilding('SM_AUR_Blacksmith_A', 'Smithy with open forge', medium, (b) => {
    b.at({ x: -1.9 }, () => house(b, {
      w: 5, d: 5.6,
      storeys: [{ h: 2.9, wall: 'stone' }],
      roof: { kind: 'tile', pitch: 46, overhang: 0.4, verge: 0.25 },
      doors: [{ side: 'front', x: 0.6, h: 2.1 }],
      windows: { w: 0.8, h: 0.95, pitch: 2.2, shutters: true },
    }));
    b.at({ x: 0.55, ry: Math.PI / 2 }, () => leanToRoof(b, { material: 'M_AUR_RoofTile', length: 5.4, depth: 3.75, yHigh: 3.25, yLow: 2.35 }));
    for (const z of [-2.3, 0, 2.3]) {
      box(b, 'M_Timber', [0.22, 2.75, 0.22], [4, 0.95, z]);
      if (b.lod < 2) {
        for (const side of [-1, 1]) {
          if (Math.abs(z + side * 0.7) < 2.5) beam(b, 'M_Timber', [4, 1.65, z], [4, 2.3, z + side * 0.7], 0.12, 0.12, { facing: [1, 0, 0] });
        }
      }
    }
    box(b, 'M_Timber', [0.22, 0.24, 5.2], [4, 2.36, 0], { grain: 'z' });
    box(b, 'M_Cobble', [3.6, 0.5, 5.4], [2.45, -0.17, 0], { bevel: 0.03, skip: ['-y'], tint: shade(0.85) });
    chimney(b, { x: 1.35, z: -1.4, y0: 0, y1: 5.6, w: 1.5, d: 1.4 });
    b.at({ x: 2.35, z: -1.4 }, () => {
      box(b, 'M_AUR_StoneRubble', [1, 0.9, 1.5], [0, 0.5, 0], { bevel: 0.05 });
      box(b, 'M_WarmLight', [0.7, 0.05, 1.1], [0, 0.96, 0], { bevel: 0, tint: shade(1) });
      box(b, 'M_Dark', [0.86, 0.06, 1.26], [0, 0.93, 0], { bevel: 0, tint: shade(1) });
    });
    b.at({ x: 2.8, z: 0.7 }, () => {
      lathe(b, 'M_Bark', [[0.27, 0], [0.24, 0.62], [0, 0.62]], { segments: b.lod === 0 ? 12 : 6 });
      box(b, 'M_Iron', [0.2, 0.12, 0.34], [0, 0.68, 0], { bevel: 0.02 });
      box(b, 'M_Iron', [0.2, 0.15, 0.62], [0, 0.82, 0], { bevel: 0.03, grain: 'z' });
      beam(b, 'M_Iron', [0, 0.82, 0.3], [0, 0.86, 0.58], 0.11, 0.09, { facing: [1, 0, 0], bevel: 0.03 });
    });
    b.at({ x: 3.2, z: 2.1 }, () => barrel(b));
    hangingSign(b, { x: -3.2, y: 2.95, z: 2.8, material: 'M_Iron' });
    b.collider([3.4, 2.4, 5.2], [2.4, 1.2, 0]);
  }),

  defineBuilding('SM_AUR_Barn_A', 'Timber barn', medium, (b) => {
    const w = 11;
    const d = 7.5;
    const h = 3.4;
    const pitch = (48 * Math.PI) / 180;
    const gable = (Math.tan(pitch) * d) / 2;
    for (const [turn, length, distance, peak] of [[0, w, d / 2, 0], [Math.PI, w, d / 2, 0], [Math.PI / 2, d, w / 2, gable], [-Math.PI / 2, d, w / 2, gable]]) {
      b.at({ ry: turn }, () => {
        stoneCourse(b, { from: -length / 2 - 0.08, to: length / 2 + 0.08, y: -0.3, height: 0.6, z: distance + 0.08, depth: 0.2 });
        const openings = turn === 0 ? [{ x: 0, y: 0.32, w: 3.2, h: 2.85, arch: null }] : [];
        if (peak) openings.push({ x: 0, y: h + 0.75, w: 1.1, h: 1.2, arch: null, attic: true });
        const outline = [[-length / 2, 0.3], [length / 2, 0.3], [length / 2, h]];
        if (peak) outline.push([0, h + peak]);
        outline.push([-length / 2, h]);
        wallPanel(b, 'M_Planks', outline, openings, { z: distance, reveal: 0.12, tint: shade(0.82) });
        timberFrame(b, { length, y0: 0.3, y1: h, openings, z: distance, gable: peak, spacing: 1.9, braces: 0.8 });
        for (const o of openings) {
          polygonFace(b, 'M_Dark', [[o.x - o.w / 2, o.y], [o.x + o.w / 2, o.y], [o.x + o.w / 2, o.y + o.h], [o.x - o.w / 2, o.y + o.h]], distance - 0.12, shade(1));
          if (peak) {
            beam(b, 'M_Timber', [0, h + 2.15, distance], [0, h + 2.15, distance + 0.95], 0.13, 0.13, { facing: [1, 0, 0] });
          } else {
            for (const side of [-1, 1]) {
              b.at({ x: side * 1.62, y: 0.35, z: distance + 0.06, ry: side * 0.62 }, () => {
                box(b, 'M_Planks', [1.6, 2.75, 0.07], [side * -0.8, 1.38, 0], { tint: shade(0.75) });
                for (const y of [0.35, 1.38, 2.4]) box(b, 'M_Timber', [1.56, 0.15, 0.05], [side * -0.8, y, 0.055], { grain: 'x', skip: ['-z'] });
                beam(b, 'M_Timber', [side * -0.1, 0.4, 0.06], [side * -1.5, 1.35, 0.06], 0.13, 0.04, { skip: ['-z'] });
              });
            }
          }
        }
      });
    }
    const overhang = 0.55;
    const halfSpan = d / 2 + overhang;
    thatchRoof(b, { length: w + 0.9, halfSpan, rise: Math.tan(pitch) * halfSpan, eaveY: h - Math.tan(pitch) * overhang, thickness: 0.4 });
    b.collider([w, h, d], [0, h / 2, 0]);
    b.collider([w, gable * 0.6, d * 0.6], [0, h + gable * 0.3, 0]);
  }),

  defineBuilding('SM_AUR_Chapel_A', 'Village chapel with spire', large, (b) => {
    const nave = { w: 6.6, d: 11, h: 5 };
    const pitch = (56 * Math.PI) / 180;
    const gable = (Math.tan(pitch) * nave.w) / 2;
    b.at({ z: -2 }, () => {
      for (const side of [1, -1]) {
        b.at({ ry: (side * Math.PI) / 2 }, () => {
          const openings = [-3.9, -1.3, 1.3, 3.9].map((x) => ({ x, y: 1.5, w: 0.95, h: 2.8, arch: 'pointed' }));
          wallPanel(b, 'M_AUR_StoneWall', [[-nave.d / 2, -0.5], [nave.d / 2, -0.5], [nave.d / 2, nave.h], [-nave.d / 2, nave.h]], openings, { z: nave.w / 2, reveal: 0.3 });
          for (const o of openings) windowUnit(b, o, { z: nave.w / 2, reveal: 0.3, style: 'stone', panes: [2, 4], lit: b.rng.chance(0.4) });
          stoneCourse(b, { from: -nave.d / 2, to: nave.d / 2, y: -0.2, height: 0.6, z: nave.w / 2 + 0.12, depth: 0.2 });
          if (b.lod < 2) box(b, 'M_AUR_StoneBlock', [nave.d, 0.2, 0.24], [0, nave.h - 0.12, nave.w / 2 + 0.05], { grain: 'x', skip: ['-z'] });
        });
        for (const z of [-5.2, -2.6, 0, 2.6]) buttress(b, { x: (side * nave.w) / 2, z, height: 3.7, width: 0.55, depth: 0.85, turn: (side * Math.PI) / 2 });
      }
      const rose = { x: 0, y: nave.h - 0.6, w: 1.9, h: 1.9, arch: 'round' };
      for (const turn of [0, Math.PI]) {
        b.at({ ry: turn }, () => {
          const openings = turn ? [rose] : [];
          wallPanel(b, 'M_AUR_StoneWall', [[-nave.w / 2, -0.5], [nave.w / 2, -0.5], [nave.w / 2, nave.h], [0, nave.h + gable], [-nave.w / 2, nave.h]], openings, { z: nave.d / 2, reveal: 0.3 });
          for (const o of openings) windowUnit(b, o, { z: nave.d / 2, reveal: 0.3, style: 'stone', panes: [4, 3], lit: true });
        });
      }
      for (const sx of [-1, 1]) for (const sz of [-1, 1]) quoins(b, { x: (sx * nave.w) / 2, z: (sz * nave.d) / 2, sx, sz, y0: 0.4, y1: nave.h });
      const overhang = 0.42;
      const halfSpan = nave.w / 2 + overhang;
      const rise = Math.tan(pitch) * halfSpan;
      b.at({ ry: Math.PI / 2 }, () => gableRoof(b, { material: 'M_AUR_Slate', length: nave.d + 0.5, halfSpan, rise, eaveY: nave.h - Math.tan(pitch) * overhang + 0.2, step: 1 }));
      b.collider([nave.w, nave.h, nave.d], [0, nave.h / 2, 0]);
    });
    // West tower
    b.at({ z: 4.6 }, () => {
      const s = 4.2;
      const top = 11.5;
      for (let i = 0; i < 4; i += 1) {
        b.at({ ry: (i * Math.PI) / 2 }, () => {
          const openings = [{ kind: 'bell', x: -0.72, y: 8.2, w: 0.8, h: 2.2, arch: 'pointed' }, { kind: 'bell', x: 0.72, y: 8.2, w: 0.8, h: 2.2, arch: 'pointed' }];
          if (i === 0) openings.push({ kind: 'door', x: 0, y: 0.4, w: 1.6, h: 2.9, arch: 'pointed' }, { kind: 'window', x: 0, y: 4.6, w: 0.9, h: 2.1, arch: 'pointed' });
          wallPanel(b, 'M_AUR_StoneWall', [[-s / 2, -0.5], [s / 2, -0.5], [s / 2, top], [-s / 2, top]], openings, { z: s / 2, reveal: 0.35 });
          for (const o of openings) {
            if (o.kind === 'door') doorUnit(b, o, { z: s / 2, reveal: 0.35, style: 'stone' });
            else windowUnit(b, o, { z: s / 2, reveal: 0.35, style: 'stone', panes: [2, 4] });
          }
          if (b.lod < 2) {
            for (const y of [4, 7.6, top - 0.12]) box(b, 'M_AUR_StoneBlock', [s + 0.3, 0.22, 0.26], [0, y, s / 2 + 0.04], { grain: 'x', skip: ['-z'] });
          }
        });
      }
      for (const sx of [-1, 1]) {
        for (const sz of [-1, 1]) {
          quoins(b, { x: (sx * s) / 2, z: (sz * s) / 2, sx, sz, y0: 0, y1: top, block: 0.42 });
          b.at({ x: sx * (s / 2 - 0.25), z: sz * (s / 2 - 0.25) }, () => {
            box(b, 'M_AUR_StoneBlock', [0.55, 1.1, 0.55], [0, top + 0.5, 0], { bevel: 0.03 });
            b.at({ ry: Math.PI / 4 }, () => lathe(b, 'M_AUR_StoneBlock', [[0.42, top + 1.05], [0, top + 2.3]], { segments: 4 }));
          });
        }
      }
      lathe(b, 'M_Cobble', [[s * 0.7, top], [0, top]], { segments: 4, from: Math.PI / 4 });
      spireRoof(b, { material: 'M_AUR_Slate', sides: 8, soffitRadius: 0, profile: [[s / 2 + 0.02, top + 0.06], [1.45, top + 1.7], [0.04, top + 8.2]] });
      spireFinial(b, top + 8.1, 1.1);
      b.collider([s, top, s], [0, top / 2, 0]);
    });
  }),

  defineBuilding('SM_AUR_Windmill_A', 'Tower windmill', large, (b) => {
    const seg = b.lod === 0 ? 20 : b.lod === 1 ? 12 : 8;
    lathe(b, 'M_AUR_StoneRubble', [[3.1, -0.5], [3.02, 0.4], [2.9, 0.4], [2.45, 5.2]], { segments: seg });
    lathe(b, 'M_AUR_Plaster', [[2.4, 5.2], [2.05, 9]], { segments: seg });
    const gallery = 5.15;
    lathe(b, 'M_Planks', [[2.3, gallery - 0.1], [3.55, gallery - 0.1], [3.55, gallery + 0.02], [2.3, gallery + 0.02]], { segments: seg });
    if (b.lod < 2) {
      const posts = b.lod === 0 ? 16 : 8;
      around(posts, (a) => b.at({ ry: a }, () => {
        box(b, 'M_Timber', [0.09, 0.95, 0.09], [0, gallery + 0.47, 3.45]);
        beam(b, 'M_Timber', [0, gallery - 1.1, 2.55], [0, gallery - 0.12, 3.4], 0.13, 0.13, { facing: [1, 0, 0] });
      }));
      for (const y of [gallery + 0.55, gallery + 0.96]) {
        lathe(b, 'M_Timber', [[3.41, y - 0.035], [3.49, y - 0.035], [3.49, y + 0.035], [3.41, y + 0.035], [3.41, y - 0.035]], { segments: seg });
      }
    }
    b.at({ z: 2.93 }, () => doorUnit(b, { x: 0, y: 0.35, w: 1.15, h: 2.15, arch: 'round' }, { z: 0.14, reveal: 0.05, style: 'stone' }));
    for (const [a, y, r] of [[1.6, 2.6, 2.68], [-1.6, 2.6, 2.68], [0, 6.7, 2.26], [2.4, 6.7, 2.26], [-2.4, 6.7, 2.26]]) {
      b.at({ ry: a }, () => {
        // Block that ties the flat window to the round, tapering wall.
        box(b, 'M_AUR_StoneBlock', [1.1, 1.2, 0.5], [0, y + 0.45, r - 0.235], { bevel: 0.02, skip: ['-z'] });
        windowUnit(b, { x: 0, y, w: 0.65, h: 0.95, arch: 'segment' }, { z: r + 0.06, reveal: 0.04, style: 'stone' });
      });
    }
    lathe(b, 'M_Timber', [[2.1, 8.92], [2.3, 9], [2.3, 9.2], [2.05, 9.25]], { segments: seg });
    spireRoof(b, { material: 'M_AUR_Slate', sides: 16, soffitRadius: 1.9, profile: [[2.45, 9.15], [2.05, 10.2], [1.3, 11.2], [0.05, 11.9]] });
    spireFinial(b, 11.85, 0.7);
    // Sails
    b.at({ y: 9.75, z: 2.1, rx: -0.09 }, () => {
      b.at({ rx: Math.PI / 2 }, () => lathe(b, 'M_Timber', [[0.24, -0.9], [0.24, 0.85], [0.34, 0.9], [0.34, 1.25], [0, 1.32]], { segments: 10 }));
      for (let i = 0; i < 4; i += 1) {
        b.at({ z: 1.08, rz: (i * Math.PI) / 2 + 0.38 }, () => {
          const reach = 5.6;
          box(b, 'M_Timber', [0.17, reach, 0.15], [0, reach / 2, 0]);
          const y0 = 1.05;
          const width = 1.25;
          box(b, 'M_Timber', [0.06, reach - y0, 0.05], [width, (reach + y0) / 2, 0.06]);
          if (b.lod < 2) {
            const bars = b.lod === 0 ? 12 : 6;
            for (let k = 0; k <= bars; k += 1) box(b, 'M_Timber', [width, 0.045, 0.045], [width / 2, y0 + ((reach - y0 - 0.05) * k) / bars, 0.06], { grain: 'x', bevel: 0.006 });
          }
          const nv = b.lod === 0 ? 8 : 2;
          b.surface('M_Canvas', 4, nv, (u, v) => {
            const s = u / 4;
            const t = v / nv;
            return [0.08 + s * (width - 0.1), y0 + 0.1 + t * (reach - y0 - 0.2), 0.1 + Math.sin(s * Math.PI) * 0.11 * (0.6 + 0.4 * Math.sin(t * Math.PI))];
          }, { uv: (u, v, p) => [0.35 + p[0] * 0.2, p[1]], tint: shade(0.92) });
        });
      }
    });
    b.collider([5, 9, 5], [0, 4.5, 0]);
  }),
];

void ring;
void vary;
