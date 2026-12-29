using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kingdoms.Game;
using UnityEditor;
using UnityEngine;

namespace Kingdoms.Editor
{
    /// <summary>
    /// Brings the exports of the Three.js workshop into the project: copies files, creates one shared
    /// material per library entry and builds prefabs with LODs, colliders and animations.
    /// Running it again updates everything in place, so references stay valid.
    /// </summary>
    public static class AssetPipeline
    {
        public const string Root = "Assets/_Project/";
        public const string Imported = Root + "Models/Workshop/";
        public const string MaterialFolder = Root + "Materials/";
        public const string ThirdParty = Root + "ThirdParty/";
        public const string PrefabFolder = Root + "Prefabs/";
        public const string LibraryPath = Root + "Settings/GameLibrary.asset";

        [Serializable]
        internal sealed class MaterialEntry
        {
            public string name;
            public float[] color;
            public float[] emissive;
            public float roughness;
            public float metallic;
            public float normalScale;
            public bool mask;
            public bool doubleSided;
            public string baseColor;
            public string normal;
            public string orm;
        }

        [Serializable]
        internal sealed class MaterialFile
        {
            public MaterialEntry[] materials;
        }

        [Serializable]
        internal sealed class AssetEntry
        {
            public string id;
            public string name;
            public string category;
            public string region;
            public bool figure;
            public bool assembled;
        }

        [Serializable]
        internal sealed class AssetFile
        {
            public AssetEntry[] assets;
        }

