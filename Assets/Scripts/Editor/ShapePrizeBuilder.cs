using UnityEngine;
using UnityEditor;

public static class ShapePrizeBuilder
{
    private const string OutputFolder =
        "Assets/Prize/PrizePrefabs";

    private enum Shape
    {
        Box,
        Capsule,
        BowlingPin
    }

    [MenuItem("Tools/Prize/Create Box Prizes")]
    private static void CreateBoxes()
    {
        Build(Shape.Box, 0.7848f);
    }

    [MenuItem("Tools/Prize/Create Capsule Prizes")]
    private static void CreateCapsules()
    {
        Build(Shape.Capsule, 1.0f);
    }

    [MenuItem("Tools/Prize/Create Bowling Pin")]
    private static void CreatePin()
    {
        Build(Shape.BowlingPin, 1.2f);
    }

    private static void Build(Shape shape, float normalSize)
    {
        if (EditorApplication.isPlaying) return;

        if (!AssetDatabase.IsValidFolder(OutputFolder))
        {
            AssetDatabase.CreateFolder(
                "Assets/Prize", "PrizePrefabs");
        }

        int index = 0;

        foreach (GameObject source in
                 Selection.GetFiltered<GameObject>(
                     SelectionMode.Assets))
        {
            string prizeName = "Prize_" + source.name;
            string path = OutputFolder + "/" +
                          prizeName + ".prefab";

            if (AssetDatabase.LoadAssetAtPath<GameObject>(path))
            {
                Debug.LogWarning("作成済み：" + prizeName);
                continue;
            }

            GameObject root = new GameObject(prizeName);

            try
            {
                root.tag = "Prize";

                GameObject model =
                    PrefabUtility.InstantiatePrefab(
                        source, root.transform) as GameObject;

                if (model == null)
                    continue;

                model.transform.localPosition = Vector3.zero;

                if (model.GetComponentInChildren<Rigidbody>(true) ||
                    model.GetComponentInChildren<Collider>(true))
                {
                    Debug.LogWarning(
                        "既存の物理設定あり：" + prizeName);
                    continue;
                }

                Bounds bounds = GetBounds(model);

                // ピンの長手方向をY軸に合わせる。
                if (shape == Shape.BowlingPin)
                {
                    int axis = LongestAxis(bounds.size);

                    Vector3 direction =
                        axis == 0 ? Vector3.right :
                        axis == 1 ? Vector3.up :
                                    Vector3.forward;

                    model.transform.rotation =
                        Quaternion.FromToRotation(
                            direction, Vector3.up)
                        * model.transform.rotation;

                    bounds = GetBounds(model);
                }

                float maxSize = Mathf.Max(
                    bounds.size.x,
                    bounds.size.y,
                    bounds.size.z);

                if (maxSize <= 0f) continue;

                // モデルの中心・基本サイズを調整。
                model.transform.position -= bounds.center;

                float factor = normalSize / 0.4f / maxSize;

                model.transform.localScale *= factor;
                model.transform.localPosition *= factor;

                bounds = GetBounds(model);

                Rigidbody rb = root.AddComponent<Rigidbody>();

                rb.mass = 1f;
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.collisionDetectionMode =
                    CollisionDetectionMode.ContinuousDynamic;

                GameObject colliderObject =
                    new GameObject(source.name + "_Collider");

                colliderObject.transform.SetParent(
                    root.transform, false);

                if (shape == Shape.Box)
                {
                    BoxCollider box =
                        colliderObject.AddComponent<BoxCollider>();

                    box.center = bounds.center;
                    box.size = bounds.size;
                }
                else if (shape == Shape.Capsule)
                {
                    int axis = LongestAxis(bounds.size);

                    CapsuleCollider capsule =
                        colliderObject.AddComponent<CapsuleCollider>();

                    capsule.center = bounds.center;
                    capsule.direction = axis;

                    capsule.radius = Mathf.Max(
                        bounds.size[(axis + 1) % 3],
                        bounds.size[(axis + 2) % 3]) / 2f;

                    capsule.height = bounds.size[axis];
                }
                else
                {
                    float h = bounds.size.y;
                    float w = Mathf.Max(
                        bounds.size.x, bounds.size.z);

                    // ピンの胴体。
                    CapsuleCollider body =
                        colliderObject.AddComponent<CapsuleCollider>();

                    body.direction = 1;
                    body.center = bounds.center
                        + Vector3.down * h * 0.19f;
                    body.radius = w * 0.5f;
                    body.height = Mathf.Max(
                        h * 0.62f, body.radius * 2f);

                    // ピンの首・頭部。
                    CapsuleCollider head =
                        colliderObject.AddComponent<CapsuleCollider>();

                    head.direction = 1;
                    head.center = bounds.center
                        + Vector3.up * h * 0.26f;
                    head.radius = w * 0.25f;
                    head.height = Mathf.Max(
                        h * 0.48f, head.radius * 2f);
                }

                root.transform.localScale =
                    Vector3.one * 0.4f;

                GameObject prefab =
                    PrefabUtility.SaveAsPrefabAsset(root, path);

                // 確認用としてHierarchyにも追加。
                if (prefab != null)
                {
                    GameObject instance =
                        PrefabUtility.InstantiatePrefab(prefab)
                        as GameObject;

                    if (instance != null)
                    {
                        instance.transform.position =
                            new Vector3(index * 2f, 10f, 0f);

                        Undo.RegisterCreatedObjectUndo(
                            instance, "Create Prize");

                        index++;
                    }

                    Debug.Log("景品作成：" + prizeName);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static Bounds GetBounds(GameObject model)
    {
        Renderer[] renderers =
            model.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
            return new Bounds();

        Bounds bounds = renderers[0].bounds;

        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }

    private static int LongestAxis(Vector3 size)
    {
        if (size.x >= size.y && size.x >= size.z)
            return 0;

        return size.y >= size.z ? 1 : 2;
    }
}