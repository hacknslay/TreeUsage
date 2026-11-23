using Avalonia.Media;

namespace TreeUsage.App.Theming;

/// <summary>All colors of one application theme.</summary>
public sealed record ThemePalette
{
    public required AppTheme Id { get; init; }
    public required string DisplayName { get; init; }
    public required bool IsDark { get; init; }

    // Surfaces
    public required Color Background { get; init; }
    public required Color Chrome { get; init; }
    public required Color Toolbar { get; init; }
    public required Color PathBar { get; init; }
    public required Color Panel { get; init; }
    public required Color PanelAlt { get; init; }
    public required Color Card { get; init; }
    public required Color Divider { get; init; }
    public required Color Input { get; init; }

    // Text
    public required Color TextPrimary { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color TextMuted { get; init; }
    public required Color TextDisabled { get; init; }

    // Accent
    public required Color Accent { get; init; }
    public required Color AccentHover { get; init; }
    public required Color AccentPressed { get; init; }
    public required Color OnAccent { get; init; }

    // Controls
    public required Color Control { get; init; }
    public required Color ControlHover { get; init; }
    public required Color ControlPressed { get; init; }
    public required Color ControlBorder { get; init; }

    // Lists and data
    public required Color RowHover { get; init; }
    public required Color Selection { get; init; }
    public required Color SelectionText { get; init; }
    public required Color BarTrack { get; init; }
    public required Color Warning { get; init; }
    public required Color FolderIcon { get; init; }

    // Charts
    /// <summary>Categorical colors for chart slices/series (at least 3:1 against panels and cards).</summary>
    public required IReadOnlyList<Color> ChartSeries { get; init; }
}

/// <summary>The four built-in themes.</summary>
public static class ThemePalettes
{
    public static ThemePalette GraphiteEmerald { get; } = new()
    {
        Id = AppTheme.GraphiteEmerald,
        DisplayName = "Graphite & Emerald",
        IsDark = true,
        Background = Color.Parse("#121417"),
        Chrome = Color.Parse("#0D0F11"),
        Toolbar = Color.Parse("#181B1F"),
        PathBar = Color.Parse("#15181B"),
        Panel = Color.Parse("#121417"),
        PanelAlt = Color.Parse("#16191D"),
        Card = Color.Parse("#1C2025"),
        Divider = Color.Parse("#262A30"),
        Input = Color.Parse("#0F1113"),
        TextPrimary = Color.Parse("#E6E8EB"),
        TextSecondary = Color.Parse("#8B929C"),
        TextMuted = Color.Parse("#6B727C"),
        TextDisabled = Color.Parse("#5A616B"),
        Accent = Color.Parse("#3DBE8B"),
        AccentHover = Color.Parse("#52CC9B"),
        AccentPressed = Color.Parse("#2FA577"),
        OnAccent = Color.Parse("#08130E"),
        Control = Color.Parse("#1F2328"),
        ControlHover = Color.Parse("#262B31"),
        ControlPressed = Color.Parse("#1A1D21"),
        ControlBorder = Color.Parse("#2C3138"),
        RowHover = Color.Parse("#1B1F24"),
        Selection = Color.Parse("#1E3A2E"),
        SelectionText = Color.Parse("#EAF7F0"),
        BarTrack = Color.Parse("#2A2F36"),
        Warning = Color.Parse("#E8B04B"),
        FolderIcon = Color.Parse("#C9A46A"),
        ChartSeries = [Color.Parse("#3DBE8B"), Color.Parse("#4C9AFF"), Color.Parse("#E8B04B"), Color.Parse("#E5677A"), Color.Parse("#9B7BE0"), Color.Parse("#2BB3C0"), Color.Parse("#D98C5F"), Color.Parse("#8FBF5A")],
    };

    public static ThemePalette MidnightAzure { get; } = new()
    {
        Id = AppTheme.MidnightAzure,
        DisplayName = "Midnight & Azure",
        IsDark = true,
        Background = Color.Parse("#0E141B"),
        Chrome = Color.Parse("#0A0F14"),
        Toolbar = Color.Parse("#121A23"),
        PathBar = Color.Parse("#111821"),
        Panel = Color.Parse("#0E141B"),
        PanelAlt = Color.Parse("#101720"),
        Card = Color.Parse("#16202B"),
        Divider = Color.Parse("#1F2A36"),
        Input = Color.Parse("#0B1117"),
        TextPrimary = Color.Parse("#E3E9F0"),
        TextSecondary = Color.Parse("#8B9DB2"),
        TextMuted = Color.Parse("#66788C"),
        TextDisabled = Color.Parse("#4F5E6E"),
        Accent = Color.Parse("#4C9AFF"),
        AccentHover = Color.Parse("#6AADFF"),
        AccentPressed = Color.Parse("#3A86EB"),
        OnAccent = Color.Parse("#06111F"),
        Control = Color.Parse("#18222D"),
        ControlHover = Color.Parse("#1F2B38"),
        ControlPressed = Color.Parse("#141C25"),
        ControlBorder = Color.Parse("#2A3746"),
        RowHover = Color.Parse("#141E29"),
        Selection = Color.Parse("#16304F"),
        SelectionText = Color.Parse("#EAF2FF"),
        BarTrack = Color.Parse("#22303F"),
        Warning = Color.Parse("#F2A65A"),
        FolderIcon = Color.Parse("#7E9BC0"),
        ChartSeries = [Color.Parse("#4C9AFF"), Color.Parse("#3DBE8B"), Color.Parse("#F2A65A"), Color.Parse("#E5677A"), Color.Parse("#A58BEA"), Color.Parse("#36C2CF"), Color.Parse("#D9C25F"), Color.Parse("#8FBF5A")],
    };

