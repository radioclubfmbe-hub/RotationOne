using System;
using System.Reflection;

namespace VersuzMusicPlanner;

/// <summary>
/// 1.5.44 – één runtime-bron voor het zichtbare Rotation One-versienummer.
/// De waarde komt uit de assembly die door RotationOne.csproj wordt opgebouwd,
/// zodat UI, logs, issue reports, MMD en exportmanifesten niet meer per bestand
/// met een hard-coded versienummer hoeven te worden bijgewerkt.
/// </summary>
public static class AppVersion1544
{
    public static string Current { get; } = ReadCurrent();
    public static string ProductLabel => $"Rotation One {Current}";

    static string ReadCurrent()
    {
        var v = typeof(AppVersion1544).Assembly.GetName().Version;
        if (v is null) return "0.0.0";
        var build = Math.Max(0, v.Build);
        return $"{v.Major}.{v.Minor}.{build}";
    }
}
