using System.Collections.Generic;
using UnityEngine;

public sealed class PrizeSpawnPlanner
{
    private Vector3 origin;
    private Vector3 xAxis;
    private Vector3 zAxis;

    private float width;
    private float depth;
    private float floorY;

    private readonly float floorTolerance;

    private readonly List<Collider> floors =
        new List<Collider>();

    private readonly List<Bounds> obstacles =
        new List<Bounds>();

    private readonly List<Bounds> exitAreas =
        new List<Bounds>();

    public PrizeSpawnPlanner(float floorTolerance)
    {
        this.floorTolerance =
            Mathf.Max(0.01f, floorTolerance);
    }

    // 筐体の可動域・床・壁・取出口を取得する。
    public bool Initialize(
        CraneUnit crane,
        Transform body,
        Transform[] floorSamples,
        out string error)
    {
        error = "";

        if (crane == null || body == null ||
            !crane.TryGetHorizontalTravel(
                out Vector3 corner,
                out Vector3 x,
                out Vector3 z))
        {
            error = "ハンド可動域または筐体参照を取得できません。";
            return false;
        }

        origin = new Vector3(corner.x, 0f, corner.z);

        x.y = 0f;
        z.y = 0f;

        width = x.magnitude;
        depth = z.magnitude;

        xAxis = x.normalized;
        zAxis = z.normalized;

        if (width <= 0.001f ||
            depth <= 0.001f ||
            Mathf.Abs(Vector3.Dot(xAxis, zAxis)) > 0.01f)
        {
            error = "水平移動軸の設定を確認してください。";
            return false;
        }

        Transform bodyColliders =
            body.Find("BodyColliders");

        Transform exit =
            body.Find("PrizeExitTrigger");

        if (bodyColliders == null ||
            exit == null ||
            exit.GetComponent<BoxCollider>() == null)
        {
            error = "BodyCollidersまたはPrizeExitTriggerが見つかりません。";
            return false;
        }

        floors.Clear();
        obstacles.Clear();
        exitAreas.Clear();

        // 床の候補となるColliderを取得する。
        foreach (Transform child in bodyColliders)
        {
            if (child.name == "Collider_ExitWall")
                continue;

            foreach (Collider c in child.GetComponents<Collider>())
            {
                if (IsSolid(c))
                    floors.Add(c);
            }
        }

        Physics.SyncTransforms();

        // 既存SpawnPointの下にある床の高さを取得する。
        List<float> heights = new List<float>();

        if (floorSamples != null)
        {
            foreach (Transform sample in floorSamples)
            {
                if (sample == null)
                    continue;

                Vector3 start =
                    sample.position + Vector3.up * 0.5f;

                if (TryFloorHit(start, 100f, out float y))
                    heights.Add(y);
            }
        }

        if (heights.Count == 0)
        {
            error = "景品台の床の高さを検出できません。";
            return false;
        }

        heights.Sort();

        floorY = heights[heights.Count / 2];

        // 取出口の範囲を取得する。
        exitAreas.Add(
            GetFrameBounds(
                exit.GetComponent<BoxCollider>()));

        Transform exitWall =
            bodyColliders.Find("Collider_ExitWall");

        if (exitWall != null)
        {
            foreach (Collider c in exitWall.GetComponents<Collider>())
            {
                if (IsSolid(c))
                    exitAreas.Add(GetFrameBounds(c));
            }
        }

        // 床より上にある壁・柱などを障害物として登録する。
        foreach (Collider c in
                 body.GetComponentsInChildren<Collider>(true))
        {
            if (!IsSolid(c))
                continue;

            Bounds b = GetFrameBounds(c);

            if (b.max.y > floorY + 0.001f)
                obstacles.Add(b);
        }

        // ハンド本体との初期接触も防ぐ。
        Transform handRoot =
            crane.transform.parent != null
            ? crane.transform.parent.Find("HandPhysicsRoot")
            : null;

        if (handRoot != null)
        {
            foreach (Collider c in
                     handRoot.GetComponentsInChildren<Collider>(true))
            {
                if (IsSolid(c))
                    obstacles.Add(GetFrameBounds(c));
            }
        }

        Debug.Log(
            crane.name +
            " / 景品配置範囲：幅 " + width.ToString("F3") +
            " / 奥行 " + depth.ToString("F3") +
            " / 床Y " + floorY.ToString("F3") +
            " / 床参照点 " + heights.Count
        );

        return true;
    }

