// Turns a figure asset into a skinned Three.js object with its animation clips.
import { AnimationClip, Bone, Group, Skeleton, SkinnedMesh } from 'three';
import { buildAsset, getAsset } from './registry.js';

export function createFigure(id, lod, materialFor) {
  const { figure } = getAsset(id);
  const built = buildAsset(id, lod);
  const [sx, sy, sz] = figure.scale;
  const bones = new Map();
  const origins = new Map();
  let root = null;
  for (const [name, parent, p] of figure.bones) {
    const bone = new Bone();
    bone.name = name;
    const own = [p[0] * sx, p[1] * sy, p[2] * sz];
    const from = parent ? origins.get(parent) : [0, 0, 0];
    bone.position.set(own[0] - from[0], own[1] - from[1], own[2] - from[2]);
    origins.set(name, own);
    bones.set(name, bone);
    if (parent) bones.get(parent).add(bone);
    else root = bone;
  }
  const list = built.materials.map(materialFor);
  const mesh = new SkinnedMesh(built.geometry, list.length === 1 ? list[0] : list);
  mesh.name = `${id}_Mesh`;
  const group = new Group();
  group.name = `${id}_LOD${lod}`;
  group.add(mesh, root);
  group.updateMatrixWorld(true);
  mesh.bind(new Skeleton([...bones.values()]));
  // Clips are authored for the unscaled body; only the root track carries metres.
  const clips = figure.clips().map((clip) => new AnimationClip(clip.name, clip.duration, clip.tracks.map((track) => {
    if (!track.name.endsWith('.position')) return track;
    const copy = track.clone();
    for (let i = 0; i < copy.values.length; i += 3) {
      copy.values[i] *= sx;
      copy.values[i + 1] *= sy;
      copy.values[i + 2] *= sz;
    }
    return copy;
  })));
  return { group, mesh, clips };
}
