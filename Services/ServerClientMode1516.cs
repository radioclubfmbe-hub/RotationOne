using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// 1.5.22 – onderscheid tussen gewone remote client, volledige Server Client en
/// de verborgen/planner-host processen die uitsluitend op de Rotation One server draaien.
/// </summary>
public static class ServerClientMode1516
{
    static readonly string[] Args = Environment.GetCommandLineArgs();
    public static bool IsPlanningWorker { get; } = Args.Any(x => x.Equals("--planning-worker", StringComparison.OrdinalIgnoreCase));
    public static bool IsPlanningHost { get; } = Args.Any(x => x.Equals("--planning-host", StringComparison.OrdinalIgnoreCase));
    public static bool IsServerClient { get; } = DetectServerClient();
    public static bool IsServerMachineMode => IsServerClient || IsPlanningWorker || IsPlanningHost;

    public static string ServerConfigPath { get; } = FindServerConfig();
    public static int ApiPort => ReadInt("Port", 5500);
    public static int WebPort => ReadInt("WebPort", 5501);
    public static string LocalServerAddress => $"http://127.0.0.1:{ApiPort}";
    public static string ProjectPath => ReadString("ProjectPath", "");
    public static string DataFolder => ReadString("DataFolder", @"C:\Rotation One\ServerData");
    public static string BackupFolder => ReadString("BackupFolder", Path.Combine(DataFolder, "Backups"));
    public static string ServerMairListDatabasePath => ReadString("ServerMairListDatabasePath", "");

    public static string PlanningHostProjectPath
    {
        get
        {
            var args = Args;
            for (var i = 0; i < args.Length; i++)
            {
                if (!args[i].Equals("--planning-host", StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) return args[i + 1];
                return ""; // 1.5.34: project komt per job uit de server-snapshot.
            }
            return "";
        }
    }

    public static string PlanningJobPath
    {
        get
        {
            var args = Args;
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i].Equals("--planning-worker", StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return "";
        }
    }

    static bool DetectServerClient()
    {
        try
        {
            var exe = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
            if (exe.Contains("ServerClient", StringComparison.OrdinalIgnoreCase)) return true;
            return Args.Any(x => x.Equals("--server-client", StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }

    static string ReadString(string key, string fallback)
    {
        try
        {
            if (!File.Exists(ServerConfigPath)) return fallback;
            using var doc = JsonDocument.Parse(File.ReadAllText(ServerConfigPath));
            if (doc.RootElement.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String)
            {
                var value = p.GetString();
                if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            }
        }
        catch { }
        return fallback;
    }

    static int ReadInt(string key, int fallback)
    {
        try
        {
            if (!File.Exists(ServerConfigPath)) return fallback;
            using var doc = JsonDocument.Parse(File.ReadAllText(ServerConfigPath));
            if (doc.RootElement.TryGetProperty(key, out var p) && p.TryGetInt32(out var n) && n > 0) return n;
        }
        catch { }
        return fallback;
    }

    static string FindServerConfig()
    {
        try
        {
            var here = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var p1 = Directory.GetParent(here)?.FullName ?? here;
            var p2 = Directory.GetParent(p1)?.FullName ?? p1;
            var candidates = new[]
            {
                Path.Combine(here, "serverconfig.json"),
                Path.Combine(p1, "serverconfig.json"),
                Path.Combine(p2, "serverconfig.json")
            };
            return candidates.FirstOrDefault(File.Exists) ?? candidates[1];
        }
        catch { return Path.Combine(AppContext.BaseDirectory, "serverconfig.json"); }
    }
}
