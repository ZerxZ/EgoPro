namespace EgoPro.Domain;

/// <summary>住民纪念印刷品，使用独立收录号，不进入 OCG 卡库或个人档案。</summary>
public sealed record ResidentKeepsake(
    string Edition, string Lineage, string Motif, int Element, int Stars, string Aura, int FocusX, int Period,
    string Credit, string Inscription, int Monster = 0, string FullPortrait = "");
