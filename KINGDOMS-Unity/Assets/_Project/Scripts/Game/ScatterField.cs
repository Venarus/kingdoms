using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Draws trees, grass and rocks with GPU instancing. Instances are grouped by map cell; each cell
    /// is culled and picks its LOD as a whole. Buildings clear the instances under their footprint.
    /// </summary>
    [ExecuteAlways]
    public sealed class ScatterField : MonoBehaviour
    {
        [Serializable]
        public sealed class Kind
        {
            public string id;
            public Mesh[] lods;
            public Material[] materials;

            /// <summary>Materials per LOD follow each other in `materials`; this is the first index of each LOD.</summary>
            public int[] materialStart;
            public float nearRange = 90;
            public float farRange = 190;
            public float cullRange = 1000;
            public bool castShadows = true;

            /// <summary>x, y, z, yaw in degrees and scale of each instance.</summary>
            public float[] instances;
        }

        public const float CellSize = 40;
        private const int Batch = 1023;

        public List<Kind> kinds = new List<Kind>();

        private readonly List<Cell> cells = new List<Cell>();
        private readonly Plane[] planes = new Plane[6];

        private sealed class Cell
        {
            public Kind Kind;
            public Bounds Bounds;
            public List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public Matrix4x4[] Packed;
        }

        public int InstanceCount
        {
            get
            {
                int sum = 0;
                foreach (Cell cell in cells) sum += cell.Matrices.Count;
                return sum;
            }
        }

        /// <summary>Meshes and materials of a prefab with LODs. The caller sets the ranges.</summary>
        public static Kind KindOf(string id, GameObject prefab, float[] instances)
        {
            MeshRenderer[] lods = prefab.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name).ToArray();
            var starts = new List<int>();
            var materials = new List<Material>();
            foreach (MeshRenderer lod in lods)
            {
                starts.Add(materials.Count);
                materials.AddRange(lod.sharedMaterials);
            }
            return new Kind
            {
                id = id,
                lods = lods.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray(),
                materials = materials.ToArray(),
                materialStart = starts.ToArray(),
                instances = instances,
            };
        }

        public void Rebuild()
        {
            cells.Clear();
            var lookup = new Dictionary<(int, int, int), Cell>();
            for (int k = 0; k < kinds.Count; k += 1)
            {
                Kind kind = kinds[k];
                for (int i = 0; i + 4 < kind.instances.Length; i += 5)
                {
                    var position = new Vector3(kind.instances[i], kind.instances[i + 1], kind.instances[i + 2]);
                    float scale = kind.instances[i + 4];
                    var key = (k, Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));
                    var box = new Bounds(position + Vector3.up * kind.lods[0].bounds.center.y * scale, kind.lods[0].bounds.size * (scale * 1.3f));
                    if (!lookup.TryGetValue(key, out Cell cell))
                    {
                        cell = new Cell { Kind = kind, Bounds = box };
                        lookup.Add(key, cell);
                        cells.Add(cell);
                    }
                    cell.Bounds.Encapsulate(box);
                    cell.Matrices.Add(Matrix4x4.TRS(position, Quaternion.Euler(0, kind.instances[i + 3], 0), Vector3.one * scale));
                }
            }
            foreach (Cell cell in cells) cell.Packed = cell.Matrices.ToArray();
        }

        /// <summary>Removes everything that grows inside a building site.</summary>
        public int ClearRect(float x, float z, float sizeX, float sizeZ)
        {
            int removed = 0;
            foreach (Cell cell in cells)
            {
                int before = cell.Matrices.Count;
                cell.Matrices.RemoveAll(m => Mathf.Abs(m.m03 - x) < sizeX / 2 && Mathf.Abs(m.m23 - z) < sizeZ / 2);
                if (cell.Matrices.Count == before) continue;
                removed += before - cell.Matrices.Count;
                cell.Packed = cell.Matrices.ToArray();
            }
            return removed;
        }

        private void OnEnable()
        {
            Rebuild();
        }

        private void Update()
        {
            Camera view = Camera.main;
            if (view == null) return;
            GeometryUtility.CalculateFrustumPlanes(view, planes);
            Vector3 eye = view.transform.position;
            float bias = Mathf.Max(0.2f, QualitySettings.lodBias);
            foreach (Cell cell in cells)
            {
                if (cell.Packed.Length == 0) continue;
                Kind kind = cell.Kind;
                float distance = Mathf.Sqrt(cell.Bounds.SqrDistance(eye)) / bias;
                if (distance > kind.cullRange) continue;
                bool visible = GeometryUtility.TestPlanesAABB(planes, cell.Bounds);
                // Trees just outside the picture still throw their shadow into it.
                if (!visible && (!kind.castShadows || distance > kind.nearRange)) continue;
                int lod = distance < kind.nearRange ? 0 : distance < kind.farRange ? 1 : 2;
                Draw(cell, Mathf.Min(lod, kind.lods.Length - 1), visible);
            }
        }

        private static void Draw(Cell cell, int lod, bool visible)
        {
            Kind kind = cell.Kind;
            Mesh mesh = kind.lods[lod];
            for (int part = 0; part < mesh.subMeshCount; part += 1)
            {
                var settings = new RenderParams(kind.materials[kind.materialStart[lod] + part])
                {
                    worldBounds = cell.Bounds,
                    receiveShadows = true,
                    shadowCastingMode = !kind.castShadows
                        ? UnityEngine.Rendering.ShadowCastingMode.Off
                        : visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly,
                };
                for (int start = 0; start < cell.Packed.Length; start += Batch)
                {
                    Graphics.RenderMeshInstanced(settings, mesh, part, cell.Packed, Mathf.Min(Batch, cell.Packed.Length - start), start);
                }
            }
        }
    }
}
