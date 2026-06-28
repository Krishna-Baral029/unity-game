using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

[InitializeOnLoad]
public class RoadBuilder : EditorWindow
{
    static RoadBuilder()
    {
        EditorApplication.delayCall += AutoBuild;
    }

    static void AutoBuild()
    {
        if (SessionState.GetBool("RoadsBuiltV11", false)) return;
        SessionState.SetBool("RoadsBuiltV11", true);

        GameObject old = GameObject.Find("RoadNetwork");
        if (old != null) DestroyImmediate(old);

        BuildRoads();
    }

    [MenuItem("Tools/Build Roads")]
    static void BuildRoads()
    {
        GameObject existing = GameObject.Find("RoadNetwork");
        if (existing != null) DestroyImmediate(existing);

        GameObject root = new GameObject("RoadNetwork");

        float bikeX = 12.41f;
        float bikeZ = -15.12f;

        float trackWidth = 22f;
        float cornerR = 60f;
        float straightLen = 200f;

        float mainX = bikeX;
        float backX = bikeX + 2f * cornerR;
        float southZ = bikeZ - straightLen * 0.5f;
        float northZ = bikeZ + straightLen * 0.5f;
        int cDetail = 40;
        int sDetail = 40;

        List<Vector3> waypoints = new List<Vector3>();

        for (int i = 0; i <= sDetail; i++)
        {
            float t = (float)i / sDetail;
            waypoints.Add(new Vector3(mainX, 0f, Mathf.Lerp(southZ, northZ, t)));
        }

        for (int i = 1; i <= cDetail; i++)
        {
            float a = Mathf.PI - Mathf.PI * (float)i / cDetail;
            waypoints.Add(new Vector3(
                mainX + cornerR + Mathf.Cos(a) * cornerR,
                0f,
                northZ + Mathf.Sin(a) * cornerR));
        }

        for (int i = 1; i <= sDetail; i++)
        {
            float t = (float)i / sDetail;
            waypoints.Add(new Vector3(backX, 0f, Mathf.Lerp(northZ, southZ, t)));
        }

        for (int i = 1; i <= cDetail; i++)
        {
            float a = -Mathf.PI * (float)i / cDetail;
            waypoints.Add(new Vector3(
                mainX + cornerR + Mathf.Cos(a) * cornerR,
                0f,
                southZ + Mathf.Sin(a) * cornerR));
        }

        List<Vector3> centerLine = CatmullRomSmooth(waypoints, 4);

        for (int i = 0; i < centerLine.Count; i++)
            centerLine[i] = new Vector3(centerLine[i].x, 0.01f, centerLine[i].z);

        centerLine.Add(centerLine[0]);

        Material asphalt = MakeAsphaltMat();
        Material white = MakeMat(new Color(0.95f, 0.95f, 0.95f), 0.0f);
        Material yellow = MakeMat(new Color(0.95f, 0.85f, 0.1f), 0.0f);
        Material redKerb = MakeMat(new Color(0.85f, 0.10f, 0.05f), 0.0f);
        Material whiteKerb = MakeMat(new Color(0.95f, 0.95f, 0.95f), 0.0f);
        Material grass = MakeGrassMat();
        Material gravel = MakeGravelMat();
        Material barrierMat = MakeMat(new Color(0.45f, 0.45f, 0.47f), 0.0f);
        Material tireMat = MakeMat(new Color(0.06f, 0.06f, 0.06f), 0.0f);
        Material darkAsphalt = MakeMat(new Color(0.06f, 0.06f, 0.07f), 0.0f);

        MakeGround(root.transform, bikeX + cornerR, bikeZ, 700f, grass);

        MakeStrip(root.transform, "GravelTrap", centerLine, trackWidth + 20f, gravel, false, 0f, -0.005f);

        MakeStrip(root.transform, "Track", centerLine, trackWidth, asphalt, true, 0f, 0f);

        MakeStrip(root.transform, "EdgeLeft", centerLine, 0.25f, white, false, -trackWidth * 0.5f + 0.125f, 0.025f);
        MakeStrip(root.transform, "EdgeRight", centerLine, 0.25f, white, false, trackWidth * 0.5f - 0.125f, 0.025f);

        MakeDashedStrip(root.transform, "CenterDash", centerLine, 0.12f, yellow, 0f, 4f, 4f, 0.025f);

        MakeRaisedCurbs(root.transform, centerLine, trackWidth, redKerb, whiteKerb, 1.2f, 0.08f, 2.5f);

        MakeBarriers(root.transform, centerLine, trackWidth, barrierMat, 1.0f, 0.6f);

        MakeTireBarriers(root.transform, centerLine, trackWidth, tireMat, 8f);

        MakeCheckeredStartLine(root.transform, centerLine, trackWidth, asphalt, white, darkAsphalt);

        MakeDirectionArrows(root.transform, centerLine, white);

        MakeBrakingZoneMarkers(root.transform, centerLine, trackWidth, redKerb);

        FixSunGlare();

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("Racing track built! V11 - Professional Circuit");
    }

