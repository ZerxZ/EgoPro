using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>2D 决斗桌的画布坐标。棋盘、手牌、HUD 和悬停菜单共享同一个安全区。</summary>
internal readonly record struct DuelFlatLayout(Rect2 Inspector, Rect2 Table, Rect2 Rail)
{
	public bool Docked => Rail.Size.X > 0;
	public const float ToolbarHeight = 54f;

	public static DuelFlatLayout From(EgoUi ui)
	{
		var a = ui.Input.SafeArea;
		return Calculate(new Vector2(ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y), new Vector4(a.Left, a.Top, a.Right, a.Bottom));
	}

	public static DuelFlatLayout Calculate(Vector2 size, Vector4 safe)
	{
		float width = MathF.Max(1f, size.X - safe.X - safe.Z);
		float height = MathF.Max(1f, size.Y - safe.Y - safe.W);
		// 竖屏和极窄窗口改用详情抽屉。保留上下操作区，避免盖住手牌和牌堆。
		if (width < 1140f || height < 630f || width < height * 1.22f)
		{
			float margin = MathF.Min(104f, height * 0.14f);
			return new(default, new Rect2(safe.X, safe.Y + margin, width, height - 2f * margin), default);
		}

		float left = Math.Clamp(MathF.Round(width * 0.2025f), 286f, 372f);
		float right = Math.Clamp(MathF.Round(width * 0.16f), 220f, 300f);
		const float gap = 10f;
		return new(
			new Rect2(safe.X + gap, safe.Y + gap, left, height - 2f * gap),
			new Rect2(safe.X + left + gap * 2f, safe.Y, width - left - right - 4f * gap, height),
			new Rect2(safe.X + width - right - gap, safe.Y + gap, right, height - 2f * gap));
	}
}
