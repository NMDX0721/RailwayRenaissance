using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 走廊分段的平面曲率、纵坡、设计与实设超高描述（支持直线、缓和曲线、圆曲线与竖曲线平滑变坡）。
    /// 与 CabReviewTrack 统一采用：s=0 位于 (0, RailDatum, 8.6)，起点切线朝 -Z。
    /// </summary>
    [Serializable]
    public struct CorridorSegment
    {
        public double length;
        public double startCurvature; // 1/R，正值沿 Right (+X) 偏转
        public double endCurvature;
        public double gradePermille;      // 起点纵坡千分数（兼容旧构造器）
        public double gradeEndPermille;   // 终点纵坡千分数（实现竖曲线过渡）
        public double designCantMm;       // 设计外轨超高 (mm)
        public double actualCantMm;       // 实设外轨超高 (mm)，K2+100 欠超高段显式偏低
        public float postedSpeedLimitKph;
        public string kind;               // station / corridor / cant_def / gully / culvert / crest

        public CorridorSegment(double length, double startCurvature, double endCurvature, double gradePermille, string kind)
            : this(length, startCurvature, endCurvature, gradePermille, gradePermille, 0.0, 0.0, 50f, kind)
        {
        }

        public CorridorSegment(
            double length,
            double startCurvature,
            double endCurvature,
            double gradeStartPermille,
            double gradeEndPermille,
            double designCantMm,
            double actualCantMm,
            float speedKph,
            string kind)
        {
            this.length = length;
            this.startCurvature = startCurvature;
            this.endCurvature = endCurvature;
            this.gradePermille = gradeStartPermille;
            this.gradeEndPermille = gradeEndPermille;
            this.designCantMm = designCantMm;
            this.actualCantMm = actualCantMm;
            this.postedSpeedLimitKph = speedKph;
            this.kind = kind;
        }
    }

    /// <summary>站场会让侧线与转辙渡线描述。</summary>
    [Serializable]
    public struct SidingSpec
    {
        public string id;
        public double startS;         // 侧线与主线岔心连接起点 s
        public double endS;           // 侧线与主线岔心或尽头止冲挡终点 s
        public double leadLength;     // S 形转辙过渡段长度
        public double lateralOffset;  // 沿 Sample.Right 方向的横向中心距（m）
        public bool deadEndAtEnd;     // true 表示尽头式存车线（配止冲挡）
    }

    /// <summary>站台几何与登车梯接驳限界元数据，供 3D 站台建造与列车停靠系统共读。</summary>
    [Serializable]
    public struct StationPlatformSpec
    {
        public string stationId;
        public string displayName;
        public double startS;
        public double endS;
        public double stopS;
        public float lateralSign;            // +1 沿 Sample.Right（默认站台侧），-1 沿对侧
        public float edgeOffsetFromCenterX;  // 靠轨侧站台边缘距轨道中心线距离（>= 2.15 m）
        public float platformWidth;
        public float platformHeightAboveRail;
        public bool isHighPlatform;
    }

    public struct CorridorTrackSample
    {
        public double s;
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right;
        public Vector3 Up;
        public Vector3 BankedRight;
        public Vector3 BankedUp;
        public double Curvature;
        public double GradePermille;
        public double DesignCantMm;
        public double ActualCantMm;
        public float CantRollRad;
        public float PostedSpeedLimitKph;
    }

    /// <summary>
    /// 雾峰线 Phase 1 (K0+000 雾1 雾峰村 -> K8+000 雾2 茶山，全长 8.32 km) 1:1 真实铁路基准与物理动力学接口。
    /// 运行期与列车防脱轨/倾覆/碰撞求解器、道床生成及多块地形共用同一几何真相。
    /// </summary>
    public sealed class RailwayCorridorAlignment : MonoBehaviour
    {
        public const float RailDatum = -1.3612222f;
        public const float ZOrigin = 8.6f;
        public const double TrackGaugeInner = 1.435;
        public const double RailHeadWidth = 0.065;
        public const double RailCenterSpan = 1.500;
        public const double RailHeight = 0.172;
        public const double Spacing = 0.25;

        [SerializeField] double rangeStart = -120.0;
        [SerializeField] List<CorridorSegment> segments = new();
        [SerializeField] List<SidingSpec> sidings = new();
        [SerializeField] List<StationPlatformSpec> stations = new();
        [SerializeField] double crossingWufengS = 185.0;
        [SerializeField] double signalWufengS = 110.0;
        [SerializeField] double cantDefCurveS = 2100.0;
        [SerializeField] double crossingGullyS = 3500.0;
        [SerializeField] double culvertS = 5200.0;
        [SerializeField] double crossingCrestS = 6000.0;
        [SerializeField] double signalChashanS = 7880.0;

        // 积分缓存表
        double rangeEnd;
        double[] segStartS;
        double[] segBaseY;
        Vector3[] samplePos;
        Vector3[] sampleFwd;
        Vector3[] sampleRight;
        double[] sampleCurv;
        double[] sampleGrade;
        double[] sampleDesignCant;
        double[] sampleActualCant;
        float[] sampleSpeedLimit;
        bool built;

        public double RangeStart => rangeStart;
        public double RangeEnd { get { EnsureBuilt(); return rangeEnd; } }
        public IReadOnlyList<CorridorSegment> Segments => segments;
        public IReadOnlyList<SidingSpec> Sidings => sidings;
        public IReadOnlyList<StationPlatformSpec> Stations => stations;
        public double CrossingWufengS => crossingWufengS;
        public double SignalWufengS => signalWufengS;
        public double CantDefCurveS => cantDefCurveS;
        public double CrossingGullyS => crossingGullyS;
        public double CulvertS => culvertS;
        public double CrossingCrestS => crossingCrestS;
        public double SignalChashanS => signalChashanS;

        // 兼容早期单站命名调用
        public double CrossingS => crossingWufengS;

        public void ConfigureWufengCorridor()
        {
            rangeStart = -120.0;
            crossingWufengS = 185.0;
            signalWufengS = 110.0;
            cantDefCurveS = 2100.0;
            crossingGullyS = 3500.0;
            culvertS = 5200.0;
            crossingCrestS = 6000.0;
            signalChashanS = 7880.0;

            double r300 = 1.0 / 300.0;
            double r360 = 1.0 / 360.0;
            double r380 = 1.0 / 380.0;
            double r420 = 1.0 / 420.0;
            double rN420 = -1.0 / 420.0;
            double rN460 = -1.0 / 460.0;
            double rN480 = -1.0 / 480.0;
            double rN520 = -1.0 / 520.0;

            // 与 tools/world_assets/build_wufeng_8km_topography.py 的 36 段对齐（K-0+120 .. K8+200）
            segments = new List<CorridorSegment>
            {
                new(520.0,  0.0,   0.0,   0.0,  0.0,  0,  0, 50f, "station"),   // -120..400
                new(60.0,   0.0,   rN520, 0.0,  5.0,  0, 40, 55f, "corridor"),  // 400..460
                new(460.0,  rN520, rN520, 5.0,  5.0, 45, 45, 55f, "corridor"),  // 460..920
                new(60.0,   rN520, 0.0,   5.0,  6.0, 45,  0, 60f, "corridor"),  // 920..980
                new(300.0,  0.0,   0.0,   6.0,  6.0,  0,  0, 60f, "corridor"),  // 980..1280
                new(60.0,   0.0,   r420,  6.0,  4.0,  0, 55, 55f, "corridor"),  // 1280..1340
                new(360.0,  r420,  r420,  4.0,  4.0, 55, 55, 55f, "corridor"),  // 1340..1700
                new(120.0,  r420,  0.0,   4.0,  7.0, 55,  0, 55f, "corridor"),  // 1700..1820
                new(70.0,   0.0,   r300,  7.0,  7.0,  0, 50, 45f, "corridor"),  // 1820..1890
                new(460.0,  r300,  r300,  7.0,  7.0, 80, 50, 45f, "cant_def"),  // 1890..2350 K2+100 欠超高段
                new(70.0,   r300,  0.0,   7.0, -3.0, 50,  0, 50f, "corridor"),  // 2350..2420
                new(280.0,  0.0,   0.0,  -3.0, -3.0,  0,  0, 60f, "corridor"),  // 2420..2700
                new(60.0,   0.0,   rN480,-3.0,  4.0,  0, 45, 55f, "corridor"),  // 2700..2760
                new(420.0,  rN480, rN480, 4.0,  4.0, 45, 45, 55f, "corridor"),  // 2760..3180
                new(60.0,   rN480, 0.0,   4.0,  3.0, 45,  0, 50f, "corridor"),  // 3180..3240
                new(660.0,  0.0,   0.0,   3.0,  3.0,  0,  0, 45f, "gully"),     // 3240..3900 K3+500 冲沟道口
                new(60.0,   0.0,   r380,  3.0,  8.0,  0, 60, 55f, "corridor"),  // 3900..3960
                new(460.0,  r380,  r380,  8.0,  8.0, 60, 60, 55f, "corridor"),  // 3960..4420
                new(60.0,   r380,  0.0,   8.0,  9.0, 60,  0, 55f, "corridor"),  // 4420..4480
                new(160.0,  0.0,   0.0,   9.0,  9.0,  0,  0, 55f, "corridor"),  // 4480..4640
                new(60.0,   0.0,   rN460, 9.0,  5.0,  0, 50, 50f, "corridor"),  // 4640..4700
                new(300.0,  rN460, rN460, 5.0,  5.0, 50, 50, 50f, "corridor"),  // 4700..5000
                new(60.0,   rN460, 0.0,   5.0,  4.0, 50,  0, 50f, "corridor"),  // 5000..5060
                new(380.0,  0.0,   0.0,   4.0,  4.0,  0,  0, 45f, "culvert"),   // 5060..5440 K5+200 涵洞与滑坡墙
                new(80.0,   0.0,   0.0,   4.0, 12.0,  0,  0, 50f, "corridor"),  // 5440..5520
                new(420.0,  0.0,   0.0,  12.0, 12.0,  0,  0, 45f, "corridor"),  // 5520..5940 +12‰ 爬坡
                new(140.0,  0.0,   0.0,  12.0, -4.0,  0,  0, 40f, "crest"),     // 5940..6080 K6+000 浅坡顶无守道口
                new(120.0,  0.0,   0.0,  -4.0, -4.0,  0,  0, 55f, "corridor"),  // 6080..6200
                new(60.0,   0.0,   rN420,-4.0,  5.0,  0, 55, 55f, "corridor"),  // 6200..6260
                new(360.0,  rN420, rN420, 5.0,  5.0, 55, 55, 55f, "corridor"),  // 6260..6620
                new(60.0,   rN420, 0.0,   5.0,  7.0, 55,  0, 55f, "corridor"),  // 6620..6680
                new(120.0,  0.0,   0.0,   7.0,  7.0,  0,  0, 55f, "corridor"),  // 6680..6800
                new(60.0,   0.0,   r360,  7.0,  7.0,  0, 65, 50f, "corridor"),  // 6800..6860
                new(420.0,  r360,  r360,  7.0,  7.0, 65, 65, 50f, "corridor"),  // 6860..7280
                new(80.0,   r360,  0.0,   7.0,  0.0, 65,  0, 50f, "corridor"),  // 7280..7360
                new(840.0,  0.0,   0.0,   0.0,  0.0,  0,  0, 45f, "station"),   // 7360..8200 K8+000 雾2 茶山站
            };

            sidings = new List<SidingSpec>
            {
                new SidingSpec
                {
                    id = "wufeng_siding_west",
                    startS = -65.0,
                    endS = 145.0,
                    leadLength = 26.0,
                    lateralOffset = -5.2,
                    deadEndAtEnd = false
                },
                new SidingSpec
                {
                    id = "chashan_tea_spur",
                    startS = 7920.0,
                    endS = 8100.0,
                    leadLength = 24.0,
                    lateralOffset = -5.0,
                    deadEndAtEnd = true
                }
            };

            stations = new List<StationPlatformSpec>
            {
                new StationPlatformSpec
                {
                    stationId = "wufeng",
                    displayName = "雾1 雾峰村",
                    startS = -55.0,
                    endS = 55.0,
                    stopS = 0.0,
                    lateralSign = 1f,
                    edgeOffsetFromCenterX = 2.15f,
                    platformWidth = 5.0f,
                    platformHeightAboveRail = 0.55f,
                    isHighPlatform = false
                },
                new StationPlatformSpec
                {
                    stationId = "chashan",
                    displayName = "雾2 茶山",
                    startS = 7955.0,
                    endS = 8045.0,
                    stopS = 8000.0,
                    lateralSign = 1f,
                    edgeOffsetFromCenterX = 2.15f,
                    platformWidth = 5.0f,
                    platformHeightAboveRail = 0.50f,
                    isHighPlatform = false
                }
            };

            built = false;
            EnsureBuilt();
        }

        public void EnsureBuilt()
        {
            if (built && samplePos != null && samplePos.Length > 1) return;
            if (segments == null || segments.Count == 0)
            {
                ConfigureWufengCorridor();
                return;
            }

            double totalLen = 0.0;
            segStartS = new double[segments.Count];
            segBaseY = new double[segments.Count];
            double curS = rangeStart;
            double curY = RailDatum;
            for (int i = 0; i < segments.Count; i++)
            {
                segStartS[i] = curS;
                segBaseY[i] = curY;
                double len = Math.Max(0.25, segments[i].length);
                curS += len;
                curY += len * 0.5 * (segments[i].gradePermille + segments[i].gradeEndPermille) * 0.001;
                totalLen += len;
            }
            rangeEnd = rangeStart + totalLen;

            int count = Math.Max(2, (int)Math.Ceiling(totalLen / Spacing) + 1);
            samplePos = new Vector3[count];
            sampleFwd = new Vector3[count];
            sampleRight = new Vector3[count];
            sampleCurv = new double[count];
            sampleGrade = new double[count];
            sampleDesignCant = new double[count];
            sampleActualCant = new double[count];
            sampleSpeedLimit = new float[count];

            double x = 0.0, z = 0.0, yaw = 0.0;
            for (int i = 0; i < count; i++)
            {
                double s = Math.Min(rangeEnd, rangeStart + i * Spacing);
                EvaluateProfile(s, out double y, out double k, out double grade, out double dc, out double ac, out float spd);
                Vector3 fwd = new Vector3((float)Math.Sin(yaw), (float)(grade * 0.001), -(float)Math.Cos(yaw)).normalized;
                Vector3 right = Vector3.Cross(fwd, Vector3.up).normalized;

                samplePos[i] = new Vector3((float)x, (float)y, (float)z);
                sampleFwd[i] = fwd;
                sampleRight[i] = right;
                sampleCurv[i] = k;
                sampleGrade[i] = grade;
                sampleDesignCant[i] = dc;
                sampleActualCant[i] = ac;
                sampleSpeedLimit[i] = spd;

                if (i + 1 < count)
                {
                    double step = Math.Min(Spacing, rangeEnd - s);
                    EvaluateProfile(s + step * 0.5, out _, out double kMid, out _, out _, out _, out _);
                    double yawMid = yaw + kMid * step * 0.5;
                    x += Math.Sin(yawMid) * step;
                    z -= Math.Cos(yawMid) * step;
                    yaw += kMid * step;
                }
            }

            // 以 s = 0 处刚体变换校准世界锚点，保证雾峰站台严格位于 (x=0, y=RailDatum, z=8.6, fwd=-Z)
            int zeroIdx = Math.Clamp((int)Math.Round((0.0 - rangeStart) / Spacing), 0, count - 1);
            Vector3 p0 = samplePos[zeroIdx];
            Vector3 f0 = sampleFwd[zeroIdx];
            float yaw0 = Mathf.Atan2(f0.x, -f0.z) * Mathf.Rad2Deg;
            Quaternion invRot = Quaternion.Euler(0f, -yaw0, 0f);
            Vector3 anchor = new Vector3(0f, 0f, ZOrigin);

            for (int i = 0; i < count; i++)
            {
                Vector3 delta = new Vector3(samplePos[i].x - p0.x, 0f, samplePos[i].z - p0.z);
                Vector3 alignedXZ = invRot * delta + anchor;
                samplePos[i] = new Vector3(alignedXZ.x, samplePos[i].y, alignedXZ.z);
                Vector3 rf = invRot * sampleFwd[i];
                sampleFwd[i] = rf.normalized;
                sampleRight[i] = Vector3.Cross(sampleFwd[i], Vector3.up).normalized;
            }

            built = true;
        }

        void EvaluateProfile(double s, out double y, out double k, out double grade, out double designCantMm, out double actualCantMm, out float speedKph)
        {
            double clamped = Math.Max(rangeStart, Math.Min(rangeEnd, s));
            int idx = Array.BinarySearch(segStartS, clamped);
            if (idx < 0) idx = Math.Max(0, ~idx - 1);
            if (idx >= segments.Count) idx = segments.Count - 1;

            var seg = segments[idx];
            double local = Math.Max(0.0, Math.Min(seg.length, clamped - segStartS[idx]));
            double u = seg.length > 0.0 ? local / seg.length : 0.0;
            grade = seg.gradePermille + (seg.gradeEndPermille - seg.gradePermille) * u;
            y = segBaseY[idx] + local * 0.5 * (seg.gradePermille + grade) * 0.001;
            k = seg.startCurvature + (seg.endCurvature - seg.startCurvature) * u;
            speedKph = seg.postedSpeedLimitKph > 0f ? seg.postedSpeedLimitKph : 50f;

            bool hasCurve = Math.Abs(k) > 1e-6;
            designCantMm = hasCurve ? seg.designCantMm : 0.0;
            actualCantMm = hasCurve ? seg.actualCantMm : 0.0;
            bool isSpiral = seg.kind == "corridor" && (Math.Abs(seg.startCurvature) < 1e-8 || Math.Abs(seg.endCurvature) < 1e-8);
            if (isSpiral)
            {
                double tCant = Math.Abs(seg.startCurvature) < 1e-8 ? u : (1.0 - u);
                designCantMm = seg.designCantMm * tCant;
                actualCantMm = seg.actualCantMm * tCant;
            }
        }

        public string SegmentKindAt(double s)
        {
            EnsureBuilt();
            double clamped = Math.Max(rangeStart, Math.Min(rangeEnd, s));
            int idx = Array.BinarySearch(segStartS, clamped);
            if (idx < 0) idx = Math.Max(0, ~idx - 1);
            if (idx >= segments.Count) idx = segments.Count - 1;
            return segments[idx].kind ?? "corridor";
        }

        public CorridorTrackSample SampleAt(double s)
        {
            EnsureBuilt();
            double bounded = Math.Max(rangeStart, Math.Min(rangeEnd, s));
            double exactIdx = (bounded - rangeStart) / Spacing;
            int i0 = Math.Clamp((int)exactIdx, 0, samplePos.Length - 2);
            float t = (float)(exactIdx - i0);

            Vector3 fwd = Vector3.Slerp(sampleFwd[i0], sampleFwd[i0 + 1], t).normalized;
            Vector3 right = Vector3.Cross(fwd, Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, fwd).normalized;
            Vector3 pos = Vector3.Lerp(samplePos[i0], samplePos[i0 + 1], t);
            if (s < rangeStart) pos += sampleFwd[0] * (float)(s - rangeStart);
            else if (s > rangeEnd) pos += sampleFwd[^1] * (float)(s - rangeEnd);

            double k = sampleCurv[i0] + (sampleCurv[i0 + 1] - sampleCurv[i0]) * t;
            double g = sampleGrade[i0] + (sampleGrade[i0 + 1] - sampleGrade[i0]) * t;
            double dc = sampleDesignCant[i0] + (sampleDesignCant[i0 + 1] - sampleDesignCant[i0]) * t;
            double ac = sampleActualCant[i0] + (sampleActualCant[i0 + 1] - sampleActualCant[i0]) * t;
            float spd = Mathf.Lerp(sampleSpeedLimit[i0], sampleSpeedLimit[i0 + 1], t);

            // +k 右转曲线时 -Right 为外轨，需要抬高外轨 -> BankedUp 向 +Right 倾斜 (+roll)
            float cantSin = Mathf.Clamp((float)(ac * 0.001 / RailCenterSpan), -0.15f, 0.15f);
            float rollRad = (float)(Math.Sign(k) * Math.Asin(cantSin));
            float cR = Mathf.Cos(rollRad);
            float sR = Mathf.Sin(rollRad);
            Vector3 bankedUp = (up * cR + right * sR).normalized;
            Vector3 bankedRight = (right * cR - up * sR).normalized;

            return new CorridorTrackSample
            {
                s = s,
                Position = pos,
                Forward = fwd,
                Right = right,
                Up = up,
                BankedRight = bankedRight,
                BankedUp = bankedUp,
                Curvature = k,
                GradePermille = g,
                DesignCantMm = dc,
                ActualCantMm = ac,
                CantRollRad = rollRad,
                PostedSpeedLimitKph = spd
            };
        }

        /// <summary>
        /// 计算任意里程与车速下的未平衡横向离心加速度、欠超高量(mm)与倾覆安全系数(overturnRatio >= 1.0 即倾覆/脱轨临界)。
        /// 供 Claude 侧列车动力学在弯道超速/欠超高段(如 K2+100)实现真实晃动、轮缘爬轨脱轨与侧翻物理。
        /// </summary>
        public void ComputeLateralDynamics(double s, float speedMs, out float netLatAccelMs2, out float cantDeficiencyMm, out float overturnRatio)
        {
            var smp = SampleAt(s);
            const float g = 9.81f;
            float absK = (float)Math.Abs(smp.Curvature);
            float centAccel = speedMs * speedMs * absK;
            float restoring = g * (float)(smp.ActualCantMm * 0.001 / RailCenterSpan);
            netLatAccelMs2 = centAccel - restoring;
            cantDeficiencyMm = (centAccel / g) * (float)(RailCenterSpan * 1000.0) - (float)smp.ActualCantMm;

            // NF-5K 标准质心高 ~1.85 m，半轮距 0.7175 m
            const float cogHeightM = 1.85f;
            const float halfTrackM = 0.7175f;
            overturnRatio = Mathf.Abs(netLatAccelMs2) * cogHeightM / (g * halfTrackM);
        }

        /// <summary>
        /// 采样侧线中心线；两端 leadLength 长度内采用平滑余弦 S 型曲线接回主线中心。
        /// </summary>
        public CorridorTrackSample SampleSidingAt(SidingSpec spec, double s)
        {
            var main = SampleAt(s);
            double total = Math.Max(1.0, spec.endS - spec.startS);
            double lead = Math.Min(spec.leadLength, total * 0.42);
            double offset;
            if (s <= spec.startS) offset = 0.0;
            else if (s < spec.startS + lead)
            {
                double u = (s - spec.startS) / lead;
                offset = spec.lateralOffset * (0.5 - 0.5 * Math.Cos(Math.PI * u));
            }
            else if (!spec.deadEndAtEnd && s >= spec.endS - lead)
            {
                double u = Mathf.Clamp01((float)((spec.endS - s) / lead));
                offset = spec.lateralOffset * (0.5 - 0.5 * Math.Cos(Math.PI * u));
            }
            else
            {
                offset = spec.lateralOffset;
            }

            main.Position += main.Right * (float)offset;
            return main;
        }

        /// <summary>将任意世界 XZ 点投影回主线最近里程与有符号横向距离（Right 方向为正）。</summary>
        public void ProjectToTrack(Vector3 worldPos, out double nearestS, out float signedLateral, out float railY)
        {
            EnsureBuilt();
            int bestIdx = 0;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < samplePos.Length; i += 16)
            {
                float dx = worldPos.x - samplePos[i].x;
                float dz = worldPos.z - samplePos[i].z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }

            int lo = Math.Max(0, bestIdx - 20);
            int hi = Math.Min(samplePos.Length - 2, bestIdx + 20);
            double bestSegS = rangeStart + bestIdx * Spacing;
            float bestFineSq = float.MaxValue;
            Vector3 bestPoint = samplePos[bestIdx];
            Vector3 bestFwd = sampleFwd[bestIdx];

            for (int i = lo; i <= hi; i++)
            {
                Vector3 a = samplePos[i];
                Vector3 b = samplePos[i + 1];
                Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
                float lenSq = ab.sqrMagnitude;
                float u = lenSq > 1e-6f
                    ? Mathf.Clamp01(Vector2.Dot(new Vector2(worldPos.x - a.x, worldPos.z - a.z), ab) / lenSq)
                    : 0f;
                Vector3 p = Vector3.Lerp(a, b, u);
                float dx = worldPos.x - p.x;
                float dz = worldPos.z - p.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestFineSq)
                {
                    bestFineSq = d2;
                    bestSegS = rangeStart + (i + u) * Spacing;
                    bestPoint = p;
                    bestFwd = Vector3.Slerp(sampleFwd[i], sampleFwd[i + 1], u).normalized;
                }
            }

            nearestS = bestSegS;
            railY = bestPoint.y;
            Vector3 right = Vector3.Cross(bestFwd, Vector3.up).normalized;
            Vector3 d = new Vector3(worldPos.x - bestPoint.x, 0f, worldPos.z - bestPoint.z);
            signedLateral = Vector3.Dot(d, right);
        }
    }
}
