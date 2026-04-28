using UnityEngine;

namespace GameFramework
{
    /// <summary>
    /// Swept OBB 충돌 결과.
    /// </summary>
    public struct SweepContactResult2D
    {
        public bool hit;
        public float toi;             // 0~1, 충돌 시점
        public Vector2 point;         // 접촉 위치 (월드)
        public Vector2 localPoint;
        public Vector2 normal;        // 접촉 법선 (target → trigger 방향)
        public float penetration;     // 관통 깊이
        public ActorID hitActorId;

        public static readonly SweepContactResult2D None = new SweepContactResult2D { hit = false };
    }

    /// <summary>
    /// 2D Oriented Bounding Box.
    /// SAT(Separating Axis Theorem) 기반 OBB vs OBB / OBB vs Point / Swept OBB 충돌 검사.
    /// 교차 축 dot product를 사전 계산하여 중복 연산을 제거한 최적화 버전.
    /// </summary>
    public struct OBB2D
    {
        public Vector2 center;
        public Vector2 halfExtents;
        public float rotationDeg;

        private const float kEpsilon = 1e-7f;
        private const float kMaxSweepRotationDeg = 45f;

        public OBB2D(Vector2 center, Vector2 halfExtents, float rotationDeg)
        {
            this.center = center;
            this.halfExtents = halfExtents;
            this.rotationDeg = rotationDeg;
        }

        public void GetAxes(out Vector2 axisX, out Vector2 axisY)
        {
            float rad = rotationDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            axisX = new Vector2(cos, sin);
            axisY = new Vector2(-sin, cos);
        }

        /// <summary>
        /// 이미 구한 축으로 4개 꼭짓점을 계산.
        /// </summary>
        public void GetCorners(Vector2 axisX, Vector2 axisY, out Vector2 c0, out Vector2 c1, out Vector2 c2, out Vector2 c3)
        {
            Vector2 ex = axisX * halfExtents.x;
            Vector2 ey = axisY * halfExtents.y;
            c0 = center - ex - ey;
            c1 = center + ex - ey;
            c2 = center + ex + ey;
            c3 = center - ex + ey;
        }

        /// <summary>
        /// 월드 좌표 점에서 OBB 표면(또는 내부)의 가장 가까운 점을 반환.
        /// </summary>
        public Vector2 ClosestPoint(Vector2 worldPoint)
        {
            GetAxes(out Vector2 axisX, out Vector2 axisY);
            Vector2 d = worldPoint - center;
            float projX = Mathf.Clamp(Vector2.Dot(d, axisX), -halfExtents.x, halfExtents.x);
            float projY = Mathf.Clamp(Vector2.Dot(d, axisY), -halfExtents.y, halfExtents.y);
            return center + axisX * projX + axisY * projY;
        }

        /// <summary>
        /// OBB의 4개 꼭짓점을 월드 좌표로 반환 (축을 내부에서 계산).
        /// </summary>
        public void GetCorners(out Vector2 c0, out Vector2 c1, out Vector2 c2, out Vector2 c3)
        {
            GetAxes(out Vector2 axisX, out Vector2 axisY);
            GetCorners(axisX, axisY, out c0, out c1, out c2, out c3);
        }

