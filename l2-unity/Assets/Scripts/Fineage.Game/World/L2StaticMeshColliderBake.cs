using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
/// <summary>
/// Builds physics meshes for Interlude static meshes. Foliage submeshes use
/// <see cref="L2Ue2MaterialApply.TreeLeafShaderName"/> / UE2 AlphaTest props (retail
/// zero-extent traces skip them — Actor.uc <c>bBlockZeroExtentTraces</c>, foliage actors
/// in .t3d set it false) while opaque bark/trunk submeshes stay solid.
/// </summary>
public static class L2StaticMeshColliderBake
{
    public enum ColliderMeshKind
    {
        /// <summary>Every submesh is solid; use the render mesh as-is.</summary>
        FullRenderMesh,
        /// <summary>Mix of solid and foliage; use <see cref="L2StaticMeshColliderMeshResult.Mesh"/> (baked shell).</summary>
        SolidSubset,
        /// <summary>Every submesh is foliage / alpha-tested; no pawn-blocking shell.</summary>
        FoliageOnly,
    }

    public readonly struct L2StaticMeshColliderMeshResult
    {
        public ColliderMeshKind Kind { get; }
        public Mesh Mesh { get; }

        public L2StaticMeshColliderMeshResult(ColliderMeshKind kind, Mesh mesh)
        {
            Kind = kind;
            Mesh = mesh;
        }
    }

    /// <summary>
    /// True when this submesh should participate in <see cref="MeshCollider"/> / pawn blocking.
    /// Foliage crowns, deco grass, and flame cards are excluded (retail non-blocking foliage/deco),
    /// while <see cref="L2StaticMeshMaterialRole.RoleStaticMesh"/> architectural/dungeon/castle
    /// materials remain solid even when they use UE2 <c>AlphaTest</c> (iron grates, floor grills,
    /// masked trim, where retail <c>StaticMesh.Materials[i].EnableCollision = true</c>).
    /// </summary>
    public static bool SubmeshBlocksSolidCollision(Material material)
    {
        if (material == null)
            throw new ArgumentNullException(nameof(material));
        if (material.shader == null)
            throw new InvalidDataException("[StaticMeshCollider] material \"" + material.name + "\" has no shader");
        if (L2Ue2MaterialApply.IsLeafShader(material.shader))
            return false;
        string shaderName = material.shader.name;
        if (shaderName.IndexOf("L2Grass", StringComparison.Ordinal) >= 0)
            return false;
        if (string.Equals(shaderName, L2StaticMeshMaterialRole.FlameAddShaderName, StringComparison.Ordinal))
            return false;

        if (L2TwoSidedMaterials.TryGetChainProps(material, out string materialName, out string package, out IReadOnlyDictionary<string, string> props))
        {
            if (L2StaticMeshMaterialRole.TryGetRole(package, materialName, out string role))
            {
                if (string.Equals(role, L2StaticMeshMaterialRole.RoleTreeLeaf, StringComparison.Ordinal)
                    || string.Equals(role, L2StaticMeshMaterialRole.RoleDecoGrass, StringComparison.Ordinal)
                    || string.Equals(role, L2StaticMeshMaterialRole.RoleFlameAdd, StringComparison.Ordinal)
                    || string.Equals(role, L2StaticMeshMaterialRole.RoleFlameGlow, StringComparison.Ordinal))
                {
                    return false;
                }
                if (string.Equals(role, L2StaticMeshMaterialRole.RoleStaticMesh, StringComparison.Ordinal))
                    return true;
            }
            if (L2Ue2MaterialChain.Evaluate(materialName, props).AlphaTest)
                return false;
            return true;
        }

        string shortName = L2Ue2MaterialChain.ShortName(L2TwoSidedMaterials.BaseName(material.name));
        if (L2StaticMeshMaterialRole.TryGetUniqueRole(shortName, out string uniqueRole))
        {
            if (IsNonSolidMaterialRole(uniqueRole))
                return false;
            if (string.Equals(uniqueRole, L2StaticMeshMaterialRole.RoleStaticMesh, StringComparison.Ordinal))
                return true;
        }

        if (L2TwoSidedMaterials.TryGetProps(material.name, out _))
        {
            string key = L2TwoSidedMaterials.BaseName(material.name);
            if (L2Ue2MaterialChain.Evaluate(key, L2TwoSidedMaterials.Props).AlphaTest)
                return false;
        }
        return true;
    }

