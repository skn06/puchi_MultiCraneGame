
using System.Collections.Generic;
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
        BowlingPin,
        Tetrahedron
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

    [MenuItem("Tools/Prize/Create Tetrahedron Prizes")]
    private static void CreateTetrahedrons()
    {
        Build(Shape.Tetrahedron, 0.9f);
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
                    shape == Shape.Tetrahedron
                    ? CollisionDetectionMode.ContinuousSpeculative
                    : CollisionDetectionMode.ContinuousDynamic;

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
                else if (shape == Shape.Tetrahedron)
                {
                    Mesh mesh = CreateTetrahedronMesh(
                        model, colliderObject.transform);

                    if (mesh == null)
                    {
                        Debug.LogError(
                            "三角錐Colliderの生成失敗：" + prizeName);
                        continue;
                    }

                    string meshPath =
                        AssetDatabase.GenerateUniqueAssetPath(
                            OutputFolder + "/" +
                            prizeName + "_ColliderMesh.asset");

                    AssetDatabase.CreateAsset(mesh, meshPath);

                    MeshCollider meshCollider =
                        colliderObject.AddComponent<MeshCollider>();

                    meshCollider.convex = true;
                    meshCollider.sharedMesh = mesh;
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

    private static Mesh CreateTetrahedronMesh(
        GameObject model, Transform colliderTransform)
    {
        List<Vector3> points = new List<Vector3>();

        // モデルを構成する全メッシュの頂点を取得。
        foreach (MeshFilter filter in
                 model.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null)
                continue;

            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 worldPoint =
                    filter.transform.TransformPoint(vertex);

                points.Add(
                    colliderTransform.InverseTransformPoint(
                        worldPoint));
            }
        }

        if (points.Count < 4)
            return null;

        Bounds bounds = new Bounds(points[0], Vector3.zero);

        foreach (Vector3 point in points)
            bounds.Encapsulate(point);

        Vector3[] corners = new Vector3[4];

        float best = -1f;

        // 1番目：中心から最も遠い頂点。
        foreach (Vector3 point in points)
        {
            float d = (point - bounds.center).sqrMagnitude;

            if (d > best)
            {
                best = d;
                corners[0] = point;
            }
        }

        best = -1f;

        // 2番目：1番目から最も遠い頂点。
        foreach (Vector3 point in points)
        {
            float d = (point - corners[0]).sqrMagnitude;

            if (d > best)
            {
                best = d;
                corners[1] = point;
            }
        }

        Vector3 edge = corners[1] - corners[0];

        if (edge.sqrMagnitude < 0.000001f)
            return null;

        best = -1f;

        // 3番目：最初の2頂点を結ぶ直線から最も遠い頂点。
        foreach (Vector3 point in points)
        {
            float d = Vector3.Cross(
                edge.normalized,
                point - corners[0]).sqrMagnitude;

            if (d > best)
            {
                best = d;
                corners[2] = point;
            }
        }

        Vector3 normal = Vector3.Cross(
            corners[1] - corners[0],
            corners[2] - corners[0]);

        if (normal.sqrMagnitude < 0.000001f)
            return null;

        normal.Normalize();

        best = -1f;

        // 4番目：最初の3頂点が作る平面から最も遠い頂点。
        foreach (Vector3 point in points)
        {
            float d = Mathf.Abs(Vector3.Dot(
                normal, point - corners[0]));

            if (d > best)
            {
                best = d;
                corners[3] = point;
            }
        }

        if (best < 0.0001f)
            return null;

        Vector3 center =
            (corners[0] + corners[1] +
             corners[2] + corners[3]) / 4f;

        int[] triangles =
        {
            0, 1, 2,
            0, 3, 1,
            0, 2, 3,
            1, 3, 2
        };

        float expansion = 1f;

        // 各面を外向きにそろえ、
        // モデル全体を覆うための拡大率を算出。
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = corners[triangles[i]];
            Vector3 b = corners[triangles[i + 1]];
            Vector3 c = corners[triangles[i + 2]];

            Vector3 faceNormal =
                Vector3.Cross(b - a, c - a).normalized;

            if (Vector3.Dot(faceNormal, center - a) > 0f)
            {
                int temp = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = temp;

                faceNormal = -faceNormal;
            }

            float distance =
                Vector3.Dot(faceNormal, a - center);

            if (distance <= 0.000001f)
                return null;

            foreach (Vector3 point in points)
            {
                float ratio = Vector3.Dot(
                    faceNormal, point - center) / distance;

                expansion = Mathf.Max(expansion, ratio);
            }
        }

        if (expansion > 1.08f)
        {
            Debug.LogWarning(
                "三角錐Colliderが大きめです。形状を確認してください：" +
                expansion.ToString("F3"));
        }

        for (int i = 0; i < corners.Length; i++)
        {
            corners[i] =
                center + (corners[i] - center) * expansion;
        }

        Mesh mesh = new Mesh();
        mesh.name = model.name + "_TetrahedronCollider";
        mesh.vertices = corners;
        mesh.triangles = triangles;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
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