        /// <summary>
        /// OBB vs OBB 겹침 검사 (SAT). 접촉 정보 불필요 시 사용.
        /// 교차 축 dot product를 사전 계산하여 중복 연산 제거.
        /// </summary>
        public static bool Overlaps(in OBB2D a, in OBB2D b)
        {
            a.GetAxes(out Vector2 aX, out Vector2 aY);
            b.GetAxes(out Vector2 bX, out Vector2 bY);

            // 교차 축 절대값 dot product 사전 계산 (4회, 기존 32회 대체)
            float absAXdBX = Mathf.Abs(aX.x * bX.x + aX.y * bX.y);
            float absAXdBY = Mathf.Abs(aX.x * bY.x + aX.y * bY.y);
            float absAYdBX = Mathf.Abs(aY.x * bX.x + aY.y * bX.y);
            float absAYdBY = Mathf.Abs(aY.x * bY.x + aY.y * bY.y);

            float dx = b.center.x - a.center.x;
            float dy = b.center.y - a.center.y;

            // aX 축: rA = a.hx (자기 축 dot=1,0), rB = 교차 dot 참조
            if (Mathf.Abs(dx * aX.x + dy * aX.y) > a.halfExtents.x + b.halfExtents.x * absAXdBX + b.halfExtents.y * absAXdBY)
                return false;
            // aY 축
            if (Mathf.Abs(dx * aY.x + dy * aY.y) > a.halfExtents.y + b.halfExtents.x * absAYdBX + b.halfExtents.y * absAYdBY)
                return false;
            // bX 축
            if (Mathf.Abs(dx * bX.x + dy * bX.y) > a.halfExtents.x * absAXdBX + a.halfExtents.y * absAYdBX + b.halfExtents.x)
                return false;
            // bY 축
            if (Mathf.Abs(dx * bY.x + dy * bY.y) > a.halfExtents.x * absAXdBY + a.halfExtents.y * absAYdBY + b.halfExtents.y)
                return false;

            return true;
        }

        /// <summary>
        /// OBB vs OBB 정적 겹침 검사 + 접촉 정보 반환.
        /// 겹치지 않으면 hit=false 반환. toi는 항상 0.
        /// </summary>
        public static SweepContactResult2D OverlapContact(in OBB2D a, in OBB2D b)
        {
            a.GetAxes(out Vector2 aX, out Vector2 aY);
            b.GetAxes(out Vector2 bX, out Vector2 bY);

            float absAXdBX = Mathf.Abs(aX.x * bX.x + aX.y * bX.y);
            float absAXdBY = Mathf.Abs(aX.x * bY.x + aX.y * bY.y);
            float absAYdBX = Mathf.Abs(aY.x * bX.x + aY.y * bX.y);
            float absAYdBY = Mathf.Abs(aY.x * bY.x + aY.y * bY.y);

            float dx = b.center.x - a.center.x;
            float dy = b.center.y - a.center.y;

            float minPen = float.MaxValue;
            Vector2 minAxis = aX;
            float proj, pen;

            // aX
            proj = Mathf.Abs(dx * aX.x + dy * aX.y);
            pen = a.halfExtents.x + b.halfExtents.x * absAXdBX + b.halfExtents.y * absAXdBY - proj;
            if (pen < 0f) return SweepContactResult2D.None;
            if (pen < minPen) { minPen = pen; minAxis = aX; }

            // aY
            proj = Mathf.Abs(dx * aY.x + dy * aY.y);
            pen = a.halfExtents.y + b.halfExtents.x * absAYdBX + b.halfExtents.y * absAYdBY - proj;
            if (pen < 0f) return SweepContactResult2D.None;
            if (pen < minPen) { minPen = pen; minAxis = aY; }

            // bX
            proj = Mathf.Abs(dx * bX.x + dy * bX.y);
            pen = a.halfExtents.x * absAXdBX + a.halfExtents.y * absAYdBX + b.halfExtents.x - proj;
            if (pen < 0f) return SweepContactResult2D.None;
            if (pen < minPen) { minPen = pen; minAxis = bX; }

            // bY
            proj = Mathf.Abs(dx * bY.x + dy * bY.y);
            pen = a.halfExtents.x * absAXdBY + a.halfExtents.y * absAYdBY + b.halfExtents.y - proj;
            if (pen < 0f) return SweepContactResult2D.None;
            if (pen < minPen) { minPen = pen; minAxis = bY; }

            // 법선 방향: A→B
            Vector2 normal = minAxis;
            if (dx * normal.x + dy * normal.y < 0f)
                normal = -normal;

            Vector2 contactPoint = ComputeContactPoint(in a, aX, aY, in b, bX, bY, normal);

            float dpx = contactPoint.x - b.center.x;
            float dpy = contactPoint.y - b.center.y;

            SweepContactResult2D result;
            result.hit = true;
            result.toi = 0f;
            result.point = contactPoint;
            result.normal = normal;
            result.penetration = minPen;
            result.hitActorId = ActorID.Invalid;
            result.localPoint = new Vector2(dpx * bX.x + dpy * bX.y, dpx * bY.x + dpy * bY.y);

            return result;
        }

