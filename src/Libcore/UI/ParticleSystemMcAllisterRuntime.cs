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

namespace Khameleon.LibCore.UI;

public sealed class ParticleSystemMcAllisterRuntime
{
    private readonly List<ParticleSystemMcAllisterParticle> _particles;
    private readonly Random _random;
    private long _lastFrameTicks;
    private float _emissionAccumulator;
    private bool _initialized;

    public ParticleSystemMcAllisterRuntime(int seed)
    {
        _particles = new List<ParticleSystemMcAllisterParticle>();
        _random = new Random(seed);
    }

    public IReadOnlyList<ParticleSystemMcAllisterParticle> Update(UIParticleSystem particleSystem, long frameTicks)
    {
        if (!_initialized)
        {
            _lastFrameTicks = frameTicks;
            _initialized = true;
            return _particles;
        }

        long previousFrameTicks = _lastFrameTicks;
        long elapsedTicks = Math.Max(0L, frameTicks - previousFrameTicks);
        _lastFrameTicks = frameTicks;
        float deltaSeconds = Math.Clamp(elapsedTicks / 1000.0f, 0.0f, 0.1f);
        if (deltaSeconds <= 0.0f)
        {
            return _particles;
        }

        EmitParticles(particleSystem, deltaSeconds, previousFrameTicks, frameTicks);
        UpdateParticles(particleSystem, deltaSeconds);
        SortParticles();
        return _particles;
    }

    private void EmitParticles(UIParticleSystem particleSystem, float deltaSeconds, long previousFrameTicks, long frameTicks)
    {
        int maxParticles = Math.Max(1, particleSystem.ParticleCount);
        if (_particles.Count >= maxParticles)
        {
            return;
        }

        if (particleSystem.EmissionInterval > 0.0f)
        {
            EmitFixedIntervalParticle(particleSystem, previousFrameTicks, frameTicks, maxParticles);
            return;
        }

        if (particleSystem.EmissionRate <= 0.0f)
        {
            return;
        }

        _emissionAccumulator += particleSystem.EmissionRate * deltaSeconds;
        int particlesToEmit = 0;
        if (particleSystem.EmitSingleParticle)
        {
            if (_emissionAccumulator >= 1.0f)
            {
                particlesToEmit = 1;
                _emissionAccumulator -= 1.0f;
            }
        }
        else
        {
            particlesToEmit = (int)Math.Floor(_emissionAccumulator);
            _emissionAccumulator -= particlesToEmit;
        }

        particlesToEmit = Math.Min(particlesToEmit, maxParticles - _particles.Count);
        for (int index = 0; index < particlesToEmit; index++)
        {
            _particles.Add(CreateParticle(particleSystem));
        }
    }

    private void EmitFixedIntervalParticle(UIParticleSystem particleSystem, long previousFrameTicks, long frameTicks, int maxParticles)
    {
        float interval = Math.Max(0.001f, particleSystem.EmissionInterval);
        float delay = Math.Max(0.0f, particleSystem.EmissionDelay);
        float previousSeconds = previousFrameTicks / 1000.0f;
        float currentSeconds = frameTicks / 1000.0f;
        if (currentSeconds < delay)
        {
            return;
        }

        int previousEmissionIndex = previousSeconds < delay
            ? -1
            : (int)MathF.Floor((previousSeconds - delay) / interval);
        int currentEmissionIndex = (int)MathF.Floor((currentSeconds - delay) / interval);
        if (currentEmissionIndex <= previousEmissionIndex)
        {
            return;
        }

        int emissionsToCreate = Math.Min(currentEmissionIndex - previousEmissionIndex, maxParticles - _particles.Count);
        for (int index = 0; index < emissionsToCreate; index++)
        {
            _particles.Add(CreateParticle(particleSystem));
        }
    }

