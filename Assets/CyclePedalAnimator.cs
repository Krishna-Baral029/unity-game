using UnityEngine;

public class CyclePedalAnimator : MonoBehaviour
{
    public Transform pivotReference;
    public Transform[] rotatingParts;
    public Vector3 localSpinAxis = Vector3.right;
    public float degreesPerUnit = 4f;
    public float degreesPerSpeed = 28f;
    public float maxDegreesPerSecond = 360f;
    public float cadenceSmooth = 8f;
    public float spinDirection = 1f;
    public bool keepPartsLevel;

    private Transform pedalPivot;
    private Vector3 lastPosition;
    private CycleController cycleController;
    private float currentDegreesPerSecond;
    private Transform[] levelParts;
    private Quaternion[] levelPartRotations;

    void OnEnable()
    {
        CreateRuntimePivot();
        cycleController = GetComponent<CycleController>();
        lastPosition = transform.position;
    }

    void LateUpdate()
    {
        float forwardSpeed = GetForwardSpeed();

        if (pedalPivot != null)
        {
            float targetDegreesPerSecond = Mathf.Clamp(Mathf.Abs(forwardSpeed) * degreesPerSpeed, 0f, maxDegreesPerSecond);
            currentDegreesPerSecond = Mathf.Lerp(currentDegreesPerSecond, targetDegreesPerSecond, cadenceSmooth * Time.deltaTime);
            float direction = Mathf.Sign(forwardSpeed);
            if (Mathf.Approximately(direction, 0f)) direction = 1f;
            float degrees = currentDegreesPerSecond * Time.deltaTime * direction * spinDirection;

            pedalPivot.Rotate(localSpinAxis, degrees, Space.Self);
        }

        KeepLevelPartsUpright();
        lastPosition = transform.position;
    }

    private void CreateRuntimePivot()
    {
        if (rotatingParts == null || rotatingParts.Length == 0)
        {
            ResolveRotatingParts();
        }

        if (rotatingParts == null || rotatingParts.Length == 0)
        {
            pedalPivot = null;
            return;
        }

        Transform firstPart = null;
        for (int i = 0; i < rotatingParts.Length; i++)
        {
            if (rotatingParts[i] != null)
            {
                firstPart = rotatingParts[i];
                break;
            }
        }

        if (firstPart == null)
        {
            pedalPivot = null;
            return;
        }

        Vector3 pivotPosition = GetPivotPosition(firstPart.position);
        GameObject pivotObject = new GameObject("Crank_Pedal_SpinPivot");
        pedalPivot = pivotObject.transform;
        pedalPivot.SetParent(firstPart.parent, false);
        pedalPivot.position = pivotPosition;
        pedalPivot.rotation = transform.rotation;
        pedalPivot.localScale = Vector3.one;

        for (int i = 0; i < rotatingParts.Length; i++)
        {
            if (rotatingParts[i] != null)
            {
                rotatingParts[i].SetParent(pedalPivot, true);
            }
        }

        CacheLevelParts();
    }

    private Vector3 GetPivotPosition(Vector3 fallbackPosition)
    {
        Transform source = pivotReference != null ? pivotReference : null;
        if (source == null && rotatingParts != null)
        {
            for (int i = 0; i < rotatingParts.Length; i++)
            {
                if (rotatingParts[i] != null)
                {
                    source = rotatingParts[i];
                    break;
                }
            }
        }

        if (source == null) return fallbackPosition;

        Renderer[] renderers = source.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return source.position;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds.center;
    }

    private void CacheLevelParts()
    {
        levelParts = new Transform[0];
        levelPartRotations = new Quaternion[0];

        if (!keepPartsLevel || rotatingParts == null) return;

        var parts = new System.Collections.Generic.List<Transform>();
        var rotations = new System.Collections.Generic.List<Quaternion>();

        for (int i = 0; i < rotatingParts.Length; i++)
        {
            if (rotatingParts[i] == null) continue;

            Transform[] children = rotatingParts[i].GetComponentsInChildren<Transform>(true);
            for (int j = 0; j < children.Length; j++)
            {
                string childName = children[j].name.ToLowerInvariant();
                if (childName.Contains("pedal"))
                {
                    parts.Add(children[j]);
                    rotations.Add(children[j].rotation);
                }
            }
        }

        levelParts = parts.ToArray();
        levelPartRotations = rotations.ToArray();   
    }

    private void ResolveRotatingParts()
    {
        Transform searchRoot = transform.Find("Visual");
        if (searchRoot == null) searchRoot = transform;

        System.Collections.Generic.List<Transform> parts = new System.Collections.Generic.List<Transform>();

        foreach (Transform child in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            Renderer r = child.GetComponent<Renderer>();
            if (r == null) continue;

            Vector3 localPos = transform.InverseTransformPoint(r.bounds.center);
            if (Mathf.Abs(localPos.x) < 0.35f && localPos.y > 0.15f && localPos.y < 0.55f && Mathf.Abs(localPos.z) < 0.3f)
            {
                if (r.bounds.size.magnitude < 0.05f) continue;
                parts.Add(child);
            }
        }

        if (parts.Count > 0)
        {
            rotatingParts = parts.ToArray();
            Debug.Log("[PedalAnimator] Auto-resolved " + parts.Count + " rotating parts for pedals.");
        }
    }

    private void KeepLevelPartsUpright()
    {
        if (!keepPartsLevel || levelParts == null || levelPartRotations == null) return;

        for (int i = 0; i < levelParts.Length && i < levelPartRotations.Length; i++)
        {
            if (levelParts[i] != null)
            {
                levelParts[i].rotation = levelPartRotations[i];
            }
        }
    }
    
    private float GetForwardSpeed()
    {
        if (cycleController != null)
        {
            return cycleController.CurrentSpeed;
        }

        if (Time.deltaTime <= 0f) return 0f;

        Vector3 movement = transform.position - lastPosition;
        return Vector3.Dot(movement, transform.forward) / Time.deltaTime;
    }
}