        /// <summary>
        /// OBB 안에 점이 포함되는지 검사.
        /// </summary>
        public static bool ContainsPoint(in OBB2D obb, Vector2 point)
        {
            Vector2 d = point - obb.center;
            obb.GetAxes(out Vector2 axisX, out Vector2 axisY);

            float projX = Mathf.Abs(Vector2.Dot(d, axisX));
            float projY = Mathf.Abs(Vector2.Dot(d, axisY));

            return projX <= obb.halfExtents.x && projY <= obb.halfExtents.y;
        }

        /// <summary>
        /// Swept OBB vs 정적 OBB 충돌 검사.
        /// 보수적 확장(Conservative Expansion) 방식으로 회전 대응, O(1).
        /// 교차 축 dot product 사전 계산 + 자기 축 dot 생략으로 최적화.
        /// </summary>
        public static SweepContactResult2D Sweep(in OBB2D prevA, in OBB2D currA, in OBB2D b)
        {
            // 회전량 검증
            float deltaRot = Mathf.DeltaAngle(prevA.rotationDeg, currA.rotationDeg);
            float absDeltaRot = Mathf.Abs(deltaRot);

            // 보수적 확장량
            float hx = prevA.halfExtents.x;
            float hy = prevA.halfExtents.y;
            float expansion = Mathf.Sqrt(hx * hx + hy * hy) * 2f * Mathf.Sin(absDeltaRot * 0.5f * Mathf.Deg2Rad);
            float ehx = hx + expansion;
            float ehy = hy + expansion;

            prevA.GetAxes(out Vector2 aX, out Vector2 aY);
            b.GetAxes(out Vector2 bX, out Vector2 bY);

            // 교차 축 절대값 dot 사전 계산 (4회, 기존 SweepAxisTest 4호출 × 8 dot = 32회 대체)
            float absAXdBX = Mathf.Abs(aX.x * bX.x + aX.y * bX.y);
            float absAXdBY = Mathf.Abs(aX.x * bY.x + aX.y * bY.y);
            float absAYdBX = Mathf.Abs(aY.x * bX.x + aY.y * bX.y);
            float absAYdBY = Mathf.Abs(aY.x * bY.x + aY.y * bY.y);

            float vx = currA.center.x - prevA.center.x;
            float vy = currA.center.y - prevA.center.y;
            float d0x = b.center.x - prevA.center.x;
            float d0y = b.center.y - prevA.center.y;

            float tEnter = 0f;
            float tExit = 1f;
            Vector2 contactNormal = Vector2.zero;

            // aX 축: rA = ehx (Dot(aX,aX)=1, Dot(aY,aX)=0), rB = 교차 dot 참조
            {
                float D = d0x * aX.x + d0y * aX.y;
                float V = vx * aX.x + vy * aX.y;
                float R = ehx + b.halfExtents.x * absAXdBX + b.halfExtents.y * absAXdBY;
                if (!SweepIntervalTest(D, V, R, aX, ref tEnter, ref tExit, ref contactNormal))
                    return SweepContactResult2D.None;
            }
            // aY 축: rA = ehy
            {
                float D = d0x * aY.x + d0y * aY.y;
                float V = vx * aY.x + vy * aY.y;
                float R = ehy + b.halfExtents.x * absAYdBX + b.halfExtents.y * absAYdBY;
                if (!SweepIntervalTest(D, V, R, aY, ref tEnter, ref tExit, ref contactNormal))
                    return SweepContactResult2D.None;
            }
            // bX 축: rB = b.hx (Dot(bX,bX)=1, Dot(bY,bX)=0)
            {
                float D = d0x * bX.x + d0y * bX.y;
                float V = vx * bX.x + vy * bX.y;
                float R = ehx * absAXdBX + ehy * absAYdBX + b.halfExtents.x;
                if (!SweepIntervalTest(D, V, R, bX, ref tEnter, ref tExit, ref contactNormal))
                    return SweepContactResult2D.None;
            }
            // bY 축: rB = b.hy
            {
                float D = d0x * bY.x + d0y * bY.y;
                float V = vx * bY.x + vy * bY.y;
                float R = ehx * absAXdBY + ehy * absAYdBY + b.halfExtents.y;
                if (!SweepIntervalTest(D, V, R, bY, ref tEnter, ref tExit, ref contactNormal))
                    return SweepContactResult2D.None;
            }

            if (tEnter > tExit || tEnter > 1f || tExit < 0f)
                return SweepContactResult2D.None;

            float toi = Mathf.Clamp01(tEnter);

            // 법선 방향 보정: velocity와 반대 방향이어야 함
            if (contactNormal.x * vx + contactNormal.y * vy > 0f)
                contactNormal = -contactNormal;

            // TOI 시점 OBB 보간 + 접촉점 계산
            OBB2D aAtTOI = Lerp(in prevA, in currA, toi);
            aAtTOI.GetAxes(out Vector2 toiAX, out Vector2 toiAY);
            // ComputeContactPoint는 A→B 방향 법선을 기대하므로 반전하여 전달
            Vector2 contactPoint = ComputeContactPoint(in aAtTOI, toiAX, toiAY, in b, bX, bY, -contactNormal);

            // TOI 시점 관통 깊이
            float pen = ComputePenetration(b.center - aAtTOI.center, contactNormal,
                aAtTOI.halfExtents, b.halfExtents, toiAX, toiAY, bX, bY);

            float dpx = contactPoint.x - b.center.x;
            float dpy = contactPoint.y - b.center.y;

            SweepContactResult2D result;
            result.hit = true;
            result.toi = toi;
            result.point = contactPoint;
            result.normal = contactNormal;
            result.penetration = pen;
            result.hitActorId = ActorID.Invalid;
            result.localPoint = new Vector2(dpx * bX.x + dpy * bX.y, dpx * bY.x + dpy * bY.y);
            return result;
        }

