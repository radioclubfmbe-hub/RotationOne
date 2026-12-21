using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.85 – duidelijke rule editor + eerlijke regelaudit.
    // De plannerwaarden blijven backwards-compatible opgeslagen in SchedulerRule.Value,
    // SecondaryValue en Qualifier, maar de gebruiker hoeft die interne velden niet meer te kennen.

    sealed record RuleEditorSpec185(
        string PrimaryLabel,
        string PrimaryStorageUnit,
        bool PrimaryVisible = true,
        string SecondaryLabel = "",
        string SecondaryStorageUnit = "",
        bool QualifierVisible = false,
        string QualifierLabel = "Kenmerk / waarde",
        bool MetadataVisible = false);

    static readonly HashSet<RuleKind> PlannerImplementedRuleKinds185 = new()
    {
        // Hard/soft history and separation
        RuleKind.MinimumArtistSeparation, RuleKind.MinimumTitleSeparation, RuleKind.MinimumTrackSeparationInFolder,
        RuleKind.MinimumArtistGroupSeparation, RuleKind.MinimumTitleGroupSeparation, RuleKind.MinimumSongRest,
        RuleKind.MaximumPlaysPerDay, RuleKind.MaximumArtistPlaysPerHour, RuleKind.MaximumSameCategoryInRow,
        RuleKind.MaximumSongDuration, RuleKind.MinimumSongDuration, RuleKind.DaypartRestriction,
        RuleKind.PreventDuplicateAudio, RuleKind.SongJourney, RuleKind.SameHourOfDayProtection, RuleKind.SlidingDayOffsetWindow,

        // Metadata engine
        RuleKind.MaximumSameLanguageInRow, RuleKind.MaximumLanguagePlaysPerHour, RuleKind.MinimumLanguageSeparation,
        RuleKind.MinimumGenreSeparation, RuleKind.MinimumMoodSeparation, RuleKind.MinimumEraSeparation,
        RuleKind.MinimumSoundCodeSeparation, RuleKind.MaximumSameGenderInRow, RuleKind.AvoidSameGenderInRow,
        RuleKind.MaximumSameEnergyInRow, RuleKind.MaximumSameTempoInRow, RuleKind.MaximumSameEraInRow,
        RuleKind.MaximumSameGenreInRow, RuleKind.MaximumSameMoodInRow, RuleKind.MaximumSameSoundCodeInRow,
        RuleKind.MaximumGenrePlaysPerHour, RuleKind.MaximumMoodPlaysPerHour, RuleKind.MaximumEraPlaysPerHour,
        RuleKind.MaximumGenderPlaysPerHour, RuleKind.MaximumEnergyPlaysPerHour, RuleKind.MaximumSoundCodePlaysPerHour,
        RuleKind.MaximumCategoryPlaysPerHour, RuleKind.MinimumBpm, RuleKind.MaximumBpm, RuleKind.MinimumEnergy,
        RuleKind.MaximumEnergy, RuleKind.MinimumYear, RuleKind.MaximumYear, RuleKind.MinimumPopularity,
        RuleKind.MaximumPopularity, RuleKind.MinimumLastFmListeners, RuleKind.MaximumLastFmListeners,
        RuleKind.MinimumLastFmPlayCount, RuleKind.MaximumLastFmPlayCount, RuleKind.MaximumPopularSongsPerHour,
        RuleKind.MaximumSlowSongsPerHour, RuleKind.MaximumNewSongsPerHour, RuleKind.RequireMetadataValue,
        RuleKind.ExcludeMetadataValue, RuleKind.MetadataNumericMinimum, RuleKind.MetadataNumericMaximum,
        RuleKind.MaximumMetadataValueInRow, RuleKind.MaximumMetadataValuePerHour, RuleKind.MinimumMetadataValueSeparation,
        RuleKind.MaximumDiscogsCountryPlaysPerHour, RuleKind.MaximumDiscogsLabelPlaysPerHour,
        RuleKind.MaximumLastFmTagPlaysPerHour, RuleKind.MaximumDiscogsStylePlaysPerHour,

        // Scoring / optimum
        RuleKind.EnergyTarget, RuleKind.PopularityTarget, RuleKind.BpmTarget, RuleKind.BpmSegueProtection,
        RuleKind.PreferHighestPriority, RuleKind.PreferLeastRested, RuleKind.OptimumSongRest
    };

    static bool PlannerSupportsRule185(RuleKind kind) => PlannerImplementedRuleKinds185.Contains(kind) || PlannerRuntimeSupportsRule186(kind);

    RuleEditorSpec185 RuleSpec185(SchedulerRule rule)
    {
        var choice = _ruleChoices.FirstOrDefault(x => x.Value == rule.Kind);
        var unit = choice?.Unit ?? "waarde";

        if (rule.Kind is RuleKind.PreventDuplicateAudio or RuleKind.PreventAdjacentVersions)
            return new("Geen extra waarde nodig", "none", false);
        if (rule.Kind is RuleKind.RequireFolder or RuleKind.ExcludeFolder)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: rule.Kind == RuleKind.RequireFolder ? "Verplichte map/categorie" : "Uitgesloten map/categorie");
        if (rule.Kind == RuleKind.WeekdayRestriction)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: "Toegestane dagen (bv. Ma,Di,Wo,Do,Vr)");
        if (rule.Kind is RuleKind.StartDateRestriction or RuleKind.EndDateRestriction)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: rule.Kind == RuleKind.StartDateRestriction ? "Geldig vanaf (dd/MM/yyyy)" : "Geldig tot (dd/MM/yyyy)");
        if (rule.Kind is RuleKind.RequireAttribute or RuleKind.ExcludeAttribute)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: "Attribuutwaarde", MetadataVisible: true);
        if (rule.Kind == RuleKind.SongJourney)
            return new("Geen extra waarde nodig", "none", false);
        if (rule.Kind == RuleKind.VocalProtection)
            return new("Veiligheidsmarge vóór eerste vocal", "seconden", true);
        if (rule.Kind == RuleKind.LibraryQueryFilter)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: "Bibliotheekfilter (bv. genre=House;year>=2020)");
        if (rule.Kind == RuleKind.SoundCodeSegueProtection)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: "Verboden overgang(en), bv. A>B;C>D");
        if (rule.Kind == RuleKind.AlternateCategoryFallback)
            return new("Fallback-prioriteit", "score", true, QualifierVisible: true, QualifierLabel: "Alternatieve map/categorie");
        if (rule.Kind == RuleKind.PacketSeparation)
            return new("Minimumafstand", "minuten", true, QualifierVisible: true, QualifierLabel: "Packet/map/categorie (optioneel)");

        if (rule.Kind == RuleKind.DaypartRestriction)
            return new("Vanaf uur", "uren", true, "Tot uur", "uren");
        if (rule.Kind == RuleKind.SameHourOfDayProtection)
            return new("Aantal dagen terugkijken", "dagen", true, "Tolerantie rond hetzelfde uur", "minuten");
        if (rule.Kind == RuleKind.MaximumPopularSongsPerHour)
            return new("Maximaal per uur", "aantal", true, "Populariteitsdrempel", "score");
        if (rule.Kind == RuleKind.MaximumSlowSongsPerHour)
            return new("Maximaal per uur", "aantal", true, "BPM-grens (traag ≤)", "BPM");
        if (rule.Kind == RuleKind.MaximumNewSongsPerHour)
            return new("Maximaal per uur", "aantal", true, "Max. leeftijd in jaren", "aantal");

        if (rule.Kind is RuleKind.RequireMetadataValue or RuleKind.ExcludeMetadataValue)
            return new("Geen getal nodig", "none", false, QualifierVisible: true, QualifierLabel: "Metadatawaarde", MetadataVisible: true);
        if (rule.Kind is RuleKind.MetadataNumericMinimum or RuleKind.MetadataNumericMaximum)
            return new(rule.Kind == RuleKind.MetadataNumericMinimum ? "Minimumwaarde" : "Maximumwaarde", "waarde", true, QualifierVisible: false, MetadataVisible: true);
        if (rule.Kind is RuleKind.MaximumMetadataValueInRow or RuleKind.MaximumMetadataValuePerHour or RuleKind.MinimumMetadataValueSeparation)
            return new(rule.Kind == RuleKind.MinimumMetadataValueSeparation ? "Minimumafstand" : "Maximum aantal", rule.Kind == RuleKind.MinimumMetadataValueSeparation ? "minuten" : "aantal", true,
                QualifierVisible: true, QualifierLabel: "Specifieke metadatawaarde (optioneel)", MetadataVisible: true);

        var qualifier = rule.Kind is
            RuleKind.MaximumSameLanguageInRow or RuleKind.MaximumLanguagePlaysPerHour or RuleKind.MinimumLanguageSeparation or
            RuleKind.MinimumGenreSeparation or RuleKind.MinimumMoodSeparation or RuleKind.MinimumEraSeparation or RuleKind.MinimumSoundCodeSeparation or
            RuleKind.MaximumGenrePlaysPerHour or RuleKind.MaximumMoodPlaysPerHour or RuleKind.MaximumEraPlaysPerHour or
            RuleKind.MaximumGenderPlaysPerHour or RuleKind.MaximumEnergyPlaysPerHour or RuleKind.MaximumSoundCodePlaysPerHour or
            RuleKind.MaximumSameGenreInRow or RuleKind.MaximumSameMoodInRow or RuleKind.MaximumSameSoundCodeInRow or
            RuleKind.MaximumDiscogsCountryPlaysPerHour or RuleKind.MaximumDiscogsLabelPlaysPerHour or
            RuleKind.MaximumLastFmTagPlaysPerHour or RuleKind.MaximumDiscogsStylePlaysPerHour;

        var primaryLabel = unit switch
        {
            "minuten" => "Minimumafstand / rusttijd",
            "seconden" => "Duur / marge",
            "aantal" => "Maximum aantal",
            "percentage" => "Percentage",
            "BPM" => "BPM",
            "1-5" => "Energieniveau (1–5)",
            "jaar" => "Jaar",
            "uren" => "Aantal uren",
            "score" => "Doelwaarde / score",
            _ => "Waarde"
        };
        return new(primaryLabel, unit, true, QualifierVisible: qualifier, QualifierLabel: "Specifieke waarde (optioneel)");
    }

    static string FriendlyKind185(RuleKind kind) => kind switch
    {
        RuleKind.MinimumArtistSeparation => "Minimumafstand artiest",
        RuleKind.MinimumTitleSeparation => "Minimumafstand titel",
        RuleKind.MinimumTrackSeparationInFolder => "Minimumafstand individuele track uit map",
        RuleKind.MinimumArtistGroupSeparation => "Minimumafstand artiestgroep",
        RuleKind.MinimumTitleGroupSeparation => "Minimumafstand titelgroep",
        RuleKind.MaximumArtistPlaysPerHour => "Maximaal plays artiest per uur",
        RuleKind.MaximumSameCategoryInRow => "Maximaal dezelfde categorie na elkaar",
        _ => kind.ToString()
    };

    static string UnitForDisplay185(string storageUnit, int value)
    {
        if (storageUnit == "minuten") return value >= 60 ? "uren" : "minuten";
        if (storageUnit == "seconden") return value >= 60 && value % 60 == 0 ? "minuten" : "seconden";
        return storageUnit;
    }

    static string DisplayValue185(int stored, string storageUnit, string displayUnit)
    {
        double value = stored;
        if (storageUnit == "minuten" && displayUnit == "uren") value = stored / 60.0;
        else if (storageUnit == "minuten" && displayUnit == "dagen") value = stored / 1440.0;
        else if (storageUnit == "seconden" && displayUnit == "minuten") value = stored / 60.0;
        return value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.CurrentCulture);
    }

    static bool TryStoredValue185(string? text, string storageUnit, string displayUnit, out int stored)
    {
        stored = 0;
        if (!double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            && !double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
        if (value < 0) return false;
        if (storageUnit == "minuten" && displayUnit == "uren") value *= 60;
        else if (storageUnit == "minuten" && displayUnit == "dagen") value *= 1440;
        else if (storageUnit == "seconden" && displayUnit == "minuten") value *= 60;
        stored = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        return true;
    }

    static IEnumerable<string> Units185(string storageUnit) => storageUnit switch
    {
        "minuten" => new[] { "minuten", "uren", "dagen" },
        "seconden" => new[] { "seconden", "minuten" },
        "uren" => new[] { "uren" },
        "dagen" => new[] { "dagen" },
        "aantal" => new[] { "aantal" },
        "percentage" => new[] { "%" },
        "BPM" => new[] { "BPM" },
        "1-5" => new[] { "1–5" },
        "jaar" => new[] { "jaar" },
        "score" => new[] { "score" },
        "none" => Array.Empty<string>(),
        _ => new[] { storageUnit }
    };

    List<string> ValidateRule185(SchedulerRule rule)
    {
        var warnings = new List<string>();
        if (!PlannerSupportsRule185(rule.Kind))
            warnings.Add("Dit regeltype is in deze build nog niet gekoppeld aan de planner-engine. Het wordt daarom niet als actief uitgevoerd.");
        if (rule.Value < 0 || rule.SecondaryValue < 0) warnings.Add("Negatieve waarden zijn niet geldig.");
        if (rule.Kind == RuleKind.MinimumTrackSeparationInFolder && rule.Scope != RuleScope.Folder && rule.Scope != RuleScope.Category)
            warnings.Add("'Minimumafstand individuele track uit map' staat niet op scope Folder/Categorie. Zo zou de rusttijd voor alle kandidaten gelden in plaats van alleen de bedoelde map.");
        if ((rule.Scope is RuleScope.Folder or RuleScope.Category or RuleScope.Program or RuleScope.MusicBlock or RuleScope.Song) && (string.IsNullOrWhiteSpace(rule.ScopeValue) || rule.ScopeValue.Equals("Alle", StringComparison.OrdinalIgnoreCase)))
            warnings.Add($"Scope {rule.Scope} heeft geen concreet doel. Kies een map/categorie/programma/song.");
        if ((rule.Kind is RuleKind.MinimumArtistSeparation or RuleKind.MinimumTitleSeparation or RuleKind.MinimumTrackSeparationInFolder or RuleKind.MinimumSongRest) && rule.Value <= 0)
            warnings.Add("De minimumafstand moet groter zijn dan 0.");
        if ((rule.Kind is RuleKind.RequireFolder or RuleKind.ExcludeFolder or RuleKind.AlternateCategoryFallback) && string.IsNullOrWhiteSpace(FolderTarget186(rule)))
            warnings.Add("Kies/vul een concrete map of categorie in voor deze regel.");
        if (rule.Kind == RuleKind.WeekdayRestriction && !SplitTokens186(rule.Qualifier).Any())
            warnings.Add("Vul de toegestane dagen in, bv. Ma,Di,Wo,Do,Vr.");
        if (rule.Kind == RuleKind.LibraryQueryFilter && string.IsNullOrWhiteSpace(rule.Qualifier))
            warnings.Add("Vul een bibliotheekfilter in, bv. genre=House;year>=2020.");
        if ((rule.Kind is RuleKind.StartDateRestriction or RuleKind.EndDateRestriction) && !TryRuleDate186(rule.Qualifier, out _))
            warnings.Add("Vul een geldige datum in, bv. 14/08/2026.");
        if ((rule.Kind is RuleKind.RequireAttribute or RuleKind.ExcludeAttribute) && string.IsNullOrWhiteSpace(rule.Qualifier))
            warnings.Add("Vul de attribuutwaarde in die verplicht/uitgesloten is.");
        if (rule.StartHour < 0 || rule.StartHour > 23 || rule.EndHour < 0 || rule.EndHour > 24)
            warnings.Add("Uren moeten tussen 0 en 24 liggen.");
        return warnings;
    }

    public void EditSelectedRule185_Click(object sender, RoutedEventArgs e)
    {
        if (RulesGrid.SelectedItem is not SchedulerRule rule)
        {
            MessageBox.Show(this, "Selecteer eerst een regel.", "Rotation One", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OpenRuleEditor185(rule);
    }

    public void RulesGrid_MouseDoubleClick185(object sender, MouseButtonEventArgs e)
    {
        if (RulesGrid.SelectedItem is SchedulerRule rule) OpenRuleEditor185(rule);
    }

    void OpenRuleEditor185(SchedulerRule rule)
    {
        var spec = RuleSpec185(rule);
        var choice = _ruleChoices.FirstOrDefault(x => x.Value == rule.Kind);
        var window = new Window
        {
            Title = "Rotation One – Regel bewerken",
            Owner = this,
            Width = 760,
            Height = 760,
            MinWidth = 660,
            MinHeight = 620,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("Bg")
        };

        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        window.Content = root;

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(new TextBlock { Text = "Regel bewerken", FontSize = 25, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Text") });
        var explanationText185 = new TextBlock { Text = choice?.Explanation ?? FriendlyKind185(rule.Kind), TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 4, 0, 0) };
        header.Children.Add(explanationText185);
        Grid.SetRow(header, 0); root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 1); root.Children.Add(scroll);
        var form = new StackPanel(); scroll.Content = form;

        var enabled = new CheckBox { Content = "Regel actief", IsChecked = rule.Enabled, Margin = new Thickness(2, 0, 0, 10) };
        form.Children.Add(enabled);

        TextBox name = new() { Text = rule.Name };
        AddField185(form, "Naam", name, "Geef de regel een naam die de echte instelling beschrijft, bv. ‘OLD C – track 60 uur’. ");

        var kindBox185 = new ComboBox { ItemsSource = _ruleChoices, DisplayMemberPath = "Label", SelectedItem = choice, IsTextSearchEnabled = true };
        AddField185(form, "Regeltype", kindBox185, "Je kunt een bestaande regel rechtstreeks naar een ander regeltype wijzigen. De invoervelden hieronder passen zich onmiddellijk aan het gekozen type aan.");

        var scope = new ComboBox { ItemsSource = Enum.GetValues(typeof(RuleScope)), SelectedItem = rule.Scope };
        AddField185(form, "Geldt voor", scope, "Kies Globaal, Folder, Category, Program, MusicBlock of Song. Voor een mapregel kies je normaal Folder.");

        var scopeValueChoices = new[] { "Alle" }
            .Concat(_stations.Select(x => x.Name))
            .Concat(_folders.Select(x => string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath))
            .Concat(_musicBlocks.Select(x => x.Name))
            .Concat(_hourTemplates.Select(x => x.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        var scopeValue = new ComboBox { ItemsSource = scopeValueChoices, IsEditable = true, Text = rule.ScopeValue ?? "Alle" };
        AddField185(form, "Doel / map / programma", scopeValue, "Bij Folder kies je hier exact de bibliotheekmap waarop de regel moet gelden.");

        var itemType = new ComboBox { ItemsSource = new[] { "Song", "Jingle", "Sweeper", "Imaging", "Promo", "Voicetrack", "Nieuws", "Commercial", "Commando", "Alle" }, SelectedItem = rule.AppliesToCsv };
        if (itemType.SelectedItem is null) itemType.Text = rule.AppliesToCsv;
        AddField185(form, "Itemtype", itemType, "Voor muziekregels is ‘Song’ meestal correct.");

        var mode = new ComboBox { ItemsSource = new[] { "Onbreekbaar", "Breekbaar 1", "Breekbaar 2", "Optimum doel" }, SelectedItem = rule.Mode };
        AddField185(form, "Prioriteit", mode, "Onbreekbaar = harde blokkade. Breekbaar/Optimum beïnvloedt de score maar kan indien nodig worden overtreden.");

        // 1.4.89: regeltype is nu echt bewerkbaar. Deze host wordt opnieuw opgebouwd
        // zodra de gebruiker een ander type kiest, zodat alleen relevante velden zichtbaar zijn.
        var kindSettingsHost185 = new StackPanel();
        form.Children.Add(kindSettingsHost185);
        ComboBox? metadata = null;
        TextBox? qualifier = null;
        TextBox? primary = null;
        ComboBox? primaryUnit = null;
        TextBox? secondary = null;
        ComboBox? secondaryUnit = null;

        void RebuildKindSettings185(RuleKindChoice selectedChoice185)
        {
            choice = selectedChoice185;
            var tempRule185 = new SchedulerRule
            {
                Kind = selectedChoice185.Value, Value = rule.Value, SecondaryValue = rule.SecondaryValue,
                Qualifier = rule.Qualifier, MetadataField = rule.MetadataField
            };
            spec = RuleSpec185(tempRule185);
            explanationText185.Text = selectedChoice185.Explanation;
            kindSettingsHost185.Children.Clear();
            metadata = null; qualifier = null; primary = null; primaryUnit = null; secondary = null; secondaryUnit = null;

            if (spec.MetadataVisible)
            {
                metadata = new ComboBox { ItemsSource = _metadataRuleFields, IsEditable = true, Text = rule.MetadataField };
                AddField185(kindSettingsHost185, "Metadata veld", metadata, "Bijvoorbeeld Taal, Genre, Mood, BPM, Jaar, Populariteit, Last.fm tags of Discogs stijl.");
            }

            if (spec.QualifierVisible)
            {
                qualifier = new TextBox { Text = rule.Qualifier ?? "" };
                AddField185(kindSettingsHost185, spec.QualifierLabel, qualifier, "Laat leeg als de regel automatisch de waarde van de kandidaat moet gebruiken; vul alleen iets in als je één specifieke waarde bedoelt.");
            }

            if (spec.PrimaryVisible)
            {
                var displayUnit = UnitForDisplay185(spec.PrimaryStorageUnit, rule.Value);
                primary = new TextBox { Text = DisplayValue185(rule.Value, spec.PrimaryStorageUnit, displayUnit), MinWidth = 160 };
                primaryUnit = new ComboBox { ItemsSource = Units185(spec.PrimaryStorageUnit), SelectedItem = displayUnit, Width = 120, Margin = new Thickness(8, 0, 0, 0) };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(primary); row.Children.Add(primaryUnit);
                AddField185(kindSettingsHost185, spec.PrimaryLabel, row, $"Rotation One zet dit automatisch om naar de interne {spec.PrimaryStorageUnit}-waarde.");
            }

            if (!string.IsNullOrWhiteSpace(spec.SecondaryLabel))
            {
                var secondaryStored = rule.SecondaryValue;
                if (selectedChoice185.Value == RuleKind.SameHourOfDayProtection && secondaryStored == 0) secondaryStored = 30;
                if (selectedChoice185.Value == RuleKind.MaximumPopularSongsPerHour && secondaryStored == 0) secondaryStored = 70;
                if (selectedChoice185.Value == RuleKind.MaximumSlowSongsPerHour && secondaryStored == 0) secondaryStored = 105;
                if (selectedChoice185.Value == RuleKind.MaximumNewSongsPerHour && secondaryStored == 0) secondaryStored = 1;
                var unit = UnitForDisplay185(spec.SecondaryStorageUnit, secondaryStored);
                secondary = new TextBox { Text = DisplayValue185(secondaryStored, spec.SecondaryStorageUnit, unit), MinWidth = 160 };
                secondaryUnit = new ComboBox { ItemsSource = Units185(spec.SecondaryStorageUnit), SelectedItem = unit, Width = 120, Margin = new Thickness(8, 0, 0, 0) };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(secondary); row.Children.Add(secondaryUnit);
                AddField185(kindSettingsHost185, spec.SecondaryLabel, row, "Alleen zichtbaar voor regeltypes die echt een tweede instelling nodig hebben.");
            }
        }

        if (choice is not null) RebuildKindSettings185(choice);
        kindBox185.SelectionChanged += (_, _) =>
        {
            if (kindBox185.SelectedItem is RuleKindChoice selectedChoice185) RebuildKindSettings185(selectedChoice185);
        };

        var days = new TextBox { Text = rule.DaysCsv };
        AddField185(form, "Dagen", days, "Ma,Di,Wo,Do,Vr,Za,Zo. Meestal wordt dit vanuit de regelgroep overgenomen.");
        var hoursPanel = new StackPanel { Orientation = Orientation.Horizontal };
        var from = new TextBox { Text = rule.StartHour.ToString(CultureInfo.InvariantCulture), Width = 90 };
        var to = new TextBox { Text = rule.EndHour.ToString(CultureInfo.InvariantCulture), Width = 90, Margin = new Thickness(8, 0, 0, 0) };
        hoursPanel.Children.Add(from); hoursPanel.Children.Add(new TextBlock { Text = "  tot  ", VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("Muted") }); hoursPanel.Children.Add(to);
        AddField185(form, "Actieve uren", hoursPanel, "Gebruik 0 tot 24. Bijvoorbeeld 6 tot 10 = alleen 06:00–10:00.");

        var validation = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 8), Foreground = (Brush)FindResource("Accent2") };
        var existingWarnings = ValidateRule185(rule);
        validation.Text = existingWarnings.Count == 0 ? "✓ Huidige regelconfiguratie ziet er logisch uit." : "⚠ " + string.Join("\n⚠ ", existingWarnings);
        form.Children.Add(validation);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var cancel = new Button { Content = "Annuleren", MinWidth = 110 };
        var save = new Button { Content = "Regel opslaan", MinWidth = 140 };
        cancel.Click += (_, _) => window.Close();
        save.Click += (_, _) =>
        {
            var errors = new List<string>();
            if (kindBox185.SelectedItem is not RuleKindChoice selectedKind185)
            {
                MessageBox.Show(window, "Kies eerst een regeltype.", "Controleer de regel", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            choice = selectedKind185;
            spec = RuleSpec185(new SchedulerRule { Kind = selectedKind185.Value, Value = rule.Value, SecondaryValue = rule.SecondaryValue });
            if (primary is not null)
            {
                var unit = primaryUnit?.SelectedItem?.ToString() ?? spec.PrimaryStorageUnit;
                if (!TryStoredValue185(primary.Text, spec.PrimaryStorageUnit, unit, out var value))
                    errors.Add($"'{spec.PrimaryLabel}' is geen geldige waarde.");
                else rule.Value = value;
            }

            if (secondary is not null)
            {
                var unit = secondaryUnit?.SelectedItem?.ToString() ?? spec.SecondaryStorageUnit;
                if (!TryStoredValue185(secondary.Text, spec.SecondaryStorageUnit, unit, out var second))
                    errors.Add($"'{spec.SecondaryLabel}' is geen geldige waarde.");
                else rule.SecondaryValue = second;
            }

            if (!int.TryParse(from.Text.Trim(), out var start) || start < 0 || start > 23) errors.Add("'Van' moet tussen 0 en 23 liggen.");
            if (!int.TryParse(to.Text.Trim(), out var end) || end < 0 || end > 24) errors.Add("'Tot' moet tussen 0 en 24 liggen.");
            if (errors.Count > 0)
            {
                MessageBox.Show(window, string.Join("\n", errors), "Controleer de regel", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            rule.Kind = selectedKind185.Value;
            rule.Enabled = enabled.IsChecked == true;
            rule.Name = string.IsNullOrWhiteSpace(name.Text) ? (choice?.Label ?? "Nieuwe regel") : name.Text.Trim();
            rule.Scope = scope.SelectedItem is RuleScope rs ? rs : rule.Scope;
            rule.ScopeValue = string.IsNullOrWhiteSpace(scopeValue.Text) ? "Alle" : scopeValue.Text.Trim();
            rule.AppliesToCsv = string.IsNullOrWhiteSpace(itemType.Text) ? "Song" : itemType.Text.Trim();
            rule.Mode = mode.SelectedItem?.ToString() ?? rule.Mode;
            if (metadata is not null) rule.MetadataField = metadata.Text.Trim();
            else rule.MetadataField = "";
            if (qualifier is not null) rule.Qualifier = qualifier.Text.Trim();
            else rule.Qualifier = "";
            if (secondary is null) rule.SecondaryValue = 0;
            rule.DaysCsv = string.IsNullOrWhiteSpace(days.Text) ? AllRuleDays170 : days.Text.Trim();
            rule.StartHour = start;
            rule.EndHour = end;

            var warnings = ValidateRule185(rule);
            if (warnings.Count > 0)
            {
                var answer = MessageBox.Show(window,
                    "De regel kan worden opgeslagen, maar Rotation One ziet dit:\n\n• " + string.Join("\n• ", warnings) + "\n\nToch opslaan?",
                    "Regelcontrole", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes) return;
            }

            RulesGrid.Items.Refresh();
            RuleHelpText.Text = $"{choice?.Label ?? rule.Kind.ToString()}\n\nInstelling: {rule.SettingDisplay}\nScope: {rule.Scope} • {rule.ScopeValue}\nStation: {rule.StationDisplay}\nActief: {rule.DaysCsv} • {rule.TimeWindowDisplay}";
            StatusText.Text = $"Regel opgeslagen: {rule.Name} • {rule.SettingDisplay}";
            window.DialogResult = true;
        };
        buttons.Children.Add(cancel); buttons.Children.Add(save);
        Grid.SetRow(buttons, 2); root.Children.Add(buttons);
        window.ShowDialog();
    }

    static void AddField185(Panel form, string label, UIElement control, string help)
    {
        var box = new StackPanel { Margin = new Thickness(0, 0, 0, 11) };
        box.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(214, 228, 255)), Margin = new Thickness(2, 0, 0, 3) });
        box.Children.Add(control);
        if (!string.IsNullOrWhiteSpace(help)) box.Children.Add(new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), FontSize = 11, Margin = new Thickness(2, 3, 0, 0) });
        form.Children.Add(box);
    }

    public void TestSelectedRule185_Click(object sender, RoutedEventArgs e)
    {
        if (RulesGrid.SelectedItem is not SchedulerRule rule)
        {
            RuleDiagnosticsText.Text = "Selecteer eerst een regel in de middelste tabel.";
            return;
        }
        if (RulesEffectiveStationBox.SelectedItem is not RuleStationChoice170 stationChoice || !stationChoice.StationId.HasValue)
        {
            RuleDiagnosticsText.Text = "Kies rechts eerst een echt station voor de regelaudit.";
            return;
        }
        var station = StationLabel170(stationChoice.StationId);
        var date = RuleTestDatePicker.SelectedDate ?? PlanningDate;
        if (!TimeSpan.TryParse(RuleTestTimeEdit.Text, CultureInfo.CurrentCulture, out var time) && !TimeSpan.TryParse(RuleTestTimeEdit.Text, CultureInfo.InvariantCulture, out time))
            time = TimeSpan.FromHours(DateTime.Now.Hour);
        var when = date.Date.Add(time);
        var hour = _hours.FirstOrDefault(x => StationNamesEqual(x.Station, station) && x.HourStart.Date == date.Date && x.HourStart.Hour == when.Hour);
        RuleDiagnosticsText.Text = ExplainSingleRule185(rule, station, when, hour, _selectedSong);
    }

    string ExplainSingleRule185(SchedulerRule rule, string station, DateTime when, HourBlock? hour, Song? song)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"REGELTEST • {rule.Name}");
        sb.AppendLine($"Type: {FriendlyKind185(rule.Kind)}");
        sb.AppendLine($"Instelling: {rule.SettingDisplay}");
        sb.AppendLine($"Station/context: {station} • {when:ddd dd/MM/yyyy HH:mm}");
        sb.AppendLine($"Scope: {rule.Scope} • {rule.ScopeValue}");
        sb.AppendLine($"Groep: {RuleGroupPath170(rule.Id)}");
        sb.AppendLine(new string('─', 68));

        foreach (var w in ValidateRule185(rule)) sb.AppendLine("⚠ " + w);
        if (!rule.Enabled) { sb.AppendLine("✕ NIET ACTIEF – de regel staat uit."); return sb.ToString(); }
        if (!RuleStationLinkMatches170(rule, station)) { sb.AppendLine("✕ NIET ACTIEF – gekoppeld aan een ander station."); return sb.ToString(); }
        if (!rule.AppliesAt(when)) { sb.AppendLine($"✕ NIET ACTIEF – buiten {rule.DaysCsv} • {rule.TimeWindowDisplay}."); return sb.ToString(); }
        if (!PlannerSupportsRule185(rule.Kind)) { sb.AppendLine("✕ NIET UITGEVOERD – dit regeltype is nog niet aan de planner-engine gekoppeld."); return sb.ToString(); }
        if (song is null && rule.Scope is RuleScope.Folder or RuleScope.Category or RuleScope.Song)
        {
            sb.AppendLine("○ CONDITIONEEL – deze regel wordt per kandidaat-song getest.");
            sb.AppendLine("Selecteer een song in Database om exact te zien of de song onder deze scope valt en of hij geblokkeerd wordt.");
            return sb.ToString();
        }
        if (song is not null)
        {
            sb.AppendLine($"Kandidaat: {song.Artist} – {song.Title}");
            if (!rule.AppliesToItemType(song.ItemType)) { sb.AppendLine($"✕ NIET ACTIEF – itemtype '{song.ItemType}' valt buiten '{rule.AppliesToCsv}'."); return sb.ToString(); }
            if (!ItemTypeProfileAllowsRule(rule, song)) { sb.AppendLine("✕ NIET ACTIEF – het itemtype-profiel in Settings schakelt deze regelfamilie uit."); return sb.ToString(); }
            if (!RuleScopeMatches(rule, song, station, hour)) { sb.AppendLine("✕ NIET ACTIEF – deze song valt niet onder de gekozen map/categorie/scope."); return sb.ToString(); }
        }
        else if (!RuleScopeMatches(rule, null, station, hour))
        {
            sb.AppendLine("○ CONDITIONEEL – programma/map/song-context ontbreekt voor een exacte test.");
            return sb.ToString();
        }

        var active = ActiveRules(when, song, station, hour).ToList();
        if (!active.Any(x => x.Id == rule.Id))
        {
            sb.AppendLine("↳ OVERSCHREVEN – dezelfde soort regel heeft in deze context een specifiekere of strengere bronregel.");
            var winner = active.FirstOrDefault(x => x.Kind == rule.Kind && string.Equals(x.Qualifier?.Trim(), rule.Qualifier?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (winner is not null) sb.AppendLine($"Winnende regel: {winner.Name} • {winner.SettingDisplay} • {RuleGroupPath170(winner.Id)}");
            return sb.ToString();
        }

        sb.AppendLine("✓ ACTIEF – deze regel zit in de exacte regelset die de planner voor deze context gebruikt.");
        if (song is not null && rule.HardRule)
        {
            var reasons = ExplainHardRuleBlocks(song, when, station, hour);
            var related = reasons.Where(x => x.Contains(rule.Name, StringComparison.OrdinalIgnoreCase)
                || x.Contains(rule.Kind.ToString(), StringComparison.OrdinalIgnoreCase)
                || (rule.Kind == RuleKind.MinimumArtistSeparation && x.Contains("Artiestscheiding", StringComparison.OrdinalIgnoreCase))).ToList();
            if (related.Count > 0)
            {
                sb.AppendLine("✕ De geselecteerde song wordt door deze/hiermee samenhangende harde regel geblokkeerd:");
                foreach (var reason in related) sb.AppendLine("  • " + reason);
            }
            else sb.AppendLine("✓ De geselecteerde song veroorzaakt op dit moment geen blokkering door deze regel.");
        }
        return sb.ToString();
    }

    string BuildAllRulesAudit185(string station, DateTime when, HourBlock? hour, Song? song)
    {
        var flattened = _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).ToList();
        var exactActive = ActiveRules(when, song, station, hour, flattened).ToList();
        var activeIds = exactActive.Select(x => x.Id).ToHashSet();
        var sb = new StringBuilder();
        sb.AppendLine($"EFFECTIEVE REGELS • {station} • {when:ddd dd/MM/yyyy HH:mm}");
        sb.AppendLine(song is null
            ? "Kandidaat: geen song geselecteerd – map/categorie/song-regels worden als CONDITIONEEL getoond, niet verborgen."
            : $"Kandidaat: {song.Artist} – {song.Title} • {song.Category}");
        sb.AppendLine(new string('─', 76));

        var shown = 0; var activeCount = 0; var conditional = 0; var inactive = 0; var unsupported = 0; var overridden = 0;
        foreach (var pair in flattened.OrderBy(x => RuleGroupPath170(x.Rule.Id)).ThenBy(x => x.Rule.Name))
        {
            var rule = pair.Rule;
            // Toon globale regels + regels voor dit station. Regels die expliciet bij een ander station horen worden onderaan geteld maar niet vervuilend uitgeschreven.
            if (!RuleStationLinkMatches170(rule, station) && rule.StationId.HasValue) continue;
            shown++;
            string status;
            if (!rule.Enabled) { status = "○ UIT"; inactive++; }
            else if (!RuleStationLinkMatches170(rule, station)) { status = "– ANDER STATION"; inactive++; }
            else if (!rule.AppliesAt(when)) { status = "– BUITEN DAG/UUR"; inactive++; }
            else if (!PlannerSupportsRule185(rule.Kind)) { status = "⚠ NIET GEÏMPLEMENTEERD"; unsupported++; }
            else if (song is null && rule.Scope is RuleScope.Folder or RuleScope.Category or RuleScope.Song)
            { status = "◇ CONDITIONEEL PER SONG"; conditional++; }
            else if (song is not null && !rule.AppliesToItemType(song.ItemType)) { status = "– ITEMTYPE"; inactive++; }
            else if (song is not null && !ItemTypeProfileAllowsRule(rule, song)) { status = "– ITEMTYPE-PROFIEL"; inactive++; }
            else if (!RuleScopeMatches(rule, song, station, hour)) { status = song is null ? "◇ CONTEXT NODIG" : "– SCOPE MATCHT NIET"; if (song is null) conditional++; else inactive++; }
            else if (activeIds.Contains(rule.Id)) { status = "✓ ACTIEF"; activeCount++; }
            else { status = "↳ OVERSCHREVEN"; overridden++; }

            sb.AppendLine($"{status} • {rule.Name} • {rule.SettingDisplay}");
            sb.AppendLine($"    {RuleGroupPath170(rule.Id)} • {rule.StationDisplay} • {rule.Scope}: {rule.ScopeValue} • {rule.DaysCsv} {rule.TimeWindowDisplay} • {rule.Mode}");
            var warnings = ValidateRule185(rule);
            foreach (var warning in warnings.Where(x => !x.StartsWith("Dit regeltype", StringComparison.OrdinalIgnoreCase))) sb.AppendLine("    ⚠ " + warning);
        }

        sb.AppendLine();
        sb.AppendLine($"SAMENVATTING • {shown} regel(s) getoond • ✓ {activeCount} actief • ◇ {conditional} conditioneel • ↳ {overridden} overschreven • ⚠ {unsupported} niet geïmplementeerd • {inactive} niet actief");
        if (song is not null)
        {
            var blocked = ExplainHardRuleBlocks(song, when, station, hour);
            sb.AppendLine();
            sb.AppendLine("HARD-RULE RESULTAAT VOOR DEZE SONG");
            if (blocked.Count == 0) sb.AppendLine("✓ Geen harde blokkering gevonden.");
            else foreach (var reason in blocked) sb.AppendLine("✕ " + reason);
        }
        return sb.ToString();
    }

    string BuildDayAudit185(string station, DateTime date)
    {
        var hours = GetStationPlannedHoursForDay(station, date.Date).OrderBy(x => x.HourStart).ToList();
        if (hours.Count == 0) return $"Geen geplande uren gevonden voor {station} op {date:dd/MM/yyyy}. Plan eerst de dag en voer de test opnieuw uit.";

        var sb = new StringBuilder();
        var songsChecked = 0; var songsWithIssues = 0; var totalReasons = 0;
        sb.AppendLine($"REGELAUDIT • {station} • {date:dddd dd/MM/yyyy}");
        sb.AppendLine("Deze audit gebruikt dezelfde ExplainHardRuleBlocks-logica als de kandidaatselectie en telt geen toekomstige history-records mee.");
        sb.AppendLine(new string('─', 76));
        foreach (var hour in hours)
        {
            var hourIssues = new List<(PlaylistItem Item, List<string> Reasons)>();
            foreach (var item in hour.Items.Where(x => x.SongId.HasValue).OrderBy(x => x.Start))
            {
                var song = CachedSong(item.SongId);
                if (song is null) continue;
                songsChecked++;
                var reasons = ExplainHardRuleBlocks(song, item.Start, station, hour);
                if (reasons.Count == 0) continue;
                songsWithIssues++;
                totalReasons += reasons.Count;
                hourIssues.Add((item, reasons));
            }
            var countSongs = hour.Items.Count(x => x.SongId.HasValue);
            if (hourIssues.Count == 0) sb.AppendLine($"{hour.HourStart:HH:00} • {countSongs} songs • ✓ 0 harde overtredingen");
            else
            {
                sb.AppendLine($"{hour.HourStart:HH:00} • {countSongs} songs • ✕ {hourIssues.Count} song(s) met {hourIssues.Sum(x => x.Reasons.Count)} regelconflict(en)");
                foreach (var issue in hourIssues.Take(4))
                {
                    sb.AppendLine($"    {issue.Item.Start:HH:mm:ss} • {issue.Item.Artist} – {issue.Item.Title}");
                    foreach (var reason in issue.Reasons.Take(3)) sb.AppendLine("      ✕ " + reason);
                }
                if (hourIssues.Count > 4) sb.AppendLine($"    … nog {hourIssues.Count - 4} song(s) met conflicten");
            }
        }
        sb.AppendLine();
        sb.AppendLine($"TOTAAL • {songsChecked} songs gecontroleerd • {songsWithIssues} song(s) met conflict • {totalReasons} concrete regelconflict(en)");
        sb.AppendLine(totalReasons == 0 ? "✓ De geplande dag voldoet aan de harde regels die de planner-engine daadwerkelijk uitvoert." : "Gebruik 'Effectieve regels' of 'Test geselecteerde regel' om per context de bron en reden te zien.");
        return sb.ToString();
    }
}
