using System.Runtime.InteropServices;

namespace EgoPro.Backend;

public sealed partial class DeckEditSession
{
	// Undo、Redo 及相反操作都可能回到上次写盘的内容，不能用「操作过」替代「有未保存修改」。
	private Snapshot _saved;
	internal void MarkSaved() => _saved = CaptureSnapshot();

	public bool IsDirty =>
		!CollectionsMarshal.AsSpan(Main).SequenceEqual(_saved.Main) ||
		!CollectionsMarshal.AsSpan(Extra).SequenceEqual(_saved.Extra) ||
		!CollectionsMarshal.AsSpan(Side).SequenceEqual(_saved.Side) ||
		!Metadata.SameAppearanceAs(_saved.Metadata);

	private const int MaxUndoSteps = 64;
	private readonly record struct Snapshot(int[] Main, int[] Extra, int[] Side, DeckExtendedMetadata Metadata);
	private readonly List<Snapshot> _undoStack = [];
	private readonly List<Snapshot> _redoStack = [];

	public bool CanUndo => _undoStack.Count > 0;
	public bool CanRedo => _redoStack.Count > 0;
	public int UndoCount => _undoStack.Count;
	public int RedoCount => _redoStack.Count;

	public bool Undo()
	{
		if (_undoStack.Count == 0)
			return false;

		_redoStack.Add(CaptureSnapshot());
		Snapshot prev = _undoStack[^1];
		_undoStack.RemoveAt(_undoStack.Count - 1);
		RestoreSnapshot(prev);
		return true;
	}

	public bool Redo()
	{
		if (_redoStack.Count == 0)
			return false;

		_undoStack.Add(CaptureSnapshot());
		Snapshot next = _redoStack[^1];
		_redoStack.RemoveAt(_redoStack.Count - 1);
		RestoreSnapshot(next);
		return true;
	}

	private void PushUndoSnapshot()
	{
		_undoStack.Add(CaptureSnapshot());
		if (_undoStack.Count > MaxUndoSteps)
			_undoStack.RemoveAt(0);
		_redoStack.Clear();
	}

	private Snapshot CaptureSnapshot() => new([.. Main], [.. Extra], [.. Side],
		Metadata with { PickupCodes = [.. Metadata.PickupCodes] });

	private void RestoreSnapshot(Snapshot s)
	{
		Main.Clear();
		Main.AddRange(s.Main);
		Extra.Clear();
		Extra.AddRange(s.Extra);
		Side.Clear();
		Side.AddRange(s.Side);
		Metadata = s.Metadata;
	}
}