        /// <summary>
        /// 두 OBB를 t로 선형 보간.
        /// </summary>
        public static OBB2D Lerp(in OBB2D a, in OBB2D b, float t)
        {
            return new OBB2D(
                Vector2.Lerp(a.center, b.center, t),
                Vector2.Lerp(a.halfExtents, b.halfExtents, t),
                Mathf.LerpAngle(a.rotationDeg, b.rotationDeg, t)
            );
        }

        // ── 내부 유틸 ──────────────────────────────────────────

        /// <summary>
        /// 1D 구간 sweep 테스트. R = rA + rB 사전 계산 완료 상태로 호출.
        /// </summary>
        private static bool SweepIntervalTest(
            float D, float V, float R, Vector2 axis,
            ref float tEnter, ref float tExit, ref Vector2 contactNormal)
        {
            if (Mathf.Abs(V) < kEpsilon)
                return Mathf.Abs(D) <= R;

            float invV = 1f / V;
            float t0 = (D - R) * invV;
            float t1 = (D + R) * invV;

            if (t0 > t1) { float tmp = t0; t0 = t1; t1 = tmp; }
            if (t0 > tEnter) { tEnter = t0; contactNormal = axis; }
            if (t1 < tExit) tExit = t1;

            return tEnter <= tExit;
        }

        /// <summary>
        /// 이미 계산된 축으로 관통 깊이 계산.
        /// </summary>
        private static float ComputePenetration(
            Vector2 d, Vector2 normal,
            Vector2 aHalf, Vector2 bHalf,
            Vector2 aX, Vector2 aY,
            Vector2 bX, Vector2 bY)
        {
            float D = Mathf.Abs(d.x * normal.x + d.y * normal.y);
            float rA = aHalf.x * Mathf.Abs(aX.x * normal.x + aX.y * normal.y)
                      + aHalf.y * Mathf.Abs(aY.x * normal.x + aY.y * normal.y);
            float rB = bHalf.x * Mathf.Abs(bX.x * normal.x + bX.y * normal.y)
                      + bHalf.y * Mathf.Abs(bY.x * normal.x + bY.y * normal.y);
            return Mathf.Max(0f, rA + rB - D);
        }