    private static bool IsSolid(Collider c)
    {
        return c != null &&
            c.enabled &&
            c.gameObject.activeInHierarchy &&
            !c.isTrigger;
    }

    // ワールド座標を配置計算用の座標へ変換する。
    private Vector3 ToFrame(Vector3 world)
    {
        Vector3 d = world - origin;

        return new Vector3(
            Vector3.Dot(d, xAxis),
            world.y,
            Vector3.Dot(d, zAxis)
        );
    }

    private Vector3 ToWorld(Vector3 p)
    {
        return origin
            + xAxis * p.x
            + Vector3.up * p.y
            + zAxis * p.z;
    }

    private Vector3 FrameDeltaToWorld(Vector3 d)
    {
        return xAxis * d.x
            + Vector3.up * d.y
            + zAxis * d.z;
    }

    // Colliderの外接範囲を配置計算用の座標で取得する。
    private Bounds GetFrameBounds(Collider c)
    {
        BoxCollider box = c as BoxCollider;

        Bounds local = box != null
            ? new Bounds(box.center, box.size)
            : c.bounds;

        Bounds result = new Bounds();

        bool first = true;

        for (int ix = -1; ix <= 1; ix += 2)
        for (int iy = -1; iy <= 1; iy += 2)
        for (int iz = -1; iz <= 1; iz += 2)
        {
            Vector3 p =
                local.center +
                Vector3.Scale(
                    local.extents,
                    new Vector3(ix, iy, iz));

            if (box != null)
                p = box.transform.TransformPoint(p);

            Vector3 f = ToFrame(p);

            if (first)
            {
                result = new Bounds(f, Vector3.zero);
                first = false;
            }
            else
            {
                result.Encapsulate(f);
            }
        }

        return result;
    }

    // 景品を構成する物理Collider全体の範囲を取得する。
    private bool TryPrizeBounds(
        Rigidbody prize,
        out Bounds bounds)
    {
        bounds = new Bounds();

        bool found = false;

        foreach (Collider c in
                 prize.GetComponentsInChildren<Collider>(true))
        {
            if (!IsSolid(c) ||
                c.GetComponentInParent<Rigidbody>(true) != prize)
                continue;

            Bounds b = GetFrameBounds(c);

            if (b.size.sqrMagnitude <= 0.00000001f)
                continue;

            if (!found)
            {
                bounds = b;
                found = true;
            }
            else
            {
                bounds.Encapsulate(b);
            }
        }

        return found;
    }

    // 指定位置の真下に床があるか確認する。
    private bool TryFloorHit(
        Vector3 start,
        float distance,
        out float y)
    {
        y = float.NegativeInfinity;

        Ray ray = new Ray(start, Vector3.down);

        foreach (Collider c in floors)
        {
            if (c.Raycast(
                    ray,
                    out RaycastHit hit,
                    distance) &&
                Vector3.Dot(hit.normal, Vector3.up) > 0.85f)
            {
                y = Mathf.Max(y, hit.point.y);
            }
        }

        return !float.IsNegativeInfinity(y);
    }

    private bool IsFloorAt(float x, float z)
    {
        Vector3 start = ToWorld(
            new Vector3(
                x,
                floorY + floorTolerance,
                z));

        return TryFloorHit(
                start,
                floorTolerance * 2f,
                out float y) &&
            Mathf.Abs(y - floorY) <= floorTolerance;
    }

    // 景品の中心と四隅の下に床があることを確認する。
    private bool HasFloor(Bounds b)
    {
        float insetX =
            Mathf.Min(0.02f, b.extents.x * 0.1f);

        float insetZ =
            Mathf.Min(0.02f, b.extents.z * 0.1f);

        return IsFloorAt(b.center.x, b.center.z) &&
            IsFloorAt(b.min.x + insetX, b.min.z + insetZ) &&
            IsFloorAt(b.min.x + insetX, b.max.z - insetZ) &&
            IsFloorAt(b.max.x - insetX, b.min.z + insetZ) &&
            IsFloorAt(b.max.x - insetX, b.max.z - insetZ);
    }

    // 水平面上で景品同士の範囲が重なるか確認する。
    private static bool OverlapXZ(
        Bounds a,
        Bounds b,
        float gap)
    {
        return a.min.x < b.max.x + gap &&
            a.max.x > b.min.x - gap &&
            a.min.z < b.max.z + gap &&
            a.max.z > b.min.z - gap;
    }

