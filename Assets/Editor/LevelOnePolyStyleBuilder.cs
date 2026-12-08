using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LevelOnePolyStyleBuilder
{
    private const string Pack = "Assets/POLY STYLE - Platformer Starter Pack/Platformer Starter Pack_URP/Prefabs/Environments/";

    [MenuItem("Tools/Project4/Extend Level 1 with POLY STYLE")]
    private static void ExtendLevelOne()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "SampleScene")
        {
            Debug.LogError("Open the Level 1 SampleScene before extending the course.");
            return;
        }

        CourseExpansion course = Object.FindFirstObjectByType<CourseExpansion>();
        if (course == null)
        {
            Debug.LogError("Could not find CourseExpansion in the active scene.");
            return;
        }

        GameObject[] trees = LoadVariants("Tree_1", "Tree_2", "Tree_3");
        GameObject[] stones = LoadVariants("Stone_1", "Stone_2", "Stone_3");
        Undo.RegisterFullObjectHierarchyUndo(course.gameObject, "Extend Level 1 with POLY STYLE");
        if (!course.ExtendSavedCourse(trees, stones))
        {
            Debug.LogWarning("Level 1 already has the extension, or its Breakwater start section is missing.");
            return;
        }

        EditorUtility.SetDirty(course);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Level 1 now includes seven connected stages with POLY STYLE scenery and graduated obstacle challenges.");
    }

    private static GameObject[] LoadVariants(params string[] names)
    {
        var result = new GameObject[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            result[i] = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + names[i] + ".prefab");
            if (result[i] == null)
                throw new System.InvalidOperationException("Missing POLY STYLE environment prefab: " + names[i]);
        }
        return result;
    }
}
