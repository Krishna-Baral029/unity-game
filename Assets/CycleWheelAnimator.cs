using UnityEngine;
using UnityEngine.Serialization;
using System.Collections.Generic;

public class CycleWheelAnimator : MonoBehaviour
{
    public Transform[] wheels;
    public Transform[] extraWheelParts;
    public bool useManualExtraWheelParts = false;

    [FormerlySerializedAs("localSpinAxis")]
    public Vector3 overrideLocalRollingAxis = Vector3.zero;
    public bool autoFindWheels = true;
    public bool autoAttachWheelDetails = true;
    public float maxAttachedDetailSize = 0.55f;

    public float wheelRadius = 0.35f;
    public float spinDirection = 1f;

    private readonly List<WheelPart> rotatingParts = new List<WheelPart>();
    private readonly List<AttachedWheelPart> attachedParts = new List<AttachedWheelPart>();
    private Vector3 lastPosition;
    private CycleController cycleController;

    private class WheelPart
    {
        public Transform VisualTransform;
        public Transform PivotTransform;
        public Transform OriginalParent;
        public Quaternion StartLocalRotation;
        public Vector3 LocalAxis;
        public float Angle;
        public float AttachRadius;
        public float RollingRadius;
        public float HalfThickness;
    }

    private class AttachedWheelPart
    {
        public Transform VisualTransform;
        public Transform OriginalParent;
    }

    void OnEnable()
    {
        cycleController = GetComponent<CycleController>();
        CacheWheelParts();
        lastPosition = transform.position;
    }

    void LateUpdate()
    {
        float forwardDistance = GetForwardDistance();
        if (Mathf.Abs(forwardDistance) < 0.00001f)
        {
            lastPosition = transform.position;
            return;
        }

        float degrees = forwardDistance / Mathf.Max(wheelRadius, 0.001f) * Mathf.Rad2Deg * spinDirection;

        for (int i = 0; i < rotatingParts.Count; i++)
        {
            WheelPart part = rotatingParts[i];
            if (part == null || part.PivotTransform == null) continue;

            part.Angle += degrees;
            part.PivotTransform.localRotation = part.StartLocalRotation * Quaternion.AngleAxis(part.Angle, part.LocalAxis);
        }

        lastPosition = transform.position;
    }

    void OnDisable()
    {
        RestoreWheelParts();
    }

    private float GetForwardDistance()
    {
        if (cycleController != null)
        {
            return cycleController.CurrentSpeed * Time.deltaTime;
        }

        Vector3 movement = transform.position - lastPosition;
        return Vector3.Dot(movement, transform.forward);
    }

    private Vector3 GetSafeLocalAxis()
    {
        return overrideLocalRollingAxis.sqrMagnitude > 0.0001f ? overrideLocalRollingAxis.normalized : Vector3.zero;
    }

    private void CacheWheelParts()
    {
        rotatingParts.Clear();
        attachedParts.Clear();

        Transform searchRoot = transform.Find("Visual");
        if (searchRoot == null) searchRoot = transform;

        if (wheels != null)
        {
            foreach (Transform wheel in wheels)
            {
                if (wheel == null) continue;
                AddWheel(wheel);
            }
        }

        Renderer[] renderers = searchRoot.GetComponentsInChildren<Renderer>(true);

        if (rotatingParts.Count == 0 && autoFindWheels)
        {
            List<Renderer> wheelRenderers = FindMainWheelRenderers(renderers);

            foreach (Renderer wheelRenderer in wheelRenderers)
            {
                AddWheel(wheelRenderer.transform);
            }
        }

        if (useManualExtraWheelParts && extraWheelParts != null)
        {
            foreach (Transform extraPart in extraWheelParts)
            {
                if (extraPart == null) continue;
                AttachToNearestWheel(extraPart);
            }
        }

        if (autoAttachWheelDetails)
        {
            AttachNamedWheelDetails(renderers);
        }

        if (rotatingParts.Count == 0)
        {
            Debug.LogWarning("[WheelAnimator] No wheel parts found to animate.", this);
        }
    }

    private void AddWheel(Transform part)
    {
        if (part == null) return;
        for (int i = 0; i < rotatingParts.Count; i++)
        {
            if (rotatingParts[i].VisualTransform == part) return;
        }

        Transform pivot = CreateCenteredPivot(part);
        Vector3 localAxis = GetWheelLocalAxis(part);
        Bounds wheelBounds = GetPartBounds(part);
        float rollingRadius;
        float halfThickness;
        GetWheelPlaneMetrics(wheelBounds, pivot, localAxis, out rollingRadius, out halfThickness);

        rotatingParts.Add(new WheelPart
        {
            VisualTransform = part,
            PivotTransform = pivot,
            OriginalParent = pivot.parent,
            StartLocalRotation = pivot.localRotation,
            LocalAxis = localAxis,
            Angle = 0f,
            AttachRadius = GetWheelAttachRadius(rollingRadius),
            RollingRadius = rollingRadius,
            HalfThickness = halfThickness
        });
    }

