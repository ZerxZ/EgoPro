namespace EgoPro.Domain;

/// <summary>街坊只申请独立套房。姓名与行业是展示文字，租约和钱包都按固定 ID 关联。</summary>
public sealed record LocalApplicant(string Name, string Job, DistrictRoute Route);
