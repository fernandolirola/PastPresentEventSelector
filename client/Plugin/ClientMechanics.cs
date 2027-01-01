using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SPTushonka.Common.Http;

namespace PPES.Client;

internal static class ClientMechanics
{
    private static float _readAt = -100f;
    private static volatile string _json = "";
    private static int _fetching;

    /// <summary>
    /// Only the first read waits for the server; later refreshes run in the background so AI and hit code on the
    /// game thread never stall on a request.
    /// </summary>
    public static string Read()
    {
        var now = UnityEngine.Time.realtimeSinceStartup;
        if (now - _readAt < 30f) return _json;
        _readAt = now;
        if (_json.Length == 0) Fetch();
        else if (Interlocked.CompareExchange(ref _fetching, 1, 0) == 0)
            Task.Run(() =>
            {
                try { Fetch(); }
                finally { Interlocked.Exchange(ref _fetching, 0); }
            });
        return _json;
    }

    private static void Fetch()
    {
        try
        {
            _json = RequestHandler.GetJson("/ppes/mechanics") ?? _json;
        }
        catch
        {
            // Keep the last settings if the server is temporarily unavailable.
        }
    }

    /// <summary>A number setting from the latest values, or <paramref name="fallback"/> when the server did not send it.</summary>
    public static float Number(string key, float fallback)
    {
        var match = Regex.Match(Read(), "\"" + key + @"""\s*:\s*(-?[\d.eE+-]+)");
        return match.Success && float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }
}