    static List<Vector3> CatmullRomSmooth(List<Vector3> pts, int subdivisions)
    {
        List<Vector3> result = new List<Vector3>();
        int count = pts.Count;

        for (int i = 0; i < count; i++)
        {
            Vector3 p0 = pts[(i - 1 + count) % count];
            Vector3 p1 = pts[i];
            Vector3 p2 = pts[(i + 1) % count];
            Vector3 p3 = pts[(i + 2) % count];

            for (int j = 0; j < subdivisions; j++)
            {
                float t = (float)j / subdivisions;
                float t2 = t * t;
                float t3 = t2 * t;

                float x = 0.5f * ((2f * p1.x) + (-p0.x + p2.x) * t +
                    (2f * p0.x - 5f * p1.x + 4f * p2.x - p3.x) * t2 +
                    (-p0.x + 3f * p1.x - 3f * p2.x + p3.x) * t3);
                float z = 0.5f * ((2f * p1.z) + (-p0.z + p2.z) * t +
                    (2f * p0.z - 5f * p1.z + 4f * p2.z - p3.z) * t2 +
                    (-p0.z + 3f * p1.z - 3f * p2.z + p3.z) * t3);

                result.Add(new Vector3(x, 0f, z));
            }
        }

        return result;
    }

    static void MakeStrip(Transform parent, string name, List<Vector3> pts, float width, Material mat, bool addCollider, float offset = 0f, float lift = 0f)
    {
        int count = pts.Count;
        Vector3[] verts = new Vector3[count * 2];
        Vector2[] uvs = new Vector2[count * 2];
        int[] tris = new int[(count - 1) * 6];
        float halfW = width * 0.5f;
        float uvD = 0f;

        for (int i = 0; i < count; i++)
        {
            Vector3 fwd = GetForward(pts, i);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 pos = pts[i] + right * offset + Vector3.up * lift;

            verts[i * 2] = pos - right * halfW;
            verts[i * 2 + 1] = pos + right * halfW;

            if (i > 0) uvD += Vector3.Distance(pts[i], pts[i - 1]);
            uvs[i * 2] = new Vector2(0, uvD * 0.15f);
            uvs[i * 2 + 1] = new Vector2(1, uvD * 0.15f);
        }

        for (int i = 0; i < count - 1; i++)
        {
            int v = i * 2;
            int t = i * 6;
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
            tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }

        Mesh mesh = new Mesh();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();

        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.material = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;

        if (addCollider)
        {
            MeshCollider mc = obj.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
    }

    static void MakeDashedStrip(Transform parent, string name, List<Vector3> pts, float width, Material mat, float offset, float dashLen, float gapLen, float lift = 0f)
    {
        float dist = 0f;
        List<Vector3> segment = new List<Vector3>();
        int dashIndex = 0;

        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) dist += Vector3.Distance(pts[i], pts[i - 1]);

            float inCycle = dist % (dashLen + gapLen);
            bool inDash = inCycle < dashLen;

            if (inDash)
            {
                segment.Add(pts[i]);
            }
            else
            {
                if (segment.Count >= 2)
                {
                    MakeStrip(parent, name + dashIndex, segment, width, mat, false, offset, lift);
                    dashIndex++;
                }
                segment.Clear();
            }
        }