    private static bool Overlap3D(Bounds a, Bounds b)
    {
        return OverlapXZ(a, b, 0f) &&
            a.min.y < b.max.y &&
            a.max.y > b.min.y;
    }

    private bool IntersectsExit(Bounds b)
    {
        foreach (Bounds exit in exitAreas)
        {
            if (OverlapXZ(b, exit, 0f))
                return true;
        }

        return false;
    }

    // 自然落下方式で使用する筐体内側の範囲。
    private float naturalMinX;
    private float naturalMaxX;
    private float naturalMinZ;
    private float naturalMaxZ;

    private float naturalMinY;
    private float naturalMaxY;

    private float naturalRadius;
    private Bounds naturalCabinetBounds;

    private readonly List<Bounds> naturalExclusions =
        new List<Bounds>();

    // 景品全体を囲む安全側の半径を取得する。
    public bool TryGetNaturalRadius(
        Rigidbody prize,
        out float radius)
    {
        radius = 0f;

        Physics.SyncTransforms();

        if (!TryPrizeBounds(prize, out Bounds bounds))
            return false;

        radius = bounds.extents.magnitude;

        return radius > 0f;
    }

    // 壁・柱・取出口から自然落下可能範囲を計算する。
    public bool InitializeNaturalDropArea(
        CraneUnit crane,
        Transform body,
        float maximumRadius,
        float safetyMargin,
        float minimumHeightRatio,
        float maximumHeightRatio)
    {
        Transform walls =
            body.Find("BodyColliders/PrizeWalls");

        if (walls == null)
        {
            Debug.LogError("PrizeWallsが見つかりません。");
            return false;
        }

        string[] wallNames =
        {
            "PrizeWall_Front",
            "PrizeWall_Back",
            "PrizeWall_Left",
            "PrizeWall_Right"
        };

        List<Bounds> wallBounds =
            new List<Bounds>();

        foreach (string wallName in wallNames)
        {
            Transform wall = walls.Find(wallName);

            if (wall == null ||
                !IsSolid(wall.GetComponent<Collider>()))
            {
                Debug.LogError(
                    "壁Collider取得失敗：" + wallName);

                return false;
            }

            wallBounds.Add(
                GetFrameBounds(
                    wall.GetComponent<Collider>()));
        }

        Bounds minXWall = wallBounds[0];
        Bounds maxXWall = wallBounds[0];
        Bounds minZWall = wallBounds[0];
        Bounds maxZWall = wallBounds[0];

        naturalCabinetBounds = wallBounds[0];

        float ceilingY = crane.transform.position.y;

        foreach (Bounds wall in wallBounds)
        {
            if (wall.center.x < minXWall.center.x)
                minXWall = wall;

            if (wall.center.x > maxXWall.center.x)
                maxXWall = wall;

            if (wall.center.z < minZWall.center.z)
                minZWall = wall;

            if (wall.center.z > maxZWall.center.z)
                maxZWall = wall;

            naturalCabinetBounds.Encapsulate(wall);

            ceilingY = Mathf.Min(
                ceilingY, wall.max.y);
        }

        naturalRadius =
            maximumRadius + Mathf.Max(0f, safetyMargin);

        // 壁の内側から最大半径分だけ離す。
        naturalMinX = minXWall.max.x + naturalRadius;
        naturalMaxX = maxXWall.min.x - naturalRadius;

        naturalMinZ = minZWall.max.z + naturalRadius;
        naturalMaxZ = maxZWall.min.z - naturalRadius;

        // 床と上部から最大半径分だけ離す。
        float safeBottom = floorY + naturalRadius;
        float safeTop = ceilingY - naturalRadius;

        if (naturalMaxX <= naturalMinX ||
            naturalMaxZ <= naturalMinZ ||
            safeTop <= safeBottom)
        {
            Debug.LogWarning(
                "自然落下範囲を確保できません。" +
                " / 最大半径：" +
                maximumRadius.ToString("F3") +
                " / 床Y：" + floorY.ToString("F3") +
                " / 上限Y：" + ceilingY.ToString("F3"));

            return false;
        }

        naturalMinY = Mathf.Lerp(
            safeBottom,
            safeTop,
            Mathf.Clamp01(minimumHeightRatio));

        naturalMaxY = Mathf.Lerp(
            safeBottom,
            safeTop,
            Mathf.Clamp01(maximumHeightRatio));

        if (naturalMaxY < naturalMinY)
        {
            Debug.LogWarning(
                "自然落下高さの設定が不正です。");

            return false;
        }

        naturalExclusions.Clear();

        // 取出口の直上を生成禁止範囲にする。
        naturalExclusions.AddRange(exitAreas);

        // 四隅の柱も生成禁止範囲にする。
        foreach (Transform child in walls)
        {
            if (!child.name.StartsWith("PrizePillar_"))
                continue;

            foreach (Collider c in
                     child.GetComponentsInChildren<Collider>(true))
            {
                if (IsSolid(c))
                    naturalExclusions.Add(GetFrameBounds(c));
            }
        }

        Debug.Log(
            crane.name +
            " / 自然落下範囲" +
            " / 最大半径X：" +
            maximumRadius.ToString("F3") +
            " / 幅：" +
            (naturalMaxX - naturalMinX).ToString("F3") +
            " / 奥行：" +
            (naturalMaxZ - naturalMinZ).ToString("F3") +
            " / 落下中心高さ（床基準）：" +
            (naturalMinY - floorY).ToString("F3") +
            " ～ " +
            (naturalMaxY - floorY).ToString("F3")
        );

        return true;
    }