    public static ThemePalette NordicLight { get; } = new()
    {
        Id = AppTheme.NordicLight,
        DisplayName = "Nordic Light",
        IsDark = false,
        Background = Color.Parse("#F4F5F7"),
        Chrome = Color.Parse("#E9EBEE"),
        Toolbar = Color.Parse("#FFFFFF"),
        PathBar = Color.Parse("#FAFBFC"),
        Panel = Color.Parse("#FFFFFF"),
        PanelAlt = Color.Parse("#F7F8FA"),
        Card = Color.Parse("#FFFFFF"),
        Divider = Color.Parse("#DDE1E6"),
        Input = Color.Parse("#FFFFFF"),
        TextPrimary = Color.Parse("#1C2026"),
        TextSecondary = Color.Parse("#5D6672"),
        TextMuted = Color.Parse("#8A929C"),
        TextDisabled = Color.Parse("#A3ABB5"),
        Accent = Color.Parse("#0F7B6C"),
        AccentHover = Color.Parse("#138A79"),
        AccentPressed = Color.Parse("#0A5E53"),
        OnAccent = Color.Parse("#FFFFFF"),
        Control = Color.Parse("#F4F5F7"),
        ControlHover = Color.Parse("#EBEDF0"),
        ControlPressed = Color.Parse("#E2E5E9"),
        ControlBorder = Color.Parse("#D3D8DE"),
        RowHover = Color.Parse("#F0F2F4"),
        Selection = Color.Parse("#DDEFEA"),
        SelectionText = Color.Parse("#0B3D36"),
        BarTrack = Color.Parse("#E6E9ED"),
        Warning = Color.Parse("#B4540A"),
        FolderIcon = Color.Parse("#D9A441"),
        ChartSeries = [Color.Parse("#0F7B6C"), Color.Parse("#2F6FD0"), Color.Parse("#B4630A"), Color.Parse("#C2405A"), Color.Parse("#7656C9"), Color.Parse("#1C7F8C"), Color.Parse("#8A6D00"), Color.Parse("#4D8A2A")],
    };

    public static ThemePalette CharcoalCopper { get; } = new()
    {
        Id = AppTheme.CharcoalCopper,
        DisplayName = "Charcoal & Copper",
        IsDark = true,
        Background = Color.Parse("#171513"),
        Chrome = Color.Parse("#110F0E"),
        Toolbar = Color.Parse("#1D1A17"),
        PathBar = Color.Parse("#1A1715"),
        Panel = Color.Parse("#171513"),
        PanelAlt = Color.Parse("#1B1816"),
        Card = Color.Parse("#221E1B"),
        Divider = Color.Parse("#2E2925"),
        Input = Color.Parse("#12100F"),
        TextPrimary = Color.Parse("#EDE6DF"),
        TextSecondary = Color.Parse("#A0958B"),
        TextMuted = Color.Parse("#7A6F66"),
        TextDisabled = Color.Parse("#5E554E"),
        Accent = Color.Parse("#D4894A"),
        AccentHover = Color.Parse("#DE9A60"),
        AccentPressed = Color.Parse("#BD773C"),
        OnAccent = Color.Parse("#1A0F06"),
        Control = Color.Parse("#241F1C"),
        ControlHover = Color.Parse("#2B2522"),
        ControlPressed = Color.Parse("#1F1B18"),
        ControlBorder = Color.Parse("#3A332E"),
        RowHover = Color.Parse("#201C19"),
        Selection = Color.Parse("#3A2A1E"),
        SelectionText = Color.Parse("#FBEFE3"),
        BarTrack = Color.Parse("#322C27"),
        Warning = Color.Parse("#E8B86A"),
        FolderIcon = Color.Parse("#B8936A"),
        ChartSeries = [Color.Parse("#D4894A"), Color.Parse("#6FA8DC"), Color.Parse("#8FBF5A"), Color.Parse("#E5677A"), Color.Parse("#B08FD9"), Color.Parse("#4FB8B0"), Color.Parse("#E8B86A"), Color.Parse("#C97B9E")],
    };

    /// <summary>All concrete themes in display order.</summary>
    public static IReadOnlyList<ThemePalette> All { get; } = [GraphiteEmerald, MidnightAzure, NordicLight, CharcoalCopper];

    public static ThemePalette Get(AppTheme theme) =>
        All.FirstOrDefault(p => p.Id == theme)
        ?? throw new ArgumentOutOfRangeException(nameof(theme), theme, "Not a concrete theme; resolve it first.");
}
