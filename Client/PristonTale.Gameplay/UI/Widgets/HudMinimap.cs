using Microsoft.Xna.Framework;
using PristonTale.Engine3D.Formats;
using PristonTale.Gameplay.UI.Rendering;
using PristonTale.Simulation.World;
using PristonTale.Contracts.Social;
using PristonTale.Contracts.Units;
using PristonTale.Engine3D;
using PristonTale.Engine3D.Rendering;

namespace PristonTale.Gameplay.UI.Widgets;

// NeighbourFieldId is another loaded field whose map is drawn under the active one where the two meet.
public readonly record struct HudWorldView(
    string FieldId,
    bool Underground,
    PristonIntRectangle MapRectangle,
    Vector3 PlayerPosition,
    Vector3 PlayerForward,
    float TimeOfDay,
    bool Running,
    bool MapHidden = false,
    string NeighbourFieldId = null,
    PristonIntRectangle NeighbourMapRectangle = default);

// Original field minimap: 128x128 box at (656,426), right and bottom anchored, black 50% backdrop, the
// field\map\<id>.tga region around the player (the neighbouring field's map first), NPC dots, the heading arrow,
// MapBox.tga and the field title. North is up; the map does not rotate.
public sealed class HudMinimap
{
    // The view radius starts at 8 cells and eases toward the field's size by 8 units per 70 Hz frame.
    private const float InitialViewSize = 8 * 64f;
    private const float ZoomSpeed = 8f * GameUnits.TicksPerSecond;
    // The original adds a specular 96 to the frame (a quarter of it to the title) under the cursor; adding the sprite's own
    // colour once (a quarter for the title) gives the same brightening on the grey frame art.
    private const int HoverHighlight = 255;

    private string _field;
    private string _neighbour;
    private string _fieldMap;
    private string _fieldTitle;
    private string _neighbourMap;
    private float _viewSize = InitialViewSize;

