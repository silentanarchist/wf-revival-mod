using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace WarpforgeRevival
{
    /// <summary>
    /// Tester builds only (0.15.47.2, claude/hook-audit-2026-12-21.md): notes which hooked game methods have run at least
    /// once, and writes the ones that have not into the log when a bug report is opened and when the game closes.
    ///
    /// Why: a hook on a method the game never calls, or one the compiler folded into its callers (differently on PC and
    /// Android), installs without an error and then does nothing. In 0.15.41 the chat translation hook was such a hook on
    /// PC. The mechanical check of the game files can only say "no direct call found"; this says what really happens in
    /// play, on both platforms, so dead hooks can be removed or moved on evidence.
    ///
    /// How: after the mod's hook classes are applied, every game method they patched gets one more prefix, the same for
    /// all, that records the method (one hash-set look-up per call). Main builds (three-part version) install nothing.
    /// A method not listed has run; a method listed has not run YET in this session - a match-only hook stays listed in
    /// a session without a match, so the lists are read across several testers' reports.
    /// </summary>
    internal static class HookCount
    {
        private static readonly HashSet<MethodBase> fired = new HashSet<MethodBase>();
        private static readonly List<MethodBase> watched = new List<MethodBase>();
        private static readonly object gate = new object();
        private static int lastReported = -1;

        /// <summary>A tester build has a fourth version number (0.15.47.2); a main build has three.</summary>
        internal static bool TesterBuild
        {
            get
            {
                string v = RevivalMod.Version; int dash = v.IndexOf('-');
                if (dash > 0) v = v.Substring(0, dash);
                return v.Split('.').Length >= 4;
            }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (!TesterBuild) return;
            try
            {
                var hit = new HarmonyMethod(AccessTools.Method(typeof(HookCount), nameof(Hit))) { priority = Priority.First };
                int failed = 0;
                foreach (var original in new List<MethodBase>(harmony.GetPatchedMethods()))
                {
                    try { harmony.Patch(original, prefix: hit); watched.Add(original); }
                    catch { failed++; }
                }
                RevivalMod.Log.Msg($"[hooks] tester build: watching {watched.Count} hooked game method(s) for whether they run" + (failed > 0 ? $" ({failed} could not be watched)" : ""));
            }
            catch (Exception e) { RevivalMod.Log.Warning("[hooks] could not set up the hook watch: " + e.Message); }
        }

        private static void Hit(MethodBase __originalMethod)
        {
            if (__originalMethod == null) return;
            lock (gate) fired.Add(__originalMethod);
        }

        /// <summary>Writes the hooked methods that have not run in this session to the log (only when the list changed).</summary>
        internal static void Report(string when)
        {
            if (watched.Count == 0) return;
            try
            {
                var idle = new List<string>();
                lock (gate)
                {
                    if (fired.Count == lastReported) return;
                    lastReported = fired.Count;
                    foreach (var m in watched) if (!fired.Contains(m)) idle.Add((m.DeclaringType?.Name ?? "?") + "." + m.Name);
                }
                idle.Sort(StringComparer.Ordinal);
                RevivalMod.Log.Msg($"[hooks] {when}: {watched.Count - idle.Count} of {watched.Count} hooked game methods have run in this session; {idle.Count} have not yet:");
                var line = new StringBuilder();
                foreach (string name in idle)
                {
                    if (line.Length + name.Length > 180) { RevivalMod.Log.Msg("[hooks]   " + line); line.Clear(); }
                    if (line.Length > 0) line.Append(", ");
                    line.Append(name);
                }
                if (line.Length > 0) RevivalMod.Log.Msg("[hooks]   " + line);
            }
            catch (Exception e) { RevivalMod.Log.Warning("[hooks] " + e.Message); }
        }
    }
}