    private ParticleSystemMcAllisterParticle CreateParticle(UIParticleSystem particleSystem)
    {
        float baseWidth = Math.Max(6.0f, particleSystem.Rect.Width * 0.12f);
        float baseHeight = Math.Max(6.0f, particleSystem.Rect.Height * 0.12f);
        float sizeScale = NextVarianceMultiplier(particleSystem.SizeVariance);
        float emitterCenterX = particleSystem.Rect.X + (particleSystem.Rect.Width / 2.0f);
        float emitterCenterY = particleSystem.Rect.Y + (particleSystem.Rect.Height / 2.0f);
        float rotationDegreesX = NextSignedValue(180.0f);
        float rotationDegreesY = NextSignedValue(180.0f);
        float rotationDegreesZ = NextSignedValue(180.0f);
        float rotationVelocityDegreesX = NextSignedValue(Math.Abs(particleSystem.RotSpeedVariance.X));
        float rotationVelocityDegreesY = NextSignedValue(Math.Abs(particleSystem.RotSpeedVariance.Y));
        float rotationVelocityVarianceZ = Math.Abs(particleSystem.RotSpeedVarianceZ);
        if (rotationVelocityVarianceZ <= 0.0f)
        {
            rotationVelocityVarianceZ = Math.Max(
                Math.Abs(particleSystem.RotSpeedVariance.X),
                Math.Abs(particleSystem.RotSpeedVariance.Y));
        }

        float rotationVelocityDegreesZ = NextSignedValue(rotationVelocityVarianceZ);
        string shapeSubtype = ResolveParticleShapeSubtype(particleSystem);
        string textureType = ResolveParticleTextureType(
            particleSystem.TextureContentKind,
            particleSystem.ParticleSubtype,
            shapeSubtype,
            particleSystem.ParticleTextureStyle);
        if (!particleSystem.AllowFlatRandomRotation && IsFlatShapeSubtype(shapeSubtype))
        {
            rotationDegreesX = 0.0f;
            rotationDegreesY = 0.0f;
            rotationVelocityDegreesX = 0.0f;
            rotationVelocityDegreesY = 0.0f;
        }

        float particleWidth = baseWidth * sizeScale;
        float particleHeight = baseHeight * sizeScale;
        float particleDepth = Math.Max(1.0f, Math.Min(baseWidth, baseHeight) * sizeScale);
        string normalizedShapeSubtype = NormalizeToken(shapeSubtype);
        if (normalizedShapeSubtype == "cube")
        {
            float sideLength = Math.Max(1.0f, Math.Min(particleWidth, Math.Min(particleHeight, particleDepth)));
            particleWidth = sideLength;
            particleHeight = sideLength;
            particleDepth = sideLength;
        }
        else if (normalizedShapeSubtype == "cuboid")
        {
            particleWidth *= 1.18f + NextSignedValue(0.18f);
            particleHeight *= 0.82f + NextSignedValue(0.12f);
            particleDepth *= 0.58f + NextSignedValue(0.10f);
            particleWidth = Math.Max(1.0f, particleWidth);
            particleHeight = Math.Max(1.0f, particleHeight);
            particleDepth = Math.Max(1.0f, particleDepth);
        }

        ParticleSystemMcAllisterParticle particle = new ParticleSystemMcAllisterParticle
        {
            Position = new KHPoint(
                emitterCenterX + NextSignedValue(particleSystem.PositionVariance.X),
                emitterCenterY + NextSignedValue(particleSystem.PositionVariance.Y)),
            PositionZ = NextSignedValue(particleSystem.PositionVarianceZ),
            Velocity = new KHPoint(
                particleSystem.TranslationSpeed.X + NextSignedValue(particleSystem.SpeedVariance.X),
                particleSystem.TranslationSpeed.Y + NextSignedValue(particleSystem.SpeedVariance.Y)),
            VelocityZ = particleSystem.TranslationSpeedZ + NextSignedValue(particleSystem.SpeedVarianceZ),
            Width = particleWidth,
            Height = particleHeight,
            Depth = particleDepth,
            RotationDegrees = rotationDegreesZ,
            RotationVelocityDegrees = rotationVelocityDegreesZ,
            RotationDegreesX = rotationDegreesX,
            RotationDegreesY = rotationDegreesY,
            RotationDegreesZ = rotationDegreesZ,
            RotationVelocityDegreesX = rotationVelocityDegreesX,
            RotationVelocityDegreesY = rotationVelocityDegreesY,
            RotationVelocityDegreesZ = rotationVelocityDegreesZ,
            Color = BuildParticleColor(particleSystem),
            ShapeSubtype = shapeSubtype,
            TextureType = textureType,
            Opacity = 1.0f
        };

        return particle;
    }

