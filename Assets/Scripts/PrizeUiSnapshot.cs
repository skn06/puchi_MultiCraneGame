using UnityEngine;

public static class PrizeUiSnapshot
{
    public static Texture2D Capture(Rigidbody prize)
    {
        if (prize == null) return null;

        int layer = LayerMask.NameToLayer("ResultPrize");

        if (layer < 0)
        {
            Debug.LogWarning("ResultPrize Layer not found.");
            return null;
        }

        Renderer[] renderers =
            prize.GetComponentsInChildren<Renderer>();

        Bounds bounds = new Bounds();
        bool found = false;

        foreach (Renderer r in renderers)
        {
            if (!r.enabled) continue;
            if (r.gameObject.layer != layer) continue;

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        if (!found) return null;

        Camera originalCamera =
            prize.GetComponentInParent<Camera>();

        GameObject cameraObject =
            new GameObject("PrizeUiSnapshotCamera");

        Camera camera =
            cameraObject.AddComponent<Camera>();

        cameraObject.hideFlags = HideFlags.HideAndDontSave;

        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.cullingMask = 1 << layer;
        camera.orthographic = true;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.useOcclusionCulling = false;

        float radius =
            Mathf.Max(bounds.extents.magnitude, 0.05f);

        float distance = radius * 3f + 0.1f;

        camera.transform.rotation =
            originalCamera != null
            ? originalCamera.transform.rotation
            : Quaternion.Euler(0f, 180f, 0f);

        camera.transform.position =
            bounds.center
            - camera.transform.forward * distance;

        camera.orthographicSize = radius * 1.08f;

        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = distance + radius * 2f;
        camera.aspect = 1f;

        const int size = 256;

        RenderTexture target =
            RenderTexture.GetTemporary(
                size,
                size,
                24,
                RenderTextureFormat.ARGB32
            );

        RenderTexture previous = RenderTexture.active;

        Texture2D image = null;

        try
        {
            camera.targetTexture = target;
            camera.Render();

            RenderTexture.active = target;

            image = new Texture2D(
                size,
                size,
                TextureFormat.RGBA32,
                false
            );

            image.ReadPixels(
                new Rect(0, 0, size, size),
                0,
                0
            );

            image.Apply();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;

            RenderTexture.ReleaseTemporary(target);

            Object.Destroy(cameraObject);
        }

        return image;
    }
}