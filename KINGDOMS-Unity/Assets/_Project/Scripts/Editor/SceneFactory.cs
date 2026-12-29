using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Game;
using Kingdoms.UI;
using Kingdoms.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Kingdoms.Editor
{
    /// <summary>Builds the two scenes of the project from the exported layout.</summary>
    public static class SceneFactory
    {
        public const string GameScene = AssetPipeline.Root + "Scenes/Aurenhold.unity";
        public const string ShowcaseScene = AssetPipeline.Root + "Scenes/Showcase.unity";

        [Serializable]
        private sealed class Instance
        {
            public string asset;
            public string group;
            public float[] position;
            public float rotationY;
            public float scale;
        }

        [Serializable]
        private sealed class Layout
        {
            public float size;
            public float waterLevel;
            public string[] terrain;
            public Instance[] instances;
        }

        [MenuItem("KINGDOMS/2. Build scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(AssetPipeline.Root + "Scenes");
            Build(GameScene, true);
            Build(ShowcaseScene, false);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScene, true), new EditorBuildSettingsScene(ShowcaseScene, true) };
            EditorSceneManager.OpenScene(GameScene);
        }

        private static void Build(string path, bool playable)
        {
            var layout = AssetPipeline.ReadJson<Layout>("milestone_village.json");
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a scene unloads assets nobody holds, so the library is loaded afterwards.
            var library = AssetDatabase.LoadAssetAtPath<GameLibrary>(AssetPipeline.LibraryPath);
            var land = new GameObject("Land");
            foreach (string id in layout.terrain)
            {
                var piece = (GameObject)PrefabUtility.InstantiatePrefab(library.Prefab(id), land.transform);
                foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = id.Contains("Terrain") ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            var scenery = new GameObject("Scenery");
            var fields = new Dictionary<string, List<Instance>>();
            if (playable)
            {
                library.landmarks.Clear();
                library.bridges.Clear();
            }
            foreach (Instance item in layout.instances)
            {
                if (item.group == "trees" || item.group == "grass" || item.group == "rocks")
                {
                    if (!fields.TryGetValue(item.asset, out List<Instance> list)) fields.Add(item.asset, list = new List<Instance>());
                    list.Add(item);
                    continue;
                }
                if (playable && !IsLandmark(item)) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(library.Prefab(item.asset), scenery.transform);
                model.transform.SetPositionAndRotation(Position(item), Rotation(item));
                model.transform.localScale = Vector3.one * item.scale;
                GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic);
                if (!playable) continue;
                Bounds bounds = model.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                Vector3 middle = model.transform.TransformPoint(new Vector3(bounds.center.x, 0, bounds.center.z));
                bool bridge = item.asset.Contains("Bridge");
                var rect = new GameLibrary.LandmarkRect { x = middle.x, z = middle.z, sizeX = bridge ? 13 : bounds.size.x * item.scale, sizeZ = bridge ? 3.6f : bounds.size.z * item.scale, yaw = model.transform.eulerAngles.y };
                (bridge ? library.bridges : library.landmarks).Add(rect);
            }

            ScatterField trees = CreateField("Trees and rocks", library, fields.Where(f => !f.Key.Contains("Grass")));
            ScatterField grass = CreateField("Grass", library, fields.Where(f => f.Key.Contains("Grass")));

            Light sun = CreateSun();
            Camera view = CreateCamera();
            CreateVolume();
            if (playable)
            {
                CreateGame(library, view, sun, new[] { trees, grass });
                var meadow = AssetDatabase.LoadAssetAtPath<Material>(AssetPipeline.MaterialFolder + "M_GrassFar.mat");
                new GameObject("Region").AddComponent<RegionLand>().Configure(new[] { land, scenery, trees.gameObject, grass.gameObject }, meadow);
            }
            else PlaceShowcaseCamera(view);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 190;
            RenderSettings.fogEndDistance = 620;
            RenderSettings.reflectionIntensity = 0.5f;
            var cycle = new GameObject("Day").AddComponent<DayCycle>();
            cycle.Configure(sun);
            cycle.Apply(11);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>glTF is right-handed: X is mirrored and turns change direction.</summary>
        private static Vector3 Position(Instance item) => new Vector3(-item.position[0], item.position[1], item.position[2]);

        private static Quaternion Rotation(Instance item) => Quaternion.Euler(0, -item.rotationY * Mathf.Rad2Deg, 0);

        // Castle, church, inn, merchant house, square and bridge stand from the start. Everything else the player builds.
        private static bool IsLandmark(Instance item)
        {
            if (item.group == "castle") return true;
            string[] kept = { "SM_AUR_Chapel_A", "SM_AUR_Inn_A", "SM_AUR_House_Wealthy_A", "SM_Well_A", "SM_Bridge_Stone_A" };
            if (kept.Contains(item.asset)) return true;
            var square = new Vector2(item.position[0], item.position[2] - 44);
            return item.group == "props" && square.magnitude < 13;
        }

        private static ScatterField CreateField(string name, GameLibrary library, IEnumerable<KeyValuePair<string, List<Instance>>> items)
        {
            var field = new GameObject(name).AddComponent<ScatterField>();
            foreach (KeyValuePair<string, List<Instance>> item in items)
            {
                MeshRenderer[] lods = library.Prefab(item.Key).GetComponentsInChildren<MeshRenderer>().OrderBy(r => r.name).ToArray();
                var starts = new List<int>();
                var materials = new List<Material>();
                foreach (MeshRenderer lod in lods)
                {
                    starts.Add(materials.Count);
                    materials.AddRange(lod.sharedMaterials);
                }
                bool grass = item.Key.Contains("Grass");
                bool tree = item.Key.Contains("Tree");
                field.kinds.Add(new ScatterField.Kind
                {
                    id = item.Key,
                    lods = lods.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray(),
                    materials = materials.ToArray(),
                    materialStart = starts.ToArray(),
                    nearRange = grass ? 60 : tree ? 85 : 65,
                    farRange = grass ? 100 : tree ? 180 : 140,
                    cullRange = grass ? 150 : tree ? 900 : 420,
                    castShadows = !grass,
                    instances = item.Value.SelectMany(i =>
                    {
                        Vector3 p = Position(i);
                        return new[] { p.x, p.y, p.z, -i.rotationY * Mathf.Rad2Deg, i.scale };
                    }).ToArray(),
                });
            }
            field.Rebuild();
            return field;
        }

        private static Light CreateSun()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            RenderSettings.sun = sun;
            return sun;
        }

        private static Camera CreateCamera()
        {
            var view = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            view.fieldOfView = 30;
            view.nearClipPlane = 1.5f;
            view.farClipPlane = 900;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.gameObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
            return view;
        }

        private static void PlaceShowcaseCamera(Camera view)
        {
            view.transform.rotation = Quaternion.Euler(38, 204, 0);
            view.transform.position = new Vector3(-2, 14, 4) - view.transform.forward * 185;
        }

        private static void CreateVolume()
        {
            string path = AssetPipeline.Root + "Settings/Look.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) AssetDatabase.DeleteAsset(path);
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                Tonemapping tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
                ColorAdjustments color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.55f);
                color.contrast.Override(-8);
                color.saturation.Override(-9);
                Bloom bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.15f);
                bloom.intensity.Override(0.25f);
                Vignette vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.16f);
                foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = new GameObject("Look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static void CreateGame(GameLibrary library, Camera view, Light sun, ScatterField[] fields)
        {
            library.villageCentre = new Vector2(0, 44);
            library.squares.Clear();
            library.squares.Add(new Vector3(0, 44, 12.5f));
            library.squares.Add(new Vector3(0, -40, 25));
            library.playerStart = FindStart(library);
            var game = new GameObject("Game");
            game.AddComponent<GameSession>().Configure(library);
            game.AddComponent<Game.Selection>();
            game.AddComponent<ScreenshotTour>();
            string sounds = AssetPipeline.ThirdParty;
            AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(sounds + file);
            new GameObject("Audio").AddComponent<AudioDirector>().Configure(
                new[] { Clip("Music/BardsTale.mp3"), Clip("Music/OldTowerInn.mp3") },
                Clip("Music/Battle.mp3"),
                Clip("Music/Victory.mp3"),
                Clip("Ambience/Forest.mp3"),
                AssetDatabase.FindAssets("t:AudioClip", new[] { sounds + "Sounds" }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray());
            new GameObject("Buildings").AddComponent<BuildingViews>().Configure(fields);
            new GameObject("Citizens").AddComponent<CitizenViews>();
            new GameObject("Companies").AddComponent<CompanyViews>();
            var strategy = view.gameObject.AddComponent<StrategyCamera>();
            view.transform.rotation = Quaternion.Euler(42, 205, 0);
            view.transform.position = new Vector3(0, 2, 44) - view.transform.forward * 95;

            var ui = new GameObject("Interface");
            var document = ui.AddComponent<UIDocument>();
            document.panelSettings = PanelSettingsAsset();
            ui.AddComponent<Hud>().Configure(AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetPipeline.Root + "Scripts/UI/Hud.uss"), strategy);
        }

        private static PanelSettings PanelSettingsAsset()
        {
            string themePath = AssetPipeline.Root + "Settings/Runtime.tss";
            if (!File.Exists(themePath))
            {
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(themePath);
            }
            string path = AssetPipeline.Root + "Settings/Interface.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        /// <summary>Free, level ground near the square for the warehouse and the two first cottages.</summary>
        private static Vector2 FindStart(GameLibrary library)
        {
            MapTerrain terrain = library.CreateTerrain();
            BuildingCatalog catalog = AurenholdBuildings.Create();
            var empty = new KingdomState("Survey", 1);
            bool Free(string id, double x, double z)
            {
                PlacementResult result = ConstructionSystem.CanPlace(empty, terrain, catalog.Get(id), x, z, false);
                return result == PlacementResult.Allowed || result == PlacementResult.TooExpensive;
            }

            for (int radius = 16; radius < 60; radius += 2)
            {
                for (int step = 0; step < 48; step += 1)
                {
                    float angle = step * Mathf.PI * 2 / 48;
                    float x = Mathf.Round(library.villageCentre.x + Mathf.Sin(angle) * radius);
                    float z = Mathf.Round(library.villageCentre.y + Mathf.Cos(angle) * radius);
                    if (Free("warehouse", x, z) && Free("cottage", x - 14, z) && Free("cottage", x - 14, z + 9)) return new Vector2(x, z);
                }
            }
            throw new InvalidOperationException("No level ground for the first buildings.");
        }
    }
}