    private static bool IsFlatShapeSubtype(string particleSubtype)
    {
        string subtype = NormalizeToken(particleSubtype);
        return subtype is "circle" or "ellipse" or "triangle" or
            "rectangle" or "rect" or "square" or "roundrect" or "roundrectangle";
    }

    private string ResolveParticleShapeSubtype(UIParticleSystem particleSystem)
    {
        if (particleSystem.ShapeTypes.HasItems)
        {
            return particleSystem.ShapeTypes.Pick(_random);
        }

        string particleSubtype = particleSystem.ParticleSubtype;
        IReadOnlyList<string> subtypes = UIParticleSystem.ResolveRandomShapeTypes(particleSubtype);

        if (subtypes.Count == 0)
        {
            return particleSubtype;
        }

        return subtypes[_random.Next(subtypes.Count)];
    }

    private string ResolveParticleTextureType(
        TextureContentKind textureContentKind,
        string particleSubtype,
        string shapeSubtype,
        string configuredTextureStyle)
    {
        string normalizedConfiguredStyle = UIParticleSystem.NormalizeTextureStyle(configuredTextureStyle);
        if (UIParticleSystem.IsTextureStyle(normalizedConfiguredStyle))
        {
            return normalizedConfiguredStyle;
        }

        string normalizedSubtype = NormalizeToken(shapeSubtype);
        if (normalizedSubtype is "cube" or "cuboid")
        {
            ReadOnlySpan<string> boxTextureTypes =
            [
                "solid",
                "wireframe",
                "shaded"
            ];
            return boxTextureTypes[_random.Next(boxTextureTypes.Length)];
        }

        string normalizedParticleSubtype = NormalizeToken(particleSubtype);
        bool isRandomSubtype = normalizedParticleSubtype is "random" or "random2d" or "random3d";
        if (!isRandomSubtype)
        {
            return textureContentKind == TextureContentKind.Gradient ? "gradient" : "solid";
        }

        ReadOnlySpan<string> textureTypes =
        [
            "solid",
            "wireframe",
            "shaded",
            "gradient"
        ];
        return textureTypes[_random.Next(textureTypes.Length)];
    }

    private void UpdateParticles(UIParticleSystem particleSystem, float deltaSeconds)
    {
        for (int index = _particles.Count - 1; index >= 0; index--)
        {
            ParticleSystemMcAllisterParticle particle = _particles[index];
            particle.AgeSeconds += deltaSeconds;

            if (particleSystem.Lifetime > 0.0f && particle.AgeSeconds > particleSystem.Lifetime)
            {
                _particles.RemoveAt(index);
                continue;
            }

            particle.Velocity = new KHPoint(
                particle.Velocity.X + (particleSystem.Gravity.X * deltaSeconds),
                particle.Velocity.Y + (particleSystem.Gravity.Y * deltaSeconds));
            particle.VelocityZ += particleSystem.GravityZ * deltaSeconds;

            particle.Position = new KHPoint(
                particle.Position.X + (particle.Velocity.X * deltaSeconds),
                particle.Position.Y + (particle.Velocity.Y * deltaSeconds));
            particle.PositionZ += particle.VelocityZ * deltaSeconds;
            particle.RotationDegreesX += particle.RotationVelocityDegreesX * deltaSeconds;
            particle.RotationDegreesY += particle.RotationVelocityDegreesY * deltaSeconds;
            particle.RotationDegreesZ += particle.RotationVelocityDegreesZ * deltaSeconds;
            particle.RotationDegrees = particle.RotationDegreesZ;
            particle.RotationVelocityDegrees = particle.RotationVelocityDegreesZ;

            ApplyBouncePlanes(particleSystem, particle);
            UpdateOpacity(particleSystem, particle);
        }
    }

