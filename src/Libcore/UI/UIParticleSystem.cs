/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/

using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UIParticleSystem : UIObject
{
    public static readonly string[] Random2DShapeTypes =
    [
        "Circle",
        "Triangle",
        "Rectangle",
        "RoundRect",
        "Ellipse"
    ];

    public static readonly string[] Random3DShapeTypes =
    [
        "Sphere",
        "Cylinder",
        "Cone",
        "Cube",
        "Cuboid",
        "Teapot"
    ];

    public static readonly string[] BuiltInShapeTypes =
    [
        "Random",
        "Random2D",
        "Random3D",
        "Circle",
        "Triangle",
        "Rectangle",
        "RoundRect",
        "Ellipse",
        "Sphere",
        "Cylinder",
        "Cone",
        "Cube",
        "Cuboid",
        "Teapot"
    ];

    public static readonly string[] TextureStyles =
    [
        string.Empty,
        "Solid",
        "Wireframe",
        "Shaded",
        "Gradient"
    ];

    public static IReadOnlyList<string> ResolveRandomShapeTypes(string particleSubtype)
    {
        string normalized = NormalizeShapeToken(particleSubtype);
        return normalized switch
        {
            "random2d" => Random2DShapeTypes,
            "random3d" => Random3DShapeTypes,
            "random" => BuiltInShapeTypes.Skip(3).ToArray(),
            _ => []
        };
    }

    public static bool IsKnownShapeSubtype(string subtype)
    {
        string normalized = NormalizeShapeToken(subtype);
        return normalized is "circle" or "ellipse" or "sphere" or "triangle" or
            "roundrect" or "roundrectangle" or "rectangle" or "rect" or "square" or
            "cylinder" or "cone" or "cube" or "cuboid" or "teapot" or
            "random" or "random2d" or "random3d";
    }

    public static bool IsTextureStyle(string textureStyle)
    {
        string normalized = NormalizeTextureStyle(textureStyle);
        return normalized is "solid" or "wireframe" or "shaded" or "gradient";
    }

    public static string NormalizeTextureStyle(string value)
        => NormalizeShapeToken(value);

    public readonly List<ParticleSystemMcAllisterParticle> Particles = [];
    private ParticleSystemMcAllisterRuntime? _runtime;
    private string _lastResolvedParticleImageKey = string.Empty;

    public string ParticleType = string.Empty;
    public string ParticleSubtype = string.Empty;
    public UIShapeTypeList ShapeTypes = new();
    public TextureContentKind TextureContentKind;
    public string TextureSubtype = string.Empty;
    public string ParticleTextureStyle = string.Empty;
    public TextureAsset TextureAsset = new();
    public float Lifetime;
    public float SizeVariance = 1.0f;
    public KHPoint TranslationSpeed;
    public float TranslationSpeedZ;
    public KHPoint SpeedVariance;
    public float SpeedVarianceZ;
    public KHPoint RotSpeedVariance;
    public float RotSpeedVarianceZ;
    public bool AllowFlatRandomRotation;
    public KHPoint PositionVariance;
    public float PositionVarianceZ;
    public KHPoint Gravity;
    public float GravityZ;
    public KHColor ColorVariance = KHColor.Transparent;
    public bool EmitSingleParticle = true;
    public int ParticleCount;
    public float EmissionRate;
    public float EmissionInterval;
    public float EmissionDelay;
    public List<ParticleBouncePlane> BouncePlanes = [];

    public string ResolvedParticleImagePath = string.Empty;
    public UIParticleSystem CreateRuntimeClone(
        UiAssetResolutionContext context,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIParticleSystem particleSystem = new UIParticleSystem
        {
            ParticleType = ParticleType,
            ParticleSubtype = ParticleSubtype,
            ShapeTypes = ShapeTypes.Clone(),
            TextureContentKind = TextureContentKind,
            TextureSubtype = TextureSubtype,
            ParticleTextureStyle = ParticleTextureStyle,
            TextureAsset = TextureAsset.Clone(),
            Lifetime = Lifetime,
            SizeVariance = SizeVariance,
            TranslationSpeed = TranslationSpeed,
            TranslationSpeedZ = TranslationSpeedZ,
            SpeedVariance = SpeedVariance,
            SpeedVarianceZ = SpeedVarianceZ,
            RotSpeedVariance = RotSpeedVariance,
            RotSpeedVarianceZ = RotSpeedVarianceZ,
            AllowFlatRandomRotation = AllowFlatRandomRotation,
            PositionVariance = PositionVariance,
            PositionVarianceZ = PositionVarianceZ,
            Gravity = Gravity,
            GravityZ = GravityZ,
            ColorVariance = ColorVariance,
            EmitSingleParticle = EmitSingleParticle,
            ParticleCount = ParticleCount,
            EmissionRate = EmissionRate,
            EmissionInterval = EmissionInterval,
            EmissionDelay = EmissionDelay
        };

        foreach (ParticleBouncePlane bouncePlane in BouncePlanes)
        {
            particleSystem.BouncePlanes.Add(new ParticleBouncePlane
            {
                Friction = bouncePlane.Friction,
                Resilience = bouncePlane.Resilience,
                Cutoff = bouncePlane.Cutoff,
                Point = bouncePlane.Point,
                PointZ = bouncePlane.PointZ,
                Normal = bouncePlane.Normal,
                NormalZ = bouncePlane.NormalZ
            });
        }

        particleSystem.CopySharedPropertiesFrom(this);
        particleSystem.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        UpdateRuntimeState(context, frameTicks, particleSystem);
        particleSystem.CopyRuntimeStateFrom(this);
        return particleSystem;
    }

    public void UpdateRuntimeState(UiAssetResolutionContext context, long frameTicks, UIParticleSystem? emitterState = null)
    {
        string resolutionKey = BuildParticleImageResolutionKey(context);
        if (Dirty || !string.Equals(_lastResolvedParticleImageKey, resolutionKey, StringComparison.Ordinal))
        {
            string? resolvedPath = ResolveParticleImagePath(context);
            ResolvedParticleImagePath = resolvedPath ?? string.Empty;
            _lastResolvedParticleImageKey = resolutionKey;
        }

        int seed = string.GetHashCode(
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{Name}|{Rect.X:0.###}|{Rect.Y:0.###}|{Rect.Width:0.###}|{Rect.Height:0.###}|{ParticleType}|{ParticleSubtype}|{ShapeTypes.ToMultilineText()}"),
            StringComparison.Ordinal);

        _runtime ??= new ParticleSystemMcAllisterRuntime(seed);
        Particles.Clear();
        Particles.AddRange(_runtime.Update(emitterState ?? this, frameTicks));
    }

    public void CopyRuntimeStateFrom(UIParticleSystem source)
    {
        ResolvedParticleImagePath = source.ResolvedParticleImagePath;
        _lastResolvedParticleImageKey = source._lastResolvedParticleImageKey;
        Particles.Clear();
        foreach (ParticleSystemMcAllisterParticle particle in source.Particles)
        {
            Particles.Add(new ParticleSystemMcAllisterParticle
            {
                Position = particle.Position,
                PositionZ = particle.PositionZ,
                Velocity = particle.Velocity,
                VelocityZ = particle.VelocityZ,
                Width = particle.Width,
                Height = particle.Height,
                Depth = particle.Depth,
                AgeSeconds = particle.AgeSeconds,
                Opacity = particle.Opacity,
                RotationDegrees = particle.RotationDegrees,
                RotationVelocityDegrees = particle.RotationVelocityDegrees,
                RotationDegreesX = particle.RotationDegreesX,
                RotationDegreesY = particle.RotationDegreesY,
                RotationDegreesZ = particle.RotationDegreesZ,
                RotationVelocityDegreesX = particle.RotationVelocityDegreesX,
                RotationVelocityDegreesY = particle.RotationVelocityDegreesY,
                RotationVelocityDegreesZ = particle.RotationVelocityDegreesZ,
                Color = particle.Color,
                ShapeSubtype = particle.ShapeSubtype,
                TextureType = particle.TextureType
            });
        }
    }

    public string? ResolveParticleImagePath(UiAssetResolutionContext context)
    {
        string? resolvedPath = UiAssetResolver.ResolveParticleImagePath(this, context);
        TextureAsset.ResolvedFileName = resolvedPath ?? string.Empty;
        Dirty = false;
        return resolvedPath;
    }

    private string BuildParticleImageResolutionKey(UiAssetResolutionContext context)
    {
        string selectedRomName = UiAssetResolver.ResolveSelectedRomName(this, context);
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{ParticleType}|{ParticleSubtype}|{ShapeTypes.ToMultilineText()}|{TextureContentKind}|{TextureSubtype}|{ParticleTextureStyle}|{context.CurrentEmulatorFileName}|{context.CurrentCategoryFileName}|{selectedRomName}|{TextureAsset.FixedFileName}|{FixedFileName}");
    }

    public static string NormalizeShapeToken(string value)
        => new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();
}