    private void AttachNamedWheelDetails(Renderer[] renderers)
    {
        if (renderers == null || rotatingParts.Count == 0) return;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !IsWheelValveCandidate(renderer)) continue;
            AttachToNearestWheel(renderer.transform, IsExactWheelValveName(renderer.name));
        }
    }

    private void AttachToNearestWheel(Transform part, bool forceNamedWheelDetail = false)
    {
        if (part == null || rotatingParts.Count == 0) return;
        if (IsAlreadyRotating(part) || IsAlreadyAttached(part)) return;

        Bounds partBounds = GetPartBounds(part);
        if (!forceNamedWheelDetail && !IsSmallWheelDetail(partBounds)) return;

        WheelPart nearestWheel = FindNearestWheel(partBounds);
        if (nearestWheel == null && forceNamedWheelDetail)
        {
            nearestWheel = FindNearestWheelByDistance(partBounds.center);
        }

        if (nearestWheel == null || nearestWheel.PivotTransform == null) return;

        attachedParts.Add(new AttachedWheelPart
        {
            VisualTransform = part,
            OriginalParent = part.parent
        });

        part.SetParent(nearestWheel.PivotTransform, true);
    }

    private WheelPart FindNearestWheel(Bounds partBounds)
    {
        WheelPart nearestWheel = null;
        float nearestScore = float.MaxValue;

        for (int i = 0; i < rotatingParts.Count; i++)
        {
            WheelPart wheel = rotatingParts[i];
            if (wheel == null || wheel.PivotTransform == null) continue;

            float score;
            if (!TryGetWheelDetailScore(partBounds, wheel, out score)) continue;
            if (score < nearestScore)
            {
                nearestScore = score;
                nearestWheel = wheel;
            }
        }

        return nearestWheel;
    }

    private WheelPart FindNearestWheelByDistance(Vector3 position)
    {
        WheelPart nearestWheel = null;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < rotatingParts.Count; i++)
        {
            WheelPart wheel = rotatingParts[i];
            if (wheel == null || wheel.PivotTransform == null) continue;

            float distance = Vector3.SqrMagnitude(position - wheel.PivotTransform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestWheel = wheel;
            }
        }

        return nearestWheel;
    }

    private bool TryGetWheelDetailScore(Bounds partBounds, WheelPart wheel, out float score)
    {
        score = float.MaxValue;

        Vector3 offset = partBounds.center - wheel.PivotTransform.position;
        Vector3 worldAxis = wheel.PivotTransform.TransformDirection(wheel.LocalAxis).normalized;
        float axialDistance = Mathf.Abs(Vector3.Dot(offset, worldAxis));
        float radialDistance = GetRadialDistance(offset, worldAxis);

        float detailRadius = partBounds.extents.magnitude;
        float minRadius = Mathf.Max(wheel.RollingRadius * 0.55f, wheelRadius * 0.25f);
        float maxRadius = wheel.RollingRadius * 1.18f + detailRadius;
        float maxAxialDistance = Mathf.Max(wheel.HalfThickness + detailRadius, wheel.RollingRadius * 0.18f);

        if (radialDistance < minRadius || radialDistance > maxRadius) return false;
        if (axialDistance > maxAxialDistance) return false;

        score = Mathf.Abs(radialDistance - wheel.RollingRadius) + axialDistance;
        return true;
    }

    private bool IsSmallWheelDetail(Bounds bounds)
    {
        Vector3 size = bounds.size;
        float largestDimension = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        float allowedSize = Mathf.Max(maxAttachedDetailSize, wheelRadius * 0.18f);

        return largestDimension <= allowedSize;
    }

    private bool IsAlreadyRotating(Transform part)
    {
        for (int i = 0; i < rotatingParts.Count; i++)
        {
            WheelPart wheel = rotatingParts[i];
            if (wheel == null) continue;

            if (wheel.VisualTransform != null &&
                (part == wheel.VisualTransform || part.IsChildOf(wheel.VisualTransform)))
            {
                return true;
            }

            if (wheel.PivotTransform != null &&
                (part == wheel.PivotTransform || part.IsChildOf(wheel.PivotTransform)))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsAlreadyAttached(Transform part)
    {
        for (int i = 0; i < attachedParts.Count; i++)
        {
            AttachedWheelPart attachedPart = attachedParts[i];
            if (attachedPart == null || attachedPart.VisualTransform == null) continue;

            if (part == attachedPart.VisualTransform || part.IsChildOf(attachedPart.VisualTransform))
            {
                return true;
            }
        }

        return false;
    }

    private Transform CreateCenteredPivot(Transform part)
    {
        Bounds bounds = GetPartBounds(part);
        Transform originalParent = part.parent;

        GameObject pivotObject = new GameObject(part.name + "_RollingPivot");
        Transform pivot = pivotObject.transform;
        pivot.SetParent(originalParent, false);
        pivot.position = bounds.center;
        pivot.rotation = part.rotation;
        pivot.localScale = Vector3.one;

        part.SetParent(pivot, true);
        return pivot;
    }

    private Bounds GetPartBounds(Transform part)
    {
        Renderer[] renderers = part.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return new Bounds(part.position, Vector3.one * wheelRadius * 2f);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private void RestoreWheelParts()
    {
        for (int i = 0; i < attachedParts.Count; i++)
        {
            AttachedWheelPart attachedPart = attachedParts[i];
            if (attachedPart == null || attachedPart.VisualTransform == null) continue;

            attachedPart.VisualTransform.SetParent(attachedPart.OriginalParent, true);
        }

        for (int i = 0; i < rotatingParts.Count; i++)
        {
            WheelPart part = rotatingParts[i];
            if (part == null) continue;

            if (part.VisualTransform != null)
            {
                part.VisualTransform.SetParent(part.OriginalParent, true);
            }

            if (part.PivotTransform != null)
            {
                Destroy(part.PivotTransform.gameObject);
            }
        }

        attachedParts.Clear();
        rotatingParts.Clear();
    }

    private float GetWheelAttachRadius(float rollingRadius)
    {
        return Mathf.Max(rollingRadius, wheelRadius) * 1.25f + maxAttachedDetailSize;
    }

    private void GetWheelPlaneMetrics(Bounds bounds, Transform pivot, Vector3 localAxis, out float rollingRadius, out float halfThickness)
    {
        Vector3 worldAxis = pivot.TransformDirection(localAxis).normalized;
        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;

        rollingRadius = 0f;
        halfThickness = 0f;

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = center + Vector3.Scale(extents, new Vector3(x, y, z));
                    Vector3 offset = corner - pivot.position;
                    float axialDistance = Mathf.Abs(Vector3.Dot(offset, worldAxis));
                    float radialDistance = GetRadialDistance(offset, worldAxis);

                    rollingRadius = Mathf.Max(rollingRadius, radialDistance);
                    halfThickness = Mathf.Max(halfThickness, axialDistance);
                }
            }
        }

        rollingRadius = Mathf.Max(rollingRadius, wheelRadius);
        halfThickness = Mathf.Max(halfThickness, 0.01f);
    }

    private float GetRadialDistance(Vector3 offset, Vector3 worldAxis)
    {
        float axialDistance = Vector3.Dot(offset, worldAxis);
        float radialSqr = Mathf.Max(0f, offset.sqrMagnitude - axialDistance * axialDistance);
        return Mathf.Sqrt(radialSqr);
    }

    private Vector3 GetWheelLocalAxis(Transform part)
    {
        Vector3 manualAxis = GetSafeLocalAxis();
        if (manualAxis != Vector3.zero)
        {
            return manualAxis;
        }

        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer == null)
        {
            return Vector3.forward;
        }

        Vector3 size = renderer.localBounds.size;

        if (size.x <= size.y && size.x <= size.z) return Vector3.right;
        if (size.y <= size.x && size.y <= size.z) return Vector3.up;
        return Vector3.forward;
    }

    private List<Renderer> FindMainWheelRenderers(Renderer[] renderers)
    {
        List<Renderer> candidates = new List<Renderer>();

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !IsWheelName(renderer.name)) continue;

            Vector3 size = renderer.bounds.size;
            float[] dimensions = { size.x, size.y, size.z };
            System.Array.Sort(dimensions);

            float thin = dimensions[0];
            float roundA = dimensions[1];
            float roundB = dimensions[2];

            bool looksLikeWheel =
                roundA > 0.6f &&
                roundB > 0.6f &&
                Mathf.Abs(roundA - roundB) < roundB * 0.35f &&
                thin < roundB * 0.55f;

            if (looksLikeWheel)
            {
                candidates.Add(renderer);
            }
        }

        candidates.Sort((a, b) => b.bounds.size.magnitude.CompareTo(a.bounds.size.magnitude));

        List<Renderer> result = new List<Renderer>();
        foreach (Renderer candidate in candidates)
        {
            bool duplicateWheel = false;
            foreach (Renderer selected in result)
            {
                if (Vector3.Distance(candidate.bounds.center, selected.bounds.center) < 0.75f)
                {
                    duplicateWheel = true;
                    break;
                }
            }

            if (duplicateWheel) continue;

            result.Add(candidate);
            if (result.Count == 2) break;
        }

        return result;
    }

    private bool IsWheelName(string objectName)
    {
        string lowerName = objectName.ToLowerInvariant();

        return lowerName.Contains("tire") ||
               lowerName.Contains("tyre") ||
               lowerName.Contains("rim");
    }

    private bool IsWheelValveCandidate(Renderer renderer)
    {
        string objectName = renderer.name;
        string lowerName = objectName.ToLowerInvariant();

        if (IsExactWheelValveName(lowerName))
        {
            return true;
        }

        if (lowerName.Contains("valve") ||
            lowerName.Contains("nozzle") ||
            lowerName.Contains("air"))
        {
            return true;
        }

        return false;
    }

    private bool IsExactWheelValveName(string objectName)
    {
        string lowerName = objectName.ToLowerInvariant();

        return lowerName == "polysurface805_rim_0" ||
               lowerName == "polysurface804_tire_0" ||
               lowerName == "pcylinder110_tire_0" ||
               lowerName == "pcylinder109_rim_0";
    }
}
