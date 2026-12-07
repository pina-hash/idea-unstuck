using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IdeaUnstuck.Core;
using Microsoft.Win32;

namespace IdeaUnstuck.AddIn
{
    /// <summary>
    /// The Windows half of the IDEA Armory card. Every decision is in IdeaUnstuck.Core/Armory.cs;
    /// this class only reads facts (a settings file, a registry value, a file's read-only bit,
    /// whether Armory's pipe is there) and hands one line to Armory. Rules it keeps:
    ///  * It never calls SOLIDWORKS and never changes the document.
    ///  * On SOLIDWORKS' UI thread it does only cheap local reads (two file stats, cached settings).
    ///    The registry and pipe check and every send run on a thread-pool thread.
    ///  * No network: the only connection is the local, current-user named pipe Armory serves.
    /// </summary>
    sealed class ArmoryLink
    {
        static readonly TimeSpan EnvironmentAge = TimeSpan.FromSeconds(5);
        static readonly TimeSpan SettingsAge = TimeSpan.FromSeconds(5);

        readonly Telemetry log;
        readonly Action changed;
        readonly string localAppData;
        readonly object gate = new object();
        // Settings cache (UI thread only).
        string vaultRoot = ArmoryPaths.DefaultVaultRoot;
        DateTime settingsStamp = DateTime.MinValue, settingsChecked = DateTime.MinValue;
        // Environment cache (written by the background check under the gate).
        string shellPath;
        bool running, pipeSeen, checking;
        DateTime environmentChecked = DateTime.MinValue;
        int sending;

