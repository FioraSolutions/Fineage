#if (UNITY_EDITOR) 
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

public partial class L2T3DInfoParser {
    public static L2TerrainInfo terrainInfo;
    public static string t3dPath;

    const string MeshSwayTableRelative = "Data/Meta/World/ue2-staticmesh-sway.tsv";
    static Dictionary<string, bool> _meshSwayFlags;

    static Dictionary<string, bool> MeshSwayFlags()
    {
        if (_meshSwayFlags != null)
            return _meshSwayFlags;
        string path = Path.Combine(Application.streamingAssetsPath, MeshSwayTableRelative);
        _meshSwayFlags = L2MetaDumpActorRotation.LoadMeshSwayFlags(
            path,
            message => Debug.LogError("[L2T3D] " + message));
        return _meshSwayFlags;
    }

    static readonly Regex SkinOverrideRe = new Regex(
        @"Skins\((?<index>\d+)\)\s*=\s*(?:Material|Texture|Shader)'(?<path>[^']+)'",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static L2TerrainInfo LoadMetadata(string mapName) {
        t3dPath = StaticMeshUtils.GetT3DPath(mapName);
        terrainInfo = new L2TerrainInfo();
        bool hasT3d = File.Exists(t3dPath);

        if (hasT3d) {
            ParseStaticMeshInfo(null);
            ParseTerrainInfo(mapName);
        } else {
            terrainInfo.staticMeshes = new List<L2StaticMesh>();
        }

        if (!hasT3d || terrainInfo.quadVisibilityBitmap == null) {
            string info0 = L2InterludeMapPaths.TerrainInfo0AbsolutePath(mapName);
            if (File.Exists(info0)) {
                L2TerrainInfo fromTxt = L2TerrainInfoParser.ParseTerrainInfo0(mapName);
                if (fromTxt != null) {
                    if (!hasT3d) {
                        terrainInfo = fromTxt;
                        if (terrainInfo.staticMeshes == null) {
                            terrainInfo.staticMeshes = new List<L2StaticMesh>();
                        }
                    } else if (fromTxt.quadVisibilityBitmap != null) {
                        terrainInfo.quadVisibilityBitmap = fromTxt.quadVisibilityBitmap;
                    }
                }
            } else if (!hasT3d) {
                Debug.LogError("[Interlude terrain] no t3d or TerrainInfo0.txt for " + mapName
                    + " at " + t3dPath + " / " + info0);
                return null;
            }
        }

        return terrainInfo;
    }

    public static L2TerrainInfo LoadStaticMeshInfo(string filePath) {
        terrainInfo = new L2TerrainInfo();

        ParseStaticMeshInfo(filePath);

        return terrainInfo;
    }

    private static void ParseStaticMeshInfo(string givenpath) {
        terrainInfo.staticMeshes = new List<L2StaticMesh>();

        string path = t3dPath;
        if (givenpath != null && givenpath.Length != 0) {
            // Debug.LogWarning("Reading staticmeshactors from file " + givenpath);
            path = givenpath;
        }

        using (StreamReader reader = new StreamReader(path)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                line = line.Trim();
                L2StaticMesh mesh = new L2StaticMesh();
                if (line.StartsWith("Begin Actor Class=MovableStaticMeshActor Name=")) {
                    while ((line = reader.ReadLine()) != null && !line.Contains("End Actor")) {
                    }
                    continue;
                }

                if (line.StartsWith("Begin Actor Class=StaticMeshActor Name=")) {
                    mesh.actorName = line.Substring("Begin Actor Class=StaticMeshActor Name=".Length).Trim();
                    mesh.collision = L2StaticMeshActorCollisionDefaults.EmptyForParsing();
                    bool hasRotation = false;
                    bool hasSwayRotationOrig = false;
                    Vector3 rotationAngles = Vector3.zero;
                    Vector3 swayAngles = Vector3.zero;
                    bool sawStaticMesh = false;
                    while ((line = reader.ReadLine()) != null && !line.Contains("End Actor")) {
                        line = line.Trim();

                        if (line.StartsWith("StaticMesh=")) {
                            sawStaticMesh = true;
                            const string quoted = "StaticMesh=StaticMesh'";
                            if (line == "StaticMesh=None") {
                                mesh.staticMesh = null;
                            } else if (line.StartsWith(quoted) && line.EndsWith("'") && line.Length > quoted.Length + 1) {
                                mesh.staticMesh = line.Substring(quoted.Length, line.Length - quoted.Length - 1);
                            } else {
                                mesh.unparsedStaticMesh = line;
                            }
                        }

                        if (line.StartsWith("SwayRotationOrig=")) {
                            swayAngles = L2MetaDataUtils.ParseRotation(line);
                            hasSwayRotationOrig = true;
                        }

                        if (line.StartsWith("Rotation=")) {
                            rotationAngles = L2MetaDataUtils.ParseRotation(line);
                            hasRotation = true;
                        }

                        if (line.StartsWith("PrePivot=")) {
                            mesh.prePivot = L2MetaDataUtils.ParseVector3(line);
                        }

                        if (line.StartsWith("Location=")) {
                            Vector3 pos = L2MetaDataUtils.ParseVector3(line);
                            mesh.x = pos.x;
                            mesh.y = pos.y;
                            mesh.z = pos.z;
                        }

                        if (line.StartsWith("DrawScale=")) {
                            string[] parts = line.Split("=");
                            mesh.sawDrawScale = true;
                            mesh.scaleX = float.Parse(parts[1]);
                            mesh.scaleY = float.Parse(parts[1]);
                            mesh.scaleZ = float.Parse(parts[1]);
                        }

                        if (line.StartsWith("DrawScale3D=")) {
                            mesh.drawScale3D = L2MetaDataUtils.ParseDrawScale3D(line);
                            mesh.hasDrawScale3D = true;
                        }

                        if (line.StartsWith("bCollideActors=")) {
                            mesh.collision.bCollideActors = L2MetaDataUtils.ParseT3dBoolLine(line);
                            mesh.collision.parsedFlagsMask |= L2StaticMeshActorCollisionFlagMask.CollideActors;
                        }
                        if (line.StartsWith("bBlockActors=")) {
                            mesh.collision.bBlockActors = L2MetaDataUtils.ParseT3dBoolLine(line);
                            mesh.collision.parsedFlagsMask |= L2StaticMeshActorCollisionFlagMask.BlockActors;
                        }
                        if (line.StartsWith("bBlockPlayers=")) {
                            mesh.collision.bBlockPlayers = L2MetaDataUtils.ParseT3dBoolLine(line);
                            mesh.collision.parsedFlagsMask |= L2StaticMeshActorCollisionFlagMask.BlockPlayers;
                        }
                        if (line.StartsWith("bBlockKarma=")) {
                            mesh.collision.bBlockKarma = L2MetaDataUtils.ParseT3dBoolLine(line);
                        }
                        if (line.StartsWith("bBlockZeroExtentTraces=")) {
                            mesh.collision.bBlockZeroExtentTraces = L2MetaDataUtils.ParseT3dBoolLine(line);
                            mesh.collision.parsedFlagsMask |= L2StaticMeshActorCollisionFlagMask.BlockZeroExtentTraces;
                        }
                        if (line.StartsWith("bBlockNonZeroExtentTraces=")) {
                            mesh.collision.bBlockNonZeroExtentTraces = L2MetaDataUtils.ParseT3dBoolLine(line);
                            mesh.collision.parsedFlagsMask |= L2StaticMeshActorCollisionFlagMask.BlockNonZeroExtentTraces;
                        }

                        Match skinMatch = SkinOverrideRe.Match(line);
                        if (skinMatch.Success) {
                            int skinIndex = int.Parse(skinMatch.Groups["index"].Value);
                            string skinPath = skinMatch.Groups["path"].Value;
                            if (mesh.skinOverrides == null)
                                mesh.skinOverrides = new Dictionary<int, string>();
                            mesh.skinOverrides[skinIndex] = skinPath;
                        }

                        L2StaticMeshActorRenderDefaults.TryApplyT3dLine(ref mesh.render, line);
                    }
                    if (!sawStaticMesh) {
                        mesh.staticMesh = null;
                    }

                    bool meshSways = false;
                    if (!string.IsNullOrEmpty(mesh.staticMesh)) {
                        L2MetaDumpActorRotation.TryGetMeshSways(
                            MeshSwayFlags(),
                            mesh.staticMesh,
                            message => Debug.LogError("[L2T3D] " + message),
                            out meshSways);
                    }

                    L2MetaDumpActorRotation.ResolveBakeRotator(
                        meshSways,
                        hasRotation,
                        (int)rotationAngles.x,
                        (int)rotationAngles.y,
                        (int)rotationAngles.z,
                        hasSwayRotationOrig,
                        (int)swayAngles.x,
                        (int)swayAngles.y,
                        (int)swayAngles.z,
                        out int bakePitch,
                        out int bakeYaw,
                        out int bakeRoll);
                    mesh.eulerAngles = new Vector3(bakePitch, bakeYaw, bakeRoll);

                    terrainInfo.staticMeshes.Add(mesh);
                }
            }
        }

        // Debug.Log($"Loaded {terrainInfo.staticMeshes.Count} staticmeshes data.");
    }

}

#endif