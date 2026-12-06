using System.Linq;
using Godot;

namespace DisposableHeroes.World;

/// <summary>
/// Sun, sky and post-processing for a mission: the "realistic world" layer of the art direction.
/// Dynamic GI (SDFGI, so it survives destruction), volumetric fog for light shafts, AgX tonemapping,
/// SSAO/SSIL contact shading, gentle glow. Time of day is a preset per level.
/// --low-gfx turns the expensive parts off.
/// </summary>
public partial class LightingRig : Node3D
{
    public enum TimeOfDay { Morning, Noon, Dusk }

    [Export] public TimeOfDay Preset { get; set; } = TimeOfDay.Morning;

    /// <summary>Optional miniature/diorama look: blur far and near the focus band. Off by default.</summary>
    [Export] public bool TiltShift { get; set; }

    public DirectionalLight3D Sun { get; private set; } = null!;
    public WorldEnvironment Environment { get; private set; } = null!;

    public static bool LowGraphics => OS.GetCmdlineUserArgs().Contains("--low-gfx");

    public override void _Ready()
    {
        var (sunRot, sunColor, sunEnergy, skyTop, horizon, fogColor) = Preset switch
        {
            TimeOfDay.Noon => (new Vector3(-68f, -30f, 0f), new Color(1f, 0.97f, 0.9f), 1.35f,
                new Color(0.28f, 0.48f, 0.78f), new Color(0.72f, 0.78f, 0.74f), new Color(0.72f, 0.78f, 0.72f)),
            TimeOfDay.Dusk => (new Vector3(-16f, -60f, 0f), new Color(1f, 0.62f, 0.38f), 1.1f,
                new Color(0.22f, 0.26f, 0.45f), new Color(0.95f, 0.58f, 0.38f), new Color(0.75f, 0.52f, 0.42f)),
            _ => (new Vector3(-34f, -40f, 0f), new Color(1f, 0.86f, 0.68f), 1.25f,
                new Color(0.3f, 0.46f, 0.68f), new Color(0.86f, 0.8f, 0.68f), new Color(0.78f, 0.8f, 0.7f)),
        };

        Sun = new DirectionalLight3D
        {
            Name = "Sun",
            RotationDegrees = sunRot,
            LightColor = sunColor,
            LightEnergy = sunEnergy,
            ShadowEnabled = true,
            ShadowBlur = 1.2f,
            DirectionalShadowMaxDistance = 90f,
            LightAngularDistance = 0.8f, // soft-edged, more natural shadows
            LightVolumetricFogEnergy = 1.6f
        };
        AddChild(Sun);

        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = skyTop,
            SkyHorizonColor = horizon,
            GroundBottomColor = new Color(0.18f, 0.2f, 0.14f),
            GroundHorizonColor = horizon,
            SunAngleMax = 20f
        };

        bool low = LowGraphics;
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.6f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.2f,

            SsaoEnabled = true,
            SsaoRadius = 1.4f,
            SsaoIntensity = 2.2f,
            SsilEnabled = !low,
            SsilIntensity = 0.8f,

            SdfgiEnabled = !low,
            SdfgiUseOcclusion = true,
            SdfgiCascades = 4,
            SdfgiMinCellSize = 0.2f,
            SdfgiEnergy = 1.0f,

            GlowEnabled = true,
            GlowIntensity = 0.55f,
            GlowBloom = 0.05f,
            GlowHdrThreshold = 1.1f,

            // Distance haze only: the camera hovers ~28 m up, so haze that starts at the lens washes out
            // the whole battlefield. Humid air beyond 45 m, nothing nearer.
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogDepthBegin = 45f,
            FogDepthEnd = 170f,
            FogLightColor = fogColor,
            FogSkyAffect = 0.5f,

            // Volumetric fog: barely there in clear air, but it catches light shafts and explosion glow.
            VolumetricFogEnabled = !low,
            VolumetricFogDensity = 0.0022f,
            VolumetricFogAlbedo = fogColor,
            VolumetricFogLength = 80f,
            VolumetricFogAnisotropy = 0.5f,

            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.08f,
            AdjustmentContrast = 1.04f
        };

        Environment = new WorldEnvironment { Name = "Environment", Environment = env };
        if (TiltShift)
        {
            Environment.CameraAttributes = new CameraAttributesPractical
            {
                DofBlurFarEnabled = true,
                DofBlurFarDistance = 34f,
                DofBlurFarTransition = 10f,
                DofBlurNearEnabled = true,
                DofBlurNearDistance = 16f,
                DofBlurNearTransition = 6f,
                DofBlurAmount = 0.08f
            };
        }
        AddChild(Environment);
    }
}
