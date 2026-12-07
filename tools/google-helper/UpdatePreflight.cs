using System.Diagnostics;
using System.Text.RegularExpressions;
internal static partial class Program
{
    // Conservative native Windows preflight; never closes or kills processes.
    static int UpdatePreflight()
    {
        try {
            foreach(var name in new[]{"firefox","wolf-google"})
                foreach(var process in Process.GetProcessesByName(name))
                    using(process) {
                        if(process.Id!=Environment.ProcessId && !process.HasExited) return 10;
                    }
            return 0;
        } catch { return 11; }
    }
    static int UpdateStatus()
    {
        // No real release signing key installed. No network or execution on startup.
        try {
            var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","wolf-update-version.txt"));
            if(!File.Exists(path) || new FileInfo(path).Length>32 ||
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return 2;
            return Regex.IsMatch(File.ReadAllText(path).Trim(),@"^(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})$") ? 0 : 2;
        } catch { return 2; }
    }
}