        /// <param name="changed">Called on a thread-pool thread when Armory appears, goes or moves; the caller marshals.</param>
        public ArmoryLink(Telemetry log, Action changed)
        {
            this.log = log; this.changed = changed;
            localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        public string VaultRoot => vaultRoot;

        /// <summary>The card's facts for the active document. Cheap; call it on every poll.</summary>
        public ArmoryFacts Observe(StateSnapshot state)
        {
            var facts = new ArmoryFacts();
            try
            {
                if (state == null || string.IsNullOrEmpty(state.Path)) return facts;
                RefreshSettings();
                facts.FullPath = state.Path;
                facts.FileName = state.FileName;
                facts.RelativePath = ArmoryPaths.RelativePath(vaultRoot, state.Path);
                if (!facts.InVault) return facts;
                facts.Dirty = state.Dirty;
                facts.OpenedReadOnly = state.OpenedReadOnly;
                try
                {
                    facts.FileExists = File.Exists(state.Path);
                    if (facts.FileExists) facts.ReadOnlyOnDisk = (File.GetAttributes(state.Path) & FileAttributes.ReadOnly) != 0;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
                {
                    facts.FileExists = true; facts.ReadOnlyOnDisk = null;
                }
                lock (gate)
                {
                    facts.ArmoryInstalled = shellPath != null || pipeSeen;
                    facts.ArmoryRunning = running;
                    if (!checking && DateTime.UtcNow - environmentChecked > EnvironmentAge) { checking = true; ThreadPool.QueueUserWorkItem(_ => CheckEnvironment()); }
                    // Until the first check has answered, say Armory is there rather than flash "not on this computer".
                    if (environmentChecked == DateTime.MinValue) facts.ArmoryInstalled = true;
                }
            }
            catch (Exception ex) { log.Exception("armory_observe", ex); }
            return facts;
        }

        void RefreshSettings()
        {
            var now = DateTime.UtcNow;
            if (now - settingsChecked < SettingsAge) return;
            settingsChecked = now;
            var file = ArmoryPaths.SettingsFile(localAppData);
            try
            {
                if (file == null || !File.Exists(file)) { vaultRoot = ArmoryPaths.DefaultVaultRoot; settingsStamp = DateTime.MinValue; return; }
                var stamp = File.GetLastWriteTimeUtc(file);
                if (stamp == settingsStamp) return;
                // Armory replaces the file by a rename, so a read never sees half a file; small, local.
                vaultRoot = ArmoryPaths.VaultRootFromSettings(File.ReadAllText(file, Encoding.UTF8));
                settingsStamp = stamp;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { /* keep the last root; try again in 5 s */ }
        }

        void CheckEnvironment()
        {
            string shell = null; bool isRunning = false;
            try
            {
                string command = null;
                using (var key = Registry.CurrentUser.OpenSubKey(ArmoryPaths.MenuCommandKey)) command = key?.GetValue("") as string;
                foreach (var candidate in ArmoryPaths.ShellCandidates(localAppData, command))
                    if (File.Exists(candidate)) { shell = candidate; break; }
                isRunning = PipeExists();
            }
            catch (Exception ex) { log.Exception("armory_check", ex); }
            bool differs;
            lock (gate)
            {
                differs = environmentChecked == DateTime.MinValue || shell != shellPath || isRunning != running;
                shellPath = shell; running = isRunning; pipeSeen |= isRunning;
                environmentChecked = DateTime.UtcNow; checking = false;
            }
            if (differs) { try { changed?.Invoke(); } catch (Exception ex) { log.Exception("armory_changed", ex); } }
        }

        static string PipeName() => ArmoryPaths.PipeName(WindowsIdentity.GetCurrent().User.Value);

        static bool PipeExists()
        {
            // WaitNamedPipe answers at once when no pipe has that name, and within 1 ms when one does.
            if (Native.WaitNamedPipe(@"\\.\pipe\" + PipeName(), 1)) return true;
            int error = Marshal.GetLastWin32Error();
            return error == Native.ErrorSemTimeout || error == Native.ErrorPipeBusy;
        }

        /// <summary>
        /// Hands one verb and the document's path to Armory, off the UI thread. done(delivered, installed)
        /// runs on a thread-pool thread. One send at a time; a second click while one is out is ignored.
        /// </summary>
        public bool Send(string verb, string path, Action<bool, bool> done)
        {
            if (!ArmoryLine.IsVerb(verb) || !ArmoryLine.IsSendablePath(path)) return false;
            if (Interlocked.CompareExchange(ref sending, 1, 0) != 0) return false;
            string shell; lock (gate) shell = shellPath;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool delivered = false; string route = "none";
                try
                {
                    if (shell != null && File.Exists(shell)) { route = "shell"; delivered = ViaShell(shell, verb, path); }
                    // ArmoryShell refuses when the running Armory is a different copy from the one
                    // beside it; then the line goes straight to whichever Armory is serving the pipe.
                    if (!delivered && PipeExists()) { route = route == "shell" ? "shell+pipe" : "pipe"; delivered = ViaPipe(verb, path); }
                }
                catch (Exception ex) { log.Exception("armory_send", ex); }
                finally { Interlocked.Exchange(ref sending, 0); }
                log.Write("armory_sent", new { verb, route, delivered });
                // Armory may have just started: look again at the next poll.
                lock (gate) if (environmentChecked != DateTime.MinValue) environmentChecked = DateTime.UtcNow - EnvironmentAge - EnvironmentAge;
                try { done?.Invoke(delivered, shell != null || pipeSeen); } catch (Exception ex) { log.Exception("armory_done", ex); }
            });
            return true;
        }

        // ArmoryShell.exe exits 0 when Armory took the line, 1 when it did not, 2 for bad arguments.
        // It starts Armory itself when Armory is not running. It ends itself within 60 seconds.
        static bool ViaShell(string shell, string verb, string path)
        {
            var info = new ProcessStartInfo(shell, ArmoryLine.ShellArguments(verb, path))
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetDirectoryName(shell) ?? "",
            };
            using (var p = Process.Start(info))
            {
                if (p == null) return false;
                if (!p.WaitForExit(65000)) return false;
                return p.ExitCode == 0;
            }
        }

        // Exactly what ArmoryShell.exe does after it connects (docs/agent/EXPLORER.md 1.3), minus
        // starting Armory: identification only, the server must be IdeaArmory.exe, let Armory
        // come to the front, one line, one answer byte.
        static bool ViaPipe(string verb, string path)
        {
            var bytes = ArmoryLine.Bytes(verb, path, Native.GetTickCount64());
            using (var pipe = new NamedPipeClientStream(".", PipeName(), PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification))
            {
                pipe.Connect(10000);
                if (!Native.GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var pid)) return false;
                if (!ArmoryPaths.IsArmoryServer(ImagePath(pid))) return false;
                Native.AllowSetForegroundWindow(pid);
                pipe.Write(bytes, 0, bytes.Length);
                pipe.Flush();
                var read = Task.Run(() => pipe.ReadByte());
                if (!read.Wait(10000)) return false;
                return read.Result == ArmoryLine.Ack;
            }
        }

        static string ImagePath(uint pid)
        {
            var process = Native.OpenProcess(Native.ProcessQueryLimitedInformation, false, pid);
            if (process == IntPtr.Zero) return null;
            try
            {
                var buffer = new StringBuilder(32768);
                int size = buffer.Capacity;
                return Native.QueryFullProcessImageName(process, 0, buffer, ref size) ? buffer.ToString(0, size) : null;
            }
            finally { Native.CloseHandle(process); }
        }

        static class Native
        {
            public const int ErrorSemTimeout = 121, ErrorPipeBusy = 231;
            public const uint ProcessQueryLimitedInformation = 0x1000;
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool WaitNamedPipe(string name, uint timeout);
            [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetNamedPipeServerProcessId(IntPtr pipe, out uint processId);
            [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
            [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr handle);
            [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
            [DllImport("user32.dll", SetLastError = true)] public static extern bool AllowSetForegroundWindow(uint processId);
        }
    }
}
