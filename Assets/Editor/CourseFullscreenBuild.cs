using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CourseFullscreenBuild
{
    private const string Output = @"C:\Users\Acer\Documents\Codex\2026-11-25\ma\outputs\Project4 Windows\Project4.exe";
    private const string MeshFolder = "Assets/CoursePolish/Smooth Scenery/";
    private const string Report = "Temp/CourseFullscreenBuild-result.txt";

    static CourseFullscreenBuild() => EditorApplication.update += Run;

    private static void Run()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || scene.isDirty) return;
        EditorApplication.update -= Run;

        try
        {
            var results = SmoothScenery();
            if (results.changed > 0)
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save smoothed scenery.");
            }
            var stage = $"Scenery meshes softened: {results.changed}; vertex normals refined: {results.normals}." +
                $" Fullscreen: {PlayerSettings.fullScreenMode}; native resolution: {PlayerSettings.defaultIsNativeResolution}.";
            File.WriteAllText(Report, stage + " Building the standalone preview.");
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene.path },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            File.WriteAllText(Report, stage + $" Build: {build.summary.result}; errors: {build.summary.totalErrors}; " +
                $"size: {build.summary.totalSize}; duration: {build.summary.totalTime}.");
        }
        catch (Exception error)
        {
            File.WriteAllText(Report, error.ToString());
            Debug.LogException(error);
        }
    }

    private static (int changed, int normals) SmoothScenery()
    {
        var filters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
        var scenery = filters.Where(filter =>
        {
            var mesh = filter.sharedMesh;
            if (mesh == null || mesh.name.EndsWith(" Smooth", StringComparison.Ordinal)) return false;
            return filter.name == "Clone Static Geometry" || filter.name.StartsWith("Tree", StringComparison.Ordinal) ||
                filter.name.StartsWith("Stone", StringComparison.Ordinal);
        });
        var shared = new Dictionary<Mesh, Mesh>();
        int changed = 0;
        int normals = 0;
        foreach (var filter in scenery)
        {
            var mesh = filter.sharedMesh;
            if (shared.TryGetValue(mesh, out var existing))
            {
                if (filter.sharedMesh != existing)
                {
                    filter.sharedMesh = existing;
                    changed++;
                }
                continue;
            }

            Mesh target;
            bool baked = filter.name == "Clone Static Geometry";
            var mats = filter.GetComponent<MeshRenderer>()?.sharedMaterials;
            var slots = Enumerable.Range(0, mesh.subMeshCount).Where(index =>
            {
                if (!baked) return true;
                string name = mats != null && index < mats.Length && mats[index] != null ? mats[index].name : "";
                return name.StartsWith("Tree-", StringComparison.Ordinal) || name.StartsWith("Stone-", StringComparison.Ordinal);
            }).ToArray();
            if (slots.Length == 0) continue;
            if (baked)
            {
                target = mesh;
            }
            else
            {
                string path = MeshFolder + mesh.name.Replace(' ', '_') + " Smooth.asset";
                target = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (target != null)
                {
                    shared[mesh] = target;
                    filter.sharedMesh = target;
                    changed++;
                    continue;
                }
                target = CopyMesh(mesh);
                AssetDatabase.CreateAsset(target, path);
            }

            int count = SoftenNormals(target, slots);
            shared[mesh] = target;
            if (!baked) filter.sharedMesh = target;
            EditorUtility.SetDirty(target);
            changed++;
            normals += count;
        }
        return (changed, normals);
    }

    private static Mesh CopyMesh(Mesh mesh)
    {
        using var source = MeshUtility.AcquireReadOnlyMeshData(mesh);
        var original = source[0];
        var writable = Mesh.AllocateWritableMeshData(1);
        var copy = writable[0];
        copy.SetVertexBufferParams(original.vertexCount, mesh.GetVertexAttributes());
        for (int stream = 0; stream < original.vertexBufferCount; stream++)
            copy.GetVertexData<byte>(stream).CopyFrom(original.GetVertexData<byte>(stream));
        if (original.indexFormat == IndexFormat.UInt16)
        {
            var indices = original.GetIndexData<ushort>();
            copy.SetIndexBufferParams(indices.Length, original.indexFormat);
            copy.GetIndexData<ushort>().CopyFrom(indices);
        }
        else
        {
            var indices = original.GetIndexData<uint>();
            copy.SetIndexBufferParams(indices.Length, original.indexFormat);
            copy.GetIndexData<uint>().CopyFrom(indices);
        }
        copy.subMeshCount = original.subMeshCount;
        for (int i = 0; i < original.subMeshCount; i++)
            copy.SetSubMesh(i, original.GetSubMesh(i), MeshUpdateFlags.DontRecalculateBounds);
        var result = new Mesh { name = mesh.name + " Smooth" };
        Mesh.ApplyAndDisposeWritableMeshData(writable, result, MeshUpdateFlags.DontRecalculateBounds);
        result.bounds = mesh.bounds;
        return result;
    }

    private static int SoftenNormals(Mesh mesh, int[] slots)
    {
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        if (normals.Length != vertices.Length) return 0;
        var groups = new Dictionary<(Vector3Int position, int material), HashSet<int>>();
        foreach (int slot in slots)
        {
            foreach (int index in mesh.GetIndices(slot))
            {
                var key = (Vector3Int.RoundToInt(vertices[index] * 6000f), slot);
                if (!groups.TryGetValue(key, out var weld))
                    groups.Add(key, weld = new HashSet<int>());
                weld.Add(index);
            }
        }

        var softened = (Vector3[])normals.Clone();
        int changed = 0;
        foreach (var weld in groups.Values)
        {
            if (weld.Count < 2) continue;
            foreach (int index in weld)
            {
                var original = normals[index];
                Vector3 sum = original;
                foreach (int neighbour in weld)
                    if (neighbour != index && Vector3.Dot(original, normals[neighbour]) > 0.50f)
                        sum += normals[neighbour];
                if (sum.sqrMagnitude <= 0.001f) continue;
                var blended = Vector3.Slerp(original, sum.normalized, 0.79f);
                if ((blended - original).sqrMagnitude < 0.00001f) continue;
                softened[index] = blended;
                changed++;
            }
        }
        mesh.normals = softened;
        return changed;
    }
}
