using Avalonia.Controls;
using Avalonia.Media;

namespace TreeUsage.App.Theming;

/// <summary>Turns a <see cref="ThemePalette"/> into the resources used by the views and the Fluent theme.</summary>
public static class ThemeResources
{
    /// <summary>Application brush keys referenced with DynamicResource in the views.</summary>
    public static readonly IReadOnlyList<string> AppBrushKeys =
    [
        "AppBackgroundBrush", "ChromeBrush", "ToolbarBrush", "PathBarBrush", "PanelBrush", "PanelAltBrush",
        "CardBrush", "DividerBrush", "InputBrush", "TextPrimaryBrush", "TextSecondaryBrush", "TextMutedBrush",
        "AccentBrush", "OnAccentBrush", "ControlBrush", "ControlBorderBrush", "RowHoverBrush", "SelectionBrush",
        "SelectionTextBrush", "BarTrackBrush", "BarFillBrush", "WarningBrush", "FolderIconBrush",
        "ChartOthersBrush", "ChartFreeBrush", .. Enumerable.Range(0, ChartSeriesCount).Select(ChartSeriesKey),
    ];

    /// <summary>Number of categorical chart colors each palette provides.</summary>
    public const int ChartSeriesCount = 8;

    /// <summary>Resource key of the chart color with the given index (wraps around).</summary>
    public static string ChartSeriesKey(int index) => $"ChartSeries{index % ChartSeriesCount}Brush";

