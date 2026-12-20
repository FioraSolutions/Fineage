using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Weapon rangesample aura (+4..+20), c_u000..c_u008 wispy flame/energy ribbon emitter (+7+),
/// and armor emission, driven by <see cref="EnchantGlow"/> placement + retail Env.int level tables.
/// </summary>
public sealed class ItemEnchantGlowView : MonoBehaviour
{
    public const string ChildName = "enchant_glow";
    public const string ParticlesChildName = "enchant_particles";
    public const string SparksChildName = "enchant_sparks";
    const string ShaderName = "L2/Effects/EnchantGlow";
    const string ParticleShaderName = "L2/Effects/EnchantGlowParticle";
    const string FallbackParticleShaderName = "Universal Render Pipeline/Particles/Unlit";
    const string OfficialMeshPath = "Data/Animations/LineageWeapons/rangesample";
    const string GlowTexturePath = "Data/SysTextures/LineageEffectsTextures/fx_m_t0063";
    /// <summary>Retail c_u000..c_u008 SpriteEmitter texture: 4x1 vertical wispy flame sheet (DXT1, black = transparent).</summary>
    const string WispTexturePath = "Data/SysTextures/LineageEffectsTextures/fx_m_t0144";
    public const int WispTilesX = 4;
    public const int WispTilesY = 1;

    static Mesh _proceduralMesh;
    static Material _sharedMaterial;
    static Material _sharedParticleMaterial;
    static Material _sharedSparkMaterial;
    static Texture2D _wispTexture;
    static Texture2D _sparkTexture;
    static bool _officialMeshTried;
    static bool _proceduralStandInLogged;
    static Mesh _officialMesh;

    Renderer[] _armorRenderers;
    MaterialPropertyBlock _block;
    MaterialPropertyBlock _particleBlock;
    MaterialPropertyBlock _sparkBlock;
    GameObject _weaponChild;
    MeshRenderer _weaponRenderer;
    Material _weaponGlowMaterial;
    GameObject _particleChild;
    ParticleSystem _particleSystem;
    GameObject _sparkChild;
    ParticleSystem _sparkSystem;
    bool _armorMode;

    public void ApplyWeapon(EnchantGlowPlacement placement, int enchantLevel)
    {
        _armorMode = false;
        if (!placement.Present || !EnchantGlow.TryStyle(EnchantGlow.KindWeapon, enchantLevel, out EnchantGlowStyle style))
        {
            SetWeaponVisible(false);
            return;
        }

        Material shared = SharedMaterial();
        if (shared == null)
        {
            SetWeaponVisible(false);
            return;
        }

        EnsureWeaponChild(placement, out Vector3 lengthAxis, out Quaternion align, out Vector3 glowLocalPos, out Vector3 glowLocalScale);
        if (_weaponRenderer == null)
            return;

        Material mat = EnsureWeaponGlowMaterial();
        if (mat == null)
        {
            SetWeaponVisible(false);
            return;
        }

        if (_weaponRenderer.sharedMaterial != mat)
            _weaponRenderer.sharedMaterial = mat;
        ApplyStyle(mat, style);
        SetWeaponVisible(true);

        if (enchantLevel >= EnchantGlow.EnchantEffectShow)
        {
            UpdateWeaponParticles(placement, style, enchantLevel, lengthAxis, align, glowLocalPos, glowLocalScale);
            UpdateWeaponSparks(placement, style, enchantLevel, lengthAxis, align, glowLocalPos, glowLocalScale);
        }
        else
        {
            SetParticlesVisible(false);
        }
    }

