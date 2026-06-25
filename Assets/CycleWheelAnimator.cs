using UnityEngine;

public class CycleWheelAnimator : MonoBehaviour
{
    public Transform[] wheels;
    public Transform[] extraWheelParts;
    public Vector3 localSpinAxis = Vector3.forward;
    public float wheelRadius = 2.2f;
    public float spinDirection = -1f;

    private Transform[] wheelPivots;
    private Vector3 lastPosition;

    void OnEnable()
    {
        CreateRuntimePivots();
        lastPosition = transform.position;
    }

    void LateUpdate()
    {
        if (wheelPivots == null || wheelPivots.Length == 0 || wheelRadius <= 0f)
        {
            lastPosition = transform.position;
            return;
        }

        Vector3 movement = transform.position - lastPosition;
        float forwardDistance = Vector3.Dot(movement, transform.forward);
        float degrees = forwardDistance / wheelRadius * Mathf.Rad2Deg * spinDirection;

        for (int i = 0; i < wheelPivots.Length; i++)
        {
            if (wheelPivots[i] != null)
            {
                wheelPivots[i].Rotate(localSpinAxis, degrees, Space.Self);
            }
        }

        lastPosition = transform.position;
    }

    private void CreateRuntimePivots()
    {
        if (wheels == null || wheels.Length == 0)
        {
            wheelPivots = null;
            return;
        }

        wheelPivots = new Transform[wheels.Length];

        for (int i = 0; i < wheels.Length; i++)
        {
            Transform wheel = wheels[i];
            if (wheel == null)
            {
                continue;
            }

            Renderer[] renderers = wheel.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                wheelPivots[i] = wheel;
                continue;
            }

            Bounds bounds = renderers[0].bounds;
            for (int j = 1; j < renderers.Length; j++)
            {
                bounds.Encapsulate(renderers[j].bounds);
            }

            GameObject pivotObject = new GameObject(wheel.name + "_SpinPivot");
            Transform pivot = pivotObject.transform;
            Transform originalParent = wheel.parent;
            pivot.SetParent(originalParent, false);
            pivot.position = bounds.center;
            pivot.rotation = wheel.rotation;
            pivot.localScale = Vector3.one;

            wheel.SetParent(pivot, true);
            wheelPivots[i] = pivot;
        }

        AttachExtraPartsToNearestPivot();
    }

    private void AttachExtraPartsToNearestPivot()
    {
        if (extraWheelParts == null || wheelPivots == null)
        {
            return;
        }

        for (int i = 0; i < extraWheelParts.Length; i++)
        {
            Transform part = extraWheelParts[i];
            if (part == null)
            {
                continue;
            }

            Transform nearestPivot = null;
            float nearestDistance = float.MaxValue;

            for (int j = 0; j < wheelPivots.Length; j++)
            {
                if (wheelPivots[j] == null)
                {
                    continue;
                }

                float distance = Vector3.SqrMagnitude(part.position - wheelPivots[j].position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestPivot = wheelPivots[j];
                }
            }

            if (nearestPivot != null)
            {
                part.SetParent(nearestPivot, true);
            }
        }
    }
}
