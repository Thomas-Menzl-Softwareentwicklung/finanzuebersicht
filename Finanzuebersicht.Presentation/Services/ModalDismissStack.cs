namespace Finanzuebersicht.Presentation.Services;

/// <summary>
/// Escape (Mac menu "Close") handlers of stacked modal sheets. The topmost registration wins;
/// disposing a registration removes only that one, so a covered sheet that settles first
/// does not clear the handler of the sheet above it.
/// </summary>
public sealed class ModalDismissStack
{
    private readonly object _gate = new();
    private readonly List<Entry> _entries = [];

    public Func<Task>? Current
    {
        get
        {
            lock (_gate)
                return _entries.Count == 0 ? null : _entries[^1].Handler;
        }
    }

    public IDisposable Push(Func<Task> handler)
    {
        var entry = new Entry(handler, this);
        lock (_gate)
            _entries.Add(entry);
        return entry;
    }

    private void Remove(Entry entry)
    {
        lock (_gate)
            _entries.Remove(entry);
    }

    private sealed class Entry(Func<Task> handler, ModalDismissStack owner) : IDisposable
    {
        public Func<Task> Handler { get; } = handler;

        public void Dispose() => owner.Remove(this);
    }
}
