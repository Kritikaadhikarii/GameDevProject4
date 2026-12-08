using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class CloneStaticGeometrySplitter
{
    private const string OutputPath = "Assets/CloneStaticGeometryChunks.asset";
    private const float ChunkSize = 12f;
    private const int MaximumChunkCount = 512;

    [MenuItem("Tools/Project4/Split Clone Static Geometry into chunks")]
    private static void SplitSelectedSceneGeometry()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject combined = GameObject.Find("Clone Static Geometry");
        if (combined == null)
        {
            Debug.LogError("Clone Static Geometry was not found in the active scene.");
            return;
        }
        if (combined.transform.childCount > 0 || combined.GetComponent<MeshRenderer>()?.enabled == false)
        {
            Debug.LogWarning("Clone Static Geometry already appears to be split.");
            return;
        }

        MeshFilter filter = combined.GetComponent<MeshFilter>();
        MeshRenderer sourceRenderer = combined.GetComponent<MeshRenderer>();
        MeshCollider sourceCollider = combined.GetComponent<MeshCollider>();
        Mesh source = filter != null ? filter.sharedMesh : null;
        if (source == null || source.subMeshCount == 0)
        {
            Debug.LogError("Clone Static Geometry has no readable mesh to split.");
            return;
        }

        List<ChunkData> chunks = BuildChunks(source, sourceRenderer.sharedMaterials);
        if (chunks.Count == 0 || chunks.Count > MaximumChunkCount)
        {
            Debug.LogError($"Split was stopped: the mesh produced {chunks.Count} chunks. No scene objects were changed.");
            DestroyMeshes(chunks);
            return;
        }
        if (AssetDatabase.LoadMainAssetAtPath(OutputPath) != null)
        {
            Debug.LogError($"The output mesh asset already exists at {OutputPath}. No scene objects were changed.");
            DestroyMeshes(chunks);
            return;
        }

        AssetDatabase.CreateAsset(chunks[0].Mesh, OutputPath);
        for (int i = 1; i < chunks.Count; i++) AssetDatabase.AddObjectToAsset(chunks[i].Mesh, OutputPath);
        AssetDatabase.SaveAssets();

        Undo.RegisterFullObjectHierarchyUndo(combined, "Split Clone Static Geometry");
        for (int i = 0; i < chunks.Count; i++)
        {
            ChunkData chunk = chunks[i];
            GameObject piece = new GameObject($"Chunk {i + 1:000} - X {chunk.Bounds.center.x:0.0} Z {chunk.Bounds.center.z:0.0}");
            Undo.RegisterCreatedObjectUndo(piece, "Create geometry chunk");
            Undo.SetTransformParent(piece.transform, combined.transform, "Parent geometry chunk");
            piece.transform.localPosition = Vector3.zero;
            piece.transform.localRotation = Quaternion.identity;
            piece.transform.localScale = Vector3.one;

            MeshFilter pieceFilter = piece.AddComponent<MeshFilter>();
            pieceFilter.sharedMesh = chunk.Mesh;
            MeshRenderer renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = chunk.Materials;
            CopyRendererSettings(sourceRenderer, renderer);

            MeshCollider collider = piece.AddComponent<MeshCollider>();
            collider.sharedMesh = chunk.Mesh;
            if (sourceCollider != null)
            {
                collider.sharedMaterial = sourceCollider.sharedMaterial;
                collider.convex = sourceCollider.convex;
                collider.cookingOptions = sourceCollider.cookingOptions;
                collider.isTrigger = sourceCollider.isTrigger;
            }
        }

        sourceRenderer.enabled = false;
        if (sourceCollider != null) sourceCollider.enabled = false;
        combined.name = "Clone Static Geometry (individual chunks)";
        EditorUtility.SetDirty(combined);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Split Clone Static Geometry into {chunks.Count} spatially separate mesh chunks. Materials and collision are preserved.");
    }

    private static List<ChunkData> BuildChunks(Mesh source, Material[] materials)
    {
        Vector3[] vertices = source.vertices;
        var uvChannels = new List<Vector4>[8];
        for (int channel = 0; channel < uvChannels.Length; channel++)
        {
            uvChannels[channel] = new List<Vector4>();
            source.GetUVs(channel, uvChannels[channel]);
        }

        var cells = new Dictionary<Vector2Int, CellData>();
        Vector3 min = source.bounds.min;
        for (int submesh = 0; submesh < source.subMeshCount; submesh++)
        {
            int[] triangles = source.GetTriangles(submesh);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 center = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                var key = new Vector2Int(Mathf.FloorToInt((center.x - min.x) / ChunkSize),
                    Mathf.FloorToInt((center.z - min.z) / ChunkSize));
                if (!cells.TryGetValue(key, out CellData cell)) cells.Add(key, cell = new CellData(source.subMeshCount));
                cell.Triangles[submesh].Add(triangles[i]);
                cell.Triangles[submesh].Add(triangles[i + 1]);
                cell.Triangles[submesh].Add(triangles[i + 2]);
            }
        }

        var sorted = cells.OrderBy(pair => pair.Key.x).ThenBy(pair => pair.Key.y).ToList();
        var chunks = new List<ChunkData>(sorted.Count);
        foreach (var entry in sorted)
        {
            Mesh chunkMesh = CreateChunkMesh(source, vertices, uvChannels, entry.Value.Triangles, "Clone geometry chunk");
            chunks.Add(new ChunkData(chunkMesh, materials, chunkMesh.bounds));
        }
        return chunks;
    }

    private static Mesh CreateChunkMesh(Mesh source, Vector3[] vertices, List<Vector4>[] uvChannels,
        List<int>[] oldTrianglesBySubmesh, string meshName)
    {
        var remap = new Dictionary<int, int>();
        var oldVertices = new List<int>();
        var mappedBySubmesh = new int[oldTrianglesBySubmesh.Length][];
        for (int submesh = 0; submesh < oldTrianglesBySubmesh.Length; submesh++)
        {
            List<int> oldTriangles = oldTrianglesBySubmesh[submesh];
            int[] mapped = new int[oldTriangles.Count];
            for (int i = 0; i < oldTriangles.Count; i++)
            {
                int old = oldTriangles[i];
                if (!remap.TryGetValue(old, out int index))
                {
                    index = oldVertices.Count;
                    remap.Add(old, index);
                    oldVertices.Add(old);
                }
                mapped[i] = index;
            }
            mappedBySubmesh[submesh] = mapped;
        }

        var mesh = new Mesh { name = meshName };
        if (oldVertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = oldVertices.Select(i => vertices[i]).ToArray();
        Vector3[] normals = source.normals;
        Vector4[] tangents = source.tangents;
        Color32[] colors = source.colors32;
        if (normals.Length == vertices.Length) mesh.normals = oldVertices.Select(i => normals[i]).ToArray();
        if (tangents.Length == vertices.Length) mesh.tangents = oldVertices.Select(i => tangents[i]).ToArray();
        if (colors.Length == vertices.Length) mesh.colors32 = oldVertices.Select(i => colors[i]).ToArray();
        for (int channel = 0; channel < uvChannels.Length; channel++)
            if (uvChannels[channel].Count == vertices.Length)
                mesh.SetUVs(channel, oldVertices.Select(i => uvChannels[channel][i]).ToList());

        mesh.subMeshCount = mappedBySubmesh.Length;
        for (int submesh = 0; submesh < mappedBySubmesh.Length; submesh++)
            mesh.SetTriangles(mappedBySubmesh[submesh], submesh, true);
        if (normals.Length != vertices.Length) mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void CopyRendererSettings(MeshRenderer source, MeshRenderer destination)
    {
        destination.shadowCastingMode = source.shadowCastingMode;
        destination.receiveShadows = source.receiveShadows;
        destination.lightProbeUsage = source.lightProbeUsage;
        destination.reflectionProbeUsage = source.reflectionProbeUsage;
        destination.motionVectorGenerationMode = source.motionVectorGenerationMode;
        destination.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
        destination.renderingLayerMask = source.renderingLayerMask;
        destination.sortingLayerID = source.sortingLayerID;
        destination.sortingOrder = source.sortingOrder;
    }

    private static void DestroyMeshes(List<ChunkData> chunks)
    {
        foreach (ChunkData chunk in chunks) if (chunk.Mesh != null) UnityEngine.Object.DestroyImmediate(chunk.Mesh);
    }

    private sealed class ChunkData
    {
        public readonly Mesh Mesh;
        public readonly Material[] Materials;
        public readonly Bounds Bounds;
        public ChunkData(Mesh mesh, Material[] materials, Bounds bounds)
        { Mesh = mesh; Materials = materials; Bounds = bounds; }
    }

    private sealed class CellData
    {
        public readonly List<int>[] Triangles;
        public CellData(int submeshCount)
        {
            Triangles = new List<int>[submeshCount];
            for (int i = 0; i < submeshCount; i++) Triangles[i] = new List<int>();
        }
    }
}