        /// <summary>
        /// 이미 구한 축으로 OBB 표면(또는 내부)의 가장 가까운 점을 반환.
        /// GetAxes()의 sin/cos 재계산을 회피.
        /// </summary>
        private static Vector2 ClosestPointWithAxes(in OBB2D obb, Vector2 axisX, Vector2 axisY, Vector2 worldPoint)
        {
            float ddx = worldPoint.x - obb.center.x;
            float ddy = worldPoint.y - obb.center.y;
            float projX = Mathf.Clamp(ddx * axisX.x + ddy * axisX.y, -obb.halfExtents.x, obb.halfExtents.x);
            float projY = Mathf.Clamp(ddx * axisY.x + ddy * axisY.y, -obb.halfExtents.y, obb.halfExtents.y);
            return new Vector2(
                obb.center.x + axisX.x * projX + axisY.x * projY,
                obb.center.y + axisX.y * projX + axisY.y * projY);
        }

        /// <summary>
        /// 접촉점 계산 (support face 방식).
        /// A: normal 방향으로 가장 돌출된 face의 중심 (동일 dot 꼭짓점 평균)
        /// B: normal 반대 방향으로 가장 돌출된 face의 중심
        /// 이후 각 support를 상대 OBB로 클램프하여 겹침 영역 내에 위치하도록 보정.
        /// </summary>
        private static Vector2 ComputeContactPoint(
            in OBB2D a, Vector2 aX, Vector2 aY,
            in OBB2D b, Vector2 bX, Vector2 bY,
            Vector2 normal)
        {
            const float kTieEps = 0.001f;
            float nx = normal.x, ny = normal.y;

            // A: normal 방향 support face center (A에서 B쪽 면)
            a.GetCorners(aX, aY, out Vector2 a0, out Vector2 a1, out Vector2 a2, out Vector2 a3);
            float dA0 = a0.x * nx + a0.y * ny, dA1 = a1.x * nx + a1.y * ny;
            float dA2 = a2.x * nx + a2.y * ny, dA3 = a3.x * nx + a3.y * ny;
            float maxA = Mathf.Max(Mathf.Max(dA0, dA1), Mathf.Max(dA2, dA3));
            float sAx = 0f, sAy = 0f; int cA = 0;
            if (dA0 >= maxA - kTieEps) { sAx += a0.x; sAy += a0.y; cA++; }
            if (dA1 >= maxA - kTieEps) { sAx += a1.x; sAy += a1.y; cA++; }
            if (dA2 >= maxA - kTieEps) { sAx += a2.x; sAy += a2.y; cA++; }
            if (dA3 >= maxA - kTieEps) { sAx += a3.x; sAy += a3.y; cA++; }
            float invCA = 1f / cA;
            Vector2 supportA = new Vector2(sAx * invCA, sAy * invCA);

            // B: normal 반대 방향 support face center (B에서 A쪽 면)
            b.GetCorners(bX, bY, out Vector2 b0, out Vector2 b1, out Vector2 b2, out Vector2 b3);
            float dB0 = b0.x * nx + b0.y * ny, dB1 = b1.x * nx + b1.y * ny;
            float dB2 = b2.x * nx + b2.y * ny, dB3 = b3.x * nx + b3.y * ny;
            float minB = Mathf.Min(Mathf.Min(dB0, dB1), Mathf.Min(dB2, dB3));
            float sBx = 0f, sBy = 0f; int cB = 0;
            if (dB0 <= minB + kTieEps) { sBx += b0.x; sBy += b0.y; cB++; }
            if (dB1 <= minB + kTieEps) { sBx += b1.x; sBy += b1.y; cB++; }
            if (dB2 <= minB + kTieEps) { sBx += b2.x; sBy += b2.y; cB++; }
            if (dB3 <= minB + kTieEps) { sBx += b3.x; sBy += b3.y; cB++; }
            float invCB = 1f / cB;
            Vector2 supportB = new Vector2(sBx * invCB, sBy * invCB);

            // 각 support를 상대 OBB로 클램프 (이미 구한 축 재사용, sin/cos 재계산 없음)
            Vector2 clampedA = ClosestPointWithAxes(in b, bX, bY, supportA);
            Vector2 clampedB = ClosestPointWithAxes(in a, aX, aY, supportB);

            return new Vector2((clampedA.x + clampedB.x) * 0.5f, (clampedA.y + clampedB.y) * 0.5f);
        }
    }
}
