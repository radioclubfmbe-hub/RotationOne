using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public static class LocalProfileService1510
{
    static LocalProfileSettings1510 _current = new();
    static string _profilePath = "";
    public static LocalProfileSettings1510 Current => _current;
    public static string CurrentProfilePath => _profilePath;

    public static string ProfilesRoot
    {
        get
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner", "Profiles");
            Directory.CreateDirectory(root);
            return root;
        }
    }

    public static string CurrentCacheRoot
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_current.CacheRoot))
            {
                try { Directory.CreateDirectory(_current.CacheRoot); return _current.CacheRoot; } catch { }
            }
            if (string.IsNullOrWhiteSpace(_profilePath)) return "";
            var folder = Path.Combine(Path.GetDirectoryName(_profilePath)!, Path.GetFileNameWithoutExtension(_profilePath), "Cache");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static void Activate(string userName, string serverAddress)
    {
        var serverKey = SafeKey(string.IsNullOrWhiteSpace(serverAddress) ? "LOCAL" : serverAddress);
        var userKey = SafeKey(string.IsNullOrWhiteSpace(userName) ? "user" : userName);
        var folder = Path.Combine(ProfilesRoot, serverKey);
        Directory.CreateDirectory(folder);
        _profilePath = Path.Combine(folder, userKey + ".json");
        try
        {
            _current = File.Exists(_profilePath)
                ? JsonSerializer.Deserialize<LocalProfileSettings1510>(File.ReadAllText(_profilePath), JsonOptions()) ?? new LocalProfileSettings1510()
                : new LocalProfileSettings1510();
        }
        catch { _current = new LocalProfileSettings1510(); }
        _current.LocalAudioPathMappings ??= new();
        _current.UserName = userName ?? "";
        _current.ServerAddress = serverAddress ?? "";
        _current.MachineName = Environment.MachineName;
        Save();
    }

    public static void Save()
    {
        if (string.IsNullOrWhiteSpace(_profilePath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_profilePath)!);
        File.WriteAllText(_profilePath, JsonSerializer.Serialize(_current, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static void Update(LocalProfileSettings1510 settings)
    {
        _current = settings ?? new LocalProfileSettings1510();
        Save();
    }

    static string SafeKey(string value)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value.ToUpperInvariant())))[..12];
        var label = value.Replace("http://", "", StringComparison.OrdinalIgnoreCase).Replace("https://", "", StringComparison.OrdinalIgnoreCase);
        foreach (var c in Path.GetInvalidFileNameChars()) label = label.Replace(c, '_');
        label = label.Replace(':', '_').Replace('\\', '_').Replace('/', '_');
        if (label.Length > 30) label = label[..30];
        return (string.IsNullOrWhiteSpace(label) ? "profile" : label) + "_" + hash;
    }

    static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };
}

public sealed class LocalProfileSettings1510
{
    public string UserName { get; set; } = "";
    public string ServerAddress { get; set; } = "";
    public string MachineName { get; set; } = "";
    public string CacheRoot { get; set; } = "";
    public bool RememberWindowPlacement { get; set; } = true;
    public bool StartMaximized { get; set; } = true;
    public double WindowLeft { get; set; }
    public double WindowTop { get; set; }
    public double WindowWidth { get; set; } = 1500;
    public double WindowHeight { get; set; } = 900;
    public bool PreferLocalAudioWhenAvailable { get; set; } = true;
    public bool UniversalPanelPopoutEnabled { get; set; } = true;
    public bool DetachedPanelsOpenMaximized { get; set; } = true;

    // 1.5.22 – machine-specifieke mAirList/database-instellingen. Deze horen bewust
    // NIET in het centrale .vmp, zodat thuis-, studio- en server-pc andere lokale
    // paden kunnen gebruiken zonder elkaar te overschrijven.
    public string LocalDatabasePath { get; set; } = "";
    public bool LocalMairListReadOnly { get; set; } = true;
    public bool UseServerMairListDatabaseWhenRemote { get; set; } = true;
    public List<PathMapping> LocalAudioPathMappings { get; set; } = new();
    public bool FastRemoteOpen { get; set; } = true;
    public bool SaveOnlyWhenProjectChanged { get; set; } = true;
}
