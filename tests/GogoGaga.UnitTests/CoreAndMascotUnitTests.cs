using System.IO;
using GogoGaga.Core.Events;
using GogoGaga.Core.Security;
using GogoGaga.Core.Utilities;
using GogoGaga.Data.Seed;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;
using GogoGaga.Mascot.Physics;
using Xunit;

namespace GogoGaga.UnitTests;

public sealed class EyeGazePhysicsTests
{
    [Theory]
    [InlineData(100000, 100000)]
    [InlineData(-100000, -100000)]
    [InlineData(50000, -50000)]
    [InlineData(-50000, 50000)]
    public void Pupils_Never_Leave_Eye_Boundary_Across_All_BuiltIn_Styles(double cursorX, double cursorY)
    {
        foreach (var preset in BuiltInDefaults.GetDefaultEyePresets())
        {
            var physics = new EyeGazePhysics();
            var (maxX, maxY) = EyeGazePhysics.ComputeAllowedTravel(preset.EyeWidth, preset.EyeHeight, preset.IrisSizeRatio);

            for (int i = 0; i < 60; i++)
            {
                physics.Update(0.016, 400, 200, 448, 200, cursorX, cursorY,
                    preset.EyeWidth, preset.EyeHeight, preset.IrisSizeRatio,
                    true, 2.5, false, 2.0);

                double normLeft = Math.Pow(physics.LeftPupilOffsetX / maxX, 2) + Math.Pow(physics.LeftPupilOffsetY / maxY, 2);
                double normRight = Math.Pow(physics.RightPupilOffsetX / maxX, 2) + Math.Pow(physics.RightPupilOffsetY / maxY, 2);

                Assert.True(normLeft <= 1.0001, $"Left pupil escaped boundary for {preset.Style}: {normLeft}");
                Assert.True(normRight <= 1.0001, $"Right pupil escaped boundary for {preset.Style}: {normRight}");
            }
        }
    }

    [Fact]
    public void Pupils_Converge_Independently_When_Cursor_Is_Between_Eyes()
    {
        var (lx, _) = EyeGazePhysics.ComputeConstrainedTarget(100, 100, 120, 100, 32, 34, 0.6, 1.0);
        var (rx, _) = EyeGazePhysics.ComputeConstrainedTarget(140, 100, 120, 100, 32, 34, 0.6, 1.0);

        Assert.True(lx > 0);
        Assert.True(rx < 0);
    }

    [Fact]
    public void Disabling_CursorTracking_Smoothly_Returns_To_Neutral()
    {
        var physics = new EyeGazePhysics();
        for (int i = 0; i < 30; i++)
            physics.Update(0.016, 100, 100, 140, 100, 600, 100, 32, 32, 0.6, true, 1.0, false, 1.5);

        Assert.True(physics.LeftPupilOffsetX > 1.0);

        for (int i = 0; i < 120; i++)
            physics.Update(0.016, 100, 100, 140, 100, 600, 100, 32, 32, 0.6, false, 1.0, false, 1.5);

        Assert.InRange(physics.LeftPupilOffsetX, -0.05, 0.05);
        Assert.InRange(physics.LeftPupilOffsetY, -0.05, 0.05);
    }
}

public sealed class MascotEngineControllerTests
{
    [Fact]
    public void BuiltInDefaults_Contain_All_14_Named_EyeStyles_With_Descriptions()
    {
        var eyes = BuiltInDefaults.GetDefaultEyePresets();
        Assert.Equal(14, eyes.Count);
        var expectedNames = new[]
        {
            "Vayli", "Bubble", "Honey", "Jade", "Galaxy", "Neon", "Anime",
            "Pixel", "Cyber", "Crystal", "Heart", "Flame", "Ocean", "Shadow"
        };
        Assert.Equal(expectedNames, eyes.Select(e => e.Name).ToArray());
        Assert.Equal(14, eyes.Select(e => e.Style).Distinct().Count());
        Assert.All(eyes, e => Assert.False(string.IsNullOrWhiteSpace(e.Description)));
    }

    [Fact]
    public void CursorProximity_Increases_Smoothly_When_Cursor_Approaches_Eyes()
    {
        var physics = new EyeGazePhysics();
        for (int i = 0; i < 40; i++)
            physics.Update(0.016, 100, 100, 140, 100, 900, 900, 34, 34, 0.72, true, 1.0, false, 1.0);
        double farProx = physics.CursorProximity;

        for (int i = 0; i < 40; i++)
            physics.Update(0.016, 100, 100, 140, 100, 120, 100, 34, 34, 0.72, true, 1.0, false, 1.0);
        double nearProx = physics.CursorProximity;

        Assert.True(farProx < 0.1);
        Assert.True(nearProx > 0.85);
    }

