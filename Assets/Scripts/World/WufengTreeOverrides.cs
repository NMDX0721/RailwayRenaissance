using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 乔木位置覆盖表读取层（独立模块，不依赖也不修改 WufengGroundScatter）。
    /// 数据：Resources/World/WufengTreeOverrides.csv，列 orig_x,orig_z,new_x,new_z,age；
    /// 键是散布生成的乔木矩阵平移（x、z 各四舍五入到 0.1 m）。
    /// 总开关 Enabled（环境变量 TREE_OVR=0 关闭）：关闭时 Apply 不做任何事，散布结果与表不存在时逐位一致。
    /// 接入方式（待授权）：散布每生成一棵乔木的最终矩阵后调用 Apply；龄级用 AgeOverride。
    /// </summary>
    public static class WufengTreeOverrides
    {
        public const string ResourcePath = "World/WufengTreeOverrides";

        /// <summary>总开关；默认关闭。</summary>
        public static bool Enabled = System.Environment.GetEnvironmentVariable("TREE_OVR") != "0";

        /// <summary>读到的表项数（加载后可查）。</summary>
        public static int Count { get { Load(); return table.Count; } }
        /// <summary>本次运行中被命中并移动的次数（用于核对表是否全部命中）。</summary>
        public static int Applied { get; private set; }

        struct Entry { public Vector2 to; public int age; public bool hit; }
        static Dictionary<long, Entry> table;
        static Dictionary<long, (Vector2 orig, int age)> ageByNew;

        static long Key(float x, float z) => (long)Mathf.RoundToInt(x * 10f) * 1000003L + Mathf.RoundToInt(z * 10f);

        /// <summary>从 Resources 读表；重复调用无副作用。传入文本可用于测试。</summary>
        public static void Load(string csv = null, bool force = false)
        {
            if (table != null && !force) return;
            table = new Dictionary<long, Entry>(); ageByNew = new Dictionary<long, (Vector2 orig, int age)>();
            Applied = 0;
            if (csv == null) { var ta = Resources.Load<TextAsset>(ResourcePath); csv = ta != null ? ta.text : null; }
            if (string.IsNullOrEmpty(csv)) return;
            var f = CultureInfo.InvariantCulture;
            var lines = csv.Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                var c = lines[i].Trim().Split(',');
                if (c.Length < 5) continue;
                if (!float.TryParse(c[0], NumberStyles.Float, f, out var ox) || !float.TryParse(c[1], NumberStyles.Float, f, out var oz)
                    || !float.TryParse(c[2], NumberStyles.Float, f, out var nx) || !float.TryParse(c[3], NumberStyles.Float, f, out var nz)
                    || !int.TryParse(c[4], NumberStyles.Integer, f, out var age)) continue;
                table[Key(ox, oz)] = new Entry { to = new Vector2(nx, nz), age = age }; ageByNew[Key(nx, nz)] = (new Vector2(ox, oz), age);
            }
        }

        /// <summary>按原坐标取龄级覆盖（young 0 / mature 1 / old 2）；矩阵已被 Apply 移动之后，用新坐标取。</summary>
        public static bool TryAge(float x, float z, out int age)
        {
            age = -1; if (!Enabled) return false; Load();
            if (table.TryGetValue(Key(x, z), out var e)) { age = e.age; return true; }
            if (ageByNew.TryGetValue(Key(x, z), out var hit)) { age = hit.age; return true; }
            return false;
        }

        /// <summary>该位置是否是某条覆盖移动后的落点；是则给出原位置。</summary>
        public static bool IsMovedTo(float x, float z, out Vector2 orig)
        {
            orig = default; if (!Enabled) return false; Load();
            if (!ageByNew.TryGetValue(Key(x, z), out var hit)) return false;
            orig = hit.orig; return true;
        }

        /// <summary>
        /// 命中则把矩阵平移改到表里的新 x、z，并按新位置重采样地面高度、保留原来的下沉量；返回是否移动。
        /// 旋转与缩放不变。未命中或总开关关闭时矩阵原样不动。
        /// </summary>
        public static bool Apply(ref Matrix4x4 m)
        {
            if (!Enabled) return false;
            Load();
            if (!table.TryGetValue(Key(m.m03, m.m23), out var e)) return false;
            float dy = m.m13 - GroundY(m.m03, m.m23);
            m.m03 = e.to.x; m.m23 = e.to.y; m.m13 = GroundY(e.to.x, e.to.y) + dy;
            Applied++;
            return true;
        }

        static float GroundY(float x, float z)
        {
            var t = WufengSite.TileAt(x, z);
            return t == null ? 0f : t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;
        }
    }
}
