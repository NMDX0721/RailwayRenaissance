using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 依据 RailwayCorridorAlignment 连续挤出 3D 双股钢轨、混凝土轨枕+扣件、道砟道床与雾峰侧线渡线。
    /// </summary>
    public static class CorridorTrackMeshGenerator
    {
        public struct TrackMaterials
        {
            public Material railSteel;
            public Material sleeperConcrete;
            public Material fastenerSteel;
            public Material rubberPad;
            public Material ballast;
        }

        sealed class MeshAcc
        {
            public readonly List<Vector3> verts = new();
            public readonly List<Vector3> normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int> tris = new();

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                if (n.sqrMagnitude < 1e-8f) return;
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            public void AddQuadOriented(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 expectedOutward, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-8f) return;
                if (Vector3.Dot(n, expectedOutward) >= 0f)
                    AddQuad(a, b, c, d, ua, ub, uc, ud);
                else
                    AddQuad(a, d, c, b, ua, ud, uc, ub);
            }

            public void AddQuadWithCustomNormal(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 geometricOutward, Vector3 shadingNormal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-8f) return;
                Vector3 sn = shadingNormal.normalized;
                int i = verts.Count;
                if (Vector3.Dot(n, geometricOutward) >= 0f)
                {
                    verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                }
                else
                {
                    verts.Add(a); verts.Add(d); verts.Add(c); verts.Add(b);
                    uvs.Add(ua); uvs.Add(ud); uvs.Add(uc); uvs.Add(ub);
                }
                normals.Add(sn); normals.Add(sn); normals.Add(sn); normals.Add(sn);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            public void AddBox(Vector3 center, Vector3 right, Vector3 up, Vector3 fwd, Vector3 size, float uvScale = 1f, bool softenSideNormals = false)
            {
                Vector3 rx = right * (size.x * 0.5f);
                Vector3 ry = up * (size.y * 0.5f);
                Vector3 rz = fwd * (size.z * 0.5f);

                Vector3 p000 = center - rx - ry - rz;
                Vector3 p100 = center + rx - ry - rz;
                Vector3 p110 = center + rx + ry - rz;
                Vector3 p010 = center - rx + ry - rz;
                Vector3 p001 = center - rx - ry + rz;
                Vector3 p101 = center + rx - ry + rz;
                Vector3 p111 = center + rx + ry + rz;
                Vector3 p011 = center - rx + ry + rz;

                Vector2 z0 = Vector2.zero;
                Vector2 zx = new(size.x * uvScale, 0f);
                Vector2 zy = new(0f, size.y * uvScale);
                Vector2 zxy = new(size.x * uvScale, size.y * uvScale);
                Vector2 zz = new(size.z * uvScale, 0f);
                Vector2 zzy = new(size.z * uvScale, size.y * uvScale);
                Vector2 zxz = new(size.x * uvScale, size.z * uvScale);

                // Top (+Y), Bottom (-Y), Right (+X), Left (-X), Front (+Z), Back (-Z) with verified outward normals
                AddQuadOriented(p010, p011, p111, p110, up, z0, new(0f, size.z * uvScale), zxz, zx);
                AddQuadOriented(p000, p100, p101, p001, -up, z0, zx, zxz, new(0f, size.z * uvScale));
                if (softenSideNormals)
                {
                    AddQuadWithCustomNormal(p100, p110, p111, p101, right, (right + up * 0.65f).normalized, z0, zy, zzy, zz);
                    AddQuadWithCustomNormal(p001, p011, p010, p000, -right, (-right + up * 0.65f).normalized, z0, zy, zzy, zz);
                    AddQuadWithCustomNormal(p001, p101, p111, p011, fwd, (fwd + up * 0.65f).normalized, z0, zx, zxy, zy);
                    AddQuadWithCustomNormal(p100, p000, p010, p110, -fwd, (-fwd + up * 0.65f).normalized, z0, zx, zxy, zy);
                }
                else
                {
                    AddQuadOriented(p100, p110, p111, p101, right, z0, zy, zzy, zz);
                    AddQuadOriented(p001, p011, p010, p000, -right, z0, zy, zzy, zz);
                    AddQuadOriented(p001, p101, p111, p011, fwd, z0, zx, zxy, zy);
                    AddQuadOriented(p100, p000, p010, p110, -fwd, z0, zx, zxy, zy);
                }
            }

            static readonly (float x, float topY, float botY, float topHZ, float botHZ)[] SleeperStations =
            {
                (-1.25f, -0.206f, -0.352f, 0.084f, 0.132f),
                (-0.96f, -0.180f, -0.358f, 0.104f, 0.144f),
                (-0.54f, -0.182f, -0.358f, 0.102f, 0.142f),
                ( 0.00f, -0.214f, -0.354f, 0.086f, 0.128f),
                ( 0.54f, -0.182f, -0.358f, 0.102f, 0.142f),
                ( 0.96f, -0.180f, -0.358f, 0.104f, 0.144f),
                ( 1.25f, -0.206f, -0.352f, 0.084f, 0.132f),
            };

            public void AddProfiledSleeper(Vector3 railTopCenter, Vector3 right, Vector3 up, Vector3 fwd)
            {
                int count = SleeperStations.Length;
                Vector3[] tl = new Vector3[count], tr = new Vector3[count], br = new Vector3[count], bl = new Vector3[count];
                for (int k = 0; k < count; k++)
                {
                    var st = SleeperStations[k];
                    Vector3 basePt = railTopCenter + right * st.x;
                    tl[k] = basePt + up * st.topY - fwd * st.topHZ;
                    tr[k] = basePt + up * st.topY + fwd * st.topHZ;
                    br[k] = basePt + up * st.botY + fwd * st.botHZ;
                    bl[k] = basePt + up * st.botY - fwd * st.botHZ;
                }

                Vector3 nFwd = (fwd + up * 0.65f).normalized;
                Vector3 nBack = (-fwd + up * 0.65f).normalized;
                for (int k = 0; k < count - 1; k++)
                {
                    float u0 = (SleeperStations[k].x + 1.25f) * 0.65f;
                    float u1 = (SleeperStations[k + 1].x + 1.25f) * 0.65f;
                    AddQuadOriented(tl[k], tr[k], tr[k + 1], tl[k + 1], up,
                        new(u0, 0f), new(u0, 0.22f), new(u1, 0.22f), new(u1, 0f));
                    AddQuadWithCustomNormal(tr[k], br[k], br[k + 1], tr[k + 1], fwd, nFwd,
                        new(u0, 0.22f), new(u0, 0.42f), new(u1, 0.42f), new(u1, 0.22f));
                    AddQuadWithCustomNormal(bl[k], tl[k], tl[k + 1], bl[k + 1], -fwd, nBack,
                        new(u0, 0.42f), new(u0, 0.22f), new(u1, 0.22f), new(u1, 0.42f));
                }

                AddQuadWithCustomNormal(tl[0], bl[0], br[0], tr[0], -right, (-right + up * 0.60f).normalized,
                    new(0f, 0f), new(0f, 0.18f), new(0.24f, 0.18f), new(0.24f, 0f));
                int last = count - 1;
                AddQuadWithCustomNormal(tr[last], br[last], bl[last], tl[last], right, (right + up * 0.60f).normalized,
                    new(0f, 0f), new(0f, 0.18f), new(0.24f, 0.18f), new(0.24f, 0f));
            }

            public Mesh ToMesh(string meshName, bool recalcSmoothNormals = false)
            {
                var m = new Mesh { name = meshName };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                if (recalcSmoothNormals) m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // 铁轨截面（局部 X=横向，Y=相对轨顶下偏）：轨头宽 0.065，轨高 0.172，底脚宽 0.140
        static readonly Vector2[] RailProfile =
        {
            new(-0.0325f,  0.000f), // 0 top-left
            new( 0.0325f,  0.000f), // 1 top-right
            new( 0.0325f, -0.042f), // 2 head-right-bot
            new( 0.0110f, -0.052f), // 3 web-right-top
            new( 0.0110f, -0.145f), // 4 web-right-bot
            new( 0.0700f, -0.158f), // 5 foot-right-top
            new( 0.0700f, -0.172f), // 6 foot-right-bot
            new(-0.0700f, -0.172f), // 7 foot-left-bot
            new(-0.0700f, -0.158f), // 8 foot-left-top
            new(-0.0110f, -0.145f), // 9 web-left-bot
            new(-0.0110f, -0.052f), // 10 web-left-top
            new(-0.0325f, -0.042f), // 11 head-left-bot
        };

        public static GameObject BuildAllTracks(Transform parent, RailwayCorridorAlignment alignment, TrackMaterials mats)
        {
            alignment.EnsureBuilt();
            var root = new GameObject("Corridor_Tracks");
            root.transform.SetParent(parent, false);

            const double chunkLen = 250.0;
            int chunkIdx = 0;
            for (double s0 = alignment.RangeStart; s0 < alignment.RangeEnd; s0 += chunkLen)
            {
                double s1 = Math.Min(alignment.RangeEnd, s0 + chunkLen);
                BuildTrackChunk(root.transform, $"MainTrack_Chunk_{chunkIdx++:D2}", alignment, null, s0, s1, 2.0, true, true, mats);
            }

            // K5+200 水泥箱涵护轨（防止桥涵处脱轨）
            BuildGuardRails(root.transform, alignment, alignment.CulvertS - 14.0, alignment.CulvertS + 14.0, mats);

            // 雾峰西侧让车线与茶山尽头存车侧线
            for (int i = 0; i < alignment.Sidings.Count; i++)
            {
                var siding = alignment.Sidings[i];
                BuildTrackChunk(root.transform, $"Siding_{siding.id}", alignment, siding, siding.startS, siding.endS, 1.0, true, false, mats);
                BuildTurnoutHardware(root.transform, alignment, siding, mats);
            }

            return root;
        }

        static void BuildTrackChunk(
            Transform parent,
            string chunkName,
            RailwayCorridorAlignment alignment,
            SidingSpec? siding,
            double sStart,
            double sEnd,
            double step,
            bool buildBallast,
            bool addBallastCollider,
            TrackMaterials mats)
        {
            var chunk = new GameObject(chunkName);
            chunk.transform.SetParent(parent, false);

            var railAcc = new MeshAcc();
            var sleeperAcc = new MeshAcc();
            var fastAcc = new MeshAcc();
            var padAcc = new MeshAcc();
            var ballastAcc = new MeshAcc();

            double halfSpan = RailwayCorridorAlignment.RailCenterSpan * 0.5; // 0.75 m
            var samples = new List<CorridorTrackSample>();
            for (double s = sStart; s < sEnd; s += step)
                samples.Add(SampleLine(alignment, siding, s));
            samples.Add(SampleLine(alignment, siding, sEnd));

            // 1. 双股钢轨挤出（左右各自形成闭合环）
            for (int side = -1; side <= 1; side += 2)
            {
                float lat = (float)(side * halfSpan);
                ExtrudeClosedStrip(railAcc, samples, lat, RailProfile, 0.35f);
            }

            // 2. 轨枕与扣件（间距 0.625 m）
            const double sleeperPitch = 0.625;
            double firstSleeper = Math.Ceiling(sStart / sleeperPitch) * sleeperPitch;
            for (double s = firstSleeper; s <= sEnd - 0.1; s += sleeperPitch)
            {
                // 侧线道岔连接末端 8 米内避免和主线轨枕叠打架
                if (siding.HasValue && (s < siding.Value.startS + 7.5 || (!siding.Value.deadEndAtEnd && s > siding.Value.endS - 7.5)))
                    continue;

                var smp = SampleLine(alignment, siding, s);
                // 按实设超高倾角倾斜枕木与扣件（BankedRight / BankedUp）
                Vector3 rDir = smp.BankedRight.sqrMagnitude > 0.5f ? smp.BankedRight : smp.Right;
                Vector3 uDir = smp.BankedUp.sqrMagnitude > 0.5f ? smp.BankedUp : smp.Up;
                sleeperAcc.AddProfiledSleeper(smp.Position, rDir, uDir, smp.Forward);

                for (int side = -1; side <= 1; side += 2)
                {
                    float rx = (float)(side * halfSpan);
                    padAcc.AddBox(smp.Position + rDir * rx + uDir * (-0.175f), rDir, uDir, smp.Forward, new Vector3(0.20f, 0.012f, 0.21f));
                    fastAcc.AddBox(smp.Position + rDir * (rx - 0.084f) + uDir * (-0.162f), rDir, uDir, smp.Forward, new Vector3(0.044f, 0.024f, 0.145f));
                    fastAcc.AddBox(smp.Position + rDir * (rx + 0.084f) + uDir * (-0.162f), rDir, uDir, smp.Forward, new Vector3(0.044f, 0.024f, 0.145f));
                    fastAcc.AddBox(smp.Position + rDir * (rx - 0.116f) + uDir * (-0.150f), rDir, uDir, smp.Forward, new Vector3(0.028f, 0.036f, 0.052f));
                    fastAcc.AddBox(smp.Position + rDir * (rx + 0.116f) + uDir * (-0.150f), rDir, uDir, smp.Forward, new Vector3(0.028f, 0.036f, 0.052f));
                }
            }

            // 2b. 主线 25m 标准钢轨接头鱼尾板
            if (!siding.HasValue)
            {
                const double jointPitch = 25.0;
                double firstJoint = Math.Ceiling(sStart / jointPitch) * jointPitch;
                for (double s = firstJoint; s <= sEnd - 0.5; s += jointPitch)
                {
                    var js = alignment.SampleAt(s);
                    Vector3 jr = js.BankedRight.sqrMagnitude > 0.5f ? js.BankedRight : js.Right;
                    Vector3 ju = js.BankedUp.sqrMagnitude > 0.5f ? js.BankedUp : js.Up;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float rx = (float)(side * halfSpan);
                        fastAcc.AddBox(js.Position + jr * (rx - 0.022f) + ju * (-0.095f), jr, ju, js.Forward, new Vector3(0.018f, 0.074f, 0.68f));
                        fastAcc.AddBox(js.Position + jr * (rx + 0.022f) + ju * (-0.095f), jr, ju, js.Forward, new Vector3(0.018f, 0.074f, 0.68f));
                    }
                }
            }

            // 3. 连续圆肩有砟道床（K5+200 水泥箱涵收窄嵌入涵墙之间，其余路堤带细微自然边坡波动）
            if (buildBallast)
            {
                for (int i = 0; i < samples.Count - 1; i++)
                {
                    var a = samples[i];
                    var b = samples[i + 1];
                    bool onCulvert = !siding.HasValue && Math.Abs(a.s - alignment.CulvertS) <= 4.5;
                    float topHalf = onCulvert ? 1.56f : 1.74f;
                    float botHalf = onCulvert ? 1.78f : 3.22f;
                    float topY = -0.204f;
                    float shoulderY = -0.242f;
                    float botY = onCulvert ? -0.50f : -1.35f;
                    float wobA = onCulvert ? 0f : (0.08f * Mathf.Sin((float)(a.s * 0.37)) + 0.045f * Mathf.Cos((float)(a.s * 0.91)));
                    float wobB = onCulvert ? 0f : (0.08f * Mathf.Sin((float)(b.s * 0.37)) + 0.045f * Mathf.Cos((float)(b.s * 0.91)));

                    Vector3 ar = a.BankedRight.sqrMagnitude > 0.5f ? a.BankedRight : a.Right;
                    Vector3 au = a.BankedUp.sqrMagnitude > 0.5f ? a.BankedUp : a.Up;
                    Vector3 br = b.BankedRight.sqrMagnitude > 0.5f ? b.BankedRight : b.Right;
                    Vector3 bu = b.BankedUp.sqrMagnitude > 0.5f ? b.BankedUp : b.Up;

                    Vector3[] profA =
                    {
                        a.Position + ar * (-(botHalf + wobA)) + au * botY,
                        a.Position + ar * (-(topHalf + 0.18f + wobA * 0.45f)) + au * shoulderY,
                        a.Position + ar * (-topHalf) + au * topY,
                        a.Position + ar * topHalf + au * topY,
                        a.Position + ar * (topHalf + 0.18f + wobA * 0.45f) + au * shoulderY,
                        a.Position + ar * (botHalf + wobA) + au * botY,
                    };
                    Vector3[] profB =
                    {
                        b.Position + br * (-(botHalf + wobB)) + bu * botY,
                        b.Position + br * (-(topHalf + 0.18f + wobB * 0.45f)) + bu * shoulderY,
                        b.Position + br * (-topHalf) + bu * topY,
                        b.Position + br * topHalf + bu * topY,
                        b.Position + br * (topHalf + 0.18f + wobB * 0.45f) + bu * shoulderY,
                        b.Position + br * (botHalf + wobB) + bu * botY,
                    };
                    float v0 = (float)(a.s * 0.45);
                    float v1 = (float)(b.s * 0.45);

                    Vector3 midUp = (au + bu).normalized;
                    Vector3 midRight = (ar + br).normalized;
                    ballastAcc.AddQuadOriented(profA[0], profB[0], profB[1], profA[1], (-midRight * 0.75f + midUp * 0.66f).normalized, new(0f, v0), new(0f, v1), new(1.0f, v1), new(1.0f, v0));
                    ballastAcc.AddQuadOriented(profA[1], profB[1], profB[2], profA[2], (-midRight * 0.35f + midUp * 0.94f).normalized, new(0f, v0), new(0f, v1), new(0.28f, v1), new(0.28f, v0));
                    ballastAcc.AddQuadOriented(profA[2], profB[2], profB[3], profA[3], midUp, new(0f, v0), new(0f, v1), new(3.4f, v1), new(3.4f, v0));
                    ballastAcc.AddQuadOriented(profA[3], profB[3], profB[4], profA[4], (midRight * 0.35f + midUp * 0.94f).normalized, new(0f, v0), new(0f, v1), new(0.28f, v1), new(0.28f, v0));
                    ballastAcc.AddQuadOriented(profA[4], profB[4], profB[5], profA[5], (midRight * 0.75f + midUp * 0.66f).normalized, new(0f, v0), new(0f, v1), new(1.0f, v1), new(1.0f, v0));
                }
            }

            CreateMeshObject(chunk.transform, "Rails", railAcc.ToMesh(chunkName + "_Rails"), mats.railSteel, true, false);
            // 轨枕关闭实时阴影投射，保留扣件阴影与钢轨连续投影，彻底消除远景 0.625m 节距莫尔条纹
            CreateMeshObject(chunk.transform, "Sleepers", sleeperAcc.ToMesh(chunkName + "_Sleepers"), mats.sleeperConcrete, false, false);
            CreateMeshObject(chunk.transform, "Fasteners", fastAcc.ToMesh(chunkName + "_Fasteners"), mats.fastenerSteel, false, false);
            CreateMeshObject(chunk.transform, "Pads", padAcc.ToMesh(chunkName + "_Pads"), mats.rubberPad, false, false);
            if (buildBallast)
                CreateMeshObject(chunk.transform, "Ballast", ballastAcc.ToMesh(chunkName + "_Ballast"), mats.ballast, false, addBallastCollider);
        }

        static CorridorTrackSample SampleLine(RailwayCorridorAlignment alignment, SidingSpec? siding, double s) =>
            siding.HasValue ? alignment.SampleSidingAt(siding.Value, s) : alignment.SampleAt(s);

        static void ExtrudeClosedStrip(MeshAcc acc, List<CorridorTrackSample> samples, float lateralOffset, Vector2[] profile, float uvU)
        {
            for (int i = 0; i < samples.Count - 1; i++)
            {
                var a = samples[i];
                var b = samples[i + 1];
                float v0 = (float)(a.s * 0.5);
                float v1 = (float)(b.s * 0.5);
                for (int p = 0; p < profile.Length; p++)
                {
                    int q = (p + 1) % profile.Length;
                    Vector2 pa = profile[p];
                    Vector2 pb = profile[q];

                    Vector3 ar = a.BankedRight.sqrMagnitude > 0.5f ? a.BankedRight : a.Right;
                    Vector3 au = a.BankedUp.sqrMagnitude > 0.5f ? a.BankedUp : a.Up;
                    Vector3 br = b.BankedRight.sqrMagnitude > 0.5f ? b.BankedRight : b.Right;
                    Vector3 bu = b.BankedUp.sqrMagnitude > 0.5f ? b.BankedUp : b.Up;

                    Vector3 a0 = a.Position + ar * (lateralOffset + pa.x) + au * pa.y;
                    Vector3 a1 = a.Position + ar * (lateralOffset + pb.x) + au * pb.y;
                    Vector3 b0 = b.Position + br * (lateralOffset + pa.x) + bu * pa.y;
                    Vector3 b1 = b.Position + br * (lateralOffset + pb.x) + bu * pb.y;

                    // 剖面为顺时针轮廓（top-left -> top-right -> ...），面向外需要 (a0, a1, b1, b0) 或校验法向
                    Vector3 n = Vector3.Cross(a1 - a0, b1 - a0);
                    Vector3 segMid = (a0 + a1) * 0.5f - (a.Position + ar * lateralOffset + au * (-0.086f));
                    if (Vector3.Dot(n, segMid) >= 0f)
                        acc.AddQuad(a0, a1, b1, b0, new(p * uvU, v0), new(q * uvU, v0), new(q * uvU, v1), new(p * uvU, v1));
                    else
                        acc.AddQuad(a0, b0, b1, a1, new(p * uvU, v0), new(p * uvU, v1), new(q * uvU, v1), new(q * uvU, v0));
                }
            }
        }

        static void BuildGuardRails(Transform parent, RailwayCorridorAlignment alignment, double s0, double s1, TrackMaterials mats)
        {
            var acc = new MeshAcc();
            var samples = new List<CorridorTrackSample>();
            for (double s = s0; s <= s1; s += 1.0)
                samples.Add(alignment.SampleAt(s));
            Vector2[] guardProf = { new(-0.025f, -0.004f), new(0.025f, -0.004f), new(0.025f, -0.145f), new(-0.025f, -0.145f) };
            for (int side = -1; side <= 1; side += 2)
                ExtrudeClosedStrip(acc, samples, side * 0.52f, guardProf, 0.4f);
            CreateMeshObject(parent, "Culvert_Guard_Rails", acc.ToMesh("Culvert_Guard_Rails"), mats.railSteel, true, false);
        }

        static void BuildTurnoutHardware(Transform parent, RailwayCorridorAlignment alignment, SidingSpec siding, TrackMaterials mats)
        {
            var acc = new MeshAcc();
            foreach (double switchS in siding.deadEndAtEnd ? new[] { siding.startS } : new[] { siding.startS, siding.endS })
            {
                var smp = alignment.SampleAt(switchS);
                float sign = siding.lateralOffset >= 0 ? 1f : -1f;
                // 转辙器底座与加压扳道重锤箱
                Vector3 leverBase = smp.Position + smp.Right * (sign * 1.95f) + smp.Up * (-0.12f);
                acc.AddBox(leverBase, smp.Right, smp.Up, smp.Forward, new Vector3(0.42f, 0.24f, 0.52f));
                acc.AddBox(leverBase + smp.Up * 0.45f + smp.Right * (sign * 0.08f), smp.Right, smp.Up, smp.Forward, new Vector3(0.06f, 0.72f, 0.06f));
                acc.AddBox(leverBase + smp.Up * 0.80f + smp.Right * (sign * 0.20f), smp.Right, smp.Up, smp.Forward, new Vector3(0.22f, 0.22f, 0.16f));
                // 横向拉杆
                acc.AddBox(smp.Position + smp.Right * (sign * 0.9f) + smp.Up * (-0.14f), smp.Right, smp.Up, smp.Forward, new Vector3(1.9f, 0.04f, 0.05f));
            }
            CreateMeshObject(parent, $"Turnout_Hardware_{siding.id}", acc.ToMesh("Turnout_Hardware"), mats.fastenerSteel, true, false);
        }

        static void CreateMeshObject(Transform parent, string objName, Mesh mesh, Material mat, bool castShadows, bool addCollider)
        {
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (addCollider)
            {
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                var hz = go.AddComponent<WorldHazardCollider>();
                hz.kind = WorldHazardKind.TerrainEmbankment;
            }
        }
    }
}
