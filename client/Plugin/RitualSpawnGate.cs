using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PPES.Client;

/// <summary>
/// Holds a group's escorts until the game asks for them. Keyed by the native object's address, because the game can hand
/// over a new wrapper for the same object; the entry keeps the object alive so its address is not reused meanwhile.
/// </summary>
internal sealed class RitualSpawnGate<TPrepared> where TPrepared : class
{
    private sealed record Entry(object KeepAlive, TPrepared Prepared);

    private readonly Dictionary<IntPtr, Entry> _pending = new();

    internal bool IsReleased(IntPtr key) => _pending.ContainsKey(key);

    internal bool TryTake(IntPtr key, out TPrepared prepared)
    {
        var found = _pending.Remove(key, out var entry);
        prepared = entry?.Prepared;
        return found;
    }

    internal async Task Run(IntPtr key, object keepAlive, Func<Task<TPrepared>> prepare, Func<bool> stopped,
        Func<Task> release, Action<Exception> preparationFailed, Action<TPrepared> abandon)
    {
        TPrepared prepared = null;
        try { prepared = await prepare(); }
        catch (Exception ex) { preparationFailed(ex); }
        if (stopped())
        {
            if (prepared != null) abandon(prepared);
            return;
        }
        _pending[key] = new Entry(keepAlive, prepared);
        try { await release(); }
        catch
        {
            if (TryTake(key, out var unused) && unused != null) abandon(unused);
            throw;
        }
    }
}
