using System;
using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;

public sealed class HourTemplateModel
{
    public long Id { get; set; } = -DateTime.Now.Ticks;
    public string Name { get; set; } = "Nieuw uurtemplate";
    public string StationName { get; set; } = "Alle zenders";
    // Doellengte van het uur. 60 betekent: zorg voor audio-inhoud tot het hele uur vol is.
    public int TargetDurationMinutes { get; set; } = 60;
    // Wanneer het template te kort is, mag het laatste muziekblok opnieuw worden gebruikt.
    public bool FillToTargetDuration { get; set; } = true;
    public bool RepeatLastMusicBlock { get; set; } = true;
    public ObservableCollection<HourTemplateElement> Elements { get; } = new();
}

public sealed class HourTemplateElement
{
    public int Order { get; set; }
    public string Type { get; set; } = "Muziekblok";
    public string Reference { get; set; } = "";
    // Voor muziekblokken: het concrete muzieksjabloon uit het tabblad
    // “Muziektemplates / muziekblokken” en het bloknummer binnen dat sjabloon.
    public string MusicTemplateName { get; set; } = "";
    // null = oud project: behoud bestaand gedrag (specifiek wanneer een naam is opgeslagen).
    // true = gebruik het standaard muzieksjabloon uit het toewijzingsrooster.
    // false = gebruik MusicTemplateName als expliciete override.
    public bool? UseRosterMusicTemplate { get; set; }
    public int MusicBlockNumber { get; set; } = 1;
    public int AdvertisingBlock { get; set; } = 1;
    // Voor Lijstpositie: algemene lijstnaam (bv. "Top 50") en vaste positie.
    // Voor Random uit map wordt Reference gebruikt als exact bibliotheekmappad; bewust geen song-ID.
    // De planner kiest op basis van de playlistdatum automatisch de juiste ISO-weekeditie.
    public string ListName { get; set; } = "";
    public int ListPosition { get; set; } = 1;
    // 1.4.71 – dynamische teaser van een toekomstige song. De doelsong wordt pas
    // na de uurplanning opgelost, zodat “eerste song na volgende reclame” ook echt
    // naar de definitieve playlist kijkt en niet naar een vooraf gekozen track.
    public string ComingUpTarget { get; set; } = "Eerste song na volgende reclame";
    public int ComingUpMaxSeconds { get; set; } = 8;
    public int TargetMinute { get; set; }
    public string Timing { get; set; } = "Vrij";
    public bool Locked { get; set; }
    public bool Optional { get; set; }
    public string Notes { get; set; } = "";
    // 1.5.04 – stabiele koppeling naar een profiel onder Shows & externe items.
    // Reference blijft de leesbare naam voor oude projecten en snelle diagnose.
    public string ExternalProfileId { get; set; } = "";

    public string BlockDisplay => Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
        ? MusicBlockNumber.ToString()
        : Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase) ? AdvertisingBlock.ToString()
        : Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)
            ? $"#{Math.Max(1, ListPosition)}"
        : Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase)
            ? $"{Math.Clamp(ComingUpMaxSeconds, 1, 10)}s"
            : "";

    public bool UsesRosterMusicTemplate => Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
        && (UseRosterMusicTemplate == true || (UseRosterMusicTemplate is null && string.IsNullOrWhiteSpace(MusicTemplateName)));

    public string TemplateDisplay => Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
        ? (UsesRosterMusicTemplate ? "Rooster (standaard muziektemplate)" : (!string.IsNullOrWhiteSpace(MusicTemplateName) ? MusicTemplateName : Reference))
        : Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase)
            ? $"{(!string.IsNullOrWhiteSpace(ListName) ? ListName : Reference)} • positie #{Math.Max(1, ListPosition)}"
        : Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)
            ? $"{(!string.IsNullOrWhiteSpace(ListName) ? ListName : Reference)} • overzicht vóór #{Math.Max(1, ListPosition)}"
        : Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase)
            ? $"Coming up • {(string.IsNullOrWhiteSpace(ComingUpTarget) ? Reference : ComingUpTarget)}"
            : Reference;
}
