using PristonTale.Simulation.World;

namespace PristonTale.Simulation.Items.Usable;

public sealed record TeleportCoreDestination(int Index, int FieldCode, string Name)
{
    public int RequiredLevel => FieldEntryLevels.Of(FieldCode);
}

// The fields a Teleport Core reaches, shown ten per page, each at its field's entry level.
public static class TeleportCoreDestinations
{
    public const int PageSize = 10;

    public static IReadOnlyList<TeleportCoreDestination> All { get; } =
    [
        new(0, 20, "风之小径"),
        new(1, 19, "宁静山谷"),
        new(2, 17, "精灵森林"),
        new(3, 0, "金合欢树林"),
        new(4, 2, "自由花园"),
        new(5, 4, "远古避难所"),
        new(6, 5, "失落城堡"),
        new(7, 7, "诅咒之地"),
        new(8, 8, "遗忘之地"),
        new(9, 10, "绿洲"),
        new(10, 11, "古代战场"),
        new(11, 12, "禁忌之地"),
        new(12, 25, "蜂巢洞穴"),
        new(13, 24, "蘑菇洞穴"),
        new(14, 26, "黑暗圣殿"),
        new(15, 13, "古代监狱 1层"),
        new(16, 14, "古代监狱 2层"),
        new(17, 15, "古代监狱 3层"),
        new(18, 22, "诅咒神殿 1层"),
        new(19, 23, "诅咒神殿 2层"),
        new(20, 42, "诅咒神殿 3层"),
        new(21, 34, "贪婪之湖"),
        new(22, 27, "混沌铁道"),
        new(23, 28, "佩鲁姆之心"),
        new(24, 29, "尤拉村"),
        new(25, 31, "加卢比亚山谷"),
        new(26, 35, "冰封圣殿"),
        new(27, 36, "凯尔维祖巢穴"),
        new(28, 37, "失落之岛"),
        new(29, 38, "失落神殿"),
        new(30, 40, "无尽之塔 1层"),
        new(31, 41, "无尽之塔 2层"),
        new(32, 43, "无尽之塔 3层"),
        new(33, 44, "寒冰矿洞 1层"),
        new(34, 46, "秘密实验室"),
        new(35, 48, "古代兵器"),
        new(36, 49, "深渊之海")
    ];

    public static int PageCount => (All.Count + PageSize - 1) / PageSize;

    public static bool TryGet(int index, out TeleportCoreDestination destination)
    {
        if (index >= 0 && index < All.Count)
        {
            destination = All[index];
            return true;
        }

        destination = null;
        return false;
    }
}
