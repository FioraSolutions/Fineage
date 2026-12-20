using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Weapon rangesample (or a procedural stand-in) and armor emission, driven by
/// <see cref="EnchantGlow"/> placement + level tables.
/// </summary>
public sealed class ItemEnchantGlowView : MonoBehaviour
{
    public const string ChildName = "enchant_glow";
    const string ShaderName = "L2/Effects/EnchantGlow";
    const string OfficialMeshPath = "Data/Animations/LineageWeapons/rangesample";
    const string GlowTexturePath = "Data/SysTextures/LineageEffectsTextures/fx_m_t0063";

    static Mesh _proceduralMesh;
    static Material _sharedMaterial;
    static bool _officialMeshTried;
    static bool _proceduralStandInLogged;
    static Mesh _officialMesh;

    Renderer[] _armorRenderers;
    MaterialPropertyBlock _block;
    GameObject _weaponChild;
    MeshRenderer _weaponRenderer;
    Material _weaponGlowMaterial;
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

        EnsureWeaponChild(placement);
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
            if (renderer.transform.name == ChildName)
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

    void EnsureWeaponChild(EnchantGlowPlacement placement)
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
        if (EnchantGlow.TryGetWeaponBladeAxes(transform, out Vector3 lengthAxis, out Vector3 widthAxis, out Vector3 thicknessAxis))
        {
            Quaternion align = Quaternion.FromToRotation(Vector3.right, lengthAxis);
            Vector3 localPos = EnchantGlow.MapUeWeaponOffsetToLocal(
                placement.OffsetX,
                placement.OffsetY,
                placement.OffsetZ,
                lengthAxis,
                widthAxis,
                thicknessAxis);
            localPos -= lengthAxis * (meshMinAlong * sx);
            glow.localRotation = align;
            glow.localPosition = localPos;
        }
        else
        {
            glow.localRotation = Quaternion.identity;
            glow.localPosition = new Vector3(px, py, pz);
        }

        glow.localScale = new Vector3(sx, sy, sz);
    }

    void SetWeaponVisible(bool visible)
    {
        if (_weaponChild != null)
            _weaponChild.SetActive(visible);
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
        Color color = new Color(style.R, style.G, style.B, 0.55f);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Intensity"))
            mat.SetFloat("_Intensity", style.Intensity);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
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
        _sharedMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        _sharedMaterial.SetInt("_DstBlend", (int)BlendMode.One);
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
            _sharedMaterial.SetTextureScale("_BaseMap", new Vector2(1f, 2.5f));
        }

        return _sharedMaterial;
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

        // Hilt-pivoted diamond along +X (1 m = 100 UU before native length scale), UV.x = length fade.
        const float length = 1f;
        const float radius = 0.06f;
        var vertices = new Vector3[]
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(length, 0f, 0f),
            new Vector3(length * 0.5f, radius, 0f),
            new Vector3(length * 0.5f, -radius, 0f),
            new Vector3(length * 0.5f, 0f, radius),
            new Vector3(length * 0.5f, 0f, -radius)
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