using System.Globalization;

namespace GogoGaga.Core.Utilities;

public static class UnitConverterEngine
{
    public static IReadOnlyList<string> Categories { get; } =
    [
        "Currency",
        "Length",
        "Weight",
        "Temperature",
        "Data Storage",
        "Volume",
        "Speed",
        "Time"
    ];

    private static readonly Dictionary<string, Dictionary<string, double>> LinearFactorsToBase = new()
    {
        ["Length"] = new()
        {
            ["Millimeter (mm)"] = 0.001,
            ["Centimeter (cm)"] = 0.01,
            ["Meter (m)"] = 1.0,
            ["Kilometer (km)"] = 1000.0,
            ["Inch (in)"] = 0.0254,
            ["Foot (ft)"] = 0.3048,
            ["Yard (yd)"] = 0.9144,
            ["Mile (mi)"] = 1609.344
        },
        ["Weight"] = new()
        {
            ["Milligram (mg)"] = 0.000001,
            ["Gram (g)"] = 0.001,
            ["Kilogram (kg)"] = 1.0,
            ["Metric Ton (t)"] = 1000.0,
            ["Ounce (oz)"] = 0.028349523125,
            ["Pound (lb)"] = 0.45359237
        },
        ["Data Storage"] = new()
        {
            ["Bit (b)"] = 0.125,
            ["Byte (B)"] = 1.0,
            ["Kilobyte (KB)"] = 1024.0,
            ["Megabyte (MB)"] = 1048576.0,
            ["Gigabyte (GB)"] = 1073741824.0,
            ["Terabyte (TB)"] = 1099511627776.0
        },
        ["Volume"] = new()
        {
            ["Milliliter (mL)"] = 0.001,
            ["Liter (L)"] = 1.0,
            ["Cubic Meter (m³)"] = 1000.0,
            ["Teaspoon (tsp)"] = 0.00492892159,
            ["Tablespoon (tbsp)"] = 0.0147867648,
            ["Cup"] = 0.2365882365,
            ["US Gallon (gal)"] = 3.785411784
        },
        ["Speed"] = new()
        {
            ["m/s"] = 1.0,
            ["km/h"] = 1.0 / 3.6,
            ["mph"] = 0.44704,
            ["Knot (kn)"] = 0.5144444444
        },
        ["Time"] = new()
        {
            ["Millisecond (ms)"] = 0.001,
            ["Second (s)"] = 1.0,
            ["Minute (min)"] = 60.0,
            ["Hour (h)"] = 3600.0,
            ["Day (d)"] = 86400.0,
            ["Week (wk)"] = 604800.0
        }
    };

    private static readonly string[] TemperatureUnits =
    [
        "Celsius (°C)",
        "Fahrenheit (°F)",
        "Kelvin (K)"
    ];

    public static IReadOnlyList<string> GetUnitsForCategory(string category, IReadOnlyCollection<string>? currencyCodes = null)
    {
        if (category == "Temperature") return TemperatureUnits;
        if (category == "Currency")
        {
            return currencyCodes is { Count: > 0 }
                ? currencyCodes.OrderBy(c => c).ToList()
                : ["USD", "EUR", "GBP", "INR", "JPY", "AUD", "CAD", "CHF", "CNY", "SGD"];
        }

        return LinearFactorsToBase.TryGetValue(category, out var map)
            ? map.Keys.ToList()
            : [];
    }

    public static double Convert(string category, string fromUnit, string toUnit, double value, IReadOnlyDictionary<string, double>? currencyRates = null)
    {
        if (string.Equals(fromUnit, toUnit, StringComparison.Ordinal))
            return value;

        if (category == "Temperature")
            return ConvertTemperature(fromUnit, toUnit, value);

        if (category == "Currency")
        {
            if (currencyRates == null ||
                !currencyRates.TryGetValue(fromUnit, out var fromRate) ||
                !currencyRates.TryGetValue(toUnit, out var toRate) ||
                fromRate <= 0)
            {
                throw new InvalidOperationException($"Missing exchange rate for {fromUnit} -> {toUnit}.");
            }
            // Rates are relative to base currency (e.g., USD)
            return value / fromRate * toRate;
        }

        if (!LinearFactorsToBase.TryGetValue(category, out var factors) ||
            !factors.TryGetValue(fromUnit, out var f1) ||
            !factors.TryGetValue(toUnit, out var f2))
        {
            throw new ArgumentException($"Unsupported conversion {category}: {fromUnit} -> {toUnit}");
        }

        return value * f1 / f2;
    }

    private static double ConvertTemperature(string from, string to, double value)
    {
        double celsius = from switch
        {
            "Celsius (°C)" => value,
            "Fahrenheit (°F)" => (value - 32.0) * 5.0 / 9.0,
            "Kelvin (K)" => value - 273.15,
            _ => throw new ArgumentException($"Unknown temperature unit: {from}")
        };

        return to switch
        {
            "Celsius (°C)" => celsius,
            "Fahrenheit (°F)" => celsius * 9.0 / 5.0 + 32.0,
            "Kelvin (K)" => celsius + 273.15,
            _ => throw new ArgumentException($"Unknown temperature unit: {to}")
        };
    }

    public static string FormatNumber(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "Error";
        if (Math.Abs(value) >= 1e12 || (Math.Abs(value) > 0 && Math.Abs(value) < 1e-6))
            return value.ToString("G8", CultureInfo.InvariantCulture);
        return Math.Round(value, 6).ToString("0.######", CultureInfo.InvariantCulture);
    }
}
