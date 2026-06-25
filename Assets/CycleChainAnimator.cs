using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class CycleChainAnimator : MonoBehaviour
{
    public Transform chainRoot;
    public CycleController cycleController;
    public GameObject chainLinkPrefab;
    public string chainLinkAssetPath = "Assets/Chain_Link_Full.glb";
    public float speedScale = 0.35f;
    public bool invertDirection;
    public bool animateInPlayModeOnly = true;
    // Runtime chain must use the clean GLB link. Moving the 252 loose imported chain mesh pieces deforms the link shapes.
    public bool hideOriginalChain = true;
    public bool animateOriginalChainMeshes = false;
    public int linkCount = 84;
    public int meshesPerOriginalLink = 3;
    public Vector3 linkRotationOffset = Vector3.zero;
    public Vector3 linkScale = Vector3.one;

    private const int ChainSampleCount = 720;
    private const float MinSegmentLength = 0.000001f;

    private readonly List<ChainLink> chainLinks = new List<ChainLink>();
    private readonly List<AuthoredChainLink> authoredChainLinks = new List<AuthoredChainLink>();
    private readonly List<ChainSlot> chainSlots = new List<ChainSlot>();
    private float offset;
    private float totalLength;
    private float frontRadius;
    private float rearRadius;
    private Vector3 frontCenter;
    private Vector3 rearCenter;
    private Vector3 dir;
    private Vector3 perp;
    private float phi;
    private float topLength;
    private float rearArcLength;
    private float bottomLength;
    private float frontArcLength;
    private Vector3 planeNormal;
    private Transform chainRuntimeRoot;
    private Transform authoredChainRuntimeRoot;
    private Transform currentRoot;
    private bool originalChainHidden;
    private Vector3 lastMotionPosition;
    private bool hasLastMotionPosition;
    private bool isStarted = false;

    private class ChainLink
    {
        public Transform pivot;
        public float pathOffset;
    }

    private class ChainItem
    {
        public Transform transform;
        public Vector3 center;
        public float pathOffset;
        public float unwrappedPathOffset;
    }

    private class AuthoredChainMember
    {
        public Transform transform;
        public Transform pivotGO;
        public Transform originalParent;
        public Vector3 originalLocalPosition;
        public Quaternion originalLocalRotation;
        public Vector3 originalLocalScale;
        public int originalSiblingIndex;
        public Vector3 linkPositionOffset;
        public Quaternion linkRotationOffset;
    }

    private class AuthoredChainLink
    {
        public Transform pivotGO;
        public float pathOffset;
        public readonly List<AuthoredChainMember> members = new List<AuthoredChainMember>();
    }

    private class RawLinkGroup
    {
        public readonly List<ChainItem> members = new List<ChainItem>();
        public Vector3 center;
        public float averagePathOffset;
    }

    private class ChainSlot
    {
        public Vector3 position;
        public float pathOffset;
    }

    private struct ChainState
    {
        public Vector3 position;
        public Vector3 tangent;
    }

    private struct SideEstimate
    {
        public Vector3 center;
        public float radius;
    }

    void Awake()
    {
        if (chainRoot == null)
        {
            chainRoot = transform;
        }

        if (cycleController == null)
        {
            cycleController = GetComponent<CycleController>();
        }
    }

    void Start()
    {
        isStarted = true;
        RebuildChain();
    }

    void OnEnable()
    {
        // After domain reload or re-enable, Awake won't run again but OnEnable will.
        // Rebuild the chain if it was destroyed by OnDisable.
        if (Application.isPlaying && isStarted && chainLinks.Count == 0 && authoredChainLinks.Count == 0)
        {
            if (chainRoot == null)
            {
                chainRoot = transform;
            }

            if (cycleController == null)
            {
                cycleController = GetComponent<CycleController>();
            }

            RebuildChain();
        }
    }

    void OnValidate()
    {
    }

    void OnDisable()
    {
        RestoreOriginalChain();
        RemoveOldRuntimeChain();
    }

    void OnDestroy()
    {
        RestoreOriginalChain();
        RemoveOldRuntimeChain();
    }

    void LateUpdate()
    {
        if (animateInPlayModeOnly && !Application.isPlaying) return;
        if ((chainLinks.Count == 0 && authoredChainLinks.Count == 0) || totalLength <= 0f || currentRoot == null)
        {
            TrackMotionPosition();
            return;
        }

        // Keep the detached runtime root in sync with the bicycle's world transform.
        if (chainRuntimeRoot != null && currentRoot != null)
        {
            chainRuntimeRoot.position = currentRoot.position;
            chainRuntimeRoot.rotation = currentRoot.rotation;
        }

        float chainSpeed = GetForwardSpeed() * speedScale * (invertDirection ? 1f : -1f);
        if (!Mathf.Approximately(chainSpeed, 0f))
        {
            offset = Mathf.Repeat(offset + chainSpeed * Time.deltaTime, totalLength);
        }

        if (authoredChainLinks.Count > 0)
        {
            PositionAuthoredChainLinks();
        }
        else
        {
            PositionLinks();
        }

        TrackMotionPosition();
    }

    [ContextMenu("Rebuild Chain")]
    public void RebuildChain()
    {
        Transform root = chainRoot != null ? chainRoot : transform;
        currentRoot = root;
        offset = 0f;
        chainLinks.Clear();
        chainSlots.Clear();
        RemoveOldRuntimeChain();
        hasLastMotionPosition = false;
        TrackMotionPosition();

        List<Renderer> originalChainRenderers = GetChainRenderers(root);
        if (animateInPlayModeOnly && !Application.isPlaying)
        {
            SetOriginalChainVisible(originalChainRenderers, true);
            return;
        }

        if (originalChainRenderers.Count == 0)
        {
            Debug.LogWarning("CycleChainAnimator found no original chain renderers in polySurface530..781 range.", this);
            return;
        }

        if (!BuildSprocketPath(root, originalChainRenderers))
        {
            return;
        }

        if (animateOriginalChainMeshes)
        {
            BuildAuthoredChainAnimation(root, originalChainRenderers);
            Debug.Log($"CycleChainAnimator built authored chain mesh animation: {authoredChainLinks.Count} links. Original chain renderers reparented.", this);
            return;
        }

        GameObject prefab = ResolveChainLinkPrefab();
        if (prefab == null)
        {
            Debug.LogWarning("CycleChainAnimator needs Chain_Link_Full.glb assigned/imported before it can build the procedural chain.", this);
            return;
        }

        if (hideOriginalChain)
        {
            SetOriginalChainVisible(originalChainRenderers, false);
            originalChainHidden = true;
        }
        else
        {
            // Original chain stays visible; no need for procedural replacement.
            return;
        }

        chainRuntimeRoot = new GameObject("BicycleChainRuntimeRoot").transform;
        // Parent to scene root to avoid non-uniform scale distortion from bicycle hierarchy.
        // Positions will be computed in world space from the chain path.
        chainRuntimeRoot.SetParent(null, false);
        chainRuntimeRoot.position = currentRoot.position;
        chainRuntimeRoot.rotation = currentRoot.rotation;
        chainRuntimeRoot.localScale = Vector3.one;

        int count = Mathf.Max(8, linkCount);
        float pitch = totalLength / count;
        for (int i = 0; i < count; i++)
        {
            Transform pivot = CreateRuntimeLink(prefab, i);
            chainLinks.Add(new ChainLink
            {
                pivot = pivot,
                pathOffset = i * pitch
            });
        }

        PositionLinks();
        Debug.Log($"CycleChainAnimator built clean procedural chain: {chainLinks.Count} links from {chainLinkAssetPath}. Original chain renderers hidden: {hideOriginalChain}.", this);
    }

    [ContextMenu("Show Original Chain")]
    public void ShowOriginalChain()
    {
        Transform root = chainRoot != null ? chainRoot : transform;
        SetOriginalChainVisible(GetChainRenderers(root), true);
    }

    private bool BuildSprocketPath(Transform root, List<Renderer> chainRenderers)
    {
        planeNormal = DetectChainPlaneNormal(root, chainRenderers);

        float chainDepth = 0f;
        for (int i = 0; i < chainRenderers.Count; i++)
        {
            chainDepth += Vector3.Dot(GetMeshCenter(root, chainRenderers[i]), planeNormal);
        }
        chainDepth /= chainRenderers.Count;

        // Try to find the axle positions directly in root-uniform space
        Transform frontPivot = FindTransform(root, "Crank_Pedal_SpinPivot");
        Transform rearPivot = FindTransform(root, "polySurface87_SpinPivot");

        if (frontPivot != null && rearPivot != null)
        {
            Vector3 frontAxle = InverseTransformPointUniform(root, frontPivot.position);
            Vector3 rearAxle = InverseTransformPointUniform(root, rearPivot.position);

            frontCenter = ProjectToChainPlane(frontAxle, chainDepth);
            rearCenter = ProjectToChainPlane(rearAxle, chainDepth);

            // Calculate radii using the known centers and chain meshes
            frontRadius = CalculateSprocketRadius(root, frontCenter, chainRenderers, 1.0f);
            rearRadius = CalculateSprocketRadius(root, rearCenter, chainRenderers, 0.45f);

            Debug.Log($"[ChainPath] Directly used axle pivots. Front: center={frontCenter}, radius={frontRadius}. Rear: center={rearCenter}, radius={rearRadius}.", this);
        }
        else
        {
            // Fallback to circle fitting if pivots not found
            Vector3 lengthAxis = DetectChainLengthAxis(root, chainRenderers, planeNormal);
            Vector3 sideAxis = Vector3.Cross(planeNormal, lengthAxis).normalized;
            SideEstimate sideA = EstimateSprocketSide(root, chainRenderers, lengthAxis, sideAxis, chainDepth, false);
            SideEstimate sideB = EstimateSprocketSide(root, chainRenderers, lengthAxis, sideAxis, chainDepth, true);

            if (sideA.radius >= sideB.radius)
            {
                frontCenter = sideA.center;
                frontRadius = sideA.radius;
                rearCenter = sideB.center;
                rearRadius = sideB.radius;
            }
            else
            {
                frontCenter = sideB.center;
                frontRadius = sideB.radius;
                rearCenter = sideA.center;
                rearRadius = sideA.radius;
            }
        }

        dir = ProjectVectorToChainPlane(rearCenter - frontCenter);
        float distance = dir.magnitude;
        if (distance <= Mathf.Epsilon)
        {
            Debug.LogWarning("CycleChainAnimator sprocket distance is zero.", this);
            return false;
        }

        dir /= distance;
        perp = Vector3.Cross(planeNormal, dir).normalized;

        frontRadius = Mathf.Clamp(frontRadius, distance * 0.04f, distance * 0.45f);
        rearRadius = Mathf.Clamp(rearRadius, distance * 0.025f, distance * 0.35f);

        phi = Mathf.Asin(Mathf.Clamp((frontRadius - rearRadius) / distance, -0.99f, 0.99f));
        topLength = distance * Mathf.Cos(phi);
        rearArcLength = rearRadius * (Mathf.PI - 2f * phi);
        bottomLength = distance * Mathf.Cos(phi);
        frontArcLength = frontRadius * (Mathf.PI + 2f * phi);
        totalLength = topLength + rearArcLength + bottomLength + frontArcLength;

        Debug.Log($"[ChainPath] Front: center={frontCenter}, radius={frontRadius}. Rear: center={rearCenter}, radius={rearRadius}. Distance={distance}, Total Length={totalLength}", this);

        return totalLength > MinSegmentLength;
    }

    private float CalculateSprocketRadius(Transform root, Vector3 center, List<Renderer> renderers, float maxSearchRadius)
    {
        List<float> distances = new List<float>();
        for (int i = 0; i < renderers.Count; i++)
        {
            Vector3 meshCenter = GetMeshCenter(root, renderers[i]);
            float dist = DistanceInChainPlane(meshCenter, center);
            if (dist <= maxSearchRadius)
            {
                distances.Add(dist);
            }
        }

        if (distances.Count == 0) return 0.2f; // fallback
        distances.Sort();

        // The closest points are the ones wrapping the sprocket.
        // Let's take the average of the closest 15% of points.
        int count = Mathf.Max(2, distances.Count / 6);
        float sum = 0f;
        for (int i = 0; i < count; i++)
        {
            sum += distances[i];
        }
        return sum / count;
    }

    private Transform CreateRuntimeLink(GameObject prefab, int index)
    {
        GameObject pivotObject = new GameObject("BicycleChainLink_" + index);
        Transform pivot = pivotObject.transform;
        pivot.SetParent(chainRuntimeRoot, false);
        pivot.localScale = GetRuntimeLocalLinkScale();

        GameObject model = InstantiateChainPrefab(prefab);
        model.name = "Chain_Link_Full_Model";
        model.transform.SetParent(pivot, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        Vector3 localCenter = GetRendererLocalBoundsCenter(pivot);
        model.transform.localPosition -= localCenter;

        return pivot;
    }

    private Vector3 GetRuntimeLocalLinkScale()
    {
        // Compute the pitch in root-local space, then convert to world units
        // by directly measuring world-space distance between two adjacent chain points.
        int count = Mathf.Max(8, linkCount);
        float pitchLocal = totalLength / count;

        // Compute actual world-space pitch by transforming two adjacent path points.
        float pitchWorld = pitchLocal;
        if (currentRoot != null && totalLength > MinSegmentLength)
        {
            ChainState state0 = GetChainState(0f);
            ChainState state1 = GetChainState(pitchLocal);
            Vector3 worldPos0 = TransformPointUniform(currentRoot, state0.position);
            Vector3 worldPos1 = TransformPointUniform(currentRoot, state1.position);
            pitchWorld = Vector3.Distance(worldPos0, worldPos1);
            pitchWorld = Mathf.Max(pitchWorld, MinSegmentLength);
        }

        // Get the chain link prefab mesh bounds to scale proportionally.
        GameObject prefab = ResolveChainLinkPrefab();
        Vector3 meshSize = Vector3.one;
        if (prefab != null)
        {
            MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                meshSize = mf.sharedMesh.bounds.size;
                // Ensure no zero components.
                meshSize.x = Mathf.Max(meshSize.x, 0.001f);
                meshSize.y = Mathf.Max(meshSize.y, 0.001f);
                meshSize.z = Mathf.Max(meshSize.z, 0.001f);
            }
        }

        // GetPathLocalRotation maps the link mesh's local X axis to the chain tangent.
        float meshLength = meshSize.x;
        float desiredScale = pitchWorld / meshLength;

        // Apply the user's linkScale as a multiplier on top of the auto-computed scale.
        // linkScale acts as a relative adjustment (1,1,1 = perfectly fitting the pitch).
        return new Vector3(
            desiredScale * linkScale.x,
            desiredScale * linkScale.y,
            desiredScale * linkScale.z);
    }

    private float SafeScale(float value, float parentScale)
    {
        if (Mathf.Abs(parentScale) <= Mathf.Epsilon)
        {
            return value;
        }

        return value / parentScale;
    }

    private GameObject InstantiateChainPrefab(GameObject prefab)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            GameObject editorInstance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (editorInstance != null)
            {
                return editorInstance;
            }
        }
