const fs = require('fs');
const path = require('path');

const reviewFile = path.resolve('Assets/Editor/TabletHyperOSAestheticReview.cs');
let code = fs.readFileSync(reviewFile, 'utf8');

const oldStage10 = `                    // ==================== Stage 10: 响应式平板多比例测试 (16:10 / 4:3) ====================
                    case 10:
                        Resize(1920, 1200); // 16:10 平板比例
                        ui.OpenSystemPanel(TabletSystemPanel.Controls);
                        Capture("10_hyperos_responsive_tablet");

                        Teardown(true, "All 10 stages completed successfully");
                        break;`;

const newStages = `                    // ==================== Stage 10: 媒姬百科 Master-Detail 图鉴网格 ====================
                    case 10:
                        Call("LaunchApp", "媒姬百科");
                        var wikiGrid = root.Q("wiki-grid-container");
                        Assert(wikiGrid != null, "wiki-grid-container should exist in Wiki App");

                        Capture("10_app_wiki_knowledge_grid");
                        stage++;
                        frame = Time.frameCount;
                        break;

                    // ==================== Stage 11: 气象监视 Hero 与水文量规卡 ====================
                    case 11:
                        Call("LaunchApp", "天气");
                        Capture("11_app_weather_hero_telemetry");
                        stage++;
                        frame = Time.frameCount;
                        break;

                    // ==================== Stage 12: 机车遥测与米家 IoT 智能网关 ====================
                    case 12:
                        Call("LaunchApp", "米家");
                        Capture("12_app_mijia_locomotive_gateway");
                        stage++;
                        frame = Time.frameCount;
                        break;

                    // ==================== Stage 13: 文件管理多色分段存储条 ====================
                    case 13:
                        Call("LaunchApp", "文件管理");
                        Capture("13_app_file_manager_segmented_bar");
                        stage++;
                        frame = Time.frameCount;
                        break;

                    // ==================== Stage 14: 铁路路线双轨几何拓扑图 ====================
                    case 14:
                        Call("LaunchApp", "地图");
                        Capture("14_app_railway_route_topology");
                        stage++;
                        frame = Time.frameCount;
                        break;

                    // ==================== Stage 15: 响应式平板多比例测试 (16:10 / 4:3) ====================
                    case 15:
                        Resize(1920, 1200); // 16:10 平板比例
                        ui.OpenSystemPanel(TabletSystemPanel.Controls);
                        Capture("15_hyperos_responsive_tablet");

                        Teardown(true, "All 15 stages completed successfully");
                        break;`;

code = code.replace(oldStage10, newStages);
fs.writeFileSync(reviewFile, code, 'utf8');
console.log('Successfully updated TabletHyperOSAestheticReview.cs with 15 stages!');