    public static ResourceDictionary Build(ThemePalette p)
    {
        var d = new ResourceDictionary();

        void Brush(string key, Color color) => d[key] = new SolidColorBrush(color);

        // Application tokens
        Brush("AppBackgroundBrush", p.Background);
        Brush("ChromeBrush", p.Chrome);
        Brush("ToolbarBrush", p.Toolbar);
        Brush("PathBarBrush", p.PathBar);
        Brush("PanelBrush", p.Panel);
        Brush("PanelAltBrush", p.PanelAlt);
        Brush("CardBrush", p.Card);
        Brush("DividerBrush", p.Divider);
        Brush("InputBrush", p.Input);
        Brush("TextPrimaryBrush", p.TextPrimary);
        Brush("TextSecondaryBrush", p.TextSecondary);
        Brush("TextMutedBrush", p.TextMuted);
        Brush("AccentBrush", p.Accent);
        Brush("OnAccentBrush", p.OnAccent);
        Brush("ControlBrush", p.Control);
        Brush("ControlBorderBrush", p.ControlBorder);
        Brush("RowHoverBrush", p.RowHover);
        Brush("SelectionBrush", p.Selection);
        Brush("SelectionTextBrush", p.SelectionText);
        Brush("BarTrackBrush", p.BarTrack);
        Brush("BarFillBrush", p.Accent);
        Brush("WarningBrush", p.Warning);
        Brush("FolderIconBrush", p.FolderIcon);
        Brush("ChartOthersBrush", p.TextMuted);
        Brush("ChartFreeBrush", p.BarTrack);
        for (var i = 0; i < ChartSeriesCount; i++)
        {
            Brush(ChartSeriesKey(i), p.ChartSeries[i % p.ChartSeries.Count]);
        }

        // Fluent accent palette
        d["SystemAccentColor"] = p.Accent;
        d["SystemAccentColorLight1"] = p.AccentHover;
        d["SystemAccentColorLight2"] = p.AccentHover;
        d["SystemAccentColorLight3"] = p.AccentHover;
        d["SystemAccentColorDark1"] = p.AccentPressed;
        d["SystemAccentColorDark2"] = p.AccentPressed;
        d["SystemAccentColorDark3"] = p.AccentPressed;
        d["SystemRegionColor"] = p.Background;
        Brush("SystemRegionBrush", p.Background);

        // Buttons
        Brush("ButtonBackground", p.Control);
        Brush("ButtonBackgroundPointerOver", p.ControlHover);
        Brush("ButtonBackgroundPressed", p.ControlPressed);
        Brush("ButtonBackgroundDisabled", Colors.Transparent);
        Brush("ButtonForeground", p.TextPrimary);
        Brush("ButtonForegroundPointerOver", p.TextPrimary);
        Brush("ButtonForegroundPressed", p.TextPrimary);
        Brush("ButtonForegroundDisabled", p.TextDisabled);
        Brush("ButtonBorderBrush", p.ControlBorder);
        Brush("ButtonBorderBrushPointerOver", p.ControlBorder);
        Brush("ButtonBorderBrushPressed", p.ControlBorder);
        Brush("ButtonBorderBrushDisabled", p.ControlBorder);

        Brush("AccentButtonBackground", p.Accent);
        Brush("AccentButtonBackgroundPointerOver", p.AccentHover);
        Brush("AccentButtonBackgroundPressed", p.AccentPressed);
        Brush("AccentButtonBackgroundDisabled", p.Control);
        Brush("AccentButtonForeground", p.OnAccent);
        Brush("AccentButtonForegroundPointerOver", p.OnAccent);
        Brush("AccentButtonForegroundPressed", p.OnAccent);
        Brush("AccentButtonForegroundDisabled", p.TextDisabled);
        Brush("AccentButtonBorderBrush", Colors.Transparent);
        Brush("AccentButtonBorderBrushPointerOver", Colors.Transparent);
        Brush("AccentButtonBorderBrushPressed", Colors.Transparent);
        Brush("AccentButtonBorderBrushDisabled", p.ControlBorder);

        // Text boxes
        Brush("TextControlBackground", p.Input);
        Brush("TextControlBackgroundPointerOver", p.Input);
        Brush("TextControlBackgroundFocused", p.Input);
        Brush("TextControlBackgroundDisabled", p.Control);
        Brush("TextControlForeground", p.TextPrimary);
        Brush("TextControlForegroundPointerOver", p.TextPrimary);
        Brush("TextControlForegroundFocused", p.TextPrimary);
        Brush("TextControlForegroundDisabled", p.TextDisabled);
        Brush("TextControlBorderBrush", p.ControlBorder);
        Brush("TextControlBorderBrushPointerOver", p.TextMuted);
        Brush("TextControlBorderBrushFocused", p.Accent);
        Brush("TextControlBorderBrushDisabled", p.ControlBorder);
        Brush("TextControlPlaceholderForeground", p.TextMuted);
        Brush("TextControlPlaceholderForegroundPointerOver", p.TextMuted);
        Brush("TextControlPlaceholderForegroundFocused", p.TextMuted);
        d["TextControlSelectionHighlightColor"] = new SolidColorBrush(p.Accent, 0.4);

        // Toggle switch
        Brush("ToggleSwitchContentForeground", p.TextPrimary);
        Brush("ToggleSwitchFillOn", p.Accent);
        Brush("ToggleSwitchFillOnPointerOver", p.AccentHover);
        Brush("ToggleSwitchFillOnPressed", p.AccentPressed);
        Brush("ToggleSwitchStrokeOn", Colors.Transparent);
        Brush("ToggleSwitchStrokeOnPointerOver", Colors.Transparent);
        Brush("ToggleSwitchStrokeOnPressed", Colors.Transparent);
        Brush("ToggleSwitchKnobFillOn", p.IsDark ? p.TextPrimary : Colors.White);
        Brush("ToggleSwitchKnobFillOnPointerOver", p.IsDark ? p.TextPrimary : Colors.White);
        Brush("ToggleSwitchKnobFillOnPressed", p.IsDark ? p.TextPrimary : Colors.White);
        Brush("ToggleSwitchFillOff", p.Control);
        Brush("ToggleSwitchFillOffPointerOver", p.ControlHover);
        Brush("ToggleSwitchFillOffPressed", p.ControlPressed);
        Brush("ToggleSwitchStrokeOff", p.TextMuted);
        Brush("ToggleSwitchStrokeOffPointerOver", p.TextSecondary);
        Brush("ToggleSwitchStrokeOffPressed", p.TextSecondary);
        Brush("ToggleSwitchKnobFillOff", p.TextSecondary);
        Brush("ToggleSwitchKnobFillOffPointerOver", p.TextPrimary);
        Brush("ToggleSwitchKnobFillOffPressed", p.TextPrimary);

        // Combo box
        Brush("ComboBoxBackground", p.Control);
        Brush("ComboBoxBackgroundPointerOver", p.ControlHover);
        Brush("ComboBoxBackgroundPressed", p.ControlPressed);
        Brush("ComboBoxBackgroundUnfocused", p.Control);
        Brush("ComboBoxForeground", p.TextPrimary);
        Brush("ComboBoxForegroundFocused", p.TextPrimary);
        Brush("ComboBoxForegroundFocusedPressed", p.TextPrimary);
        Brush("ComboBoxBorderBrush", p.ControlBorder);
        Brush("ComboBoxBorderBrushPointerOver", p.TextMuted);
        Brush("ComboBoxBorderBrushPressed", p.TextMuted);
        Brush("ComboBoxDropDownBackground", p.Card);
        Brush("ComboBoxDropDownBorderBrush", p.ControlBorder);
        Brush("ComboBoxDropDownGlyphForeground", p.TextSecondary);
        Brush("ComboBoxItemForeground", p.TextPrimary);
        Brush("ComboBoxItemForegroundPointerOver", p.TextPrimary);
        Brush("ComboBoxItemForegroundSelected", p.SelectionText);
        Brush("ComboBoxItemForegroundSelectedPointerOver", p.SelectionText);
        Brush("ComboBoxItemBackgroundPointerOver", p.RowHover);
        Brush("ComboBoxItemBackgroundSelected", p.Selection);
        Brush("ComboBoxItemBackgroundSelectedPointerOver", p.Selection);

        // Data grid (Avalonia.Controls.DataGrid Fluent theme)
        Brush("DataGridColumnHeaderBackgroundBrush", p.PanelAlt);
        Brush("DataGridColumnHeaderForegroundBrush", p.TextSecondary);
        Brush("DataGridColumnHeaderHoveredBackgroundBrush", p.RowHover);
        Brush("DataGridColumnHeaderPressedBackgroundBrush", p.ControlPressed);
        Brush("DataGridColumnHeaderDraggedBackgroundBrush", p.ControlHover);
        Brush("DataGridCellBackgroundBrush", Colors.Transparent);
        Brush("DataGridRowBackgroundBrush", Colors.Transparent);
        Brush("DataGridDetailsPresenterBackgroundBrush", p.Card);
        Brush("DataGridGridLinesBrush", p.Divider);
        Brush("DataGridFillerColumnGridLinesBrush", p.Divider);
        d["DataGridRowHoveredBackgroundColor"] = p.RowHover;
        Brush("DataGridRowSelectedBackgroundBrush", p.Selection);
        Brush("DataGridRowSelectedHoveredBackgroundBrush", p.Selection);
        Brush("DataGridRowSelectedUnfocusedBackgroundBrush", p.Selection);
        Brush("DataGridRowSelectedHoveredUnfocusedBackgroundBrush", p.Selection);
        d["DataGridRowSelectedBackgroundOpacity"] = 1.0;
        d["DataGridRowSelectedHoveredBackgroundOpacity"] = 1.0;
        d["DataGridRowSelectedUnfocusedBackgroundOpacity"] = 1.0;
        d["DataGridRowSelectedHoveredUnfocusedBackgroundOpacity"] = 1.0;
        Brush("DataGridCellFocusVisualPrimaryBrush", Colors.Transparent);
        Brush("DataGridCellFocusVisualSecondaryBrush", Colors.Transparent);
        Brush("DataGridCurrencyVisualPrimaryBrush", Colors.Transparent);

        // Tab headers
        Brush("TabItemHeaderForegroundUnselected", p.TextSecondary);
        Brush("TabItemHeaderForegroundUnselectedPointerOver", p.TextPrimary);
        Brush("TabItemHeaderForegroundSelected", p.TextPrimary);
        Brush("TabItemHeaderForegroundSelectedPointerOver", p.TextPrimary);
        Brush("TabItemHeaderSelectedPipeFill", p.Accent);

        // Tooltips
        Brush("ToolTipBackground", p.Card);
        Brush("ToolTipForeground", p.TextPrimary);
        Brush("ToolTipBorderBrush", p.ControlBorder);

        return d;
    }
}
