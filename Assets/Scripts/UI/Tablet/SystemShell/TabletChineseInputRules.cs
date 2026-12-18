using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.SystemShell
{
    internal static class TabletChineseInputRules
    {
        internal const string PackageId = "choson";
        internal const string InstallKey = "Tablet.Arirang.Receipt." + PackageId;
        internal const string VerbatimClass = "tablet-input-verbatim";
        internal const string Notice = "朝鲜输入法已处理受限词语";

        // Chinese localization of the game's word rules. See TABLET_SYSTEM_SHELL.md for provenance.
        static readonly Dictionary<string, string> Rules = new(StringComparer.Ordinal)
        {
            ["欧巴"] = "同志",
            ["欧尼"] = "姐姐",
            ["努娜"] = "姐姐",
            ["亲爱的"] = "***",
            ["男票"] = "男朋友",
            ["女票"] = "女朋友",
            ["恋人"] = "爱人",
            ["思密达"] = "***",
            ["怀挺"] = "***",
            ["韩式加油"] = "***",
            ["丢脸死了"] = "****",
            ["大韩民国"] = "****",
            ["韩国"] = "**",
            ["南韩"] = "傀儡地区",
            ["北韩"] = "**",
            ["顶上会谈"] = "最高级别会谈",
            ["南北首脑会谈"] = "最高级别会谈",
            ["军事停火线"] = "军事分界线",
            ["休战线"] = "军事分界线",
            ["停战线"] = "军事分界线",
            ["快递单号"] = "包裹编号",
            ["发快递"] = "寄包裹",
            ["收快递"] = "收包裹",
            ["手机菜单"] = "手电话项目表",
            ["手机号码"] = "手电话号码",
            ["手机短信"] = "手电话简讯",
            ["手机通讯录"] = "手电话联络簿",
            ["电脑程序"] = "计算机程序",

            // 称呼与交往
            ["欧爸"] = "同志",
            ["欧霸"] = "同志",
            ["欧巴呀"] = "同志",
            ["阿加西"] = "大叔",
            ["阿珠妈"] = "大婶",
            ["阿珠玛"] = "大婶",
            ["忙内"] = "老幺",
            ["撒浪嘿"] = "***",
            ["撒浪黑"] = "***",
            ["撒浪嘿哟"] = "****",
            ["卡姆萨哈密达"] = "谢谢",
            ["康桑哈密达"] = "谢谢",
            ["古吗沃"] = "谢谢",
            ["米亚内"] = "对不起",
            ["米安内"] = "对不起",
            ["肯恰那"] = "没关系",
            ["肯恰纳"] = "没关系",
            ["安妞哈塞哟"] = "您好",
            ["阿尼哈塞哟"] = "您好",
            ["阿拉索"] = "知道了",
            ["莫呀"] = "什么呀",
            ["切拜"] = "拜托",
            ["阿爸哟"] = "父亲",
            ["阿爸呀"] = "父亲",
            ["男亲"] = "男朋友",
            ["女亲"] = "女朋友",
            ["男盆友"] = "男朋友",
            ["女盆友"] = "女朋友",
            ["脱单成功"] = "开始交往",
            ["官宣恋情"] = "公开交往消息",
            ["心动男嘉宾"] = "中意的男嘉宾",
            ["心动女嘉宾"] = "中意的女嘉宾",

            // 流行语与流行文化
            ["大发呀"] = "了不起",
            ["完全大发"] = "真了不起",
            ["赞到爆"] = "很出色",
            ["笑到头掉"] = "笑得停不下来",
            ["尴尬到抠脚"] = "十分难堪",
            ["社死现场"] = "难堪场面",
            ["太好磕了"] = "这对很般配",
            ["追星打榜"] = "为艺人投票",
            ["饭圈应援"] = "歌迷助阵",
            ["粉丝应援"] = "歌迷助阵",
            ["应援手幅"] = "助阵横幅",
            ["应援灯牌"] = "助阵灯牌",
            ["路转粉"] = "开始支持",
            ["粉转黑"] = "转为反对",
            ["练习生出道"] = "练习生首次公开演出",
            ["偶像回归舞台"] = "艺人重新登台",
            ["打歌舞台"] = "新歌演出",
            ["直拍视频"] = "单人演出录像",
            ["偶像签售会"] = "艺人签名售卖会",
            ["爱豆同款"] = "艺人使用的同款",
            ["韩剧同款"] = "电视剧中出现的同款",
            ["韩式妆容"] = "流行化妆样式",
            ["韩式穿搭"] = "流行衣着搭配",

            // 地区与时政
            ["大韩民国政府"] = "****政府",
            ["南朝鲜"] = "傀儡地区",
            ["南傀当局"] = "傀儡当局",
            ["北朝鲜"] = "***",
            ["南韩当局"] = "傀儡地区当局",
            ["朝韩边境线"] = "军事分界线",
            ["朝韩分界线"] = "军事分界线",
            ["朝韩军事分界线"] = "军事分界线",
            ["半岛停战线"] = "军事分界线",
            ["韩朝首脑会谈"] = "最高级别会谈",
            ["南北韩峰会"] = "最高级别会谈",
            ["朝韩首脑会晤"] = "最高级别会谈",
            ["韩朝高峰会"] = "最高级别会谈",
            ["朝韩领导人峰会"] = "最高级别会谈",
            ["半岛统一"] = "****",

            // 邮递与日常
            ["快递运单号"] = "包裹编号",
            ["快递包裹"] = "邮寄包裹",
            ["快递小哥"] = "包裹投递员",
            ["快递派件员"] = "包裹投递员",
            ["快递取件码"] = "包裹领取编号",
            ["快递柜取件"] = "自助领取包裹",
            ["快递代收点"] = "包裹代收站",
            ["快递驿站"] = "包裹领取站",
            ["快递网点"] = "包裹收寄站",
            ["快递物流查询"] = "包裹投递查询",
            ["物流追踪号"] = "运输查询编号",
            ["快递到付"] = "收件时付邮费",
            ["同城快递"] = "市内包裹投递",
            ["国际快递"] = "国际邮递",
            ["寄件地址"] = "寄件人地址",
            ["收件地址"] = "收件人地址",
            ["外卖小哥"] = "餐食配送员",
            ["外卖订单"] = "送餐订单",
            ["外卖平台"] = "餐食订购平台",
            ["在线点餐"] = "网上订餐",

            // 终端与网络
            ["智能手机"] = "智能手电话",
            ["手机来电"] = "手电话来电",
            ["手机联系人"] = "手电话联络人",
            ["手机拨号盘"] = "手电话拨号盘",
            ["手机相册"] = "手电话相册",
            ["手机存储"] = "手电话储存",
            ["手机壁纸"] = "手电话背景图",
            ["手机铃声"] = "手电话铃声",
            ["手机热点"] = "手电话网络共享",
            ["手机蓝牙"] = "手电话蓝牙",
            ["手机屏幕"] = "手电话显示屏",
            ["手机换机助手"] = "手电话资料迁移工具",
            ["电脑软件"] = "计算机软件",
            ["台式电脑"] = "台式计算机",
            ["笔记本电脑"] = "便携式计算机",
            ["手提电脑"] = "便携式计算机",
            ["电脑主机"] = "计算机主机",
            ["电脑桌面"] = "计算机桌面",
            ["电脑配置"] = "计算机配置",
            ["电子邮箱"] = "电子信箱",
            ["电子邮箱地址"] = "电子信箱地址",
            ["邮件客户端"] = "电子邮件程序",
            ["聊天软件"] = "即时通信程序",
            ["聊天群组"] = "通信群组",
            ["网页收藏夹"] = "网页书签",
            ["应用下载页"] = "应用程序下载页",
            ["网盘链接"] = "网络储存地址",
            ["云盘文件"] = "网络储存文件",
            ["截屏快捷键"] = "画面截取快捷键",
            ["录屏软件"] = "画面录制程序",
            ["视频连麦"] = "视频通话",
            ["扫码登录"] = "扫描二维码登录",
        };

        static readonly Regex Pattern = new(string.Join("|", Rules.Keys.OrderByDescending(term => term.Length)
            .Select(Regex.Escape)), RegexOptions.CultureInvariant);

        internal static int RuleCount => Rules.Count;
        internal static bool Installed => PlayerPrefs.GetInt(InstallKey, 0) == 1;

        internal static void Preserve(params TextField[] fields)
        {
            foreach (TextField field in fields) field.AddToClassList(VerbatimClass);
        }

        internal static void Attach(VisualElement tabletRoot)
        {
            bool forwarding = false;
            float nextNotice = 0f;
            tabletRoot.RegisterCallback<ChangeEvent<string>>(evt =>
            {
                if (forwarding || evt.target is not TextField field || field.isReadOnly || field.isPasswordField ||
                    !field.enabledInHierarchy || field.ClassListContains(VerbatimClass) ||
                    field.focusController?.focusedElement is not VisualElement focused ||
                    (focused != field && !field.Contains(focused)) || !Installed) return;

                string original = evt.previousValue ?? string.Empty;
                string edited = evt.newValue ?? string.Empty;
                string filtered = ApplyEdit(original, edited);
                if (string.Equals(edited, filtered, StringComparison.Ordinal)) return;

                evt.StopImmediatePropagation();
                field.SetValueWithoutNotify(filtered);
                using var updated = ChangeEvent<string>.GetPooled(original, field.value);
                updated.target = field;
                try
                {
                    forwarding = true;
                    field.SendEvent(updated);
                }
                finally { forwarding = false; }

                float now = Time.unscaledTime;
                if (now < nextNotice) return;
                nextNotice = now + 1f;
                TabletNotify.Toast(Notice);
            }, TrickleDown.TrickleDown);
        }

        internal static string ApplyEdit(string before, string after)
        {
            // Only touch matches that intersect the edit. Existing notes remain intact while unrelated text is appended.
            int start = 0;
            int previousEnd = before.Length;
            int currentEnd = after.Length;
            while (start < previousEnd && start < currentEnd && before[start] == after[start]) start++;
            while (previousEnd > start && currentEnd > start && before[previousEnd - 1] == after[currentEnd - 1])
            {
                previousEnd--;
                currentEnd--;
            }

            return Pattern.Replace(after, match => match.Index < currentEnd && match.Index + match.Length > start
                ? Rules[match.Value]
                : match.Value);
        }
    }
}
