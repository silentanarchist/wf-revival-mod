using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace WarpforgeRevival
{
    /// <summary>
    /// Tester builds only (0.15.47.4, claude/hook-audit-2026-12-21.md): notes which of the mod's hooks have run at least
    /// once, and writes the ones that have not into the log when a bug report is opened, every 5 minutes when the list
    /// changed, and as the game closes.
    ///
    /// Why: a hook on a method the game never calls, or one the compiler folded into its callers (differently on PC and
    /// Android), installs without an error and then does nothing. In 0.15.41 the chat translation hook was such a hook on
    /// PC. The check of the game files can only say "no direct call found"; this says what really happens in play, on
    /// both platforms, so dead hooks can be removed or moved on evidence.
    ///
    /// How: nothing is patched for it. After a tester build is compiled, the build tool tools/hook-watch adds one call,
    /// Hit("Class.Method"), at the start of each of the mod's own patch methods, and sets <see cref="Woven"/> to how many
    /// it added. Main builds are not passed through that tool, so in them Hit is never called and Report does nothing.
    /// (0.15.47.2 did this with a second Harmony prefix on every hooked game method instead; that crashed inside the
    /// .NET runtime two seconds after the hooks were applied, on every start.)
    /// A hook not listed has run; a hook listed has not run YET in this session - a match-only hook stays listed in a
    /// session without a match, so the lists are read across several testers' reports.
    /// </summary>
    internal static class HookCount
    {
        /// <summary>How many patch methods the build tool added the call to; 0 in a build that did not go through it.</summary>
        internal static int Woven = 0;

        // The names are string constants of the mod's own code, so the same object every time: looked up by reference.
        private static readonly HashSet<string> fired = new HashSet<string>(ReferenceEqualityComparer.Instance);
        private static readonly object gate = new object();
        private static List<KeyValuePair<string, string>> all;      // patch method name -> what it hooks, for the report
        private static int lastReported = -1;

        /// <summary>Called at the start of every patch method in a tester build (added by tools/hook-watch).</summary>
        internal static void Hit(string name)
        {
            if (fired.Contains(name)) return;        // the usual case: one look-up, no lock
            lock (gate) fired.Add(name);
        }

        /// <summary>Writes the hooks that have not run in this session to the log (only when the list changed).</summary>
        internal static void Report(string when)
        {
            if (Woven <= 0) return;
            try
            {
                var ran = new HashSet<string>(StringComparer.Ordinal);
                lock (gate)
                {
                    if (fired.Count == lastReported) return;
                    lastReported = fired.Count;
                    foreach (string s in fired) ran.Add(s);
                }
                if (all == null) all = Everything();
                var idle = new List<string>();
                foreach (var hook in all) if (!ran.Contains(hook.Key)) idle.Add(hook.Key + " (" + hook.Value + ")");
                idle.Sort(StringComparer.Ordinal);
                RevivalMod.Log.Msg($"[hooks] {when}: {all.Count - idle.Count} of {all.Count} hooks have run in this session; {idle.Count} have not yet:");
                var line = new StringBuilder();
                foreach (string name in idle)
                {
                    if (line.Length > 0 && line.Length + name.Length > 200) { RevivalMod.Log.Msg("[hooks]   " + line); line.Clear(); }
                    if (line.Length > 0) line.Append("; ");
                    line.Append(name);
                }
                if (line.Length > 0) RevivalMod.Log.Msg("[hooks]   " + line);
            }
            catch (Exception e) { RevivalMod.Log.Warning("[hooks] " + e.Message); }
        }

        /// <summary>Every patch method of the mod, named as the build tool names it, with the game method(s) it hooks.</summary>
        private static List<KeyValuePair<string, string>> Everything()
        {
            var list = new List<KeyValuePair<string, string>>();
            const BindingFlags statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(HookCount).Assembly))
            {
                if (type == typeof(HookCount)) continue;
                bool patchClass = type.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0;
                string targets = null;
                foreach (var m in type.GetMethods(statics))
                {
                    bool named = patchClass && (m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer");
                    bool marked = m.GetCustomAttributes(typeof(HarmonyPrefix), false).Length > 0 || m.GetCustomAttributes(typeof(HarmonyPostfix), false).Length > 0
                               || m.GetCustomAttributes(typeof(HarmonyFinalizer), false).Length > 0;
                    if (!named && !marked) continue;
                    if (m.GetMethodBody() == null) continue;
                    if (targets == null)
                    {
                        var names = new List<string>();
                        foreach (var o in SafePatch.Originals(type)) names.Add((o.DeclaringType?.Name ?? "?") + "." + o.Name);
                        targets = names.Count > 0 ? string.Join(", ", names) : "hooked by hand";
                    }
                    string name = (type.FullName ?? type.Name).Replace("WarpforgeRevival.", "") + "." + m.Name;
                    list.Add(new KeyValuePair<string, string>(name, targets));
                }
            }
            return list;
        }
    }
}
