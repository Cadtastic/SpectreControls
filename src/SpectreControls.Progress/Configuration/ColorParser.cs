using System.Reflection;
using Spectre.Console;

namespace SpectreControls.Progress.Configuration;

/// <summary>
/// Resolves Spectre.Console Color values from string names.
/// Supports named colors ("Green", "DodgerBlue1"), hex ("#FF5500"), and RGB ("rgb(255,85,0)").
/// </summary>
internal static class ColorParser
{
    private static readonly Lazy<Dictionary<string, Color>> NamedColors = new(BuildColorMap);

    /// <summary>Parse a color string into a Spectre.Console Color.</summary>
    public static Color Parse(string colorName)
    {
        if (string.IsNullOrWhiteSpace(colorName))
            return Color.Default;

        colorName = colorName.Trim();

        // Hex: #RRGGBB
        if (colorName.StartsWith('#') && colorName.Length == 7)
        {
            var r = Convert.ToByte(colorName[1..3], 16);
            var g = Convert.ToByte(colorName[3..5], 16);
            var b = Convert.ToByte(colorName[5..7], 16);
            return new Color(r, g, b);
        }

        // RGB: rgb(r,g,b)
        if (colorName.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase) && colorName.EndsWith(')'))
        {
            var parts = colorName[4..^1].Split(',');
            if (parts.Length == 3 &&
                byte.TryParse(parts[0].Trim(), out var r) &&
                byte.TryParse(parts[1].Trim(), out var g) &&
                byte.TryParse(parts[2].Trim(), out var b))
            {
                return new Color(r, g, b);
            }
        }

        // Named color lookup (case-insensitive)
        if (NamedColors.Value.TryGetValue(colorName.ToLowerInvariant(), out var color))
            return color;

        return Color.Default;
    }

    /// <summary>Parse a decoration string into a Decoration flags value.</summary>
    public static Decoration ParseDecoration(string decoration)
    {
        if (string.IsNullOrWhiteSpace(decoration))
            return Decoration.None;

        var result = Decoration.None;
        foreach (var part in decoration.Split('|', ','))
        {
            if (Enum.TryParse<Decoration>(part.Trim(), ignoreCase: true, out var d))
                result |= d;
        }
        return result;
    }

    private static Dictionary<string, Color> BuildColorMap()
    {
        var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);

        // Reflect all public static Color properties
        foreach (var prop in typeof(Color).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (prop.PropertyType == typeof(Color) && prop.GetValue(null) is Color c)
            {
                map[prop.Name.ToLowerInvariant()] = c;
            }
        }

        return map;
    }
}
