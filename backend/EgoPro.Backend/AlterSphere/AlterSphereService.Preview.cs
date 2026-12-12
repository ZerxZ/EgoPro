namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
	// =========================================================================
	// 2. Dry-Run Hover Chain Preview (Zero Side-Effects for 2D Grid UI)
	// =========================================================================

	public AlterSphereHoverPreview PreviewOperation(string? handInstanceId, int? fromX, int? fromY, int targetX, int targetY)
	{
		lock (_sync)
		{
			if (!IsInBoundsLocked(targetX, targetY))
				return InvalidPreview(targetX, targetY, _content.UiText("field.action.preview_operation"));

			AlterSphereSaveData clone = _state.Clone();
			AlterSpherePlacedTile? targetTile = clone.PlacedTiles.FirstOrDefault(t => t.X == targetX && t.Y == targetY);

			string opLabel;
			bool wouldSwap = false;
			bool wouldOverwrite = false;
			bool wouldWarnPending = false;
			bool dailyBonusAvailable = false;

			if (!string.IsNullOrWhiteSpace(handInstanceId))
			{
				int idx = clone.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
				if (idx < 0)
					return InvalidPreview(targetX, targetY, _content.UiText("field.action.preview_operation.2"));

				AlterSphereTileCardInstance card = clone.HandCards[idx];
				dailyBonusAvailable = !clone.SameDayClaimedInstanceIds.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase);

				if (targetTile is not null)
				{
					if (targetTile.IsLocked)
						return InvalidPreview(targetX, targetY, _content.FormatText("field.action.preview_operation.3", ("format_lock_reason", FormatLockReason(targetTile.LockReason))));
					wouldOverwrite = true;
					wouldWarnPending = targetTile.PendingYieldDp > 0 || targetTile.PendingYieldRep > 0;
					clone.PlacedTiles.Remove(targetTile);
					clone.HandCards.Add(new AlterSphereTileCardInstance
					{
						InstanceId = targetTile.InstanceId,
						TileDefId = targetTile.TileDefId,
						Level = targetTile.Level,
						Progress = targetTile.Progress,
						IsDimensionalMerged = targetTile.IsDimensionalMerged,
					});
					opLabel = _content.FormatText("field.action.preview_operation.4", ("get_tile_name_locked", GetTileNameLocked(targetTile.TileDefId)));
				}
				else
				{
					opLabel = _content.FormatText("field.action.preview_operation.5", ("get_tile_name_locked", GetTileNameLocked(card.TileDefId)));
				}

				clone.HandCards.RemoveAt(idx);
				clone.PlacedTiles.Add(new AlterSpherePlacedTile
				{
					InstanceId = card.InstanceId,
					TileDefId = card.TileDefId,
					X = targetX,
					Y = targetY,
					Level = card.Level,
					Progress = card.Progress,
					IsDimensionalMerged = card.IsDimensionalMerged,
				});
			}
			else if (fromX.HasValue && fromY.HasValue)
			{
				if (fromX.Value == targetX && fromY.Value == targetY)
					return InvalidPreview(targetX, targetY, _content.UiText("field.action.preview_operation.6"));

				AlterSpherePlacedTile? src = clone.PlacedTiles.FirstOrDefault(t => t.X == fromX.Value && t.Y == fromY.Value);
				if (src is null)
					return InvalidPreview(targetX, targetY, _content.UiText("field.action.preview_operation.7"));
				if (src.IsLocked)
					return InvalidPreview(targetX, targetY, _content.FormatText("field.action.preview_operation.8", ("format_lock_reason", FormatLockReason(src.LockReason))));
				if (targetTile is not null && targetTile.IsLocked)
					return InvalidPreview(targetX, targetY, _content.FormatText("field.action.preview_operation.3", ("format_lock_reason", FormatLockReason(targetTile.LockReason))));

				if (targetTile is null)
				{
					src.X = targetX;
					src.Y = targetY;
					opLabel = _content.FormatText("field.action.preview_operation.9", ("get_tile_name_locked", GetTileNameLocked(src.TileDefId)));
				}
				else
				{
					wouldSwap = true;
					src.X = targetX;
					src.Y = targetY;
					targetTile.X = fromX.Value;
					targetTile.Y = fromY.Value;
					opLabel = _content.FormatText("field.action.preview_operation.10", ("get_tile_name_locked", GetTileNameLocked(src.TileDefId)), ("get_tile_name_locked2", GetTileNameLocked(targetTile.TileDefId)));
				}
			}
			else
			{
				return InvalidPreview(targetX, targetY, _content.UiText("field.action.preview_operation.11"));
			}

			AlterSphereSnapshot previewSnap = AlterSphereRecalcEngine.Recalculate(
				clone,
				_catalog,
				_revision,
				"",
				previousSnapshot: _snapshot);

			AlterSphereCellSnapshot? predCell = previewSnap.Cells.FirstOrDefault(c => c.X == targetX && c.Y == targetY);
			var gainedNames = previewSnap.LastDiff.GainedReactionIds
				.Select(id => previewSnap.ActiveReactions.FirstOrDefault(r => string.Equals(r.ReactionId, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id)
				.ToList();
			var lostNames = previewSnap.LastDiff.LostReactionIds
				.Select(id => _snapshot.ActiveReactions.FirstOrDefault(r => string.Equals(r.ReactionId, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id)
				.ToList();
			var attractedNames = predCell?.AttractedCharacters.Select(static c => c.DisplayName).ToList() ?? [];

			var lines = new List<string>(previewSnap.LastDiff.SummaryLines);
			if (wouldWarnPending)
				lines.Add(_content.UiText("field.action.preview_operation.12"));
			if (dailyBonusAvailable)
				lines.Add(_content.FormatText("field.action.preview_operation.13", ("daily_dp", Economy.DailyDp)));

			return new AlterSphereHoverPreview(
				IsValid: true,
				OperationLabel: opLabel,
				BlockedReason: "",
				TargetX: targetX,
				TargetY: targetY,
				WouldSwap: wouldSwap,
				WouldOverwrite: wouldOverwrite,
				WouldWarnPendingYield: wouldWarnPending,
				DailyPlacementBonusAvailable: dailyBonusAvailable,
				PredictedTargetResonance: predCell?.ResonanceTier ?? AlterSphereResonanceTier.None,
				GainedReactionNames: gainedNames,
				LostReactionNames: lostNames,
				PredictedAttractedNames: attractedNames,
				ProsperityDelta: previewSnap.LastDiff.TotalProsperityDelta,
				ProjectedDpDelta: previewSnap.LastDiff.TotalProjectedDpDelta,
				ProjectedRepDelta: previewSnap.LastDiff.TotalProjectedRepDelta,
				PreviewLines: lines);
		}
	}

	private static AlterSphereHoverPreview InvalidPreview(int x, int y, string reason) => new(
		IsValid: false,
		OperationLabel: "",
		BlockedReason: reason,
		TargetX: x,
		TargetY: y,
		WouldSwap: false,
		WouldOverwrite: false,
		WouldWarnPendingYield: false,
		DailyPlacementBonusAvailable: false,
		PredictedTargetResonance: AlterSphereResonanceTier.None,
		GainedReactionNames: [],
		LostReactionNames: [],
		PredictedAttractedNames: [],
		ProsperityDelta: 0,
		ProjectedDpDelta: 0,
		ProjectedRepDelta: 0,
		PreviewLines: []);
}
