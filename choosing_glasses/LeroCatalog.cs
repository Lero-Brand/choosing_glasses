namespace choosing_glasses;

public sealed record LeroFrame(
    string Id,
    string Name,
    string Shape,
    string Material,
    string Image,
    string Accent);

public static class LeroCatalog
{
    public static IReadOnlyList<LeroFrame> OfflineFrames { get; } =
    [
        new("demo-01", "LERO линия 01", "Овальная", "Ацетат", "lero_frame_oval_local.png", "#813042"),
        new("demo-02", "LERO линия 02", "Прямоугольная", "Ацетат", "lero_frame_rect_local.png", "#332D2D"),
        new("demo-03", "LERO линия 03", "Круглая", "Металл", "lero_frame_round_local.png", "#B28A52"),
        new("demo-04", "LERO линия 04", "Кошачий глаз", "Ацетат", "lero_frame_cat_local.png", "#702238"),
        new("demo-05", "LERO линия 05", "Геометрическая", "Металл", "lero_frame_geo_local.png", "#52606D"),
        new("demo-06", "LERO линия 06", "Броулайн", "Комбинированная", "lero_frame_brow_local.png", "#795548"),
        new("demo-07", "LERO линия 07", "Авиаторы", "Металл", "lero_frame_aviator_local.png", "#777067"),
        new("demo-08", "LERO линия 08", "Мягкий квадрат", "Ацетат", "lero_frame_square_local.png", "#2E5552")
    ];
}
