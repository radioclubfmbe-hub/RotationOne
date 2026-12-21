using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;

public sealed class ClockTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Nieuwe klok";
    public string StationName { get; set; } = "";
    public string Description { get; set; } = "";
    public ObservableCollection<ClockSlot> Slots { get; set; } = new();
    public int SlotCount => Slots.Count;
}

public sealed class ClockSlot
{
    public int Position { get; set; }
    public string SlotType { get; set; } = "Categorie";
    public string Value { get; set; } = "";
    public int TargetMinute { get; set; }
    public bool HardTime { get; set; }
    public bool Optional { get; set; }
    public int MaxDurationSeconds { get; set; }
    public string Notes { get; set; } = "";
    public string Display => $"{Position:00}  {SlotType}: {Value}";
}