    [Fact]
    public void ActivityBus_Triggers_And_Reverts_Mascot_Reaction()
    {
        var bus = new ActivityBus();
        using var controller = new MascotEngineController(bus);
        var preset = new EyePreset();

        bus.Publish(new AppActivityEvent("Test", "Task done", MascotExpression.Happy, 500));
        controller.Step(0.016, preset, 100, 100, 140, 100, 200, 200);
        Assert.Equal(MascotExpression.Happy, controller.State.ActiveExpression);

        for (int i = 0; i < 10; i++)
            controller.Step(0.08, preset, 100, 100, 140, 100, 200, 200);

        Assert.Equal(MascotExpression.Neutral, controller.State.ActiveExpression);
    }
}

public sealed class ConverterAndCalculatorTests
{
    [Theory]
    [InlineData("Length", "Kilometer (km)", "Meter (m)", 2.5, 2500)]
    [InlineData("Weight", "Kilogram (kg)", "Gram (g)", 1.25, 1250)]
    [InlineData("Temperature", "Celsius (°C)", "Fahrenheit (°F)", 100, 212)]
    [InlineData("Temperature", "Celsius (°C)", "Kelvin (K)", 0, 273.15)]
    [InlineData("Data Storage", "Gigabyte (GB)", "Megabyte (MB)", 2, 2048)]
    [InlineData("Speed", "km/h", "m/s", 36, 10)]
    [InlineData("Time", "Hour (h)", "Minute (min)", 1.5, 90)]
    public void UnitConverter_Computes_Accurate_Conversions(string cat, string from, string to, double input, double expected)
    {
        var actual = UnitConverterEngine.Convert(cat, from, to, input);
        Assert.InRange(actual, expected - 1e-4, expected + 1e-4);
    }

    [Fact]
    public void CurrencyConverter_Uses_Provided_Rates()
    {
        var rates = new Dictionary<string, double> { ["USD"] = 1.0, ["INR"] = 84.0, ["EUR"] = 0.92 };
        var inr = UnitConverterEngine.Convert("Currency", "USD", "INR", 10, rates);
        Assert.Equal(840.0, inr, 3);
    }

    [Theory]
    [InlineData("2 + 3 * 4", true, 14)]
    [InlineData("(2 + 3) * 4", true, 20)]
    [InlineData("sqrt(144) + 5!", true, 132)]
    [InlineData("sin(30)", true, 0.5)]
    [InlineData("2 ^ 10", true, 1024)]
    public void ScientificCalculator_Evaluates_Correctly(string expr, bool deg, double expected)
    {
        var (ok, result, _, err) = ScientificCalculatorEngine.Evaluate(expr, deg);
        Assert.True(ok, err);
        Assert.InRange(result, expected - 1e-6, expected + 1e-6);
    }

    [Fact]
    public void ScientificCalculator_Rejects_Division_By_Zero()
    {
        var (ok, _, _, _) = ScientificCalculatorEngine.Evaluate("10 / 0");
        Assert.False(ok);
    }
}

public sealed class DeveloperAndSecurityTests
{
    [Fact]
    public void JsonFormatter_Validates_And_Formats()
    {
        var (ok, formatted, _) = DeveloperToolsEngine.FormatJson("{\"a\":1,\"b\":[2,3]}", indented: true);
        Assert.True(ok);
        Assert.Contains("\n", formatted);

        var (badOk, _, err) = DeveloperToolsEngine.FormatJson("{bad json");
        Assert.False(badOk);
        Assert.NotNull(err);
    }

    [Fact]
    public void Base64_And_Case_And_Password_Work()
    {
        var encoded = DeveloperToolsEngine.EncodeBase64("GogoGaga Companion");
        var (ok, decoded, _) = DeveloperToolsEngine.DecodeBase64(encoded);
        Assert.True(ok);
        Assert.Equal("GogoGaga Companion", decoded);

        Assert.Equal("hello_world_test", DeveloperToolsEngine.ConvertCase("HelloWorldTest", "snake_case"));
        Assert.Equal("helloWorldTest", DeveloperToolsEngine.ConvertCase("hello_world_test", "camelCase"));

        var pwd = DeveloperToolsEngine.GeneratePassword(24);
        Assert.Equal(24, pwd.Length);
    }

    [Fact]
    public void SensitiveFilter_And_PathSanitization_Block_Traversal_And_Secrets()
    {
        Assert.True(SensitiveContentFilter.IsLikelySensitive("password=supersecret123"));
        Assert.True(SensitiveContentFilter.IsLikelySensitive("-----BEGIN PRIVATE KEY-----\nABC"));
        Assert.False(SensitiveContentFilter.IsLikelySensitive("Shopping list: milk, bread"));

        var sanitized = SensitiveContentFilter.SanitizeFileName("..\\..\\Windows\\System32\\cmd.exe");
        Assert.Equal("cmd.exe", sanitized);

        var root = Path.Combine(Path.GetTempPath(), "drop_root");
        Assert.True(SensitiveContentFilter.IsPathInsideDirectory(Path.Combine(root, "photo.png"), root));
        Assert.False(SensitiveContentFilter.IsPathInsideDirectory(Path.Combine(root, "..", "outside.txt"), root));
    }
}
