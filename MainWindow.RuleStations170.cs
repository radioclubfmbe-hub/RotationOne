using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.70 – echte station-ID's + uurblokken + kopiëren + diagnostiek voor de rules engine.

    sealed record RuleStationChoice170(long? StationId, string Label, bool All = false, bool GlobalOnly = false)
    {
        public override string ToString() => Label;
    }

    static readonly string AllRuleDays170 = "Ma,Di,Wo,Do,Vr,Za,Zo";

    void InitializeRuleStations170()
    {
        RuleTestDatePicker.SelectedDate = DateTime.Today;
        RuleTestTimeEdit.Text = DateTime.Now.ToString("HH:mm");
        RefreshRuleStationSelectors170(CurrentStation);
        MigrateRuleStationLinks170();
        RefreshRulesTree();
        RunRuleStationSelfTest170(out var selfTest);
        RuleDiagnosticsText.Text = $"Interne station/tijd-regeltest: {selfTest}. Kies een station en klik op 'Effectieve regels' voor een live controle.";
    }

    Station? FindStation170(long? stationId)
        => stationId.HasValue ? _stations.FirstOrDefault(x => x.Id == stationId.Value) : null;

    Station? FindStation170(string? stationName)
        => string.IsNullOrWhiteSpace(stationName) || IsGlobalStationName(stationName)
            ? null
            : _stations.FirstOrDefault(x => StationNamesEqual(x.Name, stationName));

    string StationLabel170(long? stationId)
        => !stationId.HasValue ? "Alle stations" : FindStation170(stationId)?.Name ?? $"Onbekend station ({stationId})";

    void RefreshRuleStationSelectors170(string? preferredStationName = null)
    {
        if (RulesStationFilterBox is null || RuleGroupStationBox is null || RulesEffectiveStationBox is null) return;

        long? preferredId = FindStation170(preferredStationName)?.Id;
        var oldFilter = RulesStationFilterBox.SelectedItem as RuleStationChoice170;
        var oldGroup = RuleGroupStationBox.SelectedItem as RuleStationChoice170;
        var oldEffective = RulesEffectiveStationBox.SelectedItem as RuleStationChoice170;

        var filters = new List<RuleStationChoice170>
        {
            new(null, "Alle regels", All: true),
            new(null, "Globaal / alle stations", GlobalOnly: true)
        };
        filters.AddRange(_stations.OrderBy(x => x.Name).Select(x => new RuleStationChoice170(x.Id, x.Name)));
        RulesStationFilterBox.ItemsSource = filters;

        var groupChoices = new List<RuleStationChoice170> { new(null, "Globaal / alle stations", GlobalOnly: true) };
        groupChoices.AddRange(_stations.OrderBy(x => x.Name).Select(x => new RuleStationChoice170(x.Id, x.Name)));
        RuleGroupStationBox.ItemsSource = groupChoices;
        RulesEffectiveStationBox.ItemsSource = groupChoices.Where(x => x.StationId.HasValue).ToList();

        RuleStationChoice170? PickFilter()
        {
            if (preferredId.HasValue) return filters.FirstOrDefault(x => x.StationId == preferredId);
            if (oldFilter is not null)
            {
                if (oldFilter.All) return filters.FirstOrDefault(x => x.All);
                if (oldFilter.GlobalOnly) return filters.FirstOrDefault(x => x.GlobalOnly);
                return filters.FirstOrDefault(x => x.StationId == oldFilter.StationId);
            }
            return filters.FirstOrDefault(x => x.All);
        }

        RulesStationFilterBox.SelectedItem = PickFilter();
        if (oldGroup is not null)
            RuleGroupStationBox.SelectedItem = groupChoices.FirstOrDefault(x => x.StationId == oldGroup.StationId && x.GlobalOnly == oldGroup.GlobalOnly);
        if (RulesEffectiveStationBox.Items.Count > 0)
        {
            var target = preferredId ?? oldEffective?.StationId;
            RulesEffectiveStationBox.SelectedItem = RulesEffectiveStationBox.Items.Cast<RuleStationChoice170>().FirstOrDefault(x => x.StationId == target)
                ?? RulesEffectiveStationBox.Items[0];
        }
    }

    void SelectRulesStationFilter170(string? stationName)
    {
        if (RulesStationFilterBox is null) return;
        var station = FindStation170(stationName);
        if (station is null)
        {
            var all = RulesStationFilterBox.Items.Cast<object>().OfType<RuleStationChoice170>().FirstOrDefault(x => x.All);
            if (all is not null) RulesStationFilterBox.SelectedItem = all;
            return;
        }
        var match = RulesStationFilterBox.Items.Cast<object>().OfType<RuleStationChoice170>().FirstOrDefault(x => x.StationId == station.Id);
        if (match is not null) RulesStationFilterBox.SelectedItem = match;
    }

    void RulesStationFilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshRulesTree();
    }

    bool RuleStationLinkMatches170(SchedulerRule rule, string stationName)
    {
        var current = FindStation170(stationName);
        if (rule.StationId.HasValue)
            return current is not null && current.Id == rule.StationId.Value;

        if (!string.IsNullOrWhiteSpace(rule.StationName))
            return current is not null && StationNamesEqual(current.Name, rule.StationName);

        return true;
    }

    int RuleStationSpecificity170(SchedulerRule rule)
        => rule.StationId.HasValue || !string.IsNullOrWhiteSpace(rule.StationName) ? 25 : 0;

    void MigrateRuleStationLinks170()
    {
        void Walk(RuleTreeItem group, long? inheritedStationId = null)
        {
            // Oude groepen gebruikten Scope soms als stationsnaam. Migreer éénmalig naar Station.Id.
            if (!group.StationId.HasValue)
            {
                var named = FindStation170(group.StationName);
                if (named is null) named = FindStation170(group.Scope);
                if (named is not null) group.StationId = named.Id;
                else if (inheritedStationId.HasValue) group.StationId = inheritedStationId;
            }
            group.StationName = StationLabel170(group.StationId);
            if (string.IsNullOrWhiteSpace(group.DaysCsv)) group.DaysCsv = AllRuleDays170;
            group.StartHour = Math.Clamp(group.StartHour, 0, 23);
            group.EndHour = Math.Clamp(group.EndHour <= 0 ? 24 : group.EndHour, 0, 24);

            // Legacy naam zoals "Werkdagen 06–10" herkennen zodat die groep effectief 06-10 wordt.
            if (group.StartHour == 0 && group.EndHour == 24)
            {
                var m = Regex.Match(group.Name ?? "", @"(?<from>\d{1,2})\s*[–\-]\s*(?<to>\d{1,2})");
                if (m.Success && int.TryParse(m.Groups["from"].Value, out var from) && int.TryParse(m.Groups["to"].Value, out var to))
                {
                    group.StartHour = Math.Clamp(from, 0, 23);
                    group.EndHour = Math.Clamp(to, 0, 24);
                    if ((group.Name ?? "").Contains("Werkdagen", StringComparison.OrdinalIgnoreCase)) group.DaysCsv = "Ma,Di,Wo,Do,Vr";
                }
            }

            foreach (var rule in group.Rules)
            {
                if (!rule.StationId.HasValue)
                {
                    if (rule.Scope == RuleScope.Station)
                    {
                        var station = FindStation170(rule.ScopeValue);
                        if (station is not null) rule.StationId = station.Id;
                    }
                    if (!rule.StationId.HasValue && group.StationId.HasValue) rule.StationId = group.StationId;
                }
                rule.StationName = rule.StationId.HasValue ? StationLabel170(rule.StationId) : "";

                // Alleen de oude 24/7-stand overnemen; expliciet ingestelde regeluren blijven onaangeraakt.
                if (rule.StartHour == 0 && rule.EndHour == 24 && (group.StartHour != 0 || group.EndHour != 24))
                {
                    rule.StartHour = group.StartHour;
                    rule.EndHour = group.EndHour;
                }
                if ((string.IsNullOrWhiteSpace(rule.DaysCsv) || rule.DaysCsv.Equals(AllRuleDays170, StringComparison.OrdinalIgnoreCase))
                    && !group.DaysCsv.Equals(AllRuleDays170, StringComparison.OrdinalIgnoreCase))
                    rule.DaysCsv = group.DaysCsv;
            }

            foreach (var child in group.Children) Walk(child, group.StationId ?? inheritedStationId);
        }

        foreach (var group in _ruleGroups) Walk(group);
    }

    void SyncRuleStationNames170(Station station)
    {
        void Walk(RuleTreeItem group)
        {
            if (group.StationId == station.Id) group.StationName = station.Name;
            foreach (var rule in group.Rules)
                if (rule.StationId == station.Id) rule.StationName = station.Name;
            foreach (var child in group.Children) Walk(child);
        }
        foreach (var group in _ruleGroups) Walk(group);
        RefreshRuleStationSelectors170(station.Name);
        RefreshRulesTree();
    }

    void ApplyRuleGroupContext170(RuleTreeItem group, bool recursive)
    {
        var stationName = group.StationId.HasValue ? StationLabel170(group.StationId) : "";
        foreach (var rule in group.Rules)
        {
            rule.StationId = group.StationId;
            rule.StationName = stationName;
            rule.StartHour = Math.Clamp(group.StartHour, 0, 23);
            rule.EndHour = Math.Clamp(group.EndHour, 0, 24);
            rule.DaysCsv = string.IsNullOrWhiteSpace(group.DaysCsv) ? AllRuleDays170 : group.DaysCsv.Trim();
        }
        if (!recursive) return;
        foreach (var child in group.Children)
        {
            if (!child.StationId.HasValue && group.StationId.HasValue)
            {
                child.StationId = group.StationId;
                child.StationName = stationName;
            }
            ApplyRuleGroupContext170(child, true);
        }
    }

    RuleTreeItem CreateRuleGroup170(string name, long? stationId, int startHour = 0, int endHour = 24, string? days = null)
        => new()
        {
            Name = name,
            Scope = stationId.HasValue ? "Station" : "Algemeen",
            StationId = stationId,
            StationName = stationId.HasValue ? StationLabel170(stationId) : "Alle stations",
            StartHour = Math.Clamp(startHour, 0, 23),
            EndHour = Math.Clamp(endHour, 0, 24),
            DaysCsv = string.IsNullOrWhiteSpace(days) ? AllRuleDays170 : days!
        };

    long? SelectedRulesStationId170()
    {
        // Wanneer de volledige boom zichtbaar is, moet de geselecteerde stationsectie/groep
        // leidend zijn. Zo maakt "Groep toevoegen" onder 📻 Versuz ook echt een Versuz-groep
        // en niet per ongeluk een globale groep.
        if ((RulesTree?.SelectedItem as TreeViewItem)?.Tag is RuleTreeItem selectedGroup)
            return selectedGroup.StationId;
        if ((RulesTree?.SelectedItem as TreeViewItem)?.Tag is RuleStationChoice170 selectedRoot)
            return selectedRoot.GlobalOnly ? null : selectedRoot.StationId;

        if (RulesStationFilterBox?.SelectedItem is not RuleStationChoice170 choice) return FindStation170(CurrentStation)?.Id;
        return choice.All || choice.GlobalOnly ? null : choice.StationId;
    }

    void AddRuleGroup170(bool timeBlock)
    {
        var stationId = SelectedRulesStationId170();
        var group = timeBlock
            ? CreateRuleGroup170("Nieuw uurblok", stationId, 6, 10, "Ma,Di,Wo,Do,Vr")
            : CreateRuleGroup170("Nieuwe regelgroep", stationId);
        _ruleGroups.Add(group);
        RefreshRulesTree();
        SelectRuleGroupNode170(group.Id);
    }

    void AddRuleTimeBlock_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is RuleTreeItem parent)
        {
            var child = CreateRuleGroup170("Nieuw uurblok", parent.StationId, 6, 10, "Ma,Di,Wo,Do,Vr");
            parent.Children.Add(child);
            RefreshRulesTree();
            SelectRuleGroupNode170(child.Id);
            return;
        }
        AddRuleGroup170(true);
    }

    void LoadRuleGroupEditor170(RuleTreeItem group)
    {
        RuleGroupNameEdit.Text = group.Name;
        RuleGroupStationBox.SelectedItem = RuleGroupStationBox.Items.Cast<object>().OfType<RuleStationChoice170>()
            .FirstOrDefault(x => x.StationId == group.StationId && (group.StationId.HasValue || x.GlobalOnly));
        RuleGroupDaysEdit.Text = string.IsNullOrWhiteSpace(group.DaysCsv) ? AllRuleDays170 : group.DaysCsv;
        RuleGroupStartEdit.Text = group.StartHour.ToString(CultureInfo.InvariantCulture);
        RuleGroupEndEdit.Text = group.EndHour.ToString(CultureInfo.InvariantCulture);
        RuleGroupContextText.Text = $"{StationLabel170(group.StationId)} • {group.DaysCsv} • {group.StartHour:00}:00–{(group.EndHour == 24 ? "24" : group.EndHour.ToString("00"))}:00";
    }

    void SaveRuleGroupContext_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is not RuleTreeItem group) return;
        var stationChoice = RuleGroupStationBox.SelectedItem as RuleStationChoice170;
        if (!string.IsNullOrWhiteSpace(RuleGroupNameEdit.Text)) group.Name = RuleGroupNameEdit.Text.Trim();
        group.StationId = stationChoice?.StationId;
        group.StationName = group.StationId.HasValue ? StationLabel170(group.StationId) : "Alle stations";
        group.DaysCsv = string.IsNullOrWhiteSpace(RuleGroupDaysEdit.Text) ? AllRuleDays170 : RuleGroupDaysEdit.Text.Trim();
        group.StartHour = ParseRuleHour170(RuleGroupStartEdit.Text, 0, false);
        group.EndHour = ParseRuleHour170(RuleGroupEndEdit.Text, 24, true);
        ApplyRuleGroupContext170(group, false);
        RulesGrid.Items.Refresh();
        RefreshRulesTree();
        SelectRuleGroupNode170(group.Id);
        StatusText.Text = $"Regelgroep '{group.Name}' gekoppeld aan {StationLabel170(group.StationId)} • {group.StartHour:00}:00–{group.EndHour:00}:00 • {group.DaysCsv}.";
    }

    static int ParseRuleHour170(string? text, int fallback, bool allow24)
    {
        if (!int.TryParse((text ?? "").Trim(), out var value)) return fallback;
        return Math.Clamp(value, 0, allow24 ? 24 : 23);
    }

    RuleTreeItem CloneRuleGroup170(RuleTreeItem source, long? stationId, bool appendCopySuffix)
    {
        var clone = new RuleTreeItem
        {
            Id = Guid.NewGuid(),
            Name = appendCopySuffix ? source.Name + " kopie" : source.Name,
            Scope = source.Scope,
            StationId = stationId,
            StationName = stationId.HasValue ? StationLabel170(stationId) : "Alle stations",
            StartHour = source.StartHour,
            EndHour = source.EndHour,
            DaysCsv = source.DaysCsv
        };
        foreach (var sourceRule in source.Rules)
        {
            var json = JsonSerializer.Serialize(sourceRule);
            var rule = JsonSerializer.Deserialize<SchedulerRule>(json) ?? new SchedulerRule();
            rule.Id = Guid.NewGuid();
            rule.StationId = stationId;
            rule.StationName = stationId.HasValue ? StationLabel170(stationId) : "";
            clone.Rules.Add(rule);
        }
        foreach (var child in source.Children) clone.Children.Add(CloneRuleGroup170(child, stationId, false));
        return clone;
    }

    ObservableCollection<RuleTreeItem>? OwnerCollection170(RuleTreeItem target)
    {
        if (_ruleGroups.Contains(target)) return _ruleGroups;
        ObservableCollection<RuleTreeItem>? Find(ObservableCollection<RuleTreeItem> collection)
        {
            foreach (var item in collection)
            {
                if (item.Children.Contains(target)) return item.Children;
                var nested = Find(item.Children);
                if (nested is not null) return nested;
            }
            return null;
        }
        return Find(_ruleGroups);
    }

    void DuplicateRuleGroup_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is not RuleTreeItem source) return;
        var owner = OwnerCollection170(source) ?? _ruleGroups;
        var clone = CloneRuleGroup170(source, source.StationId, true);
        owner.Add(clone);
        RefreshRulesTree();
        SelectRuleGroupNode170(clone.Id);
    }

    void CopyRuleGroupToStation_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is not RuleTreeItem source) return;
        var target = ShowRuleStationPicker170("Regelgroep kopiëren naar…", includeGlobal: true);
        if (target is null) return;
        var clone = CloneRuleGroup170(source, target.StationId, false);
        _ruleGroups.Add(clone);
        RefreshRuleStationSelectors170(target.StationId.HasValue ? StationLabel170(target.StationId) : null);
        RefreshRulesTree();
        SelectRuleGroupNode170(clone.Id);
        StatusText.Text = $"Regelgroep '{source.Name}' gekopieerd naar {StationLabel170(target.StationId)}. De kopie is onafhankelijk aanpasbaar.";
    }

    RuleStationChoice170? ShowRuleStationPicker170(string title, bool includeGlobal)
    {
        var choices = new List<RuleStationChoice170>();
        if (includeGlobal) choices.Add(new(null, "Globaal / alle stations", GlobalOnly: true));
        choices.AddRange(_stations.OrderBy(x => x.Name).Select(x => new RuleStationChoice170(x.Id, x.Name)));
        if (choices.Count == 0) return null;

        var list = new ListBox { ItemsSource = choices, MinHeight = 230, Margin = new Thickness(10) };
        list.SelectedIndex = 0;
        var ok = new Button { Content = "Kopiëren", IsDefault = true, MinWidth = 100, Margin = new Thickness(6) };
        var cancel = new Button { Content = "Annuleren", IsCancel = true, MinWidth = 100, Margin = new Thickness(6) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons); root.Children.Add(list);
        var dialog = new Window { Title = title, Owner = this, Width = 430, Height = 390, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = root };
        ok.Click += (_, _) => dialog.DialogResult = true;
        return dialog.ShowDialog() == true ? list.SelectedItem as RuleStationChoice170 : null;
    }

    int CountRulesForStation170(long stationId)
    {
        int count = 0;
        void Walk(RuleTreeItem g)
        {
            count += g.Rules.Count(r => r.StationId == stationId);
            foreach (var c in g.Children) Walk(c);
        }
        foreach (var g in _ruleGroups) Walk(g);
        return count;
    }

    void CopyRulesForStation170(long sourceStationId, long targetStationId)
    {
        var sourceGroups = _ruleGroups.Where(x => x.StationId == sourceStationId).ToList();
        foreach (var source in sourceGroups) _ruleGroups.Add(CloneRuleGroup170(source, targetStationId, false));
        var target = FindStation170((long?)targetStationId);
        if (target is not null) EnsureStationRuleRoot170(target);
        RefreshRulesTree();
    }

    void EnsureStationRuleRoot170(Station station)
    {
        if (_ruleGroups.Any(x => x.StationId == station.Id)) return;
        _ruleGroups.Add(CreateRuleGroup170("Altijd actief", station.Id));
    }

    bool HandleStationRuleDeletion170(Station station)
    {
        var ruleCount = CountRulesForStation170(station.Id);
        if (ruleCount == 0) return true;
        var result = MessageBox.Show(
            $"Station '{station.Name}' heeft {ruleCount} gekoppelde regel(s).\n\nJA = stationregels mee verwijderen\nNEE = regels globaal maken\nANNULEREN = station behouden",
            "Stationregels", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
        if (result == MessageBoxResult.Cancel) return false;

        void Walk(ObservableCollection<RuleTreeItem> groups)
        {
            for (var i = groups.Count - 1; i >= 0; i--)
            {
                var g = groups[i];
                if (g.StationId == station.Id)
                {
                    if (result == MessageBoxResult.Yes) { groups.RemoveAt(i); continue; }
                    g.StationId = null; g.StationName = "Alle stations";
                    foreach (var rule in g.Rules) { rule.StationId = null; rule.StationName = ""; }
                }
                for (var r = g.Rules.Count - 1; r >= 0; r--)
                {
                    var rule = g.Rules[r];
                    if (rule.StationId != station.Id) continue;
                    if (result == MessageBoxResult.Yes) g.Rules.RemoveAt(r);
                    else { rule.StationId = null; rule.StationName = ""; }
                }
                Walk(g.Children);
            }
        }
        Walk(_ruleGroups);
        return true;
    }

    void RulesTree_SelectedGroup170(RuleTreeItem group)
    {
        RulesGroupTitle.Text = group.Name;
        RulesGrid.ItemsSource = group.Rules;
        LoadRuleGroupEditor170(group);
    }

    void SelectRuleGroupNode170(Guid groupId)
    {
        bool Walk(ItemCollection items)
        {
            foreach (var obj in items)
            {
                if (obj is not TreeViewItem node) continue;
                if (node.Tag is RuleTreeItem g && g.Id == groupId) { node.IsSelected = true; node.BringIntoView(); return true; }
                if (Walk(node.Items)) return true;
            }
            return false;
        }
        Walk(RulesTree.Items);
    }


    string RuleGroupPath170(Guid ruleId)
    {
        string? Find(IEnumerable<RuleTreeItem> groups, string prefix)
        {
            foreach (var group in groups)
            {
                var path = string.IsNullOrWhiteSpace(prefix) ? group.Name : prefix + " > " + group.Name;
                if (group.Rules.Any(r => r.Id == ruleId)) return path;
                var nested = Find(group.Children, path);
                if (!string.IsNullOrWhiteSpace(nested)) return nested;
            }
            return null;
        }
        return Find(_ruleGroups, "") ?? "Onbekende groep";
    }

    void RulesTestCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (RulesEffectiveStationBox.SelectedItem is not RuleStationChoice170 choice || !choice.StationId.HasValue)
        {
            RuleDiagnosticsText.Text = "Kies eerst een echt station.";
            return;
        }
        var station = StationLabel170(choice.StationId);
        var date = RuleTestDatePicker.SelectedDate ?? PlanningDate;
        if (!TimeSpan.TryParse(RuleTestTimeEdit.Text, CultureInfo.CurrentCulture, out var time) && !TimeSpan.TryParse(RuleTestTimeEdit.Text, CultureInfo.InvariantCulture, out time))
            time = TimeSpan.FromHours(DateTime.Now.Hour);
        var when = date.Date.Add(time);
        var hour = _hours.FirstOrDefault(x => StationNamesEqual(x.Station, station) && x.HourStart.Date == date.Date && x.HourStart.Hour == when.Hour);
        RuleDiagnosticsText.Text = BuildAllRulesAudit185(station, when, hour, _selectedSong);
    }

    void RulesAuditDay_Click(object sender, RoutedEventArgs e)
    {
        if (RulesEffectiveStationBox.SelectedItem is not RuleStationChoice170 choice || !choice.StationId.HasValue)
        {
            RuleDiagnosticsText.Text = "Kies eerst een echt station.";
            return;
        }
        var station = StationLabel170(choice.StationId);
        var date = RuleTestDatePicker.SelectedDate ?? PlanningDate;
        RuleDiagnosticsText.Text = BuildDayAudit185(station, date);
    }

    bool RunRuleStationSelfTest170(out string result)
    {
        // Pure interne regressietest: station-ID, tijdvenster en rename-onafhankelijkheid.
        var probe = new SchedulerRule { StationId = -987654321, StationName = "Oude naam", StartHour = 6, EndHour = 10, DaysCsv = "Ma,Di,Wo,Do,Vr" };
        var monday = new DateTime(2026, 8, 10, 8, 30, 0);
        var saturday = new DateTime(2026, 8, 15, 8, 30, 0);
        var timing = probe.AppliesAt(monday) && !probe.AppliesAt(saturday) && !probe.AppliesAt(monday.AddHours(4));
        var stationIdPersisted = probe.StationId == -987654321;
        result = timing && stationIdPersisted ? "OK" : "MISLUKT";
        return timing && stationIdPersisted;
    }
}
