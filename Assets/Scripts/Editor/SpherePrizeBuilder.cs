using UnityEngine;
using UnityEditor;

public static class SpherePrizeBuilder
{
    private const string OutputFolder =
        "Assets/Prize/PrizePrefabs";

    private const float NormalScale = 0.4f;
    private const float NormalDiameter = 0.7848f;

    [MenuItem("Tools/Prize/Create Sphere Prizes")]
    private static void CreateSpherePrizes()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Playモードを終了してください。");
            return;
        }

        if (!AssetDatabase.IsValidFolder(OutputFolder))
        {
            AssetDatabase.CreateFolder(
                "Assets/Prize", "PrizePrefabs");
        }

        foreach (GameObject source in
                 Selection.GetFiltered<GameObject>(
                     SelectionMode.Assets))
        {
            CreatePrize(source);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void CreatePrize(GameObject source)
    {
        string prizeName = "Prize_" + source.name;
        string path = OutputFolder + "/" + prizeName + ".prefab";

        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
        {
            Debug.LogWarning("作成済み：" + prizeName);
            return;
        }

        GameObject root = new GameObject(prizeName);

        try
        {
            root.tag = "Prize";

            GameObject model =
                PrefabUtility.InstantiatePrefab(
                    source, root.transform) as GameObject;

            if (model == null) return;

            model.name = source.name;
            model.tag = "Untagged";
            model.transform.localPosition = Vector3.zero;

            if (model.GetComponentInChildren<Collider>(true) != null ||
                model.GetComponentInChildren<Rigidbody>(true) != null)
            {
                Debug.LogWarning(
                    "既存の物理設定あり：" + prizeName);
                return;
            }

            Renderer[] renderers =
                model.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;

            foreach (Renderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            float diameter = Mathf.Max(
                bounds.size.x,
                bounds.size.y,
                bounds.size.z);

            if (diameter <= 0f) return;

            float baseDiameter =
                NormalDiameter / NormalScale;

            // モデルの中心を親の原点に合わせる。
            model.transform.position -= bounds.center;

            // 景品の基本サイズを統一する。
            float factor = baseDiameter / diameter;

            model.transform.localScale *= factor;
            model.transform.localPosition *= factor;

            // Rigidbodyは親に設定する。
            Rigidbody rb = root.AddComponent<Rigidbody>();

            rb.mass = 1f;
            rb.drag = 0f;
            rb.angularDrag = 0.05f;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode =
                CollisionDetectionMode.ContinuousDynamic;

            // Collider専用の子オブジェクトを作成する。
            GameObject colliderObject =
                new GameObject(source.name + "_Collider");

            colliderObject.transform.SetParent(
                root.transform, false);

            SphereCollider sphere =
                colliderObject.AddComponent<SphereCollider>();

            sphere.center = Vector3.zero;
            sphere.radius = baseDiameter / 2f;
            sphere.isTrigger = false;

            // 難易度変更用のScale。
            root.transform.localScale =
                Vector3.one * NormalScale;

            PrefabUtility.SaveAsPrefabAsset(root, path);

            Debug.Log("景品Prefab作成：" + prizeName);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}