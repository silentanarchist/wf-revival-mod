// Adds the tester builds' hook watch to a built mod DLL (claude/hook-audit-2026-12-21.md, step 1).
//
// usage: hook-watch <WFRevival.dll or WFRevival.Android.dll> <folder with the reference libraries>...
// The file is rewritten in place (only when everything worked). The folders are the build's RefsDir ones: writing the
// file back needs to look up Harmony's and the game's types that the mod's attributes name.
//
// At the start of every Harmony patch method of the mod (Prefix / Postfix / Finalizer in a class that carries
// [HarmonyPatch], or a method marked [HarmonyPrefix] / [HarmonyPostfix] / [HarmonyFinalizer]) it puts
//     HookCount.Hit("<Class>.<Method>");
// so the tester build can log which of its hooks have run. Nothing else in the file changes, and nothing is patched
// a second time at run time (0.15.47.2 did that with a second Harmony prefix and crashed in the .NET runtime at start).
// Main builds are not passed through this tool: in them HookCount.Hit is never called.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

static class Program
{
    static bool Has(ICustomAttributeProvider p, params string[] names) =>
        p.HasCustomAttributes && p.CustomAttributes.Any(a => names.Contains(a.AttributeType.Name));

    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("usage: hook-watch <mod dll> <reference folder>..."); return 2; }
        var resolver = new DefaultAssemblyResolver();
        foreach (string dir in args.Skip(1))
            foreach (string d in new[] { dir }.Concat(System.IO.Directory.GetDirectories(dir, "*", System.IO.SearchOption.AllDirectories)))
                resolver.AddSearchDirectory(d);
        var bytes = System.IO.File.ReadAllBytes(args[0]);
        // deferred reading: the attribute data is copied as it is, without needing Harmony or the game's files
        var module = ModuleDefinition.ReadModule(new System.IO.MemoryStream(bytes), new ReaderParameters { ReadingMode = ReadingMode.Deferred, AssemblyResolver = resolver,
            ReadSymbols = true, SymbolReaderProvider = new EmbeddedPortablePdbReaderProvider() });
        var counter = module.Types.FirstOrDefault(t => t.FullName == "WarpforgeRevival.HookCount");
        var hit = counter?.Methods.FirstOrDefault(m => m.Name == "Hit" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.String");
        if (hit == null) { Console.Error.WriteLine("this build has no HookCount.Hit(string)"); return 1; }
        var woven = counter.Fields.FirstOrDefault(f => f.Name == "Woven");
        int done = 0, classes = 0;
        foreach (var type in module.GetTypes())
        {
            if (type == counter) continue;
            bool patchClass = Has(type, "HarmonyPatch", "HarmonyPatchAttribute");
            int before = done;
            foreach (var m in type.Methods)
            {
                if (!m.HasBody || !m.IsStatic) continue;
                bool named = patchClass && (m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer");
                bool marked = Has(m, "HarmonyPrefix", "HarmonyPostfix", "HarmonyFinalizer");
                if (!named && !marked) continue;
                if (m.Body.Instructions.Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference r && r.Name == "Hit" && r.DeclaringType.Name == "HookCount"))
                { Console.Error.WriteLine("already woven: " + type.FullName); return 1; }
                string name = type.FullName.Replace("WarpforgeRevival.", "").Replace('/', '+') + "." + m.Name;
                m.Body.SimplifyMacros();
                var il = m.Body.GetILProcessor();
                var first = m.Body.Instructions[0];
                il.InsertBefore(first, il.Create(OpCodes.Ldstr, name));
                il.InsertBefore(first, il.Create(OpCodes.Call, hit));
                m.Body.OptimizeMacros();
                done++;
            }
            if (done > before) classes++;
        }
        if (woven != null && woven.HasConstant) { Console.Error.WriteLine("HookCount.Woven must not be a constant"); return 1; }
        // HookCount.Woven = <count>: set in the class's static constructor by the build of HookCount itself is not possible,
        // so the count is written into the field's initial value through the static constructor's first instructions.
        var cctor = counter.Methods.FirstOrDefault(m => m.IsConstructor && m.IsStatic);
        if (woven == null || cctor == null) { Console.Error.WriteLine("HookCount.Woven or its static constructor is missing"); return 1; }
        {
            cctor.Body.SimplifyMacros();
            var il = cctor.Body.GetILProcessor();
            var last = cctor.Body.Instructions.Last(i => i.OpCode == OpCodes.Ret);
            il.InsertBefore(last, il.Create(OpCodes.Ldc_I4, done));
            il.InsertBefore(last, il.Create(OpCodes.Stsfld, woven));
            cctor.Body.OptimizeMacros();
        }
        // written beside the file first, and put in its place only when the writing worked;
        // the build keeps its line numbers inside the file (for the stack traces in logs): written back the same way
        string temp = args[0] + ".watch-tmp";
        try
        {
            module.Write(temp, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new EmbeddedPortablePdbWriterProvider() });
            System.IO.File.Copy(temp, args[0], true);
        }
        finally { try { System.IO.File.Delete(temp); } catch { } }
        Console.WriteLine($"hook watch added to {done} patch method(s) in {classes} class(es): {System.IO.Path.GetFileName(args[0])}");
        return 0;
    }
}