#endif
        return Instantiate(prefab);
    }

    private GameObject ResolveChainLinkPrefab()
    {
        if (chainLinkPrefab != null)
        {
            return chainLinkPrefab;
        }

#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(chainLinkAssetPath))
        {
            chainLinkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(chainLinkAssetPath);
        }
#endif

        return chainLinkPrefab;
    }

    private void PositionLinks()
    {
        float squash = GetSquashFactor(currentRoot);
        Vector3 frontAxle, rearAxle;
        GetAxlePositions(currentRoot, out frontAxle, out rearAxle);

        int count = chainLinks.Count;
        if (count == 0) return;

        float pitch = totalLength / count;
        Vector3[] jointPositions = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            float jointOffset = i * pitch + offset;
            jointPositions[i] = GetActiveChainState(jointOffset).position;
        }

        for (int i = 0; i < count; i++)
        {
            ChainLink link = chainLinks[i];
            if (link == null || link.pivot == null)
            {
                continue;
            }

            int nextIdx = (i + 1) % count;
            Vector3 posI = jointPositions[i];
            Vector3 posNext = jointPositions[nextIdx];

            Vector3 squashedPosI = SquashLocalPointFast(posI, squash, frontAxle, rearAxle);
            Vector3 squashedPosNext = SquashLocalPointFast(posNext, squash, frontAxle, rearAxle);

            Vector3 squashedMidpoint = (squashedPosI + squashedPosNext) * 0.5f;
            Vector3 linkTangent = squashedPosNext - squashedPosI;
            if (linkTangent.sqrMagnitude < MinSegmentLength)
            {
                linkTangent = dir;
            }
            else
            {
                linkTangent.Normalize();
            }

            Quaternion squashedPathRot = GetPathLocalRotation(linkTangent);

            link.pivot.position = TransformPointUniform(currentRoot, squashedMidpoint);
            link.pivot.rotation = currentRoot.rotation * squashedPathRot;
        }
    }

    private void BuildAuthoredChainAnimation(Transform root, List<Renderer> chainRenderers)
    {
        RestoreAuthoredChain();
        RemoveOrphanAuthoredRuntimeRoot(root);

        List<RawLinkGroup> groups = BuildSampledChainPath(root, chainRenderers);
        // Keep the sampled chain path (chainSlots) for runtime animation.
        // It follows actual mesh positions, giving accurate chain routing.

        // Create a runtime root under chainRoot with uniform scale for reparenting.
        // Chain members' original parents often have non-uniform lossyScale that
        // distorts meshes when they are repositioned via SetPositionAndRotation.
        authoredChainRuntimeRoot = new GameObject("BicycleAuthoredChainRuntimeRoot").transform;
        authoredChainRuntimeRoot.SetParent(null, false);
        authoredChainRuntimeRoot.position = root.position;
        authoredChainRuntimeRoot.rotation = root.rotation;
        authoredChainRuntimeRoot.localScale = Vector3.one;

        float squash = GetSquashFactor(root);

        for (int i = 0; i < groups.Count; i++)
        {
            RawLinkGroup group = groups[i];
            // Use the sampled path offset and position directly from chainSlots.
            // This ensures linkPositionOffset is computed relative to the same
            // path that the runtime animation uses.
            float pathOffset = chainSlots[i].pathOffset;
            Vector3 slotPos = chainSlots[i].position;
            int nextIdx = (i + 1) % chainSlots.Count;
            Vector3 slotTangent = ProjectVectorToChainPlane(chainSlots[nextIdx].position - slotPos);
            if (slotTangent.sqrMagnitude < MinSegmentLength) slotTangent = dir;
            else slotTangent.Normalize();
            Quaternion pathRotation = GetPathLocalRotation(slotTangent);

            // Compute the average world center of all meshes in the group for the shared pivot
            Vector3 groupWorldCenter = Vector3.zero;
            int validMembers = 0;
            for (int j = 0; j < group.members.Count; j++)
            {
                Renderer r = group.members[j].transform.GetComponent<Renderer>();
                if (r != null)
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        groupWorldCenter += mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                    else
                        groupWorldCenter += r.bounds.center;
                    validMembers++;
                }
            }
            if (validMembers > 0) groupWorldCenter /= validMembers;
            else groupWorldCenter = root.position;

            // Create a single pivot GameObject for the group (the link)
            GameObject pivotObj = new GameObject($"BicycleAuthoredLink_{i}");
            Transform pivotGO = pivotObj.transform;
            pivotGO.position = groupWorldCenter;
            pivotGO.rotation = root.rotation * pathRotation;
            pivotGO.localScale = Vector3.one;
            pivotGO.SetParent(authoredChainRuntimeRoot, true);

            AuthoredChainLink link = new AuthoredChainLink
            {
                pivotGO = pivotGO,
                pathOffset = pathOffset
            };

            for (int j = 0; j < group.members.Count; j++)
            {
                Transform member = group.members[j].transform;
                if (member == null)
                {
                    continue;
                }

                // Capture the member's world-space dimensions before reparenting.
                Vector3 originalLossyScale = member.lossyScale;

                Transform originalParent = member.parent;
                Vector3 originalLocalPos = member.localPosition;
                Quaternion originalLocalRot = member.localRotation;
                Vector3 originalLocalScale = member.localScale;
                int originalSiblingIndex = member.GetSiblingIndex();

                // Parent the member to the shared pivot GameObject
                member.SetParent(pivotGO, true);

                // Preserve the original visual scale (lossyScale captures the
                // cumulative scale from the entire parent hierarchy)
                member.localScale = originalLossyScale;

                AuthoredChainMember stored = new AuthoredChainMember
                {
                    transform = member,
                    pivotGO = pivotGO,
                    originalParent = originalParent,
                    originalLocalPosition = originalLocalPos,
                    originalLocalRotation = originalLocalRot,
                    originalLocalScale = originalLocalScale,
                    originalSiblingIndex = originalSiblingIndex
                };

                link.members.Add(stored);
            }

            authoredChainLinks.Add(link);
        }
    }

    private void PositionAuthoredChainLinks()
    {
        float squash = GetSquashFactor(currentRoot);
        Vector3 frontAxle, rearAxle;
        GetAxlePositions(currentRoot, out frontAxle, out rearAxle);

        int count = authoredChainLinks.Count;
        if (count == 0) return;

        Vector3[] jointPositions = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float jointOffset = authoredChainLinks[i].pathOffset + offset;
            jointPositions[i] = GetActiveChainState(jointOffset).position;
        }

        for (int i = 0; i < count; i++)
        {
            AuthoredChainLink link = authoredChainLinks[i];
            if (link == null || link.pivotGO == null)
            {
                continue;
            }

            int nextIdx = (i + 1) % count;
            Vector3 posI = jointPositions[i];
            Vector3 posNext = jointPositions[nextIdx];

            Vector3 squashedPosI = SquashLocalPointFast(posI, squash, frontAxle, rearAxle);
            Vector3 squashedPosNext = SquashLocalPointFast(posNext, squash, frontAxle, rearAxle);

            Vector3 squashedMidpoint = (squashedPosI + squashedPosNext) * 0.5f;
            Vector3 linkTangent = squashedPosNext - squashedPosI;
            if (linkTangent.sqrMagnitude < MinSegmentLength)
            {
                linkTangent = dir;
            }
            else
            {
                linkTangent.Normalize();
            }

            Quaternion squashedPathRot = GetPathLocalRotation(linkTangent);

            link.pivotGO.position = TransformPointUniform(currentRoot, squashedMidpoint);
            link.pivotGO.rotation = currentRoot.rotation * squashedPathRot;
        }
    }

    private Quaternion GetPathLocalRotation(Vector3 tangent)
    {
        Vector3 faceNormal = planeNormal.sqrMagnitude > MinSegmentLength ? planeNormal.normalized : Vector3.up;
        Vector3 chainTangent = ProjectVectorToChainPlane(tangent);
        if (chainTangent.sqrMagnitude < MinSegmentLength)
        {
            chainTangent = dir.sqrMagnitude > MinSegmentLength ? dir : Vector3.right;
        }
        else
        {
            chainTangent.Normalize();
        }

        // Chain_Link_Full.glb shows its plate face on local X/Y, so local X rides along the chain
        // and local Z points out of the bicycle chain plane.
        Vector3 up = Vector3.Cross(faceNormal, chainTangent);
        if (up.sqrMagnitude < MinSegmentLength)
        {
            up = Vector3.Cross(Vector3.up, chainTangent);
        }

        if (up.sqrMagnitude < MinSegmentLength)
        {
            up = Vector3.up;
        }

        return Quaternion.LookRotation(faceNormal, up.normalized) * Quaternion.Euler(linkRotationOffset);
    }

    private ChainState GetActiveChainState(float value)
    {
        return chainSlots.Count > 1 ? SampleAuthoredChainPath(value) : GetChainState(value);
    }

    private List<RawLinkGroup> BuildSampledChainPath(Transform root, List<Renderer> chainRenderers)
    {
        List<ChainItem> orderedItems = BuildOrderedChainItems(root, chainRenderers);
        List<RawLinkGroup> groups = BuildRawLinkGroups(
            orderedItems,
            Mathf.Max(8, linkCount),
            Mathf.Max(1, meshesPerOriginalLink));
        BuildAuthoredChainSlots(groups);
        return groups;
    }

    private List<ChainItem> BuildOrderedChainItems(Transform root, List<Renderer> chainRenderers)
    {
        // Compute all mesh centers in unsquashed root-local space
        List<ChainItem> items = new List<ChainItem>();
        for (int i = 0; i < chainRenderers.Count; i++)
        {
            Vector3 center = GetMeshCenter(root, chainRenderers[i]);
            items.Add(new ChainItem
            {
                transform = chainRenderers[i].transform,
                center = center,
                pathOffset = 0f,
                unwrappedPathOffset = 0f
            });
        }

        if (items.Count < 2) return items;

        // Nearest-neighbor chain traversal: traces the physical chain path purely
        // by spatial proximity, avoiding dependency on the analytic path which may
        // not match exactly at sprocket transitions.
        List<ChainItem> chain = new List<ChainItem>(items.Count);
        bool[] visited = new bool[items.Count];

        // Start from item 0 (arbitrary — we reorder by biggest gap below)
        visited[0] = true;
        chain.Add(items[0]);

        for (int step = 1; step < items.Count; step++)
        {
            Vector3 lastCenter = chain[chain.Count - 1].center;
            int nearest = -1;
            float nearestDistSq = float.MaxValue;
            for (int i = 0; i < items.Count; i++)
            {
                if (visited[i]) continue;
                float distSq = ProjectVectorToChainPlane(items[i].center - lastCenter).sqrMagnitude;
                if (distSq < nearestDistSq)
                {
                    nearestDistSq = distSq;
                    nearest = i;
                }
            }

            if (nearest < 0) break;
            visited[nearest] = true;
            chain.Add(items[nearest]);
        }

        // Find the biggest gap to determine the loop seam
        int startIndex = 0;
        float biggestGap = float.NegativeInfinity;
        for (int i = 0; i < chain.Count; i++)
        {
            int nextI = (i + 1) % chain.Count;
            float gap = ProjectVectorToChainPlane(chain[nextI].center - chain[i].center).magnitude;
            if (gap > biggestGap)
            {
                biggestGap = gap;
                startIndex = (i + 1) % chain.Count;
            }
        }

        // Reorder to start after the biggest gap
        List<ChainItem> ordered = new List<ChainItem>(chain.Count);
        for (int i = 0; i < chain.Count; i++)
        {
            ordered.Add(chain[(startIndex + i) % chain.Count]);
        }

        // Assign pathOffsets based on cumulative in-plane distance
        float totalDist = 0f;
        ordered[0].pathOffset = 0f;
        ordered[0].unwrappedPathOffset = 0f;
        for (int i = 1; i < ordered.Count; i++)
        {
            totalDist += ProjectVectorToChainPlane(ordered[i].center - ordered[i - 1].center).magnitude;
            ordered[i].pathOffset = totalDist;
            ordered[i].unwrappedPathOffset = totalDist;
        }

        return ordered;
    }

    private List<RawLinkGroup> BuildRawLinkGroups(List<ChainItem> orderedItems, int requestedCount, int meshesPerLink)
    {
        List<RawLinkGroup> rawGroups = new List<RawLinkGroup>();
        int count = Mathf.Min(requestedCount, Mathf.CeilToInt(orderedItems.Count / (float)meshesPerLink));
        for (int i = 0; i < count; i++)
        {
            int start = i * meshesPerLink;
            int end = Mathf.Min(start + meshesPerLink, orderedItems.Count);
            if (start >= end) continue;

            RawLinkGroup group = new RawLinkGroup();
            for (int j = start; j < end; j++)
            {
                group.members.Add(orderedItems[j]);
                group.center += orderedItems[j].center;
                group.averagePathOffset += orderedItems[j].unwrappedPathOffset;
            }

            group.center /= group.members.Count;
            group.averagePathOffset /= group.members.Count;
            rawGroups.Add(group);
        }

        return rawGroups;
    }

    private void BuildAuthoredChainSlots(List<RawLinkGroup> rawGroups)
    {
        chainSlots.Clear();
        if (rawGroups == null || rawGroups.Count < 2)
        {
            totalLength = 0f;
            return;
        }

        float distance = 0f;
        for (int i = 0; i < rawGroups.Count; i++)
        {
            if (i > 0)
            {
                distance += Vector3.Distance(rawGroups[i - 1].center, rawGroups[i].center);
            }

            chainSlots.Add(new ChainSlot
            {
                position = rawGroups[i].center,
                pathOffset = distance
            });
        }

        totalLength = distance + Vector3.Distance(rawGroups[rawGroups.Count - 1].center, rawGroups[0].center);
    }

    private ChainState SampleAuthoredChainPath(float value)
    {
        int N = chainSlots.Count;
        float d = Mathf.Repeat(value, totalLength);
        int currentIndex = 0;
        
        int low = 0;
        int high = N - 1;
        while (low <= high)
        {
            int mid = (low + high) / 2;
            float current = chainSlots[mid].pathOffset;
            float next = mid == N - 1 ? totalLength : chainSlots[mid + 1].pathOffset;
            if (d >= current && d < next)
            {
                currentIndex = mid;
                break;
            }
            else if (d < current)
            {
                high = mid - 1;
            }
            else
            {
                low = mid + 1;
            }
        }

        int i0 = (currentIndex - 1 + N) % N;
        int i1 = currentIndex;
        int i2 = (currentIndex + 1) % N;
        int i3 = (currentIndex + 2) % N;

        Vector3 P0 = chainSlots[i0].position;
        Vector3 P1 = chainSlots[i1].position;
        Vector3 P2 = chainSlots[i2].position;
        Vector3 P3 = chainSlots[i3].position;

        float currentDistance = chainSlots[i1].pathOffset;
        float nextDistance = i1 == N - 1 ? totalLength : chainSlots[i2].pathOffset;
        float segmentLength = Mathf.Max(MinSegmentLength, nextDistance - currentDistance);
        float u = Mathf.Clamp01((d - currentDistance) / segmentLength);

        // Centripetal parameterization (alpha=0.5) prevents cusps and overshooting.
        // Knot intervals are proportional to sqrt(chord length).
        float d01 = Mathf.Max(Mathf.Sqrt(Vector3.Distance(P0, P1)), 0.001f);
        float d12 = Mathf.Max(Mathf.Sqrt(Vector3.Distance(P1, P2)), 0.001f);
        float d23 = Mathf.Max(Mathf.Sqrt(Vector3.Distance(P2, P3)), 0.001f);

        float k0 = 0f;
        float k1 = k0 + d01;
        float k2 = k1 + d12;
        float k3 = k2 + d23;

        // Map u ∈ [0,1] to knot parameter t ∈ [k1, k2]
        float t = Mathf.Lerp(k1, k2, u);

        // Barry-Goldman pyramidal formulation
        Vector3 A1 = ((k1 - t) / (k1 - k0)) * P0 + ((t - k0) / (k1 - k0)) * P1;
        Vector3 A2 = ((k2 - t) / (k2 - k1)) * P1 + ((t - k1) / (k2 - k1)) * P2;
        Vector3 A3 = ((k3 - t) / (k3 - k2)) * P2 + ((t - k2) / (k3 - k2)) * P3;
        Vector3 B1 = ((k2 - t) / (k2 - k0)) * A1 + ((t - k0) / (k2 - k0)) * A2;
        Vector3 B2 = ((k3 - t) / (k3 - k1)) * A2 + ((t - k1) / (k3 - k1)) * A3;
        Vector3 position = ((k2 - t) / (k2 - k1)) * B1 + ((t - k1) / (k2 - k1)) * B2;

        // Tangent via finite difference (small step in knot space)
        float eps = (k2 - k1) * 0.001f;
        float ta = Mathf.Min(t + eps, k2 - MinSegmentLength);
        if (ta <= t) ta = t + MinSegmentLength;

        Vector3 A1a = ((k1 - ta) / (k1 - k0)) * P0 + ((ta - k0) / (k1 - k0)) * P1;
        Vector3 A2a = ((k2 - ta) / (k2 - k1)) * P1 + ((ta - k1) / (k2 - k1)) * P2;
        Vector3 A3a = ((k3 - ta) / (k3 - k2)) * P2 + ((ta - k2) / (k3 - k2)) * P3;
        Vector3 B1a = ((k2 - ta) / (k2 - k0)) * A1a + ((ta - k0) / (k2 - k0)) * A2a;
        Vector3 B2a = ((k3 - ta) / (k3 - k1)) * A2a + ((ta - k1) / (k3 - k1)) * A3a;
        Vector3 posAhead = ((k2 - ta) / (k2 - k1)) * B1a + ((ta - k1) / (k2 - k1)) * B2a;

        Vector3 rawTangent = posAhead - position;
        Vector3 tangent = ProjectVectorToChainPlane(rawTangent);
        if (tangent.sqrMagnitude < MinSegmentLength)
        {
            tangent = ProjectVectorToChainPlane(P2 - P1);
            if (tangent.sqrMagnitude < MinSegmentLength)
                tangent = dir.sqrMagnitude > MinSegmentLength ? dir : Vector3.right;
        }
        tangent.Normalize();

        return new ChainState
        {
            position = position,
            tangent = tangent
        };
    }

    private ChainState GetChainState(float value)
    {
        float d = Mathf.Repeat(value, totalLength);
        Vector2 point;
        Vector2 tangent;

        float distance = (rearCenter - frontCenter).magnitude;
        Vector2 frontTop = new Vector2(frontRadius * Mathf.Sin(phi), frontRadius * Mathf.Cos(phi));
        Vector2 rearTop = new Vector2(distance + rearRadius * Mathf.Sin(phi), rearRadius * Mathf.Cos(phi));
        Vector2 frontBottom = new Vector2(frontRadius * Mathf.Sin(phi), -frontRadius * Mathf.Cos(phi));
        Vector2 rearBottom = new Vector2(distance + rearRadius * Mathf.Sin(phi), -rearRadius * Mathf.Cos(phi));

        if (d < topLength)
        {
            float u = d / Mathf.Max(MinSegmentLength, topLength);
            point = Vector2.Lerp(frontTop, rearTop, u);
            tangent = (rearTop - frontTop).normalized;
        }
        else if (d < topLength + rearArcLength)
        {
            float u = (d - topLength) / Mathf.Max(MinSegmentLength, rearArcLength);
            float angle = (Mathf.PI / 2f - phi) - u * (Mathf.PI - 2f * phi);
            point = new Vector2(distance + rearRadius * Mathf.Cos(angle), rearRadius * Mathf.Sin(angle));
            tangent = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }
        else if (d < topLength + rearArcLength + bottomLength)
        {
            float u = (d - topLength - rearArcLength) / Mathf.Max(MinSegmentLength, bottomLength);
            point = Vector2.Lerp(rearBottom, frontBottom, u);
            tangent = (frontBottom - rearBottom).normalized;
        }
        else
        {
            float u = (d - topLength - rearArcLength - bottomLength) / Mathf.Max(MinSegmentLength, frontArcLength);
            float angle = (-Mathf.PI / 2f + phi) - u * (Mathf.PI + 2f * phi);
            point = new Vector2(frontRadius * Mathf.Cos(angle), frontRadius * Mathf.Sin(angle));
            tangent = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        Vector3 position = frontCenter + dir * point.x + perp * point.y;
        Vector3 tangent3 = (dir * tangent.x + perp * tangent.y).normalized;

        return new ChainState
        {
            position = position,
            tangent = tangent3
        };
    }

    private Vector3 DetectChainPlaneNormal(Transform root, List<Renderer> chainRenderers)
    {
        Vector3 min = GetMeshCenter(root, chainRenderers[0]);
        Vector3 max = min;
        for (int i = 1; i < chainRenderers.Count; i++)
        {
            Vector3 center = GetMeshCenter(root, chainRenderers[i]);
            min = Vector3.Min(min, center);
            max = Vector3.Max(max, center);
        }

        Vector3 size = max - min;
        if (size.x <= size.y && size.x <= size.z) return Vector3.right;
        if (size.y <= size.x && size.y <= size.z) return Vector3.up;
        return Vector3.forward;
    }

    private Vector3 DetectChainLengthAxis(Transform root, List<Renderer> chainRenderers, Vector3 normal)
    {
        Vector3 bestAxis = Vector3.right;
        float bestSpan = float.NegativeInfinity;
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        for (int i = 0; i < axes.Length; i++)
        {
            if (Mathf.Abs(Vector3.Dot(axes[i], normal)) > 0.5f)
            {
                continue;
            }

            float span = GetChainPlaneSpan(root, chainRenderers, axes[i]);
            if (span > bestSpan)
            {
                bestSpan = span;
                bestAxis = axes[i];
            }
        }

        return bestAxis.normalized;
    }

    private SideEstimate EstimateSprocketSide(
        Transform root,
        List<Renderer> chainRenderers,
        Vector3 lengthAxis,
        Vector3 sideAxis,
        float chainDepth,
        bool positiveSide)
    {
        float minLength = float.PositiveInfinity;
        float maxLength = float.NegativeInfinity;
        float minSide = float.PositiveInfinity;
        float maxSide = float.NegativeInfinity;

        for (int i = 0; i < chainRenderers.Count; i++)
        {
            Vector3 center = ProjectToChainPlane(GetMeshCenter(root, chainRenderers[i]), chainDepth);
            float lengthValue = Vector3.Dot(center, lengthAxis);
            float sideValue = Vector3.Dot(center, sideAxis);
            minLength = Mathf.Min(minLength, lengthValue);
            maxLength = Mathf.Max(maxLength, lengthValue);
            minSide = Mathf.Min(minSide, sideValue);
            maxSide = Mathf.Max(maxSide, sideValue);
        }

        float lengthSpan = Mathf.Max(MinSegmentLength, maxLength - minLength);
        // Use a narrower band (8%) to select points exclusively near the sprocket end
        float band = lengthSpan * 0.08f;
        float clusterMinSide = float.PositiveInfinity;
        float clusterMaxSide = float.NegativeInfinity;

        for (int i = 0; i < chainRenderers.Count; i++)
        {
            Vector3 center = ProjectToChainPlane(GetMeshCenter(root, chainRenderers[i]), chainDepth);
            float lengthValue = Vector3.Dot(center, lengthAxis);
            bool inCluster = positiveSide
                ? lengthValue >= maxLength - band
                : lengthValue <= minLength + band;
            if (inCluster)
            {
                float sideValue = Vector3.Dot(center, sideAxis);
                clusterMinSide = Mathf.Min(clusterMinSide, sideValue);
                clusterMaxSide = Mathf.Max(clusterMaxSide, sideValue);
            }
        }

        // Estimated radius from the side span of the end cluster
        float estimatedRadius = Mathf.Max(MinSegmentLength, (clusterMaxSide - clusterMinSide) * 0.5f);

        // Select points strictly on the curved arc (within 85% of estimated radius from the extreme end)
        List<Vector2> arcPoints = new List<Vector2>();
        float selectThreshold = estimatedRadius * 0.85f;
        for (int i = 0; i < chainRenderers.Count; i++)
        {
            Vector3 center = ProjectToChainPlane(GetMeshCenter(root, chainRenderers[i]), chainDepth);
            float lengthValue = Vector3.Dot(center, lengthAxis);
            bool inArc = positiveSide
                ? lengthValue >= maxLength - selectThreshold
                : lengthValue <= minLength + selectThreshold;
            if (inArc)
            {
                float sideValue = Vector3.Dot(center, sideAxis);
                arcPoints.Add(new Vector2(lengthValue, sideValue));
            }
        }

        // Perform circle fit to get precise center and radius
        SideEstimate fit = FitCircleToCluster(arcPoints);
        float radius = fit.radius;
        Vector3 centerPos;

        if (radius > 0.01f && radius < lengthSpan * 0.5f)
        {
            centerPos = lengthAxis * fit.center.x + sideAxis * fit.center.y + planeNormal * chainDepth;
        }
        else
        {
            // Fallback to estimated values
            radius = estimatedRadius;
            float centerLength = positiveSide ? maxLength - radius : minLength + radius;
            float centerSide = (clusterMinSide + clusterMaxSide) * 0.5f;
            centerPos = lengthAxis * centerLength + sideAxis * centerSide + planeNormal * chainDepth;
        }

        return new SideEstimate
        {
            center = centerPos,
            radius = radius
        };
    }

    private SideEstimate FitCircleToCluster(List<Vector2> points)
    {
        int N = points.Count;
        if (N < 3)
        {
            return new SideEstimate { center = Vector3.zero, radius = 0f };
        }

        double sumX = 0, sumY = 0;
        double sumX2 = 0, sumY2 = 0;
        double sumXY = 0;
        double sumX3 = 0, sumY3 = 0;
        double sumXY2 = 0, sumX2Y = 0;

        for (int i = 0; i < N; i++)
        {
            double x = points[i].x;
            double y = points[i].y;
            double x2 = x * x;
            double y2 = y * y;

            sumX += x;
            sumY += y;
            sumX2 += x2;
            sumY2 += y2;
            sumXY += x * y;
            sumX3 += x * x2;
            sumY3 += y * y2;
            sumXY2 += x * y2;
            sumX2Y += x2 * y;
        }

        double m00 = sumX2;
        double m01 = sumXY;
        double m02 = sumX;
        double m10 = sumXY;
        double m11 = sumY2;
        double m12 = sumY;
        double m20 = sumX;
        double m21 = sumY;
        double m22 = N;

        double r0 = -(sumX3 + sumXY2);
        double r1 = -(sumX2Y + sumY3);
        double r2 = -(sumX2 + sumY2);

        double det = m00 * (m11 * m22 - m12 * m21) -
                     m01 * (m10 * m22 - m12 * m20) +
                     m02 * (m10 * m21 - m11 * m20);

        if (System.Math.Abs(det) < 1e-6)
        {
            return new SideEstimate { center = Vector3.zero, radius = 0f };
        }

        double detA = r0 * (m11 * m22 - m12 * m21) -
                      m01 * (r1 * m22 - m12 * r2) +
                      m02 * (r1 * m21 - m11 * r2);

        double detB = m00 * (r1 * m22 - m12 * r2) -
                      r0 * (m10 * m22 - m12 * m20) +
                      m02 * (m10 * r2 - r1 * m20);

        double detC = m00 * (m11 * r2 - r1 * m21) -
                      m01 * (m10 * r2 - r1 * m20) +
                      r0 * (m10 * m21 - m11 * m20);

        double A = detA / det;
        double B = detB / det;
        double C = detC / det;

        double xc = -A / 2.0;
        double yc = -B / 2.0;
        double radius = System.Math.Sqrt(xc * xc + yc * yc - C);

        return new SideEstimate
        {
            center = new Vector3((float)xc, (float)yc, 0f),
            radius = (float)radius
        };
    }

    private float RefineSprocketRadius(Transform root, List<Renderer> chainRenderers, Vector3 center, float estimatedRadius, float chainDepth)
    {
        float searchRadius = estimatedRadius * 2.5f;
        List<float> distances = new List<float>();

        for (int i = 0; i < chainRenderers.Count; i++)
        {
            Vector3 meshCenter = ProjectToChainPlane(GetMeshCenter(root, chainRenderers[i]), chainDepth);
            float dist = ProjectVectorToChainPlane(meshCenter - center).magnitude;
            if (dist <= searchRadius)
            {
                distances.Add(dist);
            }
        }

        if (distances.Count < 4)
        {
            return estimatedRadius;
        }

        distances.Sort();

        // Use the lower-quartile mean: chain points wrapping the sprocket are closest
        // to the center, while points on straight sections nearby are farther.
        int quarterCount = Mathf.Max(2, distances.Count / 4);
        float sum = 0f;
        for (int i = 0; i < quarterCount; i++)
        {
            sum += distances[i];
        }

        return sum / quarterCount;
    }

    private Vector3 ProjectToChainPlane(Vector3 point, float chainDepth)
    {
        return point + planeNormal * (chainDepth - Vector3.Dot(point, planeNormal));
    }

    private Vector3 ProjectVectorToChainPlane(Vector3 vector)
    {
        return vector - planeNormal * Vector3.Dot(vector, planeNormal);
    }

    private float DistanceInChainPlane(Vector3 a, Vector3 b)
    {
        return ProjectVectorToChainPlane(a - b).magnitude;
    }

    private float GetChainPlaneSpan(Transform root, List<Renderer> chainRenderers, Vector3 axis)
    {
        float min = float.PositiveInfinity;
        float max = float.NegativeInfinity;
        for (int i = 0; i < chainRenderers.Count; i++)
        {
            float value = Vector3.Dot(GetMeshCenter(root, chainRenderers[i]), axis);
            min = Mathf.Min(min, value);
            max = Mathf.Max(max, value);
        }

        return Mathf.Max(MinSegmentLength, max - min);
    }

    private List<Renderer> GetChainRenderers(Transform root)
    {
        List<Renderer> renderers = new List<Renderer>();
        Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (IsBicycleChainMesh(all[i].name))
            {
                renderers.Add(all[i]);
            }
        }

        return renderers;
    }

    private bool IsBicycleChainMesh(string objectName)
    {
        Match match = Regex.Match(objectName, @"^polySurface(\d+)_steel_0$");
        if (!match.Success) return false;
        int id = int.Parse(match.Groups[1].Value);
        return id >= 530 && id <= 781;
    }

    private void SetOriginalChainVisible(List<Renderer> renderers, bool visible)
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = visible;
            }
        }
    }

    private Renderer FindRenderer(Transform root, string objectName)
    {
        Transform child = FindTransform(root, objectName);
        return child != null ? child.GetComponent<Renderer>() : null;
    }

    private Vector3 GetMeshCenter(Transform root, Renderer renderer)
    {
        MeshFilter meshFilter = renderer.GetComponent<MeshFilter>();
        Vector3 worldCenter;
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            worldCenter = meshFilter.transform.TransformPoint(meshFilter.sharedMesh.bounds.center);
        }
        else
        {
            worldCenter = renderer.bounds.center;
        }

        Vector3 localCenter = InverseTransformPointUniform(root, worldCenter);
        float squash = GetSquashFactor(root);
        return UnsquashLocalPoint(root, localCenter, squash);
    }

    private Vector3 GetRendererLocalBoundsCenter(Transform localRoot)
    {
        Renderer[] renderers = localRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return Vector3.zero;
        }

        Bounds localBounds = new Bounds(InverseTransformPointUniform(localRoot, renderers[0].bounds.center), Vector3.zero);
        for (int i = 0; i < renderers.Length; i++)
        {
            Bounds bounds = renderers[i].bounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            Encapsulate(localRoot, ref localBounds, new Vector3(min.x, min.y, min.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(min.x, min.y, max.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(min.x, max.y, min.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(min.x, max.y, max.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(max.x, min.y, min.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(max.x, min.y, max.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(max.x, max.y, min.z));
            Encapsulate(localRoot, ref localBounds, new Vector3(max.x, max.y, max.z));
        }

        return localBounds.center;
    }

    private void Encapsulate(Transform localRoot, ref Bounds localBounds, Vector3 worldPoint)
    {
        localBounds.Encapsulate(InverseTransformPointUniform(localRoot, worldPoint));
    }

    private Transform FindTransform(Transform root, string objectName)
    {
        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i].name == objectName)
            {
                return transforms[i];
            }
        }

        return null;
    }

    private void RemoveOldRuntimeChain()
    {
        RestoreAuthoredChain();
        RemoveOrphanAuthoredRuntimeRoot(currentRoot != null ? currentRoot : transform);

        GameObject[] existingRoots = GameObject.FindObjectsOfType<GameObject>();
        foreach (var go in existingRoots)
        {
            if (go.name == "BicycleChainRuntimeRoot")
            {
                if (Application.isPlaying)
                {
                    Destroy(go);
                }
                else
                {
                    DestroyImmediate(go);
                }
            }
        }

        chainRuntimeRoot = null;
        chainLinks.Clear();
    }

    private void RestoreAuthoredChain()
    {
        for (int i = 0; i < authoredChainLinks.Count; i++)
        {
            AuthoredChainLink link = authoredChainLinks[i];
            if (link == null)
            {
                continue;
            }

            for (int j = 0; j < link.members.Count; j++)
            {
                AuthoredChainMember member = link.members[j];
                if (member == null || member.transform == null)
                {
                    continue;
                }

                Transform targetParent = member.originalParent != null ? member.originalParent : FindOriginalParent(currentRoot != null ? currentRoot : transform, member.transform.name);
                if (member.transform.parent != targetParent && targetParent != null)
                {
                    member.transform.SetParent(targetParent, false);
                }

                member.transform.localPosition = member.originalLocalPosition;
                member.transform.localRotation = member.originalLocalRotation;
                member.transform.localScale = member.originalLocalScale;

                if (targetParent != null)
                {
                    int siblingIndex = Mathf.Clamp(member.originalSiblingIndex, 0, targetParent.childCount - 1);
                    member.transform.SetSiblingIndex(siblingIndex);
                }
            }
        }

        authoredChainLinks.Clear();

        if (authoredChainRuntimeRoot != null)
        {
            if (Application.isPlaying)
            {
                Destroy(authoredChainRuntimeRoot.gameObject);
            }
            else
            {
                DestroyImmediate(authoredChainRuntimeRoot.gameObject);
            }
        }

        authoredChainRuntimeRoot = null;
    }

    private void RemoveOrphanAuthoredRuntimeRoot(Transform fallbackParent)
    {
        GameObject[] existingRoots = GameObject.FindObjectsOfType<GameObject>();
        foreach (var go in existingRoots)
        {
            if (go.name == "BicycleAuthoredChainRuntimeRoot")
            {
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null && IsBicycleChainMesh(renderers[i].name))
                    {
                        Transform targetParent = FindOriginalParent(fallbackParent, renderers[i].name);
                        if (targetParent != null)
                        {
                            renderers[i].transform.SetParent(targetParent, false);
                            renderers[i].transform.localPosition = Vector3.zero;
                            renderers[i].transform.localRotation = Quaternion.identity;
                            renderers[i].transform.localScale = Vector3.one;
                        }
                        else
                        {
                            renderers[i].transform.SetParent(fallbackParent, true);
                        }
                        renderers[i].enabled = true;
                    }
                }

                if (Application.isPlaying)
                {
                    Destroy(go);
                }
                else
                {
                    DestroyImmediate(go);
                }
            }
        }
    }

    private Transform FindOriginalParent(Transform root, string meshName)
    {
        var parentName = meshName.Replace("_steel_0", "");
        return FindTransform(root, parentName);
    }

    private void RestoreOriginalChain()
    {
        if (!originalChainHidden && hideOriginalChain)
        {
            return;
        }

        Transform root = chainRoot != null ? chainRoot : currentRoot;
        if (root == null)
        {
            return;
        }

        SetOriginalChainVisible(GetChainRenderers(root), true);
        originalChainHidden = false;
    }

    private float Median(List<float> values)
    {
        if (values.Count == 0) return 0f;
        values.Sort();
        return values[values.Count / 2];
    }

    private float GetForwardSpeed()
    {
        if (cycleController != null)
        {
            float controllerSpeed = cycleController.CurrentSpeed;
            if (!Mathf.Approximately(controllerSpeed, 0f))
            {
                return controllerSpeed;
            }
        }

        if (!hasLastMotionPosition || Time.deltaTime <= 0f)
        {
            return 0f;
        }

        Transform motionRoot = currentRoot != null ? currentRoot : transform;
        Vector3 movement = motionRoot.position - lastMotionPosition;
        return Vector3.Dot(movement, motionRoot.forward) / Time.deltaTime;
    }

    private void TrackMotionPosition()
    {
        Transform motionRoot = currentRoot != null ? currentRoot : transform;
        lastMotionPosition = motionRoot.position;
        hasLastMotionPosition = true;
    }

    private Vector3 InverseTransformPointUniform(Transform root, Vector3 worldPoint)
    {
        return Quaternion.Inverse(root.rotation) * (worldPoint - root.position);
    }

    private Vector3 TransformPointUniform(Transform root, Vector3 localPoint)
    {
        return root.position + root.rotation * localPoint;
    }

    private Transform cachedPoly456;
    private Transform cachedFrontPivot;
    private Transform cachedRearPivot;
    private Transform cachedRoot;

    private void EnsureTransformCaches(Transform root)
    {
        if (cachedRoot != root)
        {
            cachedRoot = root;
            cachedPoly456 = FindTransform(root, "polySurface456");
            cachedFrontPivot = FindTransform(root, "Crank_Pedal_SpinPivot");
            cachedRearPivot = FindTransform(root, "polySurface87_SpinPivot");
        }
    }

    private float GetSquashFactor(Transform root)
    {
        EnsureTransformCaches(root);
        if (cachedPoly456 != null)
        {
            return cachedPoly456.localScale.z;
        }
        return 0.7656f; // fallback
    }

    private void GetAxlePositions(Transform root, out Vector3 frontAxle, out Vector3 rearAxle)
    {
        EnsureTransformCaches(root);
        if (cachedFrontPivot != null && cachedRearPivot != null)
        {
            frontAxle = InverseTransformPointUniform(root, cachedFrontPivot.position);
            rearAxle = InverseTransformPointUniform(root, cachedRearPivot.position);
        }
        else
        {
            // Fallbacks based on typical values
            frontAxle = new Vector3(-0.6117f, -0.0190f, 1.9375f);
            rearAxle = new Vector3(2.1007f, -0.0018f, 2.2339f);
        }
    }

    private Vector3 UnsquashLocalPoint(Transform root, Vector3 localPoint, float squashFactor)
    {
        if (squashFactor <= 0.01f) return localPoint;

        Vector3 frontAxle, rearAxle;
        GetAxlePositions(root, out frontAxle, out rearAxle);
        return UnsquashLocalPointFast(localPoint, squashFactor, frontAxle, rearAxle);
    }

    private Vector3 SquashLocalPoint(Transform root, Vector3 localPoint, float squashFactor)
    {
        if (squashFactor <= 0.01f) return localPoint;

        Vector3 frontAxle, rearAxle;
        GetAxlePositions(root, out frontAxle, out rearAxle);
        return SquashLocalPointFast(localPoint, squashFactor, frontAxle, rearAxle);
    }

    private Vector3 UnsquashLocalPointFast(Vector3 localPoint, float squashFactor, Vector3 frontAxle, Vector3 rearAxle)
    {
        if (squashFactor <= 0.01f) return localPoint;

        float dx = rearAxle.x - frontAxle.x;
        float zLine = frontAxle.z;
        if (Mathf.Abs(dx) > 0.001f)
        {
            float t = (localPoint.x - frontAxle.x) / dx;
            zLine = Mathf.Lerp(frontAxle.z, rearAxle.z, t);
        }

        localPoint.z = zLine + (localPoint.z - zLine) / squashFactor;
        return localPoint;
    }

    private Vector3 SquashLocalPointFast(Vector3 localPoint, float squashFactor, Vector3 frontAxle, Vector3 rearAxle)
    {
        if (squashFactor <= 0.01f) return localPoint;

        float dx = rearAxle.x - frontAxle.x;
        float zLine = frontAxle.z;
        if (Mathf.Abs(dx) > 0.001f)
        {
            float t = (localPoint.x - frontAxle.x) / dx;
            zLine = Mathf.Lerp(frontAxle.z, rearAxle.z, t);
        }

        localPoint.z = zLine + (localPoint.z - zLine) * squashFactor;
        return localPoint;
    }
}
