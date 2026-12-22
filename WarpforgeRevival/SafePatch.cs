using System;
using System.Reflection;
using HarmonyLib;

namespace WarpforgeRevival
{
    /// <summary>
    /// Applies the mod's [HarmonyPatch] hooks one class at a time, each inside its own try (0.13.31).
    /// Harmony's own PatchAll stops at the first hook that cannot be applied, and every hook after it is
    /// then left out too: in 0.13.29 one such hook left the mod's sign-in redirection unapplied and every
    /// game stopped before signing in. Here a hook that fails is logged and skipped, and the rest are applied
    /// as usual. Used on PC and Android (MelonLoader's automatic PatchAll is switched off for both).
    ///
    /// Android (0.13.53): the loader's hook copies the first 16 bytes of the game's code for the method; when those
    /// cross a 4 KB memory page it crashes the app at start-up (0.13.52's hook on WindowTabBase.TryOpenTab, which
    /// starts 8 bytes before a page end, crashed the Galaxy Tab S7 and the Pixel 8 Pro; none of the 220 hooks that
    /// worked crosses a page). Such a hook is now skipped with an error naming it, instead of being installed.
    ///
    /// Both platforms (0.15.47.2, claude/hook-audit-2026-12-21.md): a hook on a game method that takes a Nullable or
    /// another generic / non-plain struct BY VALUE IN A REGISTER is refused. The interop layer stands for such a struct
    /// with a class (it derives from Il2CppSystem.ValueType), so its hook stub reads the argument as a pointer, while
    /// the game passes a small struct as the value itself: 0.15.40 to 0.15.46 crashed in the .NET runtime on every call
    /// of RankedDeckSelector.ChangeDeck(CardDeck, Nullable&lt;CardArmy&gt;) for that reason. Hook a caller instead.
    /// (Bigger structs are passed as a pointer and are fine.)
    /// </summary>
    internal static class SafePatch
    {
        internal static void All(HarmonyLib.Harmony harmony, Assembly assembly)
        {
            int applied = 0, failed = 0;
            foreach (var type in AccessTools.GetTypesFromAssembly(assembly))
            {
                try
                {
                    string misread = MisreadArgument(type);
                    if (misread != null)
                    {
                        failed++;
                        RevivalMod.Log.Error($"[startup] the hook {type.FullName} is left out: {misread}, which a hook cannot read (it would crash the game when the method is called)");
                        continue;
                    }
#if ANDROID_PORT
                    string unsafeTarget = CrossesPage(type);
                    if (unsafeTarget != null)
                    {
                        failed++;
                        RevivalMod.Log.Error($"[startup] the hook {type.FullName} is left out: {unsafeTarget} starts too close to the end of a memory page for the Android loader to hook it");
                        continue;
                    }
#endif
                    var done = harmony.CreateClassProcessor(type).Patch();
                    if (done != null && done.Count > 0) applied++;
                }
                catch (Exception e)
                {
                    failed++;
                    var inner = e;
                    while (inner.InnerException != null) inner = inner.InnerException;
                    RevivalMod.Log.Error($"[startup] the hook {type.FullName} could not be applied and is left out: {inner.GetType().Name}: {inner.Message}");
                }
            }
            RevivalMod.Log.Msg($"[startup] {applied} hook class(es) applied" + (failed > 0 ? $", {failed} left out (see the errors above)" : ""));
            if (HookCount.Woven > 0) RevivalMod.Log.Msg($"[hooks] tester build: {HookCount.Woven} hooks are watched for whether they run");
        }

        /// <summary>The game methods a hook class is for: from its [HarmonyPatch] attributes, or its TargetMethod(s).</summary>
        internal static System.Collections.Generic.List<MethodBase> Originals(Type type)
        {
            var found = new System.Collections.Generic.List<MethodBase>();
            try
            {
                var parts = HarmonyMethodExtensions.GetFromType(type);
                if (parts == null || parts.Count == 0) return found;
                var info = HarmonyMethod.Merge(parts);
                if (info.declaringType != null)
                {
                    MethodBase m = null;
                    try
                    {
                        switch (info.methodType ?? MethodType.Normal)
                        {
                            case MethodType.Getter: m = AccessTools.PropertyGetter(info.declaringType, info.methodName); break;
                            case MethodType.Setter: m = AccessTools.PropertySetter(info.declaringType, info.methodName); break;
                            case MethodType.Constructor: m = AccessTools.Constructor(info.declaringType, info.argumentTypes); break;
                            default: if (!string.IsNullOrEmpty(info.methodName)) m = AccessTools.Method(info.declaringType, info.methodName, info.argumentTypes); break;
                        }
                    }
                    catch { }       // several overloads and no argument types: Harmony reports that itself when patching
                    if (m != null) found.Add(m);
                }
                const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                var many = type.GetMethod("TargetMethods", any);
                if (many != null && many.GetParameters().Length == 0 && many.Invoke(null, null) is System.Collections.IEnumerable list)
                    foreach (var o in list) if (o is MethodBase mb) found.Add(mb);
                var one = type.GetMethod("TargetMethod", any);
                if (one != null && one.GetParameters().Length == 0 && one.Invoke(null, null) is MethodBase single) found.Add(single);
            }
            catch { }
            return found;
        }

