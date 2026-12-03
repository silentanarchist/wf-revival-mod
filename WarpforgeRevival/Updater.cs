using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
#if !ANDROID_PORT
using System.Diagnostics;
#endif

namespace WarpforgeRevival
{
    /// <summary>
    /// Keeps the mod itself up to date from the revival server (GET /api/v1/mod/manifest; on Android with
    /// ?platform=android). One updater for both platforms since 0.13.74 (code review M-22); only the file name,
    /// the manifest's platform and the last step (Install) differ.
    ///
    /// One way of updating, the same as on phones: when the server has a newer build - seen by the
    /// check at start-up, or because the server refuses to sign in an outdated mod - the game's
    /// sign-in window says so while the game loads, the build is downloaded and checked against the
    /// server's checksum and the project owner's signature (ModSignature, 0.14.0), and the game closes and
    /// starts again with it.
    ///
    /// Updates go to Mods\WFRevival\WFRevival.dll (Mods\WarpforgeRevival\WarpforgeRevival.dll before 0.15.0;
    /// Migration moves a copy found there). If the running copy is somewhere
    /// else (straight in Mods, say) it is removed after the update so the game never loads two
    /// copies. The game keeps the installed file open, so a small script swaps the files once the
    /// game has closed and then starts it again.
    /// AutoUpdate setting: Off never checks; anything else updates.
    /// </summary>
    ///
    /// Android: the new build is put in place at once (a file in use can be replaced there) and the app closes
    /// (AndroidUpdater.CloseApp); the next start uses it. Only the mod is updated; the loader is part of the app.
    /// </summary>
    internal static class Updater
    {
        /// <summary>Where MelonLoader loaded this mod from (set at start-up; empty when unknown).</summary>
        internal static string LoadedFrom = "";

        private const string FileName = Migration.FileName;      // WFRevival(.Android).dll since the rename (0.15.0)
#if ANDROID_PORT
        private const string ManifestQuery = "?platform=android";
#else
        private const string ManifestQuery = "";
#endif
        private static string server, dataDir;
        private static Task<bool> running;
        private static readonly object Gate = new object();

        private static bool SameFile(string a, string b) =>
            string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

        private static bool UpdatesOff => (RevivalMod.Config.AutoUpdate ?? "").Trim().Equals("Off", StringComparison.OrdinalIgnoreCase);

        public static void Start(string serverUrl, string data)
        {
            server = serverUrl;
            dataDir = data;
            Task.Run(SelfCheck);
#if !ANDROID_PORT
            Task.Run(CleanUp);
#endif
            if (UpdatesOff) return;
            Task.Run(async () =>
            {
                try
                {
                    var m = await Manifest();
                    if (m == null) { RevivalMod.Log.Msg("[update] the server has no mod to offer for this platform"); return; }
                    if (!m.Value.newer)
                    {
                        RevivalMod.Log.Msg($"[update] mod is up to date (installed {RevivalMod.Version}, server has {m.Value.label})");
                        return;
                    }
                    RevivalMod.Log.Msg($"[update] server has mod {m.Value.label} (installed {RevivalMod.Version})");
                    await Run(Loc.T("update.newer", "A newer WF Revival mod is available from the server. Downloading it..."), false, m);
                }
                catch (Exception e) { RevivalMod.Log.Warning("[update] update check failed: " + e.Message); }
            });
        }