        private static string Exports => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "KINGDOMS-3D-WORKSHOP", "exports"));

        [MenuItem("KINGDOMS/1. Import workshop assets")]
        public static void ImportAll()
        {
            int copied = CopyFiles();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Dictionary<string, Material> materials = BuildMaterials();
            GameLibrary library = BuildPrefabs(materials);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Pipeline] {copied} files copied, {materials.Count} materials, {library.entries.Count(e => e.prefab != null)} prefabs");
        }

        internal static T ReadJson<T>(string file)
        {
            return JsonUtility.FromJson<T>(File.ReadAllText(Path.Combine(Application.dataPath, "..", Imported, "layout", file)));
        }

        private static int CopyFiles()
        {
            int copied = 0;
            foreach (string folder in new[] { "glb", "textures", "layout", "icons" })
            {
                string source = Path.Combine(Exports, folder);
                string target = Path.Combine(Imported, folder);
                Directory.CreateDirectory(target);
                foreach (string file in Directory.GetFiles(source))
                {
                    // The assembled castle is placed from its parts, a second copy would only cost space.
                    if (Path.GetFileName(file) == "SM_AUR_Castle_A.glb") continue;
                    string destination = Path.Combine(target, Path.GetFileName(file));
                    byte[] data = File.ReadAllBytes(file);
                    if (File.Exists(destination) && data.AsSpan().SequenceEqual(File.ReadAllBytes(destination))) continue;
                    File.WriteAllBytes(destination, data);
                    copied += 1;
                }
            }
            return copied;
        }

        // ---- materials ---------------------------------------------------------

        private static Dictionary<string, Material> BuildMaterials()
        {
            Directory.CreateDirectory(MaterialFolder);
            var result = new Dictionary<string, Material>();
            Shader surface = Shader.Find("KINGDOMS/Surface");
            foreach (MaterialEntry entry in ReadJson<MaterialFile>("materials.json").materials)
            {
                Shader shader = entry.name == "M_Water" ? Shader.Find("KINGDOMS/Water") : surface;
                Material material = LoadOrCreate(MaterialFolder + entry.name + ".mat", shader);
                result[entry.name] = material;
                if (entry.name == "M_Water") continue;
                // Library factors are linear, material colours are sRGB.
                material.SetColor("_BaseColor", new Color(entry.color[0], entry.color[1], entry.color[2]).gamma);
                material.SetColor("_EmissionColor", new Color(entry.emissive[0], entry.emissive[1], entry.emissive[2]) * 1.6f);
                material.SetFloat("_Roughness", entry.roughness);
                material.SetFloat("_Metallic", entry.metallic);
                material.SetFloat("_BumpScale", entry.normalScale);
                material.SetTexture("_BaseMap", Texture(entry.baseColor));
                material.SetTexture("_BumpMap", Texture(entry.normal));
                material.SetTexture("_MaskMap", Texture(entry.orm));
                material.SetFloat("_AlphaClip", entry.mask ? 1 : 0);
                material.SetFloat("_Cull", entry.doubleSided ? 0 : 2);
                material.SetFloat("_Wind", Wind(entry.name));
                if (entry.mask) material.EnableKeyword("_ALPHATEST_ON");
                else material.DisableKeyword("_ALPHATEST_ON");
                bool ground = entry.name == "M_Terrain_Milestone" || entry.name == "M_GrassFar" || entry.name == "M_Ground";
                material.SetFloat("_Detail", ground ? 1 : 0);
                if (ground)
                {
                    material.EnableKeyword("_DETAIL");
                    material.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ThirdParty + "Textures/GrassDetail_BC.jpg"));
                    material.SetTexture("_DetailNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(ThirdParty + "Textures/GrassDetail_N.jpg"));
                    material.SetFloat("_DetailMean", 0.2442f);
                    material.SetFloat("_DetailTile", 3.1f);
                }
                material.renderQueue = entry.mask ? 2450 : 2000;
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
            LoadOrCreate(MaterialFolder + "M_Ghost.mat", Shader.Find("KINGDOMS/Ghost")).enableInstancing = true;
            LoadOrCreate(MaterialFolder + "M_LavaStream.mat", Shader.Find("KINGDOMS/Lava"));
            LoadOrCreate(MaterialFolder + "M_Puff.mat", Shader.Find("KINGDOMS/Puff")).enableInstancing = true;
            return result;
        }

        private static float Wind(string material)
        {
            switch (material)
            {
                case "M_LeavesOak":
                case "M_LeavesGold":
                case "M_LeavesBirch": return 0.1f;
                case "M_NeedlesSnow":
                case "M_NeedlesPine": return 0.07f;
                case "M_Grass": return 0.09f;
                case "M_Wheat": return 0.12f;
                default: return 0;
            }
        }

        private static Material LoadOrCreate(string path, Shader shader)
        {
            if (shader == null) throw new InvalidOperationException($"Shader for {path} is missing or does not compile.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            return material;
        }

        private static Texture2D Texture(string file)
        {
            return string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Imported + "textures/" + file);
        }

        // ---- prefabs -------------------------------------------------------------

        private static GameLibrary BuildPrefabs(Dictionary<string, Material> materials)
        {
            var library = AssetDatabase.LoadAssetAtPath<GameLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<GameLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.entries.Clear();
            foreach (AssetEntry asset in ReadJson<AssetFile>("assets.json").assets)
            {
                if (asset.assembled) continue;
                GameObject prefab = asset.figure ? BuildFigure(asset, materials) : BuildStatic(asset, materials);
                library.entries.Add(new GameLibrary.Entry
                {
                    id = asset.id,
                    displayName = asset.name,
                    category = asset.category,
                    prefab = prefab,
                    icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Imported}icons/{asset.id}.png"),
                });
            }
            library.heights = AssetDatabase.LoadAssetAtPath<TextAsset>(Imported + "layout/milestone_heights.json");
            library.water = materials["M_Water"];
            library.ground = materials["M_Ground"];
            library.puff = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Puff.mat");
            library.lava = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_LavaStream.mat");
            library.ghost = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Ghost.mat");
            EditorUtility.SetDirty(library);
            return library;
        }

        private static GameObject BuildStatic(AssetEntry asset, Dictionary<string, Material> materials)
        {
            string path = $"{Imported}glb/{asset.id}.glb";
            List<GameObject> roots = Roots(path);
            var root = new GameObject(asset.id);
            try
            {
                var lods = new List<Renderer>();
                for (int lod = 0; lod < 3; lod += 1)
                {
                    MeshFilter source = roots.Where(r => LodOf(r, asset.id) == lod).Select(r => r.GetComponentInChildren<MeshFilter>(true)).FirstOrDefault(f => f != null);
                    if (source == null) throw new InvalidOperationException($"{asset.id}: LOD{lod} was not imported. Found: {string.Join(", ", roots.Select(r => r.name))}");
                    if (lod > 0 && asset.category == "terrain") break;
                    var part = new GameObject($"LOD{lod}");
                    part.transform.SetParent(root.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    var renderer = part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials.Select(m => Shared(m, materials, asset.id)).ToArray();
                    lods.Add(renderer);
                }
                if (lods.Count == 3) AddLodGroup(root, lods.Select(r => new[] { r }).ToArray(), 0.14f, 0.055f);
                foreach (GameObject collision in roots.Where(r => r.name.Contains("COL")))
                {
                    foreach (MeshFilter box in collision.GetComponentsInChildren<MeshFilter>(true)) AddBox(root, collision, box);
                }
                return Save(root, asset);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildFigure(AssetEntry asset, Dictionary<string, Material> materials)
        {
            var root = new GameObject(asset.id);
            try
            {
                var levels = new List<Renderer[]>();
                var players = new List<Animation>();
                foreach (string file in new[] { asset.id, asset.id + "_LOD1" })
                {
                    string path = $"{Imported}glb/{file}.glb";
                    GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    GameObject part = UnityEngine.Object.Instantiate(source, root.transform);
                    part.name = $"LOD{levels.Count}";
                    foreach (Animator animator in part.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(animator);
                    Animation player = part.GetComponentInChildren<Animation>();
                    if (player == null) player = part.AddComponent<Animation>();
                    foreach (string old in player.Cast<AnimationState>().Select(s => s.name).ToArray()) player.RemoveClip(old);
                    foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                    {
                        AnimationClip own = LegacyClip(clip, asset.id, levels.Count);
                        player.AddClip(own, clip.name);
                        if (clip.name == "Idle") player.clip = own;
                    }
                    player.playAutomatically = true;
                    player.cullingType = AnimationCullingType.BasedOnRenderers;
                    players.Add(player);
                    SkinnedMeshRenderer[] renderers = part.GetComponentsInChildren<SkinnedMeshRenderer>();
                    if (renderers.Length == 0) throw new InvalidOperationException($"{file}: no skinned mesh was imported.");
                    foreach (SkinnedMeshRenderer renderer in renderers)
                    {
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(m => Shared(m, materials, asset.id)).ToArray();
                        renderer.quality = SkinQuality.Bone2;
                        renderer.skinnedMotionVectors = false;
                    }
                    levels.Add(renderers.Cast<Renderer>().ToArray());
                }
                AddLodGroup(root, levels.ToArray(), 0.045f, 0.004f);
                root.AddComponent<FigureAnimator>().Configure(players.ToArray());
                return Save(root, asset);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static AnimationClip LegacyClip(AnimationClip source, string id, int lod)
        {
            string folder = Root + "Animations/";
            Directory.CreateDirectory(folder);
            string path = $"{folder}{id}_LOD{lod}_{source.name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            clip.ClearCurves();
            clip.legacy = true;
            clip.name = source.name;
            clip.frameRate = 30;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source)) AnimationUtility.SetEditorCurve(clip, binding, AnimationUtility.GetEditorCurve(source, binding));
            clip.wrapMode = source.name == "Die" ? WrapMode.ClampForever : WrapMode.Loop;
            if (isNew) AssetDatabase.CreateAsset(clip, path);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>One imported root per glTF scene.</summary>
        private static List<GameObject> Roots(string path)
        {
            List<GameObject> roots = AssetDatabase.LoadAllAssetsAtPath(path).OfType<GameObject>().Where(g => g.transform.parent == null).ToList();
            if (roots.Count == 0) throw new InvalidOperationException($"{path} was not imported.");
            return roots;
        }

        // The importer names the default scene after the file; that is LOD0.
        private static int LodOf(GameObject root, string id)
        {
            if (root.name == id) return 0;
            Match match = Regex.Match(root.name, @"LOD(\d)$");
            if (match.Success) return int.Parse(match.Groups[1].Value);
            foreach (Transform child in root.transform)
            {
                match = Regex.Match(child.name, @"LOD(\d)$");
                if (match.Success) return int.Parse(match.Groups[1].Value);
            }
            return -1;
        }

        private static Material Shared(Material imported, Dictionary<string, Material> materials, string id)
        {
            string name = imported == null ? "(none)" : imported.name.Replace(" (Instance)", string.Empty);
            if (materials.TryGetValue(name, out Material material)) return material;
            throw new InvalidOperationException($"{id} uses the unknown material {name}.");
        }

        private static void AddBox(GameObject root, GameObject collision, MeshFilter source)
        {
            var holder = new GameObject("Collider");
            holder.transform.SetParent(root.transform, false);
            Matrix4x4 matrix = source.transform.localToWorldMatrix;
            holder.transform.localPosition = matrix.GetColumn(3);
            holder.transform.localRotation = matrix.rotation;
            holder.transform.localScale = matrix.lossyScale;
            var box = holder.AddComponent<BoxCollider>();
            box.center = source.sharedMesh.bounds.center;
            box.size = source.sharedMesh.bounds.size;
        }

        private static void AddLodGroup(GameObject root, Renderer[][] levels, float first, float second)
        {
            var group = root.AddComponent<LODGroup>();
            float[] heights = levels.Length == 3 ? new[] { first, second, 0.003f } : new[] { first, second };
            group.SetLODs(levels.Select((renderers, i) => new LOD(heights[i], renderers)).ToArray());
            group.RecalculateBounds();
        }

        private static GameObject Save(GameObject root, AssetEntry asset)
        {
            string folder = PrefabFolder + char.ToUpperInvariant(asset.category[0]) + asset.category.Substring(1);
            Directory.CreateDirectory(folder);
            return PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{asset.id}.prefab");
        }
    }

    /// <summary>Import settings of workshop textures and models.</summary>
    internal sealed class WorkshopImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            var importer = (AudioImporter)assetImporter;
            bool isLong = assetPath.Contains("/Music/") || assetPath.Contains("/Ambience/");
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = isLong ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = isLong ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = isLong;
        }

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(AssetPipeline.ThirdParty) && assetPath.EndsWith("_N.jpg")) importer.textureType = TextureImporterType.NormalMap;
            if (!assetPath.StartsWith(AssetPipeline.Imported)) return;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (assetPath.Contains("/icons/"))
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 256;
                return;
            }
            bool normal = file.EndsWith("_N");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = file.EndsWith("_BC");
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 6;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            bool foliage = file.Contains("Leaves") || file.Contains("Needles") || file.Contains("Grass_") || file.Contains("Wheat");
            if (!foliage || !file.EndsWith("_BC")) return;
            importer.alphaIsTransparency = true;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.5f;
        }
    }
}
