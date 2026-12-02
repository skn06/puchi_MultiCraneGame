using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class RopeController : MonoBehaviour
{
    [SerializeField] private Transform topPoint;
    [SerializeField] private Transform bottomPoint;

    [Header("Rope Settings")]
    [SerializeField] private float ropeWidth = 0.1f;

    private LineRenderer lineRenderer;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
        lineRenderer.useWorldSpace = true;

        lineRenderer.startWidth = ropeWidth;
        lineRenderer.endWidth = ropeWidth;
    }

    private void LateUpdate()
    {
        if (topPoint == null || bottomPoint == null) return;

        lineRenderer.SetPosition(0, topPoint.position);
        lineRenderer.SetPosition(1, bottomPoint.position);
    }
}