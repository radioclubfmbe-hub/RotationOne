using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;

public sealed class RuleTreeItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Nieuwe regelgroep";
    public string Scope { get; set; } = "Algemeen";

    // 1.4.70: een regelgroep kan aan een echt station gekoppeld zijn. De Id is leidend;
    // StationName is alleen leesbaar/migratievriendelijk. null = globaal / alle stations.
    public long? StationId { get; set; }
    public string StationName { get; set; } = "";

    // Uur- en dagcontext van deze groep. Bij opslaan wordt deze context op de regels
    // in de groep gezet, zodat de bestaande planner-engine dezelfde filters gebruikt.
    public int StartHour { get; set; } = 0;
    public int EndHour { get; set; } = 24;
    public string DaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";

    public ObservableCollection<RuleTreeItem> Children { get; } = new();
    public ObservableCollection<SchedulerRule> Rules { get; } = new();
    public override string ToString() => Name;
}
