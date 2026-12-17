# 周家钟表铺｜第一章第三幕，镇上门外小街

从 #34 的第一章第三幕 / EP06 接续：林彪悍、老陈随茶嫂坐收茶车下山，场景在镇上，**不是雾峰村或银杏空场**。原店内和后院排演没改。新资产只补店门前短街，从到达点能走过石板路、沿排水沟边进入店里，也能原路回到另一处接驳标记。镇上地图坐标、收茶车资产及触发、饭后剧情事件尚未接正式游戏，别由本排演补写。

## Unity 入口

先保存手头工作，新建单一未保存 **Empty** 场景，编辑模式打开 **Railway → World → Wufeng Chapter Drafts → Clock Shop - Town front → 1 Open at the town arrival**，再进入 Play 体验。WASD 走动，按住右键或方向键环顾，H 隐藏原排演提示。开局在店门东侧路沿，有屋檐、暖灯、半关的木排门。进门右侧通后院，后院按 G 仅模拟饭后，再回柜台对着老钟下的原合影按 E；E/Esc 放下。原 **Clock Shop - Act III** 室内入口没改。

- **2 Recheck walk and photograph**：抽样查到达→店门、回镇街和西侧路径。使用实体地面和 0.215m 半径、1.68m 高的角色胶囊，不采用抬高台阶上限假装消掉挡路。再次检查原有店内走廊、饭前锁照片、饭后与面对/距离门槛。
- **3 Bake the isolated street prefab**：静态资产及材料/碰撞保存在 Assets/Prefabs/World/ClockTownFront/；已有版本只验证不覆盖 GUID。它不包含相机、灯、脚本、剧情或车，供后续镇场景用。正常预览优先用已烘资产，没有才临时从本模型生成。只关闭这份临时场景，不加入 Build Settings、不改正式开局或任何存档。

## 建模及接入接口

可编辑 Blender 源 tools/world_assets/blend/WF_ClockTownFront.blend；可重跑脚本 tools/world_assets/build_wufeng_clockshop_townfront.py；实际 FBX 与局部着色 Assets/Models/World/ClockTownFront/。路石、檐口材质复用既有视觉纹理，可见砖补丁、压石和排水接角来自真实几何或薄层，没有使用或修改公用材质资产。导出 1m=1 Unity 单位，正 X 向右，正 Z 走进店。门槛采用老店内地板原点，旧预览碰撞高度 0.46m 与原角色 0.14m 最大台阶冲突；新门槛补到了相同高度，街面沿排水坡实际收口。街巷的尽端只是本关局部，非全镇平面图。

| 本地锚点 | 坐标约值 (x,y,z) | 作用 |
|---|---|---|
| TownClock_Arrival | 6.12, −0.087, −2.73 | 从茶车下来后的站立朝向样点 |
| TownClock_Return | 6.92, −0.087, −2.86 | 等待回程的样点，不触发车 |
| TownClock_ShopThreshold | 1.28, 0, −0.31 | 与原店门对位 |
 
接到正式游戏前先核城市地图的变换、接驳逻辑、故事门槛、原合影正式文件和存档回归。不要把 G 键、测试露出状态、独立相机或临时天气迁进正式场景。旧相框优先使用项目正式原图路径，此分支没有则保留既有同图 Editor 备份，既不重绘，也不误称正式相片已入库。

