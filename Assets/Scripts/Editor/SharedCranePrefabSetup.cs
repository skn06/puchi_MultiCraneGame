using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class SharedCranePrefabSetup
{
    private const string PrefabPath =
        "Assets/Prefabs/CraneStation_Common.prefab";

    [MenuItem("Tools/Multi Crane/Create Shared Prefab")]
    private static void CreateSharedPrefab()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Stop Play Mode first.");
            return;
        }

        GameObject left = GameObject.Find("/CraneStation1");
        GameObject right = GameObject.Find("/CraneStation2");

        if (left == null || right == null)
        {
            Debug.LogError("CraneStation1 or CraneStation2 not found.");
            return;
        }

        if (PrefabUtility.IsPartOfPrefabInstance(left) ||
            PrefabUtility.IsPartOfPrefabInstance(right))
        {
            Debug.LogError("Station is already a Prefab instance.");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Debug.LogError("Shared Prefab already exists.");
            return;
        }

        var renamePlan =
            new List<(GameObject obj, string newName)>();

        try
        {
            BuildRenamePlan(
                left.transform,
                right.transform,
                true,
                renamePlan
            );
        }
        catch (Exception e)
        {
            Debug.LogError(
                "Hierarchy check failed: " + e.Message
            );
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(
            left, "Create Shared Crane Prefab"
        );

        Undo.RegisterFullObjectHierarchyUndo(
            right, "Create Shared Crane Prefab"
        );

        foreach (var item in renamePlan)
        {
            Undo.RecordObject(
                item.obj, "Normalize Crane Names"
            );

            item.obj.name = item.newName;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
        {
            AssetDatabase.CreateFolder(
                "Assets", "Prefabs"
            );
        }

        try
        {
            GameObject prefab =
                PrefabUtility.SaveAsPrefabAssetAndConnect(
                    left,
                    PrefabPath,
                    InteractionMode.UserAction
                );

            if (prefab == null)
            {
                Debug.LogError("Failed to create Prefab.");
                return;
            }

            var settings =
                new ConvertToPrefabInstanceSettings
                {
                    objectMatchMode =
                        ObjectMatchMode.ByHierarchy,

                    recordPropertyOverridesOfMatches = true,

                    gameObjectsNotMatchedBecomesOverride = true,

                    componentsNotMatchedBecomesOverride = true,

                    changeRootNameToAssetName = false
                };

            PrefabUtility.ConvertToPrefabInstance(
                right,
                prefab,
                settings,
                InteractionMode.UserAction
            );

            left.name = "CraneStation1";
            right.name = "CraneStation2";

            Transform rightCrane =
                right.transform.Find("MainCrane1");

            Transform rightController =
                right.transform.Find("CraneController");

            if (rightCrane == null ||
                rightController == null)
            {
                Debug.LogError(
                    "Right station references need checking."
                );
                return;
            }

            rightCrane.name = "MainCrane2";
            rightController.name = "CraneController2";

            PrefabUtility.RecordPrefabInstancePropertyModifications(
                rightCrane.gameObject
            );

            PrefabUtility.RecordPrefabInstancePropertyModifications(
                rightController.gameObject
            );

            PrefabUtility.RecordPrefabInstancePropertyModifications(
                left
            );

            PrefabUtility.RecordPrefabInstancePropertyModifications(
                right
            );

            EditorSceneManager.MarkSceneDirty(left.scene);

            Selection.activeGameObject = left;

            Debug.Log(
                "Shared Crane Prefab created successfully."
            );
        }
        catch (Exception e)
        {
            Debug.LogError(
                "Prefab conversion failed: " + e
            );
        }
    }

    private static void BuildRenamePlan(
        Transform left,
        Transform right,
        bool isRoot,
        List<(GameObject obj, string newName)> plan)
    {
        var leftGroups = left
            .Cast<Transform>()
            .GroupBy(t => t.name)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rightGroups = right
            .Cast<Transform>()
            .GroupBy(t => NormalizeRightName(t.name, isRoot))
            .ToDictionary(g => g.Key, g => g.ToList());

        if (leftGroups.Count != rightGroups.Count)
        {
            throw new Exception(left.name);
        }

        var usedNames =
            new HashSet<string>(leftGroups.Keys);

        foreach (var group in leftGroups)
        {
            if (!rightGroups.TryGetValue(
                    group.Key, out var rightChildren) ||
                rightChildren.Count != group.Value.Count)
            {
                throw new Exception(
                    left.name + "/" + group.Key
                );
            }

            for (int i = 0; i < group.Value.Count; i++)
            {
                Transform l = group.Value[i];
                Transform r = rightChildren[i];

                string commonName = group.Key;

                if (i > 0)
                {
                    int suffix = i + 1;

                    do
                    {
                        commonName =
                            group.Key + "_Shared" + suffix;

                        suffix++;
                    }
                    while (usedNames.Contains(commonName));

                    usedNames.Add(commonName);
                }

                if (l.name != commonName)
                {
                    plan.Add((l.gameObject, commonName));
                }

                if (r.name != commonName)
                {
                    plan.Add((r.gameObject, commonName));
                }

                BuildRenamePlan(
                    l, r, false, plan
                );
            }
        }
    }

    private static string NormalizeRightName(
        string objectName,
        bool isRoot)
    {
        if (!isRoot) return objectName;

        if (objectName == "MainCrane2")
            return "MainCrane1";

        if (objectName == "CraneController2")
            return "CraneController";

        return objectName;
    }
}