        /// <summary>
        /// "Type.Method takes a Nullable&lt;X&gt; by value" when a hooked game method has an argument the hook stub misreads
        /// (see the class summary); null when every argument is fine.
        /// </summary>
        private static string MisreadArgument(Type type)
        {
            foreach (var m in Originals(type))
            {
                try
                {
                    foreach (var p in m.GetParameters())
                    {
                        var t = p.ParameterType;
                        if (t.IsByRef || t.IsValueType) continue;            // by reference, or a plain struct the stub copies as it is
                        if (!typeof(Il2CppSystem.ValueType).IsAssignableFrom(t)) continue;
                        // A struct too big for a register is handed over as a pointer to a copy, which the stub does read
                        // correctly (BattleAction, PhotonMessageInfo: hooked without trouble since 0.13). The crash is with
                        // the small ones that travel in registers: up to 8 bytes on PC, up to 16 on Android (ARM64).
                        int size = NativeSize(t);
                        bool small = size > 0 ? size <= RegisterBytes
                                              : t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Il2CppSystem.Nullable<>);   // size unknown: a Nullable is small
                        if (small)
                            return $"{m.DeclaringType?.Name}.{m.Name} takes a {Describe(t)} by value ({(size > 0 ? size + " bytes, " : "")}passed in a register)";
                    }
                }
                catch { }
            }
            return null;
        }

#if ANDROID_PORT
        private const int RegisterBytes = 16;
#else
        private const int RegisterBytes = 8;
#endif

        /// <summary>The size in bytes of a game struct as the game passes it, or 0 when it cannot be read.</summary>
        private static int NativeSize(Type t)
        {
            try
            {
                IntPtr klass = Il2CppInterop.Runtime.Il2CppClassPointerStore.GetNativeClassPointer(t);
                if (klass == IntPtr.Zero) return 0;
                uint align = 0;
                return Il2CppInterop.Runtime.IL2CPP.il2cpp_class_value_size(klass, ref align);
            }
            catch { return 0; }
        }

        private static string Describe(Type t)
        {
            if (!t.IsGenericType) return t.Name;
            string name = t.Name; int tick = name.IndexOf('`'); if (tick > 0) name = name.Substring(0, tick);
            return name + "<" + string.Join(", ", Array.ConvertAll(t.GetGenericArguments(), a => a.Name)) + ">";
        }

#if ANDROID_PORT
        /// <summary>The hooked game method, when its code's first 16 bytes cross a 4 KB page; null when safe or unknown.</summary>
        private static unsafe string CrossesPage(Type type)
        {
            try
            {
                var parts = HarmonyMethodExtensions.GetFromType(type);
                if (parts == null || parts.Count == 0) return null;
                var info = HarmonyMethod.Merge(parts);
                if (info.declaringType == null || string.IsNullOrEmpty(info.methodName)) return null;
                var original = AccessTools.Method(info.declaringType, info.methodName, info.argumentTypes);
                if (original == null) return null;
                var field = Il2CppInterop.Common.Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(original);
                if (field == null) return null;
                var methodInfo = (IntPtr)field.GetValue(null);
                if (methodInfo == IntPtr.Zero) return null;
                long code = (*(IntPtr*)methodInfo).ToInt64();      // Il2CppMethodInfo starts with the code pointer
                if (code == 0) return null;
                return (code & 0xFFF) > 0x1000 - 16 ? $"{info.declaringType.Name}.{info.methodName} (code at page offset 0x{code & 0xFFF:X})" : null;
            }
            catch { return null; }
        }
#endif
    }
}