    static bool IsNonSolidMaterialRole(string role)
    {
        return string.Equals(role, L2StaticMeshMaterialRole.RoleTreeLeaf, StringComparison.Ordinal)
            || string.Equals(role, L2StaticMeshMaterialRole.RoleDecoGrass, StringComparison.Ordinal)
            || string.Equals(role, L2StaticMeshMaterialRole.RoleFlameAdd, StringComparison.Ordinal)
            || string.Equals(role, L2StaticMeshMaterialRole.RoleFlameGlow, StringComparison.Ordinal);
    }

    /// <summary>
    /// Collider mesh for <paramref name="renderMesh"/> and its renderer materials.
    /// </summary>
    public static L2StaticMeshColliderMeshResult ResolveColliderMesh(Mesh renderMesh, Material[] materials, string ownerId)
        => ResolveColliderMesh(renderMesh, materials, ownerId, blockZeroExtentTraces: false);

    /// <param name="blockZeroExtentTraces">
    /// When true and every submesh is non-solid foliage, retail still keeps a <see cref="MeshCollider"/>
    /// on the full render mesh for actors that block zero-extent traces (e.g. lobby flame cards).
    /// </param>
    public static L2StaticMeshColliderMeshResult ResolveColliderMesh(
        Mesh renderMesh,
        Material[] materials,
        string ownerId,
        bool blockZeroExtentTraces)
    {
        if (renderMesh == null)
            throw new ArgumentNullException(nameof(renderMesh));
        if (string.IsNullOrEmpty(ownerId))
            throw new ArgumentNullException(nameof(ownerId));
        if (materials == null || materials.Length == 0)
            throw new InvalidDataException("[StaticMeshCollider] " + ownerId + " has no renderer materials");

        using Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(renderMesh);
        if (dataArray.Length != 1)
        {
            throw new InvalidDataException("[StaticMeshCollider] " + ownerId + " mesh data length "
                + dataArray.Length + " (expected 1)");
        }

        Mesh.MeshData meshData = dataArray[0];
        if (materials.Length != meshData.subMeshCount)
        {
            throw new InvalidDataException("[StaticMeshCollider] " + ownerId + " material count " + materials.Length
                + " != mesh submesh count " + meshData.subMeshCount);
        }

        var solidTriangles = new List<int>(renderMesh.triangles.Length);
        bool anyFoliage = false;
        bool anySolid = false;
        for (int submesh = 0; submesh < materials.Length; submesh++)
        {
            Material submeshMaterial = materials[submesh];
            if (submeshMaterial == null)
            {
                throw new InvalidDataException("[StaticMeshCollider] " + ownerId + " submesh " + submesh
                    + " material is null (renderer material slot missing)");
            }
            if (SubmeshBlocksSolidCollision(submeshMaterial))
            {
                anySolid = true;
                SubMeshDescriptor subDesc = meshData.GetSubMesh(submesh);
                if (meshData.indexFormat == IndexFormat.UInt16)
                {
                    NativeArray<ushort> indices = meshData.GetIndexData<ushort>();
                    int end = subDesc.indexStart + subDesc.indexCount;
                    for (int i = subDesc.indexStart; i < end; i++)
                        solidTriangles.Add(indices[i] + subDesc.baseVertex);
                }
                else
                {
                    NativeArray<uint> indices = meshData.GetIndexData<uint>();
                    int end = subDesc.indexStart + subDesc.indexCount;
                    for (int i = subDesc.indexStart; i < end; i++)
                        solidTriangles.Add((int)indices[i] + subDesc.baseVertex);
                }
            }
            else
                anyFoliage = true;
        }

        if (!anySolid)
        {
            if (blockZeroExtentTraces)
                return new L2StaticMeshColliderMeshResult(ColliderMeshKind.FullRenderMesh, renderMesh);
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.FoliageOnly, null);
        }
        if (!anyFoliage)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.FullRenderMesh, renderMesh);

        var colliderMesh = new Mesh
        {
            name = renderMesh.name + "_SolidCollider",
            indexFormat = meshData.indexFormat,
        };
        // Stream 0 is interleaved (position + normal + tangent + uv); GetVertexData<Vector3>(0) would read
        // that raw buffer as positions. GetVertices decodes only the Position attribute.
        using (var positions = new NativeArray<Vector3>(meshData.vertexCount, Allocator.Temp))
        {
            meshData.GetVertices(positions);
            colliderMesh.vertices = positions.ToArray();
        }
        colliderMesh.triangles = solidTriangles.ToArray();
        colliderMesh.RecalculateBounds();
        return new L2StaticMeshColliderMeshResult(ColliderMeshKind.SolidSubset, colliderMesh);
    }


}