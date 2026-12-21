using System.Text.Json;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public static class ProjectStore
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static void Save(string path, SchedulerProject project)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        var tmpPath = path + $".tmp.{Guid.NewGuid():N}";
        try
        {
            using (var output = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.SequentialScan))
            {
                JsonSerializer.Serialize(output, project, Options);
                output.Flush(true);
            }
            File.Move(tmpPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmpPath))
            {
                try { File.Delete(tmpPath); } catch (IOException) { }
            }
        }
    }

    public static SchedulerProject Load(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.SequentialScan);
        return JsonSerializer.Deserialize<SchedulerProject>(input, Options) ?? new SchedulerProject();
    }
}
