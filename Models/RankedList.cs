using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;

public sealed class RankedList
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Nieuwe lijst";
    public string SourceFile { get; set; } = "";
    public string SheetName { get; set; } = "";
    public DateTime ImportedAt { get; set; } = DateTime.Now;
    public bool IsWeeklyChart { get; set; }
    public string ChartName { get; set; } = "Top 50";
    public int ChartYear { get; set; } = DateTime.Today.Year;
    public int ChartWeek { get; set; } = System.Globalization.ISOWeek.GetWeekOfYear(DateTime.Today);
    public int ChartSize { get; set; } = 50;
    // Eerste dag waarop deze editie gebruikt mag worden. Bestaande projecten gebruiken dit veld al.
    public DateTime? BroadcastDate { get; set; }
    // 1.4.94 – optionele inclusieve einddatum. Als null blijft de legacy ISO-weeklogica actief.
    public DateTime? BroadcastEndDate { get; set; }
    public Guid? PreviousEditionId { get; set; }
    public string NumberJingleFolder { get; set; } = "";
    public string VariantPolicy { get; set; } = "Waarschuwen";
    // 1.4.61 – optionele hitlijst-hookoverzichten.
    public bool HookOverviewEnabled { get; set; }
    // Posities waarvoor vóór de song een overzicht wordt gezet, bv. "40,30,20,10".
    public string HookOverviewTriggerPositionsCsv { get; set; } = "10";
    public int HookOverviewCount { get; set; } = 10;
    // "Afgelopen" = bij #10 bijvoorbeeld hooks #20 t/m #11. "Komende" = #9 t/m #1.
    public string HookOverviewDirection { get; set; } = "Afgelopen";
    public double HookMaxSeconds { get; set; } = 10;
    public bool HookNumberJingleBeforeEach { get; set; } = true;
    public string HookEffectArtist { get; set; } = "";
    public string HookEffectTitle { get; set; } = "";
    public string HookEffectFileName { get; set; } = "";
    public string HookEffectLocalFileName { get; set; } = "";
    public ObservableCollection<RankedListEntry> Entries { get; } = new();
    public string EditionLabel => IsWeeklyChart ? $"{ChartName} – week {ChartWeek:00}/{ChartYear}" : Name;
    public string Summary => $"{Entries.Count} items • {Entries.Count(x => x.HasStableSongLink || x.SongId.HasValue)} gekoppeld";
}