        if (segment.Count >= 2)
            MakeStrip(parent, name + dashIndex, segment, width, mat, false, offset, lift);
    }

    static void MakeRaisedCurbs(Transform parent, List<Vector3> pts, float trackWidth, Material red, Material white, float curbWidth, float curbHeight, float stripeLen)
    {
        float halfTrack = trackWidth * 0.5f;
        float dist = 0f;

        List<Vector3> redOuterPts = new List<Vector3>();
        List<Vector3> whiteOuterPts = new List<Vector3>();
        List<Vector3> redInnerPts = new List<Vector3>();
        List<Vector3> whiteInnerPts = new List<Vector3>();

        int lastStripe = -1;
        int meshCount = 0;

        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) dist += Vector3.Distance(pts[i], pts[i - 1]);
            int stripeIndex = (int)(dist / stripeLen);

            if (stripeIndex != lastStripe && lastStripe >= 0)
            {
                if (redOuterPts.Count >= 2) { MakeCurbStrip(parent, "CurbRO" + meshCount, redOuterPts, curbWidth, curbHeight, red, halfTrack + curbWidth * 0.5f); meshCount++; }
                if (whiteOuterPts.Count >= 2) { MakeCurbStrip(parent, "CurbWO" + meshCount, whiteOuterPts, curbWidth, curbHeight, white, halfTrack + curbWidth * 0.5f); meshCount++; }
                if (redInnerPts.Count >= 2) { MakeCurbStrip(parent, "CurbRI" + meshCount, redInnerPts, curbWidth, curbHeight, red, -(halfTrack + curbWidth * 0.5f)); meshCount++; }
                if (whiteInnerPts.Count >= 2) { MakeCurbStrip(parent, "CurbWI" + meshCount, whiteInnerPts, curbWidth, curbHeight, white, -(halfTrack + curbWidth * 0.5f)); meshCount++; }

                redOuterPts.Clear();
                whiteOuterPts.Clear();
                redInnerPts.Clear();
                whiteInnerPts.Clear();
            }

            lastStripe = stripeIndex;
            bool isRed = stripeIndex % 2 == 0;

            if (isRed) { redOuterPts.Add(pts[i]); redInnerPts.Add(pts[i]); }
            else { whiteOuterPts.Add(pts[i]); whiteInnerPts.Add(pts[i]); }
        }

        if (redOuterPts.Count >= 2) MakeCurbStrip(parent, "CurbRO" + meshCount, redOuterPts, curbWidth, curbHeight, red, halfTrack + curbWidth * 0.5f);
        if (whiteOuterPts.Count >= 2) MakeCurbStrip(parent, "CurbWO" + meshCount, whiteOuterPts, curbWidth, curbHeight, white, halfTrack + curbWidth * 0.5f);
        if (redInnerPts.Count >= 2) MakeCurbStrip(parent, "CurbRI" + meshCount, redInnerPts, curbWidth, curbHeight, red, -(halfTrack + curbWidth * 0.5f));
        if (whiteInnerPts.Count >= 2) MakeCurbStrip(parent, "CurbWI" + meshCount, whiteInnerPts, curbWidth, curbHeight, white, -(halfTrack + curbWidth * 0.5f));
    }

    static void MakeCurbStrip(Transform parent, string name, List<Vector3> pts, float width, float height, Material mat, float offset)
    {
        int count = pts.Count;
        float halfW = width * 0.5f;

        Vector3[] verts = new Vector3[count * 8];
        Vector2[] uvs = new Vector2[count * 8];
        int[] tris = new int[(count - 1) * 24];

        float uvD = 0f;

        for (int i = 0; i < count; i++)
        {
            Vector3 fwd = GetForward(pts, i);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 basePos = pts[i] + right * offset;

            int vi = i * 8;

            verts[vi + 0] = basePos - right * halfW;
            verts[vi + 1] = basePos - right * halfW + Vector3.up * height;
            verts[vi + 2] = basePos + right * halfW + Vector3.up * height;
            verts[vi + 3] = basePos + right * halfW;

            verts[vi + 4] = basePos - right * halfW;
            verts[vi + 5] = basePos - right * halfW + Vector3.up * height;
            verts[vi + 6] = basePos - right * halfW + Vector3.up * height - right * 0.01f;
            verts[vi + 7] = basePos - right * halfW - right * 0.01f;

            if (i > 0) uvD += Vector3.Distance(pts[i], pts[i - 1]);
            float u0 = 0f, u1 = 1f;
            float v = uvD * 0.3f;
            uvs[vi + 0] = new Vector2(u0, v);
            uvs[vi + 1] = new Vector2(u0, v);
            uvs[vi + 2] = new Vector2(u1, v);
            uvs[vi + 3] = new Vector2(u1, v);
            uvs[vi + 4] = new Vector2(0, v);
            uvs[vi + 5] = new Vector2(0, v);
            uvs[vi + 6] = new Vector2(0, v);
            uvs[vi + 7] = new Vector2(0, v);
        }

        List<int> triList = new List<int>();
        for (int i = 0; i < count - 1; i++)
        {
            int v = i * 8;
            int n = (i + 1) * 8;

            triList.Add(v + 1); triList.Add(n + 1); triList.Add(v + 2);
            triList.Add(v + 2); triList.Add(n + 1); triList.Add(n + 2);

            triList.Add(v + 0); triList.Add(n + 0); triList.Add(v + 1);
            triList.Add(v + 1); triList.Add(n + 0); triList.Add(n + 1);

            triList.Add(v + 2); triList.Add(n + 2); triList.Add(v + 3);
            triList.Add(v + 3); triList.Add(n + 2); triList.Add(n + 3);
        }

        Mesh mesh = new Mesh();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = triList.ToArray();
        mesh.RecalculateNormals();

        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.material = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
    }

    static void MakeBarriers(Transform parent, List<Vector3> pts, float trackWidth, Material mat, float barrierWidth, float barrierHeight)
    {
        float halfTrack = trackWidth * 0.5f;
        float offset = halfTrack + 1.2f + barrierWidth * 0.5f + 6f;

        int step = 6;
        List<Vector3> outerPts = new List<Vector3>();
        List<Vector3> innerPts = new List<Vector3>();

        for (int i = 0; i < pts.Count; i += step)
        {
            Vector3 fwd = GetForward(pts, i);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            outerPts.Add(pts[i] + right * offset);
            innerPts.Add(pts[i] - right * offset);
        }

        if (outerPts.Count >= 2)
            MakeBarrierStrip(parent, "BarrierOuter", outerPts, barrierWidth, barrierHeight, mat);
        if (innerPts.Count >= 2)
            MakeBarrierStrip(parent, "BarrierInner", innerPts, barrierWidth, barrierHeight, mat);
    }

    static void MakeBarrierStrip(Transform parent, string name, List<Vector3> pts, float width, float height, Material mat)
    {
        int count = pts.Count;
        float halfW = width * 0.5f;
        Vector3[] verts = new Vector3[count * 4];
        Vector2[] uvs = new Vector2[count * 4];
        int[] tris = new int[(count - 1) * 24];
        float uvD = 0f;

        for (int i = 0; i < count; i++)
        {
            Vector3 fwd = GetForward(pts, i);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            int vi = i * 4;

            verts[vi + 0] = pts[i] - right * halfW;
            verts[vi + 1] = pts[i] - right * halfW + Vector3.up * height;
            verts[vi + 2] = pts[i] + right * halfW + Vector3.up * height;
            verts[vi + 3] = pts[i] + right * halfW;

            if (i > 0) uvD += Vector3.Distance(pts[i], pts[i - 1]);
            float v = uvD * 0.5f;
            uvs[vi + 0] = new Vector2(0, v);
            uvs[vi + 1] = new Vector2(0, v + height * 0.5f);
            uvs[vi + 2] = new Vector2(1, v + height * 0.5f);
            uvs[vi + 3] = new Vector2(1, v);
        }

        for (int i = 0; i < count - 1; i++)
        {
            int v = i * 4;
            int t = i * 24;

            tris[t + 0] = v + 0; tris[t + 1] = v + 4; tris[t + 2] = v + 1;
            tris[t + 3] = v + 1; tris[t + 4] = v + 4; tris[t + 5] = v + 5;

            tris[t + 6] = v + 1; tris[t + 7] = v + 5; tris[t + 8] = v + 2;
            tris[t + 9] = v + 2; tris[t + 10] = v + 5; tris[t + 11] = v + 6;

            tris[t + 12] = v + 1; tris[t + 13] = v + 4; tris[t + 14] = v + 0;
            tris[t + 15] = v + 5; tris[t + 16] = v + 1; tris[t + 17] = v + 4;

            tris[t + 18] = v + 2; tris[t + 19] = v + 5; tris[t + 20] = v + 1;
            tris[t + 21] = v + 6; tris[t + 22] = v + 5; tris[t + 23] = v + 2;
        }

        Mesh mesh = new Mesh();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();

        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.material = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
    }

    static void MakeTireBarriers(Transform parent, List<Vector3> pts, float trackWidth, Material mat, float spacing)
    {
        float halfTrack = trackWidth * 0.5f;
        float totalDist = 0f;
        float nextTire = spacing;
        float tireRadius = 0.5f;
        float tireHeight = 0.8f;
        int tireCount = 0;

        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) totalDist += Vector3.Distance(pts[i], pts[i - 1]);

            if (totalDist >= nextTire)
            {
                nextTire += spacing;

                Vector3 fwd = GetForward(pts, i);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                float curvature = 0f;
                if (i > 0 && i < pts.Count - 1)
                {
                    Vector3 d1 = (pts[i] - pts[i - 1]).normalized;
                    Vector3 d2 = (pts[i + 1] - pts[i]).normalized;
                    curvature = Vector3.Cross(d1, d2).y;
                }

                float side = curvature > 0.001f ? 1f : (curvature < -0.001f ? -1f : 0f);
                if (side == 0f) continue;

                float offset = halfTrack + 3.5f;
                Vector3 pos = pts[i] + right * (offset * side) + Vector3.up * tireRadius;

                for (int stack = 0; stack < 2; stack++)
                {
                    GameObject tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tire.name = "TireBarrier_" + tireCount + "_" + stack;
                    tire.transform.SetParent(parent);
                    tire.transform.position = pos + Vector3.up * stack * tireHeight;
                    tire.transform.rotation = Quaternion.Euler(90f, 0f, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg);
                    tire.transform.localScale = new Vector3(tireRadius * 2f, 0.3f, tireRadius * 2f);

                    MeshRenderer mr = tire.GetComponent<MeshRenderer>();
                    mr.material = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

                    Object.DestroyImmediate(tire.GetComponent<Collider>());
                    tireCount++;
                }
            }
        }
    }

    static void MakeCheckeredStartLine(Transform parent, List<Vector3> pts, float trackWidth, Material dark, Material light, Material darkAccent)
    {
        if (pts.Count < 2) return;
        Vector3 fwd = GetForward(pts, 0);
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 center = pts[0] + Vector3.up * 0.035f;

        int cols = 14;
        int rows = 4;
        float cellW = trackWidth / cols;
        float cellH = 0.6f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                bool isWhite = (r + c) % 2 == 0;
                Material cellMat = isWhite ? light : darkAccent;

                Vector3 cellCenter = center + fwd * ((r - rows * 0.5f + 0.5f) * cellH) + right * ((c - cols * 0.5f + 0.5f) * cellW);

                Mesh mesh = new Mesh();
                float hw = cellW * 0.48f;
                float hh = cellH * 0.48f;

                mesh.vertices = new Vector3[] {
                    cellCenter - fwd * hh - right * hw,
                    cellCenter - fwd * hh + right * hw,
                    cellCenter + fwd * hh + right * hw,
                    cellCenter + fwd * hh - right * hw
                };
                mesh.uv = new Vector2[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
                mesh.RecalculateNormals();

                GameObject obj = new GameObject("Checker_" + r + "_" + c);
                obj.transform.SetParent(parent);
                obj.AddComponent<MeshFilter>().mesh = mesh;
                MeshRenderer mr = obj.AddComponent<MeshRenderer>();
                mr.material = cellMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        Vector3 bannerCenter = center + Vector3.up * 7f;
        float bannerHalfW = trackWidth * 0.6f;
        float bannerH = 2.5f;

        Mesh bannerMesh = new Mesh();
        bannerMesh.vertices = new Vector3[] {
            bannerCenter - right * bannerHalfW,
            bannerCenter - right * bannerHalfW + Vector3.up * bannerH,
            bannerCenter + right * bannerHalfW + Vector3.up * bannerH,
            bannerCenter + right * bannerHalfW
        };
        bannerMesh.uv = new Vector2[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        bannerMesh.triangles = new int[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
        bannerMesh.RecalculateNormals();

        GameObject banner = new GameObject("StartBanner");
        banner.transform.SetParent(parent);
        banner.AddComponent<MeshFilter>().mesh = bannerMesh;
        MeshRenderer bmr = banner.AddComponent<MeshRenderer>();
        Material bannerMat = MakeMat(new Color(0.08f, 0.08f, 0.08f), 0.0f);
        bannerMat.SetFloat("_Metallic", 0f);
        bmr.material = bannerMat;
        bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        float poleRadius = 0.25f;
        Material poleMat = MakeMat(new Color(0.15f, 0.15f, 0.15f), 0.0f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 polePos = bannerCenter + right * (bannerHalfW * side);

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "BannerPole" + (side > 0 ? "R" : "L");
            pole.transform.SetParent(parent);
            pole.transform.position = polePos + Vector3.up * (bannerH * 0.5f - 4f);
            pole.transform.localScale = new Vector3(poleRadius * 2f, 7f, poleRadius * 2f);
            pole.GetComponent<MeshRenderer>().material = poleMat;
            Object.DestroyImmediate(pole.GetComponent<Collider>());
        }
    }

    static void MakeDirectionArrows(Transform parent, List<Vector3> pts, Material mat)
    {
        float totalDist = 0f;
        float nextArrow = 30f;
        float arrowSpacing = 60f;
        int arrowIdx = 0;

        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) totalDist += Vector3.Distance(pts[i], pts[i - 1]);

            if (totalDist >= nextArrow)
            {
                nextArrow += arrowSpacing;

                Vector3 fwd = GetForward(pts, i);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 pos = pts[i] + Vector3.up * 0.03f;

                MakeArrowMesh(parent, "Arrow" + arrowIdx, pos, fwd, right, mat);
                arrowIdx++;
            }
        }
    }

    static void MakeArrowMesh(Transform parent, string name, Vector3 pos, Vector3 fwd, Vector3 right, Material mat)
    {
        Mesh mesh = new Mesh();

        float s = 2.5f;
        Vector3 v0 = pos - fwd * 1.2f * s;
        Vector3 v1 = pos - right * 0.25f * s;
        Vector3 v2 = pos + right * 0.25f * s;
        Vector3 v3 = pos + fwd * 0.2f * s - right * 0.25f * s;
        Vector3 v4 = pos + fwd * 0.2f * s + right * 0.25f * s;
        Vector3 v5 = pos - right * 0.7f * s;
        Vector3 v6 = pos + right * 0.7f * s;
        Vector3 v7 = pos + fwd * 1.2f * s;

        mesh.vertices = new Vector3[] { v0, v1, v2, v3, v4, v5, v6, v7 };
        mesh.uv = new Vector2[] {
            new Vector2(0.5f, 0f), new Vector2(0.4f, 0.4f), new Vector2(0.6f, 0.4f),
            new Vector2(0.4f, 0.5f), new Vector2(0.6f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 1f)
        };
        mesh.triangles = new int[] {
            0, 1, 2,
            1, 3, 2,
            3, 4, 2,
            1, 5, 3,
            5, 7, 3,
            2, 4, 6,
            4, 7, 6,
            3, 7, 4
        };
        mesh.RecalculateNormals();

        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.material = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    static void MakeBrakingZoneMarkers(Transform parent, List<Vector3> pts, float trackWidth, Material mat)
    {
        float totalDist = 0f;
        float trackLen = 0f;
        for (int i = 1; i < pts.Count; i++)
            trackLen += Vector3.Distance(pts[i], pts[i - 1]);

        float halfTrack = trackWidth * 0.5f;

        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) totalDist += Vector3.Distance(pts[i], pts[i - 1]);

            if (i > 2 && i < pts.Count - 2)
            {
                Vector3 d1 = (pts[i] - pts[i - 2]).normalized;
                Vector3 d2 = (pts[i + 2] - pts[i]).normalized;
                float curvature = Vector3.Cross(d1, d2).magnitude;

                if (curvature > 0.02f)
                {
                    float markerDist = totalDist;
                    float endDist = markerDist + 15f;

                    List<Vector3> markerPts = new List<Vector3>();
                    for (int j = i; j < pts.Count && j < i + 40; j++)
                    {
                        if (j > i) markerDist += Vector3.Distance(pts[j], pts[j - 1]);
                        if (markerDist > endDist) break;
                        markerPts.Add(pts[j]);
                    }

                    if (markerPts.Count >= 2)
                    {
                        MakeStrip(parent, "BrakeZoneL", markerPts, 0.4f, mat, false, -halfTrack + 1.5f, 0.028f);
                        MakeStrip(parent, "BrakeZoneR", markerPts, 0.4f, mat, false, halfTrack - 1.5f, 0.028f);
                    }
                    break;
                }
            }
        }
    }

    static void FixSunGlare()
    {
        Light[] lights = Object.FindObjectsOfType<Light>();
        foreach (Light l in lights)
        {
            if (l.type == LightType.Directional)
            {
                l.intensity = 1.0f;
                l.transform.rotation = Quaternion.Euler(60f, 150f, 0f);
            }
        }

        Camera[] cams = Object.FindObjectsOfType<Camera>();
        foreach (Camera c in cams)
        {
            var data = c.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data != null)
            {
                data.renderPostProcessing = false;
            }
        }

        if (RenderSettings.skybox != null)
        {
            RenderSettings.skybox.SetFloat("_SunSize", 0f);
            RenderSettings.skybox.SetFloat("_SunSizeConvergence", 0f);
        }
    }

    static void MakeGround(Transform parent, float cx, float cz, float size, Material mat)
    {
        float h = size * 0.5f;
        Mesh mesh = new Mesh();
        mesh.vertices = new Vector3[] {
            new Vector3(cx - h, -0.02f, cz - h),
            new Vector3(cx - h, -0.02f, cz + h),
            new Vector3(cx + h, -0.02f, cz + h),
            new Vector3(cx + h, -0.02f, cz - h)
        };
        mesh.uv = new Vector2[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();

        GameObject obj = new GameObject("Ground");
        obj.transform.SetParent(parent);
        obj.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.material = mat;
        mr.receiveShadows = true;
    }

    static Vector3 GetForward(List<Vector3> pts, int i)
    {
        if (i < pts.Count - 1) return (pts[i + 1] - pts[i]).normalized;
        return (pts[i] - pts[i - 1]).normalized;
    }

    static Material MakeMat(Color c, float smooth)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = c;
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    static Material MakeAsphaltMat()
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = new Color(0.10f, 0.10f, 0.11f);
        m.SetFloat("_Smoothness", 0.0f);
        m.SetFloat("_Metallic", 0f);

        Texture2D tex = MakeAsphaltTex(512);
        m.mainTexture = tex;
        m.mainTextureScale = new Vector2(8f, 8f);
        return m;
    }

    static Texture2D MakeAsphaltTex(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        Color[] px = new Color[size * size];

        System.Random rng = new System.Random(42);
        float baseR = 0.10f, baseG = 0.10f, baseB = 0.11f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int idx = y * size + x;
                float noise = ((float)rng.NextDouble() - 0.5f) * 0.04f;
                float grain = ((float)rng.NextDouble() - 0.5f) * 0.02f;

                float largeNoise = 0f;
                int bx = x / 16, by = y / 16;
                largeNoise = ((float)((bx * 7 + by * 13) % 17) / 17f - 0.5f) * 0.03f;

                float r = Mathf.Clamp01(baseR + noise + grain + largeNoise);
                float g = Mathf.Clamp01(baseG + noise + grain + largeNoise);
                float b = Mathf.Clamp01(baseB + noise * 0.8f + grain + largeNoise);

                px[idx] = new Color(r, g, b);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Material MakeGrassMat()
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = new Color(0.18f, 0.40f, 0.14f);
        m.SetFloat("_Smoothness", 0.0f);
        m.SetFloat("_Metallic", 0f);

        Texture2D tex = MakeGrassTex(512);
        m.mainTexture = tex;
        m.mainTextureScale = new Vector2(50f, 50f);
        return m;
    }

    static Texture2D MakeGrassTex(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        Color[] px = new Color[size * size];

        System.Random rng = new System.Random(123);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int idx = y * size + x;
                float n1 = ((float)rng.NextDouble() - 0.5f) * 0.08f;
                float n2 = ((float)rng.NextDouble() - 0.5f) * 0.04f;

                int bx = x / 8, by = y / 8;
                float patch = ((float)((bx * 31 + by * 17) % 23) / 23f - 0.5f) * 0.06f;

                float baseR = 0.18f + n1 + patch;
                float baseG = 0.40f + n2 + patch * 0.5f;
                float baseB = 0.14f + n1 * 0.5f + patch * 0.3f;

                if (rng.NextDouble() < 0.03f)
                {
                    baseR += 0.05f;
                    baseG -= 0.08f;
                    baseB += 0.02f;
                }

                px[idx] = new Color(
                    Mathf.Clamp01(baseR),
                    Mathf.Clamp01(baseG),
                    Mathf.Clamp01(baseB));
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Material MakeGravelMat()
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = new Color(0.55f, 0.48f, 0.35f);
        m.SetFloat("_Smoothness", 0.0f);
        m.SetFloat("_Metallic", 0f);

        Texture2D tex = MakeGravelTex(256);
        m.mainTexture = tex;
        m.mainTextureScale = new Vector2(20f, 20f);
        return m;
    }

    static Texture2D MakeGravelTex(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        Color[] px = new Color[size * size];

        System.Random rng = new System.Random(77);

        for (int i = 0; i < px.Length; i++)
        {
            float n = ((float)rng.NextDouble() - 0.5f) * 0.12f;
            float base_ = 0.48f + n;
            px[i] = new Color(
                Mathf.Clamp01(base_ + 0.07f),
                Mathf.Clamp01(base_),
                Mathf.Clamp01(base_ - 0.13f));
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
