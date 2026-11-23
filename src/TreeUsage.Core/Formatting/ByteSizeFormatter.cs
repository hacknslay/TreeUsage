using System.Globalization;

namespace TreeUsage.Core.Formatting;

/// <summary>Formats byte counts with binary units (KiB, MiB, ...).</summary>
public static class ByteSizeFormatter
{
    private static readonly string[] Units = ["B", "KiB", "MiB", "GiB", "TiB", "PiB"];

    /// <summary>Formats using the current culture (e.g. "1.5 GiB" or "1,5 GiB").</summary>
    public static string Format(long bytes)
    {
        var culture = CultureInfo.CurrentCulture;
        if (bytes < 1024)
        {
            return string.Create(culture, $"{bytes} B");
        }

        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = value >= 100 ? "F0" : "F1";
        return string.Create(culture, $"{value.ToString(format, culture)} {Units[unit]}");
    }
}