    // 自然落下を開始できるランダムな位置を探す。
    public bool TryPlaceNaturalDrop(
        Rigidbody prize,
        List<Bounds> occupied,
        int attempts)
    {
        Physics.SyncTransforms();

        if (!TryPrizeBounds(prize, out Bounds current))
            return false;

        for (int n = 0; n < Mathf.Max(1, attempts); n++)
        {
            Bounds candidate = new Bounds(
                new Vector3(
                    Random.Range(naturalMinX, naturalMaxX),
                    Random.Range(naturalMinY, naturalMaxY),
                    Random.Range(naturalMinZ, naturalMaxZ)),
                current.size
            );

            // 最大半径Xを基準にした水平判定範囲。
            Bounds safetyBounds = new Bounds(
                candidate.center,
                new Vector3(
                    naturalRadius * 2f,
                    current.size.y,
                    naturalRadius * 2f));

            bool blocked = false;

            // 取出口・柱の付近には生成しない。
            foreach (Bounds exclusion in naturalExclusions)
            {
                if (OverlapXZ(
                        safetyBounds, exclusion, 0f))
                {
                    blocked = true;
                    break;
                }
            }

            if (blocked || !HasFloor(candidate))
                continue;

            // 壁・ハンド本体等との初期貫通を防ぐ。
            foreach (Bounds obstacle in obstacles)
            {
                if (Overlap3D(candidate, obstacle))
                {
                    blocked = true;
                    break;
                }
            }

            if (blocked)
                continue;

            // 既に落下中・配置済みの景品との
            // 初期貫通を防ぐ。
            foreach (Bounds other in occupied)
            {
                if (Overlap3D(candidate, other))
                {
                    blocked = true;
                    break;
                }
            }

            if (blocked)
                continue;

            prize.transform.position +=
                FrameDeltaToWorld(
                    candidate.center - current.center);

            Physics.SyncTransforms();

            return true;
        }

        return false;
    }

    // 筐体外へ完全に逸脱していないか確認する。
    // ハンドの可動域は判定に使用しない。
    public bool IsOutsideNaturalCabinet(Rigidbody prize)
    {
        if (prize == null ||
            !TryPrizeBounds(prize, out Bounds b))
            return true;

        return
            b.max.x < naturalCabinetBounds.min.x ||
            b.min.x > naturalCabinetBounds.max.x ||
            b.max.z < naturalCabinetBounds.min.z ||
            b.min.z > naturalCabinetBounds.max.z;
    }

