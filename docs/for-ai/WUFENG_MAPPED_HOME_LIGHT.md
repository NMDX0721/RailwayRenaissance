# 两宅搬家后的光影预览

这个光影只在 雾峰站图对应的 **Geographic Homes** 预览实例上生效，不写原场景、地形、光源或材质文件。旧位置仍使用原灯光。没有新增或搬动房屋、门、窗、植物、碰撞、道路、轨道；透过窗口仍看原场景，不是贴图补景。

1. 打开 `WufengCorridor_V1`，按接地预览的说明启用 Village route 并 Play。
2. 在 **Railway → World → Wufeng Whitebox → Geographic Homes** 里选 **2 Place Old Li northeast of crossing** 和/或 **3 Place Li Xiulan northwest of station**，再用 **5 Match lighting to new site** 对比同机位原光与搬家光。选项默认开，但只匹配已经搬到新点的这两宅。灯光开关不会切换或修改地景材质。
3. 执行 **4 Restore legacy previews** 或退出 Play 会还原原材质引用；房材质资产不是测试目标。

技术：`Assets/Editor/World/WufengMappedHomeLighting.cs` 只在检测到新位实例后，给每宅共享一份不保存的本地材质副本。沿前后窗朝向各取少量物理射线估计近场围挡，并结合真实场景太阳与天色，调节同一房屋的窗下、门槛和台灯。老李家白天的窗边有受限的浅天光反弹，阴影一侧仍能分辨铁皮小车与被褥，不再靠一团强点光填满整屋。射线只检测场景已有碰撞，不把纯视觉枝叶当作实体挡光；树和原天空维持工程渲染，室内光反弹是局部近似，不是 GI 烘焙。保留现有玻璃、纱帘及灰尘渲染，不新增实时点光。

两份 shader 的 `_WFHomeContext.x` 默认 0；只由上述副本开启。组合 Play 对照在两处实际搬家点验证切换，857 项原站场及轨周数据、四个原近便道碰撞网格不变，恢复旧预览后原村道 43,616 个采样通过；随后对老李家窗台反光的调节做单屋复测。截图取在相同相机和时刻，原光和新光不混用不同布局。批量测试不能替代手动自由路线和移动端性能检查。
