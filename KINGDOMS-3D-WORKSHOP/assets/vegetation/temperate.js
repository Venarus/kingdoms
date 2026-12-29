import { broadleafTree, bush, crossedBlades, pineTree, rock } from '../../src/geometry/nature.js';

const plant = (id, name, budget, build, extra = {}) => ({ id, name, category: 'vegetation', region: 'Common', budget, build, grime: 0, ...extra });
const stone = (id, name, budget, build) => ({ id, name, category: 'environment', region: 'Common', budget, build, grime: 0.25, origin: 'embedded' });

export const vegetation = [
  plant('SM_Tree_Oak_A', 'Oak, broad crown', [2600, 1000, 340], (b) => {
    broadleafTree(b, { height: 9.4, trunk: 0.42, crownRadius: 3.9, crownBase: 2.5, material: 'M_LeavesOak', clusters: 150, clusterSize: 1.75 });
    b.collider([0.8, 3, 0.8], [0, 1.4, 0]);
  }),
  plant('SM_Tree_Oak_B', 'Oak, tall', [2400, 1000, 340], (b) => {
    broadleafTree(b, { height: 11.2, trunk: 0.38, crownRadius: 3.1, crownBase: 3.3, material: 'M_LeavesOak', clusters: 135, clusterSize: 1.65, lean: 0.55 });
    b.collider([0.8, 3.4, 0.8], [0, 1.6, 0]);
  }),
  plant('SM_Tree_Linden_A', 'Linden, light green', [2400, 1000, 340], (b) => {
    broadleafTree(b, { height: 8, trunk: 0.26, crownRadius: 2.5, crownBase: 2.1, material: 'M_LeavesBirch', clusters: 125, clusterSize: 1.35, lean: 0.25 });
    b.collider([0.6, 2.6, 0.6], [0, 1.2, 0]);
  }),
  plant('SM_Tree_Pine_A', 'Spruce, tall', [2400, 700, 260], (b) => {
    pineTree(b, { height: 12.5, trunk: 0.24, radius: 2.7, whorls: 20 });
    b.collider([0.6, 4, 0.6], [0, 1.9, 0]);
  }),
  plant('SM_Tree_Pine_B', 'Spruce, young', [2000, 600, 240], (b) => {
    pineTree(b, { height: 8, trunk: 0.17, radius: 2.05, whorls: 15, bare: 0.09 });
    b.collider([0.5, 3, 0.5], [0, 1.4, 0]);
  }),
  plant('SM_Bush_A', 'Hedge bush', [400, 160, 80], (b) => bush(b, { radius: 1.05, height: 1.35, clusters: 20 })),
  plant('SM_Grass_A', 'Grass tuft patch', [120, 60, 30], (b) => {
    crossedBlades(b, 'M_Grass', { count: [14, 8, 4][b.lod], radius: 0.6, width: 0.62, height: 0.42 });
  }),
  stone('SM_Rock_A', 'Boulder', [2100, 520, 90], (b) => rock(b, { size: [2.4, 1.9, 2], seed: 4 })),
  stone('SM_Rock_B', 'Low slab', [2100, 520, 90], (b) => rock(b, { size: [3.1, 1.3, 2.2], seed: 9, cuts: 11 })),
  stone('SM_Rock_Cliff_A', 'Cliff block', [2100, 520, 90], (b) => rock(b, { size: [7.5, 7, 5.5], seed: 15, cuts: 16, sink: 0.3, roughness: 0.1 })),
];