    private static readonly Dictionary<string, string> FieldNamesZh = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fall_game"] = "坠落试炼",
        ["swamp"] = "诅咒沼泽",
        ["Slab"] = "秘密实验室",
        ["ancientW"] = "古代兵器",
        ["LandofNurwn"] = "努尔温之地",
        ["Boss"] = "首领领域",
        ["HeartOfFire"] = "火焰之心",
        ["castle"] = "祝福城堡",
        ["Tcave"] = "蘑菇洞穴",
        ["Mcave"] = "蜂巢洞穴",
        ["Dcave"] = "黑暗圣殿",
        ["De-1"] = "古代战场",
        ["De-2"] = "禁忌之地",
        ["De-3"] = "遗忘之地",
        ["De-4"] = "绿洲",
        ["dun-1"] = "古代监狱 1层",
        ["dun-2"] = "古代监狱 2层",
        ["dun-3"] = "古代监狱 3层",
        ["dun-4"] = "诅咒神殿 1层",
        ["dun-5"] = "诅咒神殿 2层",
        ["dun-6"] = "诅咒神殿 3层",
        ["dun-7"] = "无尽之塔 1层",
        ["dun-8"] = "无尽之塔 2层",
        ["dun-9"] = "无尽之塔 3层",
        ["fore-1"] = "宁静山谷",
        ["fore-2"] = "竹林",
        ["fore-3"] = "金合欢树林",
        ["forever-fall-01"] = "精灵森林",
        ["forever-fall-02"] = "风之小径",
        ["forever-fall-03"] = "宁静山谷",
        ["forever-fall-04"] = "自由花园",
        ["Greedy"] = "贪婪之湖",
        ["ice1"] = "加卢比亚山谷",
        ["ice2"] = "冰封圣殿",
        ["ice_ura"] = "尤拉村",
        ["iron-1"] = "混沌铁道",
        ["iron-2"] = "佩鲁姆之心",
        ["lost"] = "失落之岛",
        ["Losttemple"] = "失落神殿",
        ["mine-1"] = "寒冰矿洞 1层",
        ["CrystalNest"] = "凯尔维祖巢穴",
        ["village-1"] = "纳维斯科",
        ["village-2"] = "里卡登",
        ["pilai"] = "皮莱村",
        ["office"] = "管理室",
        ["quest_IV"] = "任务竞技场",
        ["ruin-1"] = "远古避难所",
        ["ruin-2"] = "失落城堡",
        ["ruin-3"] = "诅咒之地",
        ["ruin-4"] = "鲁伊嫩村",
        ["SeaA"] = "深渊之海",
        ["Stemple"] = "黑暗神殿",
        ["sod-1"] = "贝拉特拉 1",
        ["sod-2"] = "贝拉特拉 2",
    };

    private static string DisplayName(string fieldId) =>
        fieldId is not null && FieldNamesZh.TryGetValue(fieldId, out var zh) ? zh : (fieldId ?? string.Empty);

    private static void DrawTitleBar(HudPainter painter, Rectangle title, string fieldId, bool hovered)
    {
        painter.Fill(new Rectangle(title.X, title.Y, title.Width, title.Height), hovered ? new Color(65, 58, 42, 235) : new Color(18, 18, 18, 220));
        painter.Fill(new Rectangle(title.X, title.Y, title.Width, 1), new Color(165, 140, 90, 220));
        painter.Fill(new Rectangle(title.X, title.Bottom - 1, title.Width, 1), new Color(165, 140, 90, 220));
        painter.TextCentered(DisplayName(fieldId), title.Left, title.Right, title.Y + 1, hovered ? new Color(255, 240, 180) : new Color(240, 232, 210));
    }

    private const int TitleHeight = 16;

    public bool Expanded { get; set; }

    public static Rectangle ExpandedBox(HudLayout layout)
    {
        var size = Math.Max(220, (int)(Math.Min(layout.Width, layout.Height) * 0.80f));
        var topOffset = 10;
        var x = (layout.Width - size) / 2;
        var y = (layout.Height - size) / 2 + topOffset;
        return new Rectangle(x, Math.Max(TitleHeight + 4, y), size, size);
    }

    public static Rectangle Box(HudLayout layout, MobileControlOffset offset = default)
    {
        var box = layout.BottomRight(new Rectangle(656, 426, 128, 128));
        if (!layout.Mobile)
        {
            return box;
        }
        offset = offset.Validated();
        const int margin = 12;
        var top = Math.Min(layout.Width, layout.Height) / 10 + TitleHeight;
        box.X = Math.Clamp(box.X + (int)MathF.Round(offset.X * layout.Width), margin, layout.Width - box.Width - margin);
        box.Y = Math.Clamp(box.Y + (int)MathF.Round(offset.Y * layout.Height), top, layout.Height - box.Height - margin);
        return box;
    }

    internal static Rectangle Footprint(Rectangle box) => new(box.X, box.Y - TitleHeight, box.Width, box.Height + TitleHeight);

    // 16 (dungeon) or 24 (other fields) cells of 64 world units from the centre to the box edge.
    public static float ViewSize(bool underground) => (underground ? 16 : 24) * 64f;

    public float CurrentViewSize => _viewSize;

    // The original shows no minimap in the Bellatra arena, the quest arena, the boss field and the action fields.
    public static bool HiddenOn(int fieldCode, FieldState state) =>
        fieldCode is FieldCodes.Bellatra or FieldCodes.QuestArena or FieldCodes.Boss
        || state is FieldState.QuestArena or FieldState.Room or FieldState.Action;

    // Original stage coordinates are fixed point with Z mirrored relative to the engine (stage vertex Z = -z).
    public static Vector2 MapPoint(PristonIntRectangle rectangle, Vector3 position) =>
        new(position.X - rectangle.Left / GameUnits.FixedScale, rectangle.Bottom / GameUnits.FixedScale + position.Z);

    // Returns the texture source (normalized) and destination (relative to the 126x126 interior) after the original clipping.
    public static bool MapRegion(PristonIntRectangle rectangle, Vector3 position, bool underground, out Vector4 source, out Vector4 destination) =>
        MapRegion(rectangle, position, ViewSize(underground), out source, out destination);

    public static bool MapRegion(PristonIntRectangle rectangle, Vector3 position, float size, out Vector4 source, out Vector4 destination)
    {
        source = default;
        destination = default;
        var width = (rectangle.Right - rectangle.Left) / GameUnits.FixedScale;
        var height = (rectangle.Bottom - rectangle.Top) / GameUnits.FixedScale;
        if (width <= 0 || height <= 0 || size <= 0)
        {
            return false;
        }

        var point = MapPoint(rectangle, position);
        var fpx = size / width;
        var fpy = size / height;
        var fx = point.X / width - fpx;
        var fw = point.X / width + fpx;
        var fy = point.Y / height - fpy;
        var fh = point.Y / height + fpy;
        if (fx < 0 && fw < 0 || fx > 1 && fw > 1 || fy < 0 && fh < 0 || fy > 1 && fh > 1)
        {
            return false;
        }

        float dx = 0;
        float dy = 0;
        float dw = 126;
        float dh = 126;
        if (fx < 0)
        {
            var clip = -fx * (64 / fpx);
            dx += clip;
            dw -= clip;
            fx = 0;
        }

        if (fw > 1)
        {
            dw -= (fw - 1) * (64 / fpx);
            fw = 1;
        }

        if (fy < 0)
        {
            var clip = -fy * (64 / fpy);
            dy += clip;
            dh -= clip;
            fy = 0;
        }

        if (fh > 1)
        {
            dh -= (fh - 1) * (64 / fpy);
            fh = 1;
        }

        source = new Vector4(fx, fy, fw - fx, fh - fy);
        destination = new Vector4(dx, dy, dw, dh);
        return dw > 0 && dh > 0;
    }

    // The minimap arrow bitmap points down and is turned half a circle before applying the heading.
    public static float ArrowRotation(Vector3 forward) =>
        forward.X == 0 && forward.Z == 0 ? MathF.PI : WorldSpace.TransportFacing(forward) + MathF.PI;

    // A world offset from the player to the box centre: x east, y south (engine z), 64 pixels per view radius.
    public static Vector2 MarkerOffset(Vector3 player, Vector3 marker, float size) =>
        new((marker.X - player.X) * 64 / size, (marker.Z - player.Z) * 64 / size);

    public static float EaseViewSize(float current, float target, double elapsedSeconds)
    {
        var step = (float)(ZoomSpeed * Math.Max(0, elapsedSeconds));
        return current < target ? MathF.Min(target, current + step) : MathF.Max(target, current - step);
    }

    public void Update(HudSprites sprites, HudWorldView world, double elapsedSeconds)
    {
        var neighbour = string.Equals(world.NeighbourFieldId, world.FieldId, StringComparison.OrdinalIgnoreCase) ? null : world.NeighbourFieldId;
        if (!string.Equals(world.FieldId, _field, StringComparison.OrdinalIgnoreCase) || !string.Equals(neighbour, _neighbour, StringComparison.OrdinalIgnoreCase))
        {
            // Field art is not reference counted: when the two fields swap, keep what stays in use.
            var fieldMap = world.FieldId is null ? null : HudArt.FieldMap(world.FieldId);
            var fieldTitle = world.FieldId is null ? null : HudArt.FieldTitle(world.FieldId);
            var neighbourMap = neighbour is null ? null : HudArt.FieldMap(neighbour);
            ReleaseUnless(sprites, _fieldMap, fieldMap, neighbourMap);
            ReleaseUnless(sprites, _fieldTitle, fieldTitle, null);
            ReleaseUnless(sprites, _neighbourMap, fieldMap, neighbourMap);
            _field = world.FieldId;
            _neighbour = neighbour;
            _fieldMap = fieldMap;
            _fieldTitle = fieldTitle;
            _neighbourMap = neighbourMap;
            Request(sprites, _fieldMap);
            Request(sprites, _fieldTitle);
            Request(sprites, _neighbourMap);
        }

        _viewSize = EaseViewSize(_viewSize, ViewSize(world.Underground), elapsedSeconds);
    }

    // party: the other members' places, marked red past PartyLimits.NearRange, as the original marks them.
    public void Draw(HudPainter painter, HudLayout layout, HudWorldView world, IReadOnlyList<Vector3> npcs, IReadOnlyList<Vector3> party, bool hovered,
        Rectangle? placedBox = null)
    {
        if (Expanded)
        {
            DrawExpanded(painter, layout, world, npcs, party);
            return;
        }

        var box = placedBox ?? Box(layout);
        painter.ColorBox(box, 0, 0, 0, 128);
        if (_neighbour is not null)
        {
            DrawMap(painter, box, _neighbourMap, world.NeighbourMapRectangle, world.PlayerPosition);
        }

        if (_field is not null)
        {
            DrawMap(painter, box, _fieldMap, world.MapRectangle, world.PlayerPosition);
        }

        var center = new Vector2(box.X + 64, box.Y + 64);
        for (var index = 0; index < npcs.Count; index++)
        {
            var npc = npcs[index];
            if (MathF.Abs(npc.X - world.PlayerPosition.X) < _viewSize && MathF.Abs(npc.Z - world.PlayerPosition.Z) < _viewSize)
            {
                var offset = MarkerOffset(world.PlayerPosition, npc, _viewSize);
                painter.Sprite(HudArt.MapNpc, (int)(center.X + offset.X) - 3, (int)(center.Y + offset.Y) - 3);
            }
        }

        for (var index = 0; index < party.Count; index++)
        {
            var member = party[index];
            var dx = member.X - world.PlayerPosition.X;
            var dz = member.Z - world.PlayerPosition.Z;
            if (MathF.Abs(dx) < _viewSize && MathF.Abs(dz) < _viewSize)
            {
                var offset = MarkerOffset(world.PlayerPosition, member, _viewSize);
                var near = dx * dx + dz * dz < PartyLimits.NearRange * PartyLimits.NearRange;
                painter.Stretch(Parties.HudPartyArt.MapMark, new Rectangle((int)(center.X + offset.X) - 3, (int)(center.Y + offset.Y) - 3, 8, 8), null,
                    near ? Color.White : Color.Red);
            }
        }

        painter.Rotated(HudArt.MapArrow, center, ArrowRotation(world.PlayerForward));
        painter.Sprite(HudArt.MapBox, box.X, box.Y);
        if (hovered)
        {
            painter.Highlight(HudArt.MapBox, box, HoverHighlight);
        }

        if (_field is not null)
        {
            var title = new Rectangle(box.X, box.Y - TitleHeight, box.Width, TitleHeight);
            DrawTitleBar(painter, title, _field, hovered);
        }
    }

    private void DrawExpanded(HudPainter painter, HudLayout layout, HudWorldView world, IReadOnlyList<Vector3> npcs, IReadOnlyList<Vector3> party)
    {
        painter.ColorBox(new Rectangle(0, 0, layout.Width, layout.Height), 0, 0, 0, 120);
        var box = ExpandedBox(layout);
        painter.Fill(new Rectangle(box.X - 2, box.Y - 2, box.Width + 4, box.Height + 4), new Color(185, 155, 95));
        painter.ColorBox(box, 10, 10, 10, 220);

        if (_field is not null)
        {
            var map = _fieldMap is null ? null : painter.Texture(_fieldMap);
            if (map is not null)
            {
                painter.Stretch(_fieldMap, box);
            }

            var width = (world.MapRectangle.Right - world.MapRectangle.Left) / GameUnits.FixedScale;
            var height = (world.MapRectangle.Bottom - world.MapRectangle.Top) / GameUnits.FixedScale;
            if (width > 0 && height > 0)
            {
                Vector2 ToScreen(Vector3 pos)
                {
                    var mp = MapPoint(world.MapRectangle, pos);
                    var u = Math.Clamp(mp.X / width, 0f, 1f);
                    var v = Math.Clamp(mp.Y / height, 0f, 1f);
                    return new Vector2(box.X + u * box.Width, box.Y + v * box.Height);
                }

                for (var index = 0; index < npcs.Count; index++)
                {
                    var p = ToScreen(npcs[index]);
                    painter.Sprite(HudArt.MapNpc, (int)p.X - 3, (int)p.Y - 3);
                }

                for (var index = 0; index < party.Count; index++)
                {
                    var member = party[index];
                    var dx = member.X - world.PlayerPosition.X;
                    var dz = member.Z - world.PlayerPosition.Z;
                    var near = dx * dx + dz * dz < PartyLimits.NearRange * PartyLimits.NearRange;
                    var p = ToScreen(member);
                    painter.Stretch(Parties.HudPartyArt.MapMark, new Rectangle((int)p.X - 4, (int)p.Y - 4, 8, 8), null,
                        near ? Color.White : Color.Red);
                }

                painter.Rotated(HudArt.MapArrow, ToScreen(world.PlayerPosition), ArrowRotation(world.PlayerForward));
            }

            var titleWidth = Math.Min(box.Width, 180);
            var title = new Rectangle(box.X + (box.Width - titleWidth) / 2, box.Y - TitleHeight - 2, titleWidth, TitleHeight + 2);
            DrawTitleBar(painter, title, _field, false);
        }
    }

    private void DrawMap(HudPainter painter, Rectangle box, string path, PristonIntRectangle rectangle, Vector3 player)
    {
        var map = painter.Texture(path);
        if (map is null || !MapRegion(rectangle, player, _viewSize, out var source, out var destination))
        {
            return;
        }

        var from = new Rectangle((int)(source.X * map.Width), (int)(source.Y * map.Height),
            Math.Max(1, (int)(source.Z * map.Width)), Math.Max(1, (int)(source.W * map.Height)));
        var to = new Rectangle(box.X + 1 + (int)destination.X, box.Y + 1 + (int)destination.Y, (int)destination.Z, (int)destination.W);
        painter.Stretch(path, to, from);
    }

    private static void Request(HudSprites sprites, string path)
    {
        if (path is not null)
        {
            sprites.Request(path);
        }
    }

    private static void ReleaseUnless(HudSprites sprites, string path, string keep, string keepToo)
    {
        if (path is not null && !string.Equals(path, keep, StringComparison.OrdinalIgnoreCase) && !string.Equals(path, keepToo, StringComparison.OrdinalIgnoreCase))
        {
            sprites.Release(path);
        }
    }
}