    private void ApplyBouncePlanes(UIParticleSystem particleSystem, ParticleSystemMcAllisterParticle particle)
    {
        foreach (ParticleBouncePlane bouncePlane in particleSystem.BouncePlanes)
        {
            KHPoint normalizedNormal = Normalize(bouncePlane.Normal, bouncePlane.NormalZ);
            if (normalizedNormal.IsEmpty())
            {
                continue;
            }

            float distance = ((particle.Position.X - bouncePlane.Point.X) * normalizedNormal.X) +
                ((particle.Position.Y - bouncePlane.Point.Y) * normalizedNormal.Y);
            if (distance >= 0.0f)
            {
                continue;
            }

            float velocityAlongNormal = (particle.Velocity.X * normalizedNormal.X) +
                (particle.Velocity.Y * normalizedNormal.Y);
            if (Math.Abs(velocityAlongNormal) < bouncePlane.Cutoff)
            {
                continue;
            }

            particle.Position = new KHPoint(
                particle.Position.X - (distance * normalizedNormal.X),
                particle.Position.Y - (distance * normalizedNormal.Y));

            KHPoint tangentialVelocity = new KHPoint(
                particle.Velocity.X - (velocityAlongNormal * normalizedNormal.X),
                particle.Velocity.Y - (velocityAlongNormal * normalizedNormal.Y));

            float reflectedNormalSpeed = -velocityAlongNormal * bouncePlane.Resilience;
            float frictionScale = Math.Clamp(1.0f - bouncePlane.Friction, 0.0f, 1.0f);

            particle.Velocity = new KHPoint(
                (tangentialVelocity.X * frictionScale) + (reflectedNormalSpeed * normalizedNormal.X),
                (tangentialVelocity.Y * frictionScale) + (reflectedNormalSpeed * normalizedNormal.Y));
        }
    }

    private static KHPoint Normalize(KHPoint normal, float normalZ)
    {
        float length = MathF.Sqrt((normal.X * normal.X) + (normal.Y * normal.Y) + (normalZ * normalZ));
        if (length <= 0.0001f)
        {
            return KHPoint.Empty;
        }

        return new KHPoint(normal.X / length, normal.Y / length);
    }

    private static void UpdateOpacity(UIParticleSystem particleSystem, ParticleSystemMcAllisterParticle particle)
    {
        if (particleSystem.Lifetime <= 0.0f)
        {
            particle.Opacity = 1.0f;
            return;
        }

        float normalizedAge = Math.Clamp(particle.AgeSeconds / particleSystem.Lifetime, 0.0f, 1.0f);
        particle.Opacity = 1.0f - normalizedAge;
    }

    private void SortParticles()
    {
        _particles.Sort(static (left, right) => right.PositionZ.CompareTo(left.PositionZ));
    }

    private float NextSignedValue(float range)
    {
        if (range <= 0.0f)
        {
            return 0.0f;
        }

        return ((float)_random.NextDouble() * 2.0f * range) - range;
    }

    private float NextVarianceMultiplier(float variance)
    {
        if (variance <= 0.0f)
        {
            return 1.0f;
        }

        if (variance == 1.0f)
        {
            return 1.0f;
        }

        float low = Math.Min(variance, 1.0f / variance);
        float high = Math.Max(variance, 1.0f / variance);
        return low + ((float)_random.NextDouble() * (high - low));
    }

    private KHColor BuildParticleColor(UIParticleSystem particleSystem)
    {
        KHColor baseColor = particleSystem.Color.A == 0 ? KHColor.White : particleSystem.Color;
        int red = ClampColor(baseColor.R + NextSignedByte(particleSystem.ColorVariance.R));
        int green = ClampColor(baseColor.G + NextSignedByte(particleSystem.ColorVariance.G));
        int blue = ClampColor(baseColor.B + NextSignedByte(particleSystem.ColorVariance.B));
        int alpha = baseColor.A == 0 ? 255 : ClampColor(baseColor.A + NextSignedByte(particleSystem.ColorVariance.A));
        return KHColor.FromArgb(alpha, red, green, blue);
    }

    private int NextSignedByte(int range)
    {
        if (range <= 0)
        {
            return 0;
        }

        return _random.Next(-range, range + 1);
    }

    private static int ClampColor(int value)
    {
        return Math.Clamp(value, 0, 255);
    }

    private static string NormalizeToken(string value)
        => new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();
}


