using System;

namespace AstraBricks
{
    /// <summary>
    /// String.Format with a safety net: the patterns come from the config asset, and one stray brace in
    /// the inspector must not throw from a per-frame loop. A broken pattern falls back to the built-in
    /// one, so the number still shows.
    /// </summary>
    public static class SafeFormat
    {
        public static string Format(string pattern, string fallback, params object[] args)
        {
            if (!string.IsNullOrEmpty(pattern))
            {
                try { return string.Format(pattern, args); }
                catch (FormatException) { }
            }

            if (string.IsNullOrEmpty(fallback))
                return args != null && args.Length > 0 ? Convert.ToString(args[0]) : string.Empty;

            try { return string.Format(fallback, args); }
            catch (FormatException) { return string.Empty; }
        }
    }
}
