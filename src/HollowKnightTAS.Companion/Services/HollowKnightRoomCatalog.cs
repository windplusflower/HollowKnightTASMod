using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowKnightTAS.Companion.Services
{
    public sealed class RoomCatalogEntry
    {
        public RoomCatalogEntry(string sceneName, string displayName, string area, params string[] commonGates)
        {
            SceneName = sceneName;
            DisplayName = displayName;
            Area = area;
            CommonGates = Array.AsReadOnly(commonGates);
        }

        public string SceneName { get; }
        public string DisplayName { get; }
        public string Area { get; }
        public IReadOnlyList<string> CommonGates { get; }
        public string Summary => $"{SceneName} — {DisplayName} [{Area}]";
    }

    public static class HollowKnightRoomCatalog
    {
        public static IReadOnlyList<RoomCatalogEntry> Entries { get; } = Array.AsReadOnly(new[]
        {
            new RoomCatalogEntry("Town", "德特茅斯 (Dirtmouth)", "德特茅斯", "left1", "right1", "door_sly", "door_bretta"),
            new RoomCatalogEntry("Tutorial_01", "国王山道 (King's Pass)", "德特茅斯", "right1", "top1"),
            new RoomCatalogEntry("Crossroads_01", "遗忘十字路入口", "遗忘十字路", "top1", "left1", "right1"),
            new RoomCatalogEntry("Crossroads_04", "格鲁兹之母 / 萨鲁巴路口", "遗忘十字路", "left1", "right1", "top1"),
            new RoomCatalogEntry("Crossroads_10", "假骑士 Boss 房", "遗忘十字路", "left1", "right1"),
            new RoomCatalogEntry("Crossroads_ShamanTemple", "祖先山丘 (复仇之魂)", "遗忘十字路", "left1"),
            new RoomCatalogEntry("Fungus1_01", "苍绿之径入口", "苍绿之径", "right1", "left1"),
            new RoomCatalogEntry("Fungus1_04", "大黄蜂1 (Hornet Protector)", "苍绿之径", "left1", "right1"),
            new RoomCatalogEntry("Fungus1_20_v02", "苍绿石之圣殿 / 乌恩附近", "苍绿之径", "left1", "right1"),
            new RoomCatalogEntry("Fungus2_01", "王后驿站", "真菌荒地", "left1", "right1", "top1"),
            new RoomCatalogEntry("Fungus2_15_boss", "螳螂领主 Boss 房", "真菌荒地", "top1", "left1"),
            new RoomCatalogEntry("Ruins1_01", "泪水之城西侧入口", "泪水之城", "left1", "right1"),
            new RoomCatalogEntry("Ruins1_24", "灵魂圣所大厅 / 灵魂大师", "泪水之城", "left1", "right1"),
            new RoomCatalogEntry("Ruins2_03_boss", "守望者骑士 Boss 房", "泪水之城", "left1", "right1"),
            new RoomCatalogEntry("Ruins2_04", "国王驿站", "泪水之城", "left1", "right1"),
            new RoomCatalogEntry("Waterways_01", "皇家水道入口", "皇家水道", "top1", "left1", "right1"),
            new RoomCatalogEntry("Waterways_05", "吸虫之母 / 屎壳郎附近", "皇家水道", "left1", "right1"),
            new RoomCatalogEntry("Abyss_01", "古老盆地入口", "古老盆地", "top1", "left1"),
            new RoomCatalogEntry("Abyss_15", "残破容器 Boss 房", "古老盆地", "left1", "right1"),
            new RoomCatalogEntry("Abyss_06_Core", "深渊核心", "古老盆地", "top1", "left1", "right1"),
            new RoomCatalogEntry("Deepnest_East_01", "王国边缘入口", "王国边缘", "left1", "right1"),
            new RoomCatalogEntry("Deepnest_East_Hornet", "大黄蜂2 (Hornet Sentinel)", "王国边缘", "left1", "right1"),
            new RoomCatalogEntry("Mines_01", "水晶山峰入口", "水晶山峰", "left1", "right1"),
            new RoomCatalogEntry("Mines_18", "水晶守卫1", "水晶山峰", "left1", "right1"),
            new RoomCatalogEntry("Mines_32", "圣巢之巅 (水晶守卫2)", "水晶山峰", "bot1"),
            new RoomCatalogEntry("RestingGrounds_04", "安息之地 (梦之钉)", "安息之地", "left1", "right1"),
            new RoomCatalogEntry("RestingGrounds_07", "先知大厅", "安息之地", "left1"),
            new RoomCatalogEntry("Deepnest_01", "深邃巢穴入口", "深邃巢穴", "top1", "left1", "right1"),
            new RoomCatalogEntry("Deepnest_Spider_Town", "遥远村庄", "深邃巢穴", "right1"),
            new RoomCatalogEntry("Fungus3_01", "王后花园入口", "王后花园", "right1", "left1"),
            new RoomCatalogEntry("Fungus3_23_boss", "叛徒领主 Boss 房", "王后花园", "left1", "right1"),
            new RoomCatalogEntry("Room_Colosseum_01", "愚人斗兽场大厅", "愚人斗兽场", "left1", "door1"),
            new RoomCatalogEntry("Room_Colosseum_Bronze", "斗兽场1（勇士试炼）", "愚人斗兽场", "left1"),
            new RoomCatalogEntry("Room_Colosseum_Silver", "斗兽场2（征服者试炼）", "愚人斗兽场", "left1"),
            new RoomCatalogEntry("Room_Colosseum_Gold", "斗兽场3（愚人试炼）", "愚人斗兽场", "left1"),
            new RoomCatalogEntry("White_Palace_01", "白色宫殿入口", "白色宫殿", "bot1", "right1"),
            new RoomCatalogEntry("White_Palace_18", "苦痛之路入口", "白色宫殿", "left1", "right1"),
            new RoomCatalogEntry("Room_temple", "黑卵圣殿大厅", "黑卵圣殿", "left1", "door1"),
            new RoomCatalogEntry("Room_Final_Boss_Atrium", "黑卵圣殿长椅大厅", "黑卵圣殿", "left1", "door1"),
            new RoomCatalogEntry("Room_Final_Boss_Core", "空洞骑士 / 辐光 Boss 房", "黑卵圣殿", "left1"),
            new RoomCatalogEntry("GG_Atrium", "神居中庭", "神居", "door_Workshop", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Workshop", "诸神堂 (Hall of Gods)", "神居", "left1", "right1"),
            new RoomCatalogEntry("GG_Hollow_Knight", "纯粹容器 (Pure Vessel)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Radiance", "无上辐光 (Absolute Radiance)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Grimm", "剧团团长格林", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Grimm_Nightmare", "梦魇之王格林", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Hornet_1", "守护者大黄蜂 (神居)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Hornet_2", "哨兵大黄蜂 (神居)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Mantis_Lords", "螳螂领主 (神居)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Mantis_Lords_V", "战斗姐妹 (Sisters of Battle)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Sly", "伟大骨钉贤者斯莱", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Soul_Master", "灵魂大师 (神居)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Soul_Tyrant", "灵魂暴君 (神居)", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Painter", "绘画大师席奥", "神居 Boss", "door_dreamReturn"),
            new RoomCatalogEntry("GG_Nailmasters", "奥罗与马托 (骨钉大师)", "神居 Boss", "door_dreamReturn")
        });

        public static IReadOnlyList<RoomCatalogEntry> Search(string? query)
        {
            if (string.IsNullOrWhiteSpace(query)) return Entries;
            var trimmed = query.Trim();
            return Entries.Where(entry =>
                entry.SceneName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || entry.DisplayName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || entry.Area.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
    }
}