    public void ApplyArmor(int enchantLevel)
    {
        _armorMode = true;
        HideWeaponChild();
        if (!EnchantGlow.TryStyle(EnchantGlow.KindArmor, enchantLevel, out EnchantGlowStyle style))
        {
            ClearArmorEmission();
            return;
        }

        if (_armorRenderers == null)
            _armorRenderers = GetComponentsInChildren<Renderer>(true);

        if (_block == null)
            _block = new MaterialPropertyBlock();

        Color emission = new Color(style.R, style.G, style.B, 1f) * style.Intensity;
        for (int i = 0; i < _armorRenderers.Length; i++)
        {
            Renderer renderer = _armorRenderers[i];
            if (renderer == null || renderer.GetComponentInParent<ItemEnchantGlowView>() != this)
                continue;
            if (renderer.transform.name == ChildName || renderer.transform.name == ParticlesChildName || renderer.transform.name == SparksChildName)
                continue;
            renderer.GetPropertyBlock(_block);
            _block.SetColor("_EmissionColor", emission);
            renderer.SetPropertyBlock(_block);
        }
    }

    public void Clear()
    {
        SetWeaponVisible(false);
        ClearArmorEmission();
    }

    void OnDisable()
    {
        Clear();
    }

    void OnDestroy()
    {
        DestroyWeaponGlowMaterial();
    }

    void EnsureWeaponChild(
        EnchantGlowPlacement placement,
        out Vector3 lengthAxis,
        out Quaternion align,
        out Vector3 glowLocalPos,
        out Vector3 glowLocalScale)
    {
        if (_weaponChild == null)
        {
            Transform existing = transform.Find(ChildName);
            _weaponChild = existing != null ? existing.gameObject : new GameObject(ChildName);
            _weaponChild.transform.SetParent(transform, false);
        }

        Mesh mesh = ResolveMesh(placement.Mesh);
        MeshFilter filter = _weaponChild.GetComponent<MeshFilter>();
        if (filter == null)
            filter = _weaponChild.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        _weaponRenderer = _weaponChild.GetComponent<MeshRenderer>();
        if (_weaponRenderer == null)
            _weaponRenderer = _weaponChild.AddComponent<MeshRenderer>();
        _weaponRenderer.shadowCastingMode = ShadowCastingMode.Off;
        _weaponRenderer.receiveShadows = false;

        EnchantGlow.MeasureGlowMesh(mesh, out float meshLengthM, out float meshMinAlong);
        EnchantGlow.ComputeWeaponLocalTransform(
            placement,
            meshLengthM,
            meshMinAlong,
            out float px,
            out float py,
            out float pz,
            out float sx,
            out float sy,
            out float sz);

        Transform glow = _weaponChild.transform;
        if (EnchantGlow.TryGetWeaponBladeAxes(transform, out lengthAxis, out Vector3 widthAxis, out Vector3 thicknessAxis))
        {
            align = Quaternion.FromToRotation(Vector3.right, lengthAxis);
            glowLocalPos = lengthAxis * px + widthAxis * py + thicknessAxis * pz;
            glow.localRotation = align;
            glow.localPosition = glowLocalPos;
        }
        else
        {
            lengthAxis = Vector3.right;
            align = Quaternion.identity;
            glowLocalPos = new Vector3(px, py, pz);
            glow.localRotation = Quaternion.identity;
            glow.localPosition = glowLocalPos;
        }

        glowLocalScale = new Vector3(sx, sy, sz);
        glow.localScale = glowLocalScale;
    }

