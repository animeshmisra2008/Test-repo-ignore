using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Strike3D
{
    /// <summary>Lighting, global post-processing and reflection setup.</summary>
    public static class PostFxAndEnvironment
    {
        public const float FogDensity = 0.0085f;

        public static void ConfigureEnvironment(Transform root)
        {
            // Cool dark industrial ambience; the physical lamps and key light do the rest.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogColor = new Color(0.035f, 0.055f, 0.085f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.15f, 0.2f, 0.3f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.11f, 0.15f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.035f, 0.045f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.85f;
            RenderSettings.reflectionBounces = 2;

            // Directional key light. The arena has an open truss ceiling so this light can
            // cast crisp architectural shadows across the floor.
            var keyGo = new GameObject("Key Light");
            keyGo.transform.SetParent(root, false);
            keyGo.transform.rotation = Quaternion.Euler(54f, -36f, 0f);
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.78f, 0.86f, 1f);
            key.intensity = 0.95f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.86f;
            key.shadowBias = 0.05f;
            key.shadowNormalBias = 0.45f;
            key.shadowNearPlane = 0.2f;

            // Subtle warm fill from the opposite side to keep unlit faces readable.
            var fillGo = new GameObject("Fill Light");
            fillGo.transform.SetParent(root, false);
            fillGo.transform.rotation = Quaternion.Euler(38f, 140f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.45f, 0.36f, 0.3f);
            fill.intensity = 0.22f;
            fill.shadows = LightShadows.None;

            // Real-time reflection probe rendered once after the arena has been built.
            var probeGo = new GameObject("Arena Reflection Probe");
            probeGo.transform.SetParent(root, false);
            Vector3 center = MapData.CellCenter(MapData.Cols / 2, MapData.Rows / 2, MapData.WallHeight * 0.5f);
            probeGo.transform.position = center;
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = new Vector3(MapData.Cols * MapData.Cell, MapData.WallHeight, MapData.Rows * MapData.Cell);
            probe.boxProjection = true;
            probe.blendDistance = 1.5f;
            probe.intensity = 0.85f;
            probe.cullingMask = ~(1 << 8 | 1 << 10);
            var runner = probeGo.AddComponent<ReflectionProbeRunner>();
            runner.probe = probe;
        }

        public static void ConfigureCamera(Camera cam, bool weaponOverlay)
        {
            cam.nearClipPlane = 0.04f;
            cam.farClipPlane = 140f;
            cam.fieldOfView = weaponOverlay ? 58f : 72f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.backgroundColor = new Color(0.012f, 0.018f, 0.03f);
            cam.clearFlags = weaponOverlay ? CameraClearFlags.Depth : CameraClearFlags.SolidColor;

            var data = cam.GetUniversalAdditionalCameraData();
            // URP applies post-processing for the whole camera stack through the base camera.
            data.renderPostProcessing = !weaponOverlay;
            data.renderShadows = !weaponOverlay;
            data.requiresDepthTexture = !weaponOverlay;
            data.requiresColorTexture = false;
            data.dithering = true;
            data.stopNaN = true;
            data.antialiasing = weaponOverlay ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }

        public static void CreateGlobalVolume(Transform root)
        {
            var go = new GameObject("Global Post Processing");
            go.transform.SetParent(root, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Strike3D Post Profile";
            volume.sharedProfile = profile;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.85f));
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(65000f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.12f);
            color.contrast.Override(14f);
            color.saturation.Override(6f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.94f));

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);
            wb.tint.Override(0f);

            var vignette = profile.Add<Vignette>(true);
            vignette.color.Override(Color.black);
            vignette.center.Override(new Vector2(0.5f, 0.5f));
            vignette.intensity.Override(0.27f);
            vignette.smoothness.Override(0.42f);
            vignette.rounded.Override(false);

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.intensity.Override(0.18f);
            grain.response.Override(0.8f);

            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.07f);
        }
    }

    /// <summary>Renders the reflection probe a couple of frames after the scene is built.</summary>
    public class ReflectionProbeRunner : MonoBehaviour
    {
        public ReflectionProbe probe;
        int frames;

        void Update()
        {
            if (probe == null) return;
            frames++;
            if (frames == 3 || frames == 30)
                probe.RenderProbe();
        }
    }
}