        /// <summary>A signed build checks its own signature once at start-up (in the background): proves on each
        /// platform that the check updates rely on works, before an update ever depends on it. Logs only.</summary>
        private static void SelfCheck()
        {
            try
            {
                string me = !string.IsNullOrEmpty(LoadedFrom) && File.Exists(LoadedFrom) ? LoadedFrom : typeof(Updater).Assembly.Location;
                if (string.IsNullOrEmpty(me) || !File.Exists(me)) return;
                var data = File.ReadAllBytes(me);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                string refused = ModSignature.Check(data, FileName, out string v);
                if (refused == "the download is not signed") RevivalMod.Log.Msg("[update] this build is not signed (a build made for testing)");
                else if (refused == null) RevivalMod.Log.Msg($"[update] signature check works: this build ({v}) is signed by the project owner ({watch.ElapsedMilliseconds} ms)");
                else RevivalMod.Log.Warning($"[update] this build's own signature: {refused}");
            }
            catch (Exception e) { RevivalMod.Log.Warning("[update] signature self-check failed: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>The server refused to sign in because this mod is out of date: update now.</summary>
        internal static Task<bool> UpdateNow() => Run(Loc.T("update.needed", "This server needs a newer WF Revival mod. Downloading it..."));

        /// <summary>
        /// The "Check for updates" button (Settings > Mod): asks the server now, even with AutoUpdate Off.
        /// Answers what to tell the player, or null when an update has started (the sign-in window
        /// then shows the download and closes the game, as at start-up).
        /// </summary>
        internal static async Task<string> CheckNow()
        {
            if (server == null) return Loc.T("update.noServer", "Not connected to a server.");
            var m = await Manifest();
            if (m == null) return Loc.T("update.noMod", "The server has no mod to offer.");
            if (!m.Value.newer) return Loc.T("update.latest", "You have the latest mod ({version}).", ("version", RevivalMod.Version));
            RevivalMod.Log.Msg($"[update] check button: server has mod {m.Value.label} (installed {RevivalMod.Version})");
            _ = Run(Loc.T("update.updating", "Updating the mod to {version}...", ("version", m.Value.label)), true, m);
            return null;
        }

        /// <summary>One update at a time; a failed one may be tried again. known: the server's offer when it was
        /// just read (M-13: it was read a second time before the download).</summary>
        private static Task<bool> Run(string message, bool asked = false, Offer? known = null)
        {
            if ((UpdatesOff && !asked) || server == null) return Task.FromResult(false);
            lock (Gate)
            {
                if (running == null || (running.IsCompleted && !running.Result))
                    running = Task.Run(() => Update(message, known));
                return running;
            }
        }

        private struct Offer { public bool newer; public string label, sha, url, login; public Version number; }

        /// <summary>
        /// What the server offers. Two builds (0.15.32): the main build for everyone (/api/v1/mod/manifest) and the
        /// testers' build (/api/v1/content/tester-mod/manifest, answered only for a tester's or admin's saved sign-in).
        /// A tester build is the main version plus a fourth number (0.15.32.1, .2, ...), so the newer of the two is
        /// taken: a tester gets the tester build, and moves to the next main version (0.15.33) once it is out, until a
        /// tester build of that one exists.
        /// </summary>
        private static async Task<Offer?> Manifest()
        {
            using var http = Net.Client(TimeSpan.FromSeconds(Math.Max(30, RevivalMod.Config.TimeoutSeconds)));
            Offer? main;
            using (var manifest = JsonDocument.Parse(await http.GetStringAsync(server + "/api/v1/mod/manifest" + ManifestQuery)))
                main = Read(manifest.RootElement, null);
            Offer? tester = null;
            string login = null;
            try { login = GameSignIn.Token(); } catch { }
            if (!string.IsNullOrEmpty(login))
            {
                // Up to three tries (0.15.35): the server sometimes closed this request with no answer ("The response
                // ended prematurely", 2026-12-03), and one failure meant a tester was told the main build was the newest.
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    try
                    {
                        using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, server + "/api/v1/content/tester-mod/manifest" + ManifestQuery);
                        req.Headers.TryAddWithoutValidation("X-Revival-Login", login);
                        using var reply = await http.SendAsync(req);
                        if (reply.IsSuccessStatusCode)
                        {
                            using var doc = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
                            tester = Read(doc.RootElement, login);
                            RevivalMod.Log.Msg("[update] tester build check: " + (tester == null ? "the server has no testers' build for this platform" : "the server has " + tester.Value.label)
                                + (attempt > 1 ? $" (try {attempt})" : ""));
                        }
                        // 403 is the normal answer for an account that is not a tester
                        else RevivalMod.Log.Msg($"[update] tester build check: the server answered HTTP {(int)reply.StatusCode}" + ((int)reply.StatusCode == 403 ? " (this account is not a tester)" : ""));
                        break;
                    }
                    // the whole chain of causes (0.15.33): "An error occurred while sending the request" alone did not say why
                    catch (Exception e)
                    {
                        RevivalMod.Log.Warning($"[update] tester build check failed (try {attempt} of 3): " + Causes(e));
                        if (attempt < 3) await Task.Delay(700 * attempt);
                    }
                }
            }
            else RevivalMod.Log.Msg("[update] tester build check: skipped, no saved sign-in on this device yet");
            if (tester != null && (main == null || tester.Value.number > main.Value.number))
            {
                if (tester.Value.newer) RevivalMod.Log.Msg($"[update] the testers' build {tester.Value.label} is newer than the main build {main?.label ?? "(none)"}");
                return tester;
            }
            return main;
        }

        /// <summary>An error with every inner cause, each as "Type: message", for the log.</summary>
        private static string Causes(Exception e)
        {
            var text = new System.Text.StringBuilder();
            for (int depth = 0; e != null && depth < 6; e = e.InnerException, depth++)
            {
                if (depth > 0) text.Append(" <- ");
                text.Append(e.GetType().Name).Append(": ").Append(e.Message);
                if (e is System.Net.Sockets.SocketException se) text.Append(" (socket error ").Append(se.SocketErrorCode).Append(')');
            }
            return text.ToString();
        }

        private static Offer? Read(JsonElement root, string login)
        {
            if (!root.TryGetProperty("available", out var av) || !av.GetBoolean()) return null;
            // "version" stays in the form older builds understand; "label" is the name shown to people
            string number = root.GetProperty("version").GetString();
            var rv = RevivalMod.Number(number); var lv = RevivalMod.Number(RevivalMod.Version);
            if (rv == null) return null;
            return new Offer
            {
                newer = lv != null && rv > lv,
                number = rv,
                label = root.TryGetProperty("label", out var lb) && lb.ValueKind == JsonValueKind.String ? lb.GetString() : number,
                sha = root.GetProperty("sha256").GetString(),
                url = root.GetProperty("url").GetString(),
                login = login
            };
        }

        /// <summary>Downloads the newer build, checks it against the server's checksum, puts it in place and lets
        /// the sign-in window close the game.</summary>
        private static async Task<bool> Update(string message, Offer? known)
        {
            GameSignIn.Updating(message);
            try
            {
                var offer = known ?? await Manifest();
                if (offer == null || !offer.Value.newer) throw new InvalidOperationException("the server has no newer mod to offer");
                // keeps going for as long as data arrives (0.15.28; a fixed 120 s gave up on slow connections)
                // the testers' build is only handed out with the tester's saved sign-in
                var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, server + offer.Value.url);
                if (offer.Value.login != null) request.Headers.TryAddWithoutValidation("X-Revival-Login", offer.Value.login);
                var download = await Net.Download(request, progress: (got, total) =>
                    GameSignIn.Updating(message + "\n" + (total > 0
                        ? Loc.T("update.progress", "{done} of {total} KB", ("done", (got / 1024).ToString()), ("total", (total / 1024).ToString()))
                        : Loc.T("update.progressNoTotal", "{done} KB", ("done", (got / 1024).ToString())))));
                if (!download.Ok) throw new System.Net.Http.HttpRequestException($"the server answered HTTP {(int)download.Status}");
                var data = download.Data;
                string sum = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
                if (sum != offer.Value.sha) throw new InvalidDataException("downloaded mod does not match the server's checksum");
                // signed by the project owner (0.14.0), and newer than the running build by its own version
                string refused = ModSignature.Check(data, FileName, out string signedVersion);
                if (refused != null) throw new InvalidDataException("downloaded mod refused: " + refused);
                var sv = RevivalMod.Number(signedVersion); var lv = RevivalMod.Number(RevivalMod.Version);
                if (sv == null || lv == null || !(sv > lv)) throw new InvalidDataException($"downloaded mod refused: it is {signedVersion}, not newer than {RevivalMod.Version}");
                RevivalMod.Log.Msg($"[update] mod {signedVersion} is signed by the project owner");
                Install(signedVersion, data);
                return true;
            }
            catch (Exception e)
            {
                RevivalMod.Log.Warning("[update] could not update the mod: " + e.Message);
                GameSignIn.UpdateFailed();
                return false;
            }
        }

#if ANDROID_PORT
        /// <summary>Android: put in place in one step; the running game keeps using the copy it already loaded.</summary>
        private static void Install(string remote, byte[] data)
        {
            string mods = MelonLoader.Utils.MelonEnvironment.ModsDirectory;
            string dll = Migration.NewPath;
            string fresh = dll + ".new";
            File.WriteAllBytes(fresh, data);
            // Put in place in one step; the running game keeps using the copy it already loaded.
            File.Move(fresh, dll, true);
            RevivalMod.Log.Msg($"[update] mod {remote} installed at {dll}; it is used from the next start of the game");
            // the sign-in window counts down and closes the app for real (CloseApp)
            GameSignIn.Updated(Loc.T("update.doneReopen", "Updated to {version}. Open the game again to use it.", ("version", remote)), 5f);
        }
#else
        /// <summary>Windows: written next to the old one, and swapped by a small script once the game has closed.</summary>
        private static void Install(string remote, byte[] data)
        {
            string mods = MelonLoader.Utils.MelonEnvironment.ModsDirectory;
            string dll = Migration.NewPath;
            string folder = Path.GetDirectoryName(dll);
            // Any other copy the game could load: the one running now, one left straight in Mods, and the old names
            var old = new System.Collections.Generic.List<string>();
            var candidates = new System.Collections.Generic.List<string> { LoadedFrom, typeof(Updater).Assembly.Location, Path.Combine(mods, FileName) };
            candidates.AddRange(Migration.OldPaths());
            foreach (string p in candidates)
                if (!string.IsNullOrEmpty(p) && File.Exists(p) && !SameFile(p, dll) && !old.Exists(o => SameFile(o, p))
                    && Array.Exists(ModSignature.FileNames, n => string.Equals(Path.GetFileName(p), n, StringComparison.OrdinalIgnoreCase)))
                    old.Add(Path.GetFullPath(p));
            string fresh = dll + ".new";
            try { if (File.Exists(fresh)) File.Delete(fresh); } catch { }

            Directory.CreateDirectory(folder);
            // MelonLoader only loads mods from a folder inside Mods when that folder holds a
            // manifest.json. Without one the updated mod would silently stop loading.
            string manifestFile = Path.Combine(folder, "manifest.json");
            if (!File.Exists(manifestFile))
                File.WriteAllText(manifestFile,
                    "{\n  \"name\": \"WFRevival\",\n  \"description\": \"WF Revival mod. MelonLoader needs this file to load mods from this folder - do not delete it.\"\n}\n");
            File.WriteAllBytes(fresh, data);

            // 0.15.33: swapped here, with no script. Windows refuses to overwrite a file that is in use but allows
            // renaming it, so the running mod is renamed to .old (the game keeps using it under that name) and the
            // new build takes its name. The .old files are deleted at the next start (CleanUp). The game then closes
            // and is opened again by one hidden command line. The script below stays only as the fallback for a PC
            // where the rename is refused.
            if (SwapNow(dll, fresh, old, out string why))
            {
                RevivalMod.Log.Msg($"[update] mod {remote} installed at {dll}; it is used from the next start of the game");
                try { File.AppendAllText(Path.Combine(dataDir, "update.log"), $"{DateTime.Now:ddd MM/dd/yyyy HH:mm:ss} updated to {remote} (swapped by the mod, no script)\r\n"); } catch { }
                // Opens the game again once it has closed: one hidden command line, no script file. It waits about
                // 6 seconds (the 3-second countdown and the game closing), then until this process is gone, and
                // starts the game. If it cannot start, the player opens the game by hand; the swap is already done.
                bool reopens = false;
                try
                {
                    string game = Environment.ProcessPath; int id = Environment.ProcessId;
                    string line = "ping -n 7 127.0.0.1 >nul & for /l %i in (1,1,30) do " +
                        $"(tasklist /FI \"PID eq {id}\" 2>nul | find \" {id} \" >nul || (start \"\" /d \"{Path.GetDirectoryName(game)}\" \"{game}\" & exit) & ping -n 2 127.0.0.1 >nul)";
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + line + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dataDir });
                    reopens = true;
                }
                catch (Exception e) { RevivalMod.Log.Warning("[update] could not set the game to open again by itself: " + Causes(e)); }
                RevivalMod.Log.Msg(reopens ? "[update] the game closes and opens again by itself" : "[update] the game closes; open it again to use the new build");
                GameSignIn.Updated(reopens
                    ? Loc.T("update.doneRestart", "Updated to {version}. The game closes and starts again to use it.", ("version", remote))
                    : Loc.T("update.doneReopen", "Updated to {version}. Open the game again to use it.", ("version", remote)), 3f);
                return;
            }
            RevivalMod.Log.Warning("[update] could not swap the mod file directly (" + why + "); using the update script instead");

