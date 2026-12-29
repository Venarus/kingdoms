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
  M_VAR_Granite: { texture: 'VAR_Granite', tile: 3, ...stone },
  M_VAR_Block: { texture: 'VAR_Block', tile: 1.5, ...stone },
  M_VAR_Shingle: { texture: 'VAR_Shingle', tile: 2, ...stone },
  M_VAR_Log: { texture: 'VAR_Log', tile: 1.4, ...stone },
  M_VAR_Banner: { texture: 'VAR_Banner', tile: 1, ...stone, doubleSided: true },
  M_THA_Stone: { texture: 'THA_Stone', tile: 2.4, ...stone },
  M_THA_Block: { texture: 'THA_Block', tile: 1.5, ...stone },
  M_THA_Limewash: { texture: 'THA_Limewash', tile: 3, ...stone },
  M_THA_Tile: { texture: 'THA_Tile', tile: 2, ...stone },
  M_THA_Planks: { texture: 'THA_Planks', tile: 1.6, ...stone },
  M_THA_Banner: { texture: 'THA_Banner', tile: 1, ...stone, doubleSided: true },
  M_ELD_Wood: { texture: 'ELD_Wood', tile: 1.6, ...stone },
  M_ELD_Leaf: { texture: 'ELD_Leaf', tile: 2.4, ...stone },
  M_ELD_Stone: { texture: 'ELD_Stone', tile: 2.2, ...stone },
  M_ELD_Banner: { texture: 'ELD_Banner', tile: 1, ...stone, doubleSided: true },
  M_DRA_Basalt: { texture: 'DRA_Basalt', tile: 4, ...stone },
  M_DRA_Block: { texture: 'DRA_Block', tile: 1.5, ...stone },
  M_DRA_Metal: { texture: 'DRA_Metal', tile: 2, ...stone },
  M_DRA_Banner: { texture: 'DRA_Banner', tile: 1, ...stone, doubleSided: true },
  // Pale ground that the vertex colours of each region turn into meadow, sand, snow or ash.
  M_Ground: { texture: 'Ground', tile: 70, ...stone },
  M_NeedlesSnow: { texture: 'NeedlesSnow', tile: 1, ...stone, mask: true },
  M_LeavesGold: { texture: 'LeavesGold', tile: 1, ...stone, mask: true },
  // White cloth that the game dyes in the colour of its owner.
  M_Flag: { tile: 1, color: [0.85, 0.85, 0.85], roughness: 0.85, metallic: 0, doubleSided: true },
  M_Snow: { tile: 1, color: [0.78, 0.82, 0.88], roughness: 0.72, metallic: 0 },
  M_Lava: { tile: 1, color: [0.25, 0.05, 0.015], roughness: 0.55, metallic: 0, emissive: [1, 0.22, 0.03] },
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
