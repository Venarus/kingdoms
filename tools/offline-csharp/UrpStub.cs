// Signatures of URP the editor tools use, only for the offline compile check.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityEngine.Rendering
{
    public class VolumeParameter<T> { public void Override(T value) { } }
    public class VolumeComponent : ScriptableObject { }
    public sealed class VolumeProfile : ScriptableObject
    {
        public List<VolumeComponent> components = new List<VolumeComponent>();
        public T Add<T>(bool overrides = false) where T : VolumeComponent => null;
    }
    public sealed class Volume : MonoBehaviour
    {
        public bool isGlobal;
        public VolumeProfile sharedProfile;
    }
}

namespace UnityEngine.Rendering.Universal
{
    public abstract class ScriptableRendererFeature : ScriptableObject { public void SetActive(bool active) { } }
    public class ScriptableRendererData : ScriptableObject { public List<ScriptableRendererFeature> rendererFeatures => null; }
    public class UniversalRendererData : ScriptableRendererData { }
    public class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        public float shadowDistance, renderScale;
        public int shadowCascadeCount, msaaSampleCount;
        public bool supportsCameraDepthTexture, supportsHDR;
        protected override RenderPipeline CreatePipeline() => null;
    }
    public enum AntialiasingMode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntiAliasing }
    public enum AntialiasingQuality { Low, Medium, High }
    public sealed class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderPostProcessing;
        public AntialiasingMode antialiasing;
        public AntialiasingQuality antialiasingQuality;
    }
    public static class CameraExtensions { public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null; }
    public enum TonemappingMode { None, Neutral, ACES }
    public sealed class Tonemapping : VolumeComponent { public VolumeParameter<TonemappingMode> mode; }
    public sealed class ColorAdjustments : VolumeComponent { public VolumeParameter<float> postExposure, contrast, saturation; }
    public sealed class Bloom : VolumeComponent { public VolumeParameter<float> threshold, intensity; }
    public sealed class Vignette : VolumeComponent { public VolumeParameter<float> intensity; }
}
