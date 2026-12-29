// Single source of truth for every material. `tile` is the size in metres that
// one repeat of the texture covers. `texture` names the file set in exports/textures:
// T_<texture>_BC.png (base colour), _N.png (OpenGL/glTF normal), _ORM.png
// (occlusion, roughness, metallic).

const stone = { roughness: 1, metallic: 1, normalScale: 1 };

export const MATERIALS = {
  M_AUR_StoneWall: { texture: 'AUR_StoneWall', tile: 3, ...stone },
  M_AUR_StoneRubble: { texture: 'AUR_StoneRubble', tile: 2, ...stone },
  M_AUR_StoneBlock: { texture: 'AUR_StoneBlock', tile: 1.5, ...stone },
  M_AUR_Plaster: { texture: 'AUR_Plaster', tile: 3, ...stone },
  M_AUR_RoofTile: { texture: 'AUR_RoofTile', tile: 2, ...stone },
  M_AUR_Slate: { texture: 'AUR_Slate', tile: 2, ...stone },
  M_AUR_Banner: { texture: 'AUR_Banner', tile: 1, ...stone, doubleSided: true },
  M_Cobble: { texture: 'Cobble', tile: 2.5, ...stone },
  M_Timber: { texture: 'Timber', tile: 1, ...stone },
  M_Planks: { texture: 'Planks', tile: 1.6, ...stone },
  M_Thatch: { texture: 'Thatch', tile: 2, ...stone },
  M_Straw: { texture: 'Thatch', tile: 1.2, ...stone, color: [1, 0.9, 0.62] },
  M_Iron: { texture: 'Iron', tile: 0.8, ...stone },
  M_Canvas: { texture: 'Canvas', tile: 1.2, ...stone, doubleSided: true },
  M_Bark: { texture: 'Bark', tile: 1.2, ...stone },
  M_Rock: { texture: 'Rock', tile: 3, ...stone },
  M_Soil: { texture: 'Soil', tile: 2, ...stone },
  // Foliage cards carry both windings in the mesh, so shading normals never flip.
  M_LeavesOak: { texture: 'LeavesOak', tile: 1, ...stone, mask: true },
  M_LeavesBirch: { texture: 'LeavesBirch', tile: 1, ...stone, mask: true },
  M_NeedlesPine: { texture: 'NeedlesPine', tile: 1, ...stone, mask: true },
  M_Grass: { texture: 'Grass', tile: 1, ...stone, mask: true },
  M_Wheat: { texture: 'Wheat', tile: 1, ...stone, mask: true },
  M_GrassFar: { texture: 'GrassFar', tile: 70, ...stone },
  M_Terrain_Milestone: { texture: 'Terrain_Milestone', tile: 1, ...stone, normalScale: 0.6 },
  M_Cloth: { texture: 'Cloth', tile: 0.5, ...stone },
  M_Leather: { texture: 'Leather', tile: 0.16, ...stone },
  M_Mail: { texture: 'Mail', tile: 0.16, ...stone },
  M_Steel: { tile: 1, color: [0.5, 0.51, 0.53], roughness: 0.36, metallic: 0.92 },
  M_Skin: { tile: 1, color: [1, 1, 1], roughness: 0.62, metallic: 0 },
  M_Coat: { tile: 1, color: [1, 1, 1], roughness: 0.7, metallic: 0 },
  M_Hair: { tile: 1, color: [1, 1, 1], roughness: 0.78, metallic: 0 },
  M_Glass: { tile: 1, color: [0.035, 0.05, 0.06], roughness: 0.16, metallic: 0 },
  M_WarmLight: { tile: 1, color: [0.5, 0.28, 0.1], roughness: 0.6, metallic: 0, emissive: [0.55, 0.23, 0.06] },
  M_Dark: { tile: 1, color: [0.012, 0.011, 0.01], roughness: 1, metallic: 0 },
  M_Water: { tile: 1, color: [0.045, 0.12, 0.125], roughness: 0.08, metallic: 0 },
  M_Aether: { tile: 1, color: [0.08, 0.5, 0.62], roughness: 0.12, metallic: 0.1, emissive: [0.03, 0.42, 0.55] },
  M_Gold: { tile: 1, color: [0.83, 0.58, 0.2], roughness: 0.34, metallic: 1 },
};

export const EDITABLE_KEYS = ['color', 'roughness', 'metallic', 'normalScale'];

export function materialDef(name) {
  const def = MATERIALS[name];
  if (!def) throw new Error(`Unknown material: ${name}`);
  return def;
}

// Saved edits from the material editor (assets/materials.overrides.json).
export function applyOverrides(overrides) {
  for (const [name, values] of Object.entries(overrides ?? {})) {
    if (!MATERIALS[name]) continue;
    for (const key of EDITABLE_KEYS) {
      if (values[key] !== undefined) MATERIALS[name][key] = values[key];
    }
  }
}

export function textureFiles(def) {
  if (!def.texture) return null;
  return {
    baseColor: `T_${def.texture}_BC.png`,
    normal: `T_${def.texture}_N.png`,
    orm: `T_${def.texture}_ORM.png`,
  };
}