            // Swap the files after this process has exited, then start the game again.
            string exe = Environment.ProcessPath;
            int pid = Environment.ProcessId;
            string script = Path.Combine(dataDir, "apply-update.cmd");
            string log = Path.Combine(dataDir, "update.log");
            File.WriteAllText(script,
                "@echo off\r\n" +
                ":wait\r\n" +
                $"tasklist /FI \"PID eq {pid}\" 2>nul | find \" {pid} \" >nul\r\n" +
                "if not errorlevel 1 (\r\n  ping -n 2 127.0.0.1 >nul\r\n  goto wait\r\n)\r\n" +
                $"move /y \"{fresh}\" \"{dll}\" >> \"{log}\" 2>&1\r\n" +
                $"echo %date% %time% updated to {remote} (exit code %errorlevel%) >> \"{log}\"\r\n" +
                // only once the new file is in place: drop the copies outside the folder
                string.Concat(old.ConvertAll(o => $"if exist \"{dll}\" if not exist \"{fresh}\" del /q \"{o}\" >> \"{log}\" 2>&1\r\n")) +
                $"start \"\" /d \"{Path.GetDirectoryName(exe)}\" \"{exe}\"\r\n");
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"\"{script}\"\"")
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dataDir
            });
            RevivalMod.Log.Msg($"[update] mod {remote} downloaded; the game closes and starts again to use it");
            // the sign-in window counts down and closes the game; the script then starts it again
            GameSignIn.Updated(Loc.T("update.doneRestart", "Updated to {version}. The game closes and starts again to use it.", ("version", remote)), 3f);
        }

        /// <summary>Puts the downloaded build in place while the game runs: every copy the game could load is
        /// renamed to .old first, then the new file takes the mod's name. On any failure the renames are undone
        /// and false comes back with the reason.</summary>
        private static bool SwapNow(string dll, string fresh, System.Collections.Generic.List<string> others, out string why)
        {
            why = null;
            var renamed = new System.Collections.Generic.List<string>();
            try
            {
                var all = new System.Collections.Generic.List<string>(others);
                if (File.Exists(dll)) all.Insert(0, dll);
                foreach (string p in all)
                {
                    File.Move(p, p + ".old", true);
                    renamed.Add(p);
                    RevivalMod.Log.Msg($"[update] {Path.GetFileName(p)} renamed to {Path.GetFileName(p)}.old ({Path.GetDirectoryName(p)})");
                }
                File.Move(fresh, dll, true);
                return true;
            }
            catch (Exception e)
            {
                why = Causes(e);
                // back to how it was, so the game still has a mod to load
                foreach (string p in renamed)
                    try { if (!File.Exists(p)) File.Move(p + ".old", p); } catch { }
                return false;
            }
        }

        /// <summary>Start-up: deletes the .old copies a direct swap left behind (they were in use until the game closed).</summary>
        private static void CleanUp()
        {
            try
            {
                var places = new System.Collections.Generic.List<string> { Migration.NewPath, LoadedFrom, Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, FileName) };
                places.AddRange(Migration.OldPaths());
                foreach (string p in places)
                {
                    if (string.IsNullOrEmpty(p)) continue;
                    string leftover = p + ".old";
                    if (!File.Exists(leftover)) continue;
                    try { File.Delete(leftover); RevivalMod.Log.Msg("[update] removed the previous build's file " + leftover); }
                    catch (Exception e) { RevivalMod.Log.Warning("[update] could not remove " + leftover + ": " + e.Message); }
                }
            }
            catch (Exception e) { RevivalMod.Log.Warning("[update] clean-up of old mod files failed: " + e.Message); }
        }
#endif
    }
}
