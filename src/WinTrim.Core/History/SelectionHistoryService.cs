namespace WinTrim.Core.History;

/// <summary>
/// #99 Ctrl+Z / Ctrl+Y için bileşen seçimi geri alma / ileri alma yığını.
/// </summary>
public sealed class SelectionHistoryService
{
    private readonly Stack<HashSet<string>> _undo = new();
    private readonly Stack<HashSet<string>> _redo = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Snapshot(IEnumerable<string> currentSelection)
    {
        _undo.Push(new HashSet<string>(currentSelection, StringComparer.OrdinalIgnoreCase));
        _redo.Clear();
    }

    public HashSet<string>? Undo(IEnumerable<string> currentSelection)
    {
        if (_undo.Count == 0) return null;
        _redo.Push(new HashSet<string>(currentSelection, StringComparer.OrdinalIgnoreCase));
        return _undo.Pop();
    }

    public HashSet<string>? Redo(IEnumerable<string> currentSelection)
    {
        if (_redo.Count == 0) return null;
        _undo.Push(new HashSet<string>(currentSelection, StringComparer.OrdinalIgnoreCase));
        return _redo.Pop();
    }
}
