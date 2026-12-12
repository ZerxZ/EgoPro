using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>同一张桌面牌盘始终为主、额外、副保留 4 + 1 + 1 行，三处卡面等高。</summary>
internal readonly record struct DeckGridLayout(float Header, float RowHeight, float RowGap, bool Dense)
{
	private const float Frame = 14f; // 区内上下各 5，标题间隔 4
	public float Height(int rows) => (Dense ? 10f : Frame) + Header + GridHeight(rows);
	public float GridHeight(int rows) => RowHeight * rows + RowGap * (rows - 1);

	public static DeckGridLayout Fit(EgoUi ui, float availableHeight, bool dense = false)
	{
		float header = dense ? 0f : MathF.Max(26f, ui.MeasureText("M", 14f, bold: true).Y + 4f);
		float cells = MathF.Max(6f, availableHeight - 3f * ((dense ? 10f : Frame) + header));
		float gap = Math.Clamp(cells * 0.012f, 2f, 9f);
		float rowHeight = MathF.Max(1f, (cells - gap * 3f) / 6f);
		return new DeckGridLayout(header, rowHeight, gap, dense);
	}

	public (int Columns, float CardWidth, float CardHeight, float Step) Arrange(int count, int rows, float width)
	{
		// 40 张十列、41 张十一列、60 张十五列。压叠时仍保留完整的末张和相同的行基线。
		int columns = Math.Max(10, (count + rows - 1) / rows);
		if (Dense)
		{
			// 横屏手机将单元格整个作为点击目标，卡图居中裁切，禁限标识仍完整显示。
			float pitch = (width + 4f) / columns;
			return (columns, Math.Max(1f, pitch - 4f), RowHeight, pitch);
		}
		float cardWidth = MathF.Min(RowHeight / 1.44f, MathF.Max(1f, (width - 9f * 4f) / 10f));
		return (columns, cardWidth, cardWidth * 1.44f, (width - cardWidth) / (columns - 1));
	}
}
