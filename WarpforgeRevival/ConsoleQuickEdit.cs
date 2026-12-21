#if !ANDROID_PORT   // Windows only; left out of the Android build
using System;
using System.Runtime.InteropServices;

namespace WarpforgeRevival
{
    /// <summary>
    /// Turns off "Quick Edit" on the MelonLoader console window (0.15.46, owner 2026-12-21).
    ///
    /// With Quick Edit on (the Windows default), clicking into the console or selecting text in it puts the console into
    /// selection mode, and Windows then holds every write to it until the selection ends (Esc, Enter or a right-click).
    /// MelonLoader writes each log line to the console from the thread that logs it, so the first log line the game's
    /// main thread writes waits there, and the whole game freezes for as long as the selection stays. Turning Quick Edit
    /// off means a click or a drag in the console no longer starts a selection, so it can no longer stop the game.
    /// (Copying is still possible from the window menu's Edit > Mark, which holds the game the same way while marking.)
    /// Only this process's console is changed; the player's console settings for other windows are left as they are.
    /// </summary>
    internal static class ConsoleQuickEdit
    {
        private const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;
        private const uint ENABLE_QUICK_EDIT_MODE = 0x0040, ENABLE_EXTENDED_FLAGS = 0x0080;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetConsoleMode(IntPtr handle, out uint mode);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetConsoleMode(IntPtr handle, uint mode);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        internal static void Apply()
        {
            try
            {
                if (GetConsoleWindow() == IntPtr.Zero) return;          // console hidden or not opened: nothing to do
                // the console's own input handle, whatever the game did with its standard handles
                var input = CreateFileW("CONIN$", GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (input == INVALID_HANDLE_VALUE || input == IntPtr.Zero)
                {
                    RevivalMod.Log.Warning("[console] could not open the console input (error " + Marshal.GetLastWin32Error() + ")");
                    return;
                }
                try
                {
                    if (!GetConsoleMode(input, out uint mode))
                    {
                        RevivalMod.Log.Warning("[console] could not read the console mode (error " + Marshal.GetLastWin32Error() + ")");
                        return;
                    }
                    if ((mode & ENABLE_QUICK_EDIT_MODE) == 0) return;   // already off
                    // ENABLE_EXTENDED_FLAGS must be set for the Quick Edit bit to be taken into account
                    uint wanted = (mode | ENABLE_EXTENDED_FLAGS) & ~ENABLE_QUICK_EDIT_MODE;
                    if (SetConsoleMode(input, wanted))
                        RevivalMod.Log.Msg("[console] Quick Edit turned off, so clicking or selecting in this window no longer freezes the game");
                    else
                        RevivalMod.Log.Warning("[console] could not turn Quick Edit off (error " + Marshal.GetLastWin32Error() + ")");
                }
                finally { CloseHandle(input); }
            }
            catch (Exception e) { RevivalMod.Log.Warning("[console] " + e.Message); }
        }
    }
}
#endif
