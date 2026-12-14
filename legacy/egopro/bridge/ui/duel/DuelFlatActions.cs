using EgoGui.Core;
using EgoGui.Widgets;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>2D 的牌边菜单。留在选中牌上方，空间不足时自动换列或翻到下方。</summary>
internal static class DuelFlatActions
{
	public static void Render(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb, Rect2 area)
	{
		int count = s.ContextActions.Count;
		if (count < 1) return;
		const float gap = 4f;
		float itemH = MathF.Max(44f, MathF.Ceiling(ui.MeasureText("M", 13f, bold: true).Y) + 14f);
		float w = 156f;
		foreach (var item in s.ContextActions)
			w = MathF.Max(w, ui.MeasureText(item.Verb, 13f, bold: true).X + 52f);
		int maxRows = Math.Max(1, (int)((area.Size.Y * 0.46f) / (itemH + gap)));
		int cols = (count + maxRows - 1) / maxRows;
		int rows = (count + cols - 1) / cols;
		w = MathF.Min(w, MathF.Min(258f, (area.Size.X - 12f) / cols - gap));
		float width = (w + gap) * cols - gap;
		float height = (itemH + gap) * rows - gap;
		float x = Math.Clamp(s.ContextAnchor.X - width / 2f, area.Position.X, MathF.Max(area.Position.X, area.End.X - width));
		float y = s.ContextAnchor.Y - height - 3f;
		if (y < area.Position.Y)
			y = s.ContextAnchor.Y + MathF.Min(108f, area.Size.Y * 0.13f);
		y = Math.Clamp(y, area.Position.Y, MathF.Max(area.Position.Y, area.End.Y - height));
		s.FlatActionRect = new Rect2(x, y, width, height);

		using var key = ui.Key(s.ContextPromptId);
		using var menu = ui.Row("flat_actions").Position(EgoPosition.Fixed).Inset(y, x).Size(width, height)
			.Gap(gap).ZIndex(80).CapturePointer();
		for (int col = 0; col < cols; col++)
		{
			using var columnKey = ui.Key(col);
			using var column = ui.Column("commands").Width(w).Gap(gap).Shrink(0f);
			for (int i = col * rows; i < Math.Min(count, (col + 1) * rows); i++)
			{
				var item = s.ContextActions[i];
				using var id = ui.Key(item.ActionIndex);
				CyberIcon icon = item.Kind switch
				{
					"activate" => CyberIcon.Zap,
					"attack" => CyberIcon.Swords,
					"summon" => CyberIcon.ArrowUp,
					"spsummon" or "flipsummon" or "pendulum_summon" => CyberIcon.Sparkles,
					"set" or "set_monster" or "set_spell" or "mset" or "sset" => CyberIcon.ArrowDownToLine,
					"repos" or "to_attack" or "to_defense" or "reposition" => CyberIcon.RotateCw,
					_ => CyberIcon.Gem
				};
				if (CyberPrimitives.ChamferSlashButton(ui, "action", item.Verb, w, itemH,
					primary: i == 0, danger: item.Kind == "attack", fontSize: 13f, icon: icon))
				{
					s.ContextVisible = false;
					cb.SubmitSingle(s.ContextPromptId, item.ActionIndex);
					return;
				}
			}
		}
	}
}