    void UpdateWeaponParticles(
        EnchantGlowPlacement placement,
        EnchantGlowStyle style,
        int enchantLevel,
        Vector3 lengthAxis,
        Quaternion align,
        Vector3 glowLocalPos,
        Vector3 glowLocalScale)
    {
        Material pMat = SharedParticleMaterial();
        if (pMat == null)
            return;

        if (_particleChild == null)
        {
            Transform existing = transform.Find(ParticlesChildName);
            _particleChild = existing != null ? existing.gameObject : new GameObject(ParticlesChildName);
            _particleChild.transform.SetParent(transform, false);
        }

        if (_particleSystem == null)
            _particleSystem = _particleChild.GetComponent<ParticleSystem>();
        if (_particleSystem == null)
        {
            _particleSystem = _particleChild.AddComponent<ParticleSystem>();
            ConfigureParticleSystemDefaults(_particleSystem, pMat);
        }

        bool spherical = EnchantGlow.IsSpherical(placement);
        bool centered = Mathf.Abs(placement.OffsetX) < 0.5f;

        EnchantGlow.ComputeParticleParams(enchantLevel, out float rate, out int maxParticles, out float peakAlpha, out float hdr);

        float nativeM = EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters;
        float bladeSpanM = Mathf.Clamp(glowLocalScale.x * nativeM * 0.65f, 0.08f, 0.58f);

        ParticleSystem.MainModule main = _particleSystem.main;
        ParticleSystem.EmissionModule emission = _particleSystem.emission;
        ParticleSystem.ShapeModule shape = _particleSystem.shape;
        ParticleSystem.ForceOverLifetimeModule force = _particleSystem.forceOverLifetime;
        ParticleSystemRenderer pr = _particleSystem.GetComponent<ParticleSystemRenderer>();

        main.startSize3D = true;

        if (spherical)
        {
            // c_u001 (fists) & c_u007 (maces/staves): compact wisps around the fist/head, no clumping into a white ball.
            _particleChild.transform.localPosition = glowLocalPos;
            _particleChild.transform.localRotation = Quaternion.identity;
            _particleChild.transform.localScale = Vector3.one;

            float radius = Mathf.Clamp(glowLocalScale.x * nativeM * 0.34f, 0.05f, 0.11f);
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.rotation = Vector3.zero;
            shape.radius = radius;
            shape.scale = Vector3.one;

            main.startLifetime = 1.4f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.095f);
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.038f, 0.057f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.050f, 0.078f);
            main.startSizeZ = 0.001f;

            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f;
            force.y = 0.09f;
            force.z = 0f;

            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.08f;
                pr.lengthScale = 0.95f;
                pr.cameraVelocityScale = 0f;
                pr.normalDirection = 0f;
            }
        }
        else if (centered)
        {
            // c_u003 / c_u008 (bows): wisps along centered bow limbs drifting gently outward/upward.
            _particleChild.transform.localPosition = glowLocalPos;
            _particleChild.transform.localRotation = align;
            _particleChild.transform.localScale = Vector3.one;

            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(bladeSpanM, 0.038f, 0.038f);

            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.038f, 0.057f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.076f, 0.114f);
            main.startSizeZ = 0.001f;

            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f;
            force.y = 0.09f;
            force.z = 0f;

            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.10f;
                pr.lengthScale = 1.05f;
                pr.cameraVelocityScale = 0f;
                pr.normalDirection = 0f;
            }
        }
        else
        {
            // c_u000 / c_u004 / c_u006 (swords, duals, 2H, daggers, spears):
            // Rotate Box shape by (0, 90, 0) so Unity Box's +Z emission normal points strictly along emitter local +X
            // (the weapon blade axis), matching force.x (local +X). Transverse spread is +-0.01905 m (1 UU) on Y/Z.
            _particleChild.transform.localPosition = glowLocalPos - lengthAxis * (bladeSpanM * 0.25f);
            _particleChild.transform.localRotation = align;
            _particleChild.transform.localScale = Vector3.one;

            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = new Vector3(0f, 90f, 0f);
            // In shape space before +90 deg Y rotation: Z maps to +X (blade length), X/Y are transverse cross-section.
            shape.scale = new Vector3(0.0381f, 0.0381f, bladeSpanM * 0.65f);

            // Retail c_u004 converted via 1 UU = 0.01905 m:
            // Lifetime = 2.0 s, StartVelocity.X = 4..16 UU/s, Acceleration.X = 9..12 UU/s^2, StartSize = 2.2..3.2 x 7..10 UU.
            main.startLifetime = 2.0f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.0762f, 0.3048f);
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.042f, 0.061f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.133f, 0.191f);
            main.startSizeZ = 0.001f;

            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.Local;
            force.x = 0.1905f; // 10 UU/s^2 (midpoint of c_u004 9..12 UU/s^2)
            force.y = 0f;
            force.z = 0f;

            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.12f;
                pr.lengthScale = 1.2f;
                pr.cameraVelocityScale = 0f;
                pr.normalDirection = 0f;
            }
        }

        main.maxParticles = maxParticles;
        emission.rateOverTime = rate;

        // Pure retail Env.int enchant color (NO white lerp!) with soft-additive HDR intensity per level.
        Color c1 = new Color(style.R, style.G, style.B, 1f);
        Color c2 = new Color(style.R2, style.G2, style.B2, 1f);

        ParticleSystem.ColorOverLifetimeModule col = _particleSystem.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(c1, 0f),
                new GradientColorKey(c1, 0.45f),
                new GradientColorKey(c2, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(peakAlpha, 0.24f),
                new GradientAlphaKey(peakAlpha * 0.85f, 0.64f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        if (pr != null)
        {
            if (_particleBlock == null)
                _particleBlock = new MaterialPropertyBlock();
            pr.GetPropertyBlock(_particleBlock);
            _particleBlock.SetFloat("_Intensity", hdr);
            pr.SetPropertyBlock(_particleBlock);
        }

        if (!_particleChild.activeSelf)
            _particleChild.SetActive(true);
        if (Application.isPlaying && !_particleSystem.isPlaying)
            _particleSystem.Play();
    }

    static void ConfigureParticleSystemDefaults(ParticleSystem ps, Material particleMat)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 2.0f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.0762f, 0.3048f);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.042f, 0.061f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.133f, 0.191f);
        main.startSizeZ = 0.001f;
        main.startColor = Color.white;
        main.maxParticles = 8;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 4f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.rotation = new Vector3(0f, 90f, 0f);
        shape.scale = new Vector3(0.0381f, 0.0381f, 0.22f);

        ParticleSystem.ForceOverLifetimeModule force = ps.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.Local;
        force.x = 0.1905f;
        force.y = 0f;
        force.z = 0f;

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        var curve = new AnimationCurve(
            new Keyframe(0f, 1.0f),
            new Keyframe(1f, 0.5f));
        sol.size = new ParticleSystem.MinMaxCurve(1f, curve);

        // c_u004: TextureUSubdivisions=4, TextureVSubdivisions=1, UseRandomSubdivision=true -> one random tile per particle.
        ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = WispTilesX;
        sheet.numTilesY = WispTilesY;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.cycleCount = 1;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.12f;
            pr.lengthScale = 1.2f;
            pr.cameraVelocityScale = 0f;
            pr.normalDirection = 0f;
            pr.sharedMaterial = particleMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }
    }

    void UpdateWeaponSparks(
        EnchantGlowPlacement placement,
        EnchantGlowStyle style,
        int enchantLevel,
        Vector3 lengthAxis,
        Quaternion align,
        Vector3 glowLocalPos,
        Vector3 glowLocalScale)
    {
        Material sMat = SharedSparkMaterial();
        if (sMat == null)
            return;

        if (_sparkChild == null)
        {
            Transform existing = transform.Find(SparksChildName);
            _sparkChild = existing != null ? existing.gameObject : new GameObject(SparksChildName);
            _sparkChild.transform.SetParent(transform, false);
        }

        if (_sparkSystem == null)
            _sparkSystem = _sparkChild.GetComponent<ParticleSystem>();
        if (_sparkSystem == null)
        {
            _sparkSystem = _sparkChild.AddComponent<ParticleSystem>();
            ConfigureSparkSystemDefaults(_sparkSystem, sMat);
        }

        bool spherical = EnchantGlow.IsSpherical(placement);
        bool centered = Mathf.Abs(placement.OffsetX) < 0.5f;
        EnchantGlow.ComputeParticleParams(enchantLevel, out float wispRate, out int wispMax, out float peakAlpha, out float hdr);

        float nativeM = EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters;
        float bladeSpanM = Mathf.Clamp(glowLocalScale.x * nativeM * 0.65f, 0.08f, 0.58f);

        ParticleSystem.MainModule main = _sparkSystem.main;
        ParticleSystem.EmissionModule emission = _sparkSystem.emission;
        ParticleSystem.ShapeModule shape = _sparkSystem.shape;
        ParticleSystem.ForceOverLifetimeModule force = _sparkSystem.forceOverLifetime;
        ParticleSystemRenderer pr = _sparkSystem.GetComponent<ParticleSystemRenderer>();

        if (spherical)
        {
            _sparkChild.transform.localPosition = glowLocalPos;
            _sparkChild.transform.localRotation = Quaternion.identity;
            _sparkChild.transform.localScale = Vector3.one;

            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.rotation = Vector3.zero;
            shape.radius = Mathf.Clamp(glowLocalScale.x * nativeM * 0.36f, 0.055f, 0.12f);
            shape.scale = Vector3.one;

            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f;
            force.y = 0.12f;
            force.z = 0f;
        }
        else if (centered)
        {
            _sparkChild.transform.localPosition = glowLocalPos;
            _sparkChild.transform.localRotation = align;
            _sparkChild.transform.localScale = Vector3.one;

            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(bladeSpanM, 0.045f, 0.045f);

            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f;
            force.y = 0.10f;
            force.z = 0f;
        }
        else
        {
            _sparkChild.transform.localPosition = glowLocalPos;
            _sparkChild.transform.localRotation = align;
            _sparkChild.transform.localScale = Vector3.one;

            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = new Vector3(0f, 90f, 0f);
            shape.scale = new Vector3(0.05f, 0.05f, bladeSpanM * 0.85f);

            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            force.space = ParticleSystemSimulationSpace.Local;
            force.x = 0.16f;
            force.y = 0.06f;
            force.z = 0f;
        }

        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.030f);
        main.maxParticles = Mathf.Clamp(wispMax + 4, 10, 22);
        emission.rateOverTime = Mathf.Clamp(wispRate * 1.15f, 3.5f, 10.5f);

        Color c1 = new Color(style.R, style.G, style.B, 1f);
        Color c2 = new Color(style.R2, style.G2, style.B2, 1f);
        Color tipTint = Color.Lerp(c1, Color.white, 0.30f);

        ParticleSystem.ColorOverLifetimeModule col = _sparkSystem.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(tipTint, 0f),
                new GradientColorKey(c1, 0.4f),
                new GradientColorKey(c2, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(Mathf.Clamp01(peakAlpha * 1.1f), 0.18f),
                new GradientAlphaKey(Mathf.Clamp01(peakAlpha * 0.8f), 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        if (pr != null)
        {
            if (_sparkBlock == null)
                _sparkBlock = new MaterialPropertyBlock();
            pr.GetPropertyBlock(_sparkBlock);
            _sparkBlock.SetFloat("_Intensity", hdr * 0.85f);
            pr.SetPropertyBlock(_sparkBlock);
        }

        if (!_sparkChild.activeSelf)
            _sparkChild.SetActive(true);
        if (Application.isPlaying && !_sparkSystem.isPlaying)
            _sparkSystem.Play();
    }

    static void ConfigureSparkSystemDefaults(ParticleSystem ps, Material sparkMat)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.030f);
        main.startColor = Color.white;
        main.maxParticles = 16;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 6f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;

        ParticleSystem.ForceOverLifetimeModule force = ps.forceOverLifetime;
        force.enabled = true;

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        var curve = new AnimationCurve(
            new Keyframe(0f, 0.4f),
            new Keyframe(0.25f, 1.0f),
            new Keyframe(1f, 0.0f));
        sol.size = new ParticleSystem.MinMaxCurve(1f, curve);

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = sparkMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }
    }

    static Material SharedSparkMaterial()
    {
        if (_sharedSparkMaterial != null)
            return _sharedSparkMaterial;

        Shader shader = Shader.Find(ParticleShaderName) ?? Shader.Find(FallbackParticleShaderName) ?? Shader.Find("Sprites/Default");
        if (shader == null)
            return null;

        _sharedSparkMaterial = new Material(shader) { name = "EnchantGlowSparks" };
        Texture2D spark = EnsureSparkTexture();
        if (_sharedSparkMaterial.HasProperty("_BaseMap"))
            _sharedSparkMaterial.SetTexture("_BaseMap", spark);
        else if (_sharedSparkMaterial.HasProperty("_MainTex"))
            _sharedSparkMaterial.SetTexture("_MainTex", spark);
        if (_sharedSparkMaterial.HasProperty("_TilesX"))
            _sharedSparkMaterial.SetFloat("_TilesX", 1f);
        if (_sharedSparkMaterial.HasProperty("_RotateTile90"))
            _sharedSparkMaterial.SetFloat("_RotateTile90", 0f);
        if (_sharedSparkMaterial.HasProperty("_Intensity"))
            _sharedSparkMaterial.SetFloat("_Intensity", 2.0f);
        return _sharedSparkMaterial;
    }

    static Texture2D EnsureSparkTexture()
    {
        if (_sparkTexture != null)
            return _sparkTexture;

        const int size = 32;
        _sparkTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "EnchantSparkProcedural",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float half = (size - 1) * 0.5f;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                float cross = Mathf.Clamp01(1f - Mathf.Abs(dx) * 4.5f) * Mathf.Clamp01(1f - Mathf.Abs(dy) * 1.4f)
                    + Mathf.Clamp01(1f - Mathf.Abs(dy) * 4.5f) * Mathf.Clamp01(1f - Mathf.Abs(dx) * 1.4f);
                float a = Mathf.Clamp01(core + cross * 0.35f * Mathf.Clamp01(1f - r));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        _sparkTexture.SetPixels(pixels);
        _sparkTexture.Apply(false, true);
        return _sparkTexture;
    }

    void SetWeaponVisible(bool visible)
    {
        if (_weaponChild != null)
            _weaponChild.SetActive(visible);
        if (!visible)
            SetParticlesVisible(false);
    }

    void SetParticlesVisible(bool visible)
    {
        if (_particleSystem != null && !visible)
            _particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (_particleChild != null)
            _particleChild.SetActive(visible);
        if (_sparkSystem != null && !visible)
            _sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (_sparkChild != null)
            _sparkChild.SetActive(visible);
    }

    void HideWeaponChild()
    {
        SetWeaponVisible(false);
    }

    void ClearArmorEmission()
    {
        if (_armorRenderers == null)
            return;
        if (_block == null)
            _block = new MaterialPropertyBlock();
        _block.Clear();
        for (int i = 0; i < _armorRenderers.Length; i++)
        {
            Renderer renderer = _armorRenderers[i];
            if (renderer != null)
                renderer.SetPropertyBlock(null);
        }
    }

    Material EnsureWeaponGlowMaterial()
    {
        if (_weaponGlowMaterial != null)
            return _weaponGlowMaterial;

        Material template = SharedMaterial();
        if (template == null)
            return null;

        _weaponGlowMaterial = new Material(template) { name = "EnchantGlow (instance)" };
        return _weaponGlowMaterial;
    }

    void DestroyWeaponGlowMaterial()
    {
        if (_weaponGlowMaterial == null)
            return;

        if (Application.isPlaying)
            Destroy(_weaponGlowMaterial);
        else
            DestroyImmediate(_weaponGlowMaterial);
        _weaponGlowMaterial = null;
    }

    static void ApplyStyle(Material mat, EnchantGlowStyle style)
    {
        if (mat == null)
            return;
        Color colorA = new Color(style.R, style.G, style.B, 1f);
        Color colorB = new Color(style.R2, style.G2, style.B2, 1f);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", colorA);
        if (mat.HasProperty("_ColorB"))
            mat.SetColor("_ColorB", colorB);
        if (mat.HasProperty("_Opacity"))
            mat.SetFloat("_Opacity", Mathf.Clamp01(style.Opacity));
        if (mat.HasProperty("_Intensity"))
            mat.SetFloat("_Intensity", style.Intensity);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", colorA);
    }

    static Material SharedMaterial()
    {
        if (_sharedMaterial != null)
            return _sharedMaterial;

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError(
                "[ItemEnchantGlowView] Shader not found: " + ShaderName +
                ". Import Assets/Resources/Data/Shaders/Effects/EnchantGlow.shader or add the shader to Always Included Shaders.");
            return null;
        }

        _sharedMaterial = new Material(shader);
        _sharedMaterial.name = "EnchantGlow";
        Texture2D glowTex = Resources.Load<Texture2D>(GlowTexturePath);
        if (glowTex == null)
        {
            Debug.LogError(
                "[ItemEnchantGlowView] Enchant glow texture missing at Resources/" + GlowTexturePath +
                ". Import LineageEffectsTextures.fx_m_t0063 from Interlude.");
        }
        else if (_sharedMaterial.HasProperty("_BaseMap"))
        {
            _sharedMaterial.SetTexture("_BaseMap", glowTex);
            _sharedMaterial.SetTextureScale("_BaseMap", new Vector2(1f, 2f));
        }

        return _sharedMaterial;
    }

    static Material SharedParticleMaterial()
    {
        if (_sharedParticleMaterial != null)
            return _sharedParticleMaterial;

        Shader shader = Shader.Find(ParticleShaderName);
        bool dedicated = shader != null;
        if (shader == null)
        {
            Debug.LogError(
                "[ItemEnchantGlowView] Shader not found: " + ParticleShaderName +
                ". Import Assets/Resources/Data/Shaders/Effects/EnchantGlowParticle.shader; falling back to URP Particles/Unlit.");
            shader = Shader.Find(FallbackParticleShaderName) ?? Shader.Find("Sprites/Default");
        }
        if (shader == null)
            return null;

        _sharedParticleMaterial = new Material(shader) { name = "EnchantGlowParticles" };

        // Retail fx_m_t0144 is 4x1 vertical DXT1 flame wisps with solid alpha and black background.
        Texture2D wisp = Resources.Load<Texture2D>(WispTexturePath);
        bool usingOfficial = wisp != null;
        if (wisp == null)
        {
            Debug.LogError(
                "[ItemEnchantGlowView] Enchant wisp texture missing at Resources/" + WispTexturePath +
                ". Export LineageEffectsTextures.fx_m_t0144 from Interlude; using procedural stand-in.");
            wisp = EnsureWispTexture();
        }

        if (dedicated)
        {
            _sharedParticleMaterial.SetTexture("_BaseMap", wisp);
            _sharedParticleMaterial.SetFloat("_TilesX", WispTilesX);
            _sharedParticleMaterial.SetFloat("_RotateTile90", usingOfficial ? 1f : 0f);
            _sharedParticleMaterial.SetFloat("_Intensity", 0.85f);
        }
        else
        {
            if (_sharedParticleMaterial.HasProperty("_Surface"))
                _sharedParticleMaterial.SetFloat("_Surface", 1f);
            if (_sharedParticleMaterial.HasProperty("_Blend"))
                _sharedParticleMaterial.SetFloat("_Blend", 2f);
            if (_sharedParticleMaterial.HasProperty("_SrcBlend"))
                _sharedParticleMaterial.SetFloat("_SrcBlend", (float)BlendMode.One);
            if (_sharedParticleMaterial.HasProperty("_DstBlend"))
                _sharedParticleMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcColor);
            if (_sharedParticleMaterial.HasProperty("_ZWrite"))
                _sharedParticleMaterial.SetFloat("_ZWrite", 0f);
            _sharedParticleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _sharedParticleMaterial.EnableKeyword("_BLENDMODE_ADD");
            _sharedParticleMaterial.renderQueue = (int)RenderQueue.Transparent + 55;
            if (_sharedParticleMaterial.HasProperty("_BaseMap"))
                _sharedParticleMaterial.SetTexture("_BaseMap", wisp);
            else if (_sharedParticleMaterial.HasProperty("_MainTex"))
                _sharedParticleMaterial.SetTexture("_MainTex", wisp);
        }

        return _sharedParticleMaterial;
    }

    static Texture2D EnsureWispTexture()
    {
        if (_wispTexture != null)
            return _wispTexture;

        const int width = 64;
        const int height = 128;
        _wispTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "EnchantWispProcedural",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float v = (float)y / (height - 1);
            float lenEnv = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.75f);
            float taper = Mathf.Lerp(0.55f, 0.16f, v);
            float sway = Mathf.Sin(v * Mathf.PI * 2.2f) * 0.14f * (1f - v * 0.4f);

            for (int x = 0; x < width; x++)
            {
                float u = ((float)x / (width - 1)) * 2f - 1f;
                float du = (u - sway) / Mathf.Max(0.08f, taper);
                float core = Mathf.Exp(-du * du * 2.4f);
                float a = Mathf.Clamp01(core * lenEnv);
                pixels[y * width + x] = new Color(1f, 1f, 1f, a);
            }
        }
        _wispTexture.SetPixels(pixels);
        _wispTexture.Apply(false, true);
        return _wispTexture;
    }

    static Mesh ResolveMesh(string meshName)
    {
        if (!_officialMeshTried)
        {
            _officialMeshTried = true;
            GameObject prefab = Resources.Load<GameObject>(OfficialMeshPath);
            if (prefab != null)
            {
                MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    _officialMesh = filter.sharedMesh;
            }

            if (_officialMesh == null && !_proceduralStandInLogged)
            {
                _proceduralStandInLogged = true;
                Debug.LogError(
                    "[ItemEnchantGlowView] Official enchant mesh not found at Resources/" + OfficialMeshPath +
                    ". Bake LineageWeapons.rangesample or import the Interlude mesh; using procedural stand-in.");
            }
        }

        if (_officialMesh != null)
            return _officialMesh;
        return ProceduralMesh();
    }

    static Mesh ProceduralMesh()
    {
        if (_proceduralMesh != null)
            return _proceduralMesh;

        float halfLen = EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters * 0.5f;
        float radius = halfLen * 0.5f;
        var vertices = new Vector3[]
        {
            new Vector3(-halfLen, 0f, 0f),
            new Vector3(halfLen, 0f, 0f),
            new Vector3(0f, radius, 0f),
            new Vector3(0f, -radius, 0f),
            new Vector3(0f, 0f, radius),
            new Vector3(0f, 0f, -radius)
        };
        var uvs = new Vector2[]
        {
            new Vector2(0f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.75f),
            new Vector2(0.5f, 0.25f)
        };
        var triangles = new int[]
        {
            0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2,
            1, 4, 2, 1, 3, 4, 1, 5, 3, 1, 2, 5
        };
        _proceduralMesh = new Mesh { name = "rangesample_standin" };
        _proceduralMesh.vertices = vertices;
        _proceduralMesh.uv = uvs;
        _proceduralMesh.triangles = triangles;
        _proceduralMesh.RecalculateNormals();
        _proceduralMesh.RecalculateBounds();
        return _proceduralMesh;
    }
}