    // 条件を満たすランダムな配置位置を探す。
    public bool TryPlace(
        Rigidbody prize,
        List<Bounds> placed,
        float gap,
        bool allowStacking,
        float dropHeight,
        float maxSpawnTop,
        int attempts)
    {
        Physics.SyncTransforms();

        if (!TryPrizeBounds(prize, out Bounds current))
        {
            Debug.LogWarning(
                prize.name + " / Collider範囲取得失敗");

            return false;
        }

        gap = Mathf.Max(0f, gap);
        dropHeight = Mathf.Max(0.005f, dropHeight);

        int exitRejected = 0;
        int floorRejected = 0;
        int gapRejected = 0;
        int heightRejected = 0;
        int obstacleRejected = 0;

        bool found = false;
        Bounds bestCandidate = new Bounds();

        int validCandidates = 0;

        int requiredCandidates =
            allowStacking ? 8 : 1;

        for (int n = 0; n < Mathf.Max(1, attempts); n++)
        {
            Bounds candidate = new Bounds(
                new Vector3(
                    Random.Range(0f, width),
                    floorY + dropHeight + current.extents.y,
                    Random.Range(0f, depth)),
                current.size
            );

            if (IntersectsExit(candidate))
            {
                exitRejected++;
                continue;
            }

            if (!HasFloor(candidate))
            {
                floorRejected++;
                continue;
            }

            bool blocked = false;

            float bottom = floorY + dropHeight;

            foreach (Bounds previous in placed)
            {
                if (!OverlapXZ(candidate, previous, gap))
                    continue;

                if (!allowStacking)
                {
                    blocked = true;
                    break;
                }

                bottom = Mathf.Max(
                    bottom,
                    previous.max.y + gap + dropHeight);
            }

            if (blocked)
            {
                gapRejected++;
                continue;
            }

            candidate.center = new Vector3(
                candidate.center.x,
                bottom + candidate.extents.y,
                candidate.center.z
            );

            if (candidate.max.y > floorY + maxSpawnTop)
            {
                heightRejected++;
                continue;
            }

            foreach (Bounds obstacle in obstacles)
            {
                if (Overlap3D(candidate, obstacle))
                {
                    blocked = true;
                    break;
                }
            }

            if (blocked)
            {
                obstacleRejected++;
                continue;
            }

            // 複数の有効候補から低い位置を優先する。
            if (!found ||
                candidate.min.y < bestCandidate.min.y)
            {
                bestCandidate = candidate;
                found = true;
            }

            validCandidates++;

            // 床に直接配置できる場合は探索を終了する。
            if (bottom <= floorY + dropHeight + 0.001f ||
                validCandidates >= requiredCandidates)
                break;
        }

        if (found)
        {
            prize.transform.position +=
                FrameDeltaToWorld(
                    bestCandidate.center - current.center);

            placed.Add(bestCandidate);

            return true;
        }

        Debug.LogWarning(
            "配置位置探索失敗：" + prize.name +
            " / 配置済み：" + placed.Count +
            " / 景品寸法：" + current.size.ToString("F3") +
            " / 取出口：" + exitRejected +
            " / 床：" + floorRejected +
            " / 間隔：" + gapRejected +
            " / 高さ：" + heightRejected +
            " / 障害物：" + obstacleRejected
        );

        return false;
    }

    // 再配置時に既存景品の現在の範囲を取得する。
    public bool TryGetPlacementBounds(
        Rigidbody prize,
        out Bounds bounds)
    {
        bounds = new Bounds();

        if (prize == null ||
            !prize.gameObject.activeInHierarchy)
            return false;

        return TryPrizeBounds(prize, out bounds);
    }

    // 落下・安定後も取得可能範囲内にあるか確認する。
    public bool IsValidAfterSettling(Rigidbody prize)
    {
        if (prize == null)
            return false;

        if (!prize.gameObject.activeInHierarchy)
        {
            Debug.LogWarning(
                prize.name + " / 配置検証NG：非表示");

            return false;
        }

        if (!TryPrizeBounds(prize, out Bounds b))
        {
            Debug.LogWarning(
                prize.name + " / 配置検証NG：Collider取得失敗");

            return false;
        }

        const float epsilon = 0.005f;

        bool valid = true;

        if (b.center.x < -epsilon ||
            b.center.x > width + epsilon)
        {
            Debug.LogWarning(
                prize.name +
                " / 配置検証NG：X方向の可動域外" +
                " / X：" + b.center.x.ToString("F3") +
                " / 範囲：0 ～ " + width.ToString("F3"));

            valid = false;
        }

        if (b.center.z < -epsilon ||
            b.center.z > depth + epsilon)
        {
            Debug.LogWarning(
                prize.name +
                " / 配置検証NG：Z方向の可動域外" +
                " / Z：" + b.center.z.ToString("F3") +
                " / 範囲：0 ～ " + depth.ToString("F3"));

            valid = false;
        }

        if (b.min.y < floorY - floorTolerance)
        {
            Debug.LogWarning(
                prize.name +
                " / 配置検証NG：床より下" +
                " / 景品底面：" + b.min.y.ToString("F3") +
                " / 床：" + floorY.ToString("F3"));

            valid = false;
        }

        if (IntersectsExit(b))
        {
            Debug.LogWarning(
                prize.name +
                " / 配置検証NG：取出口範囲と重複");

            valid = false;
        }

        return valid;
    }
}