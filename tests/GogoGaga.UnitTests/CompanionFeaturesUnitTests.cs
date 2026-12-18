using System.IO;
using GogoGaga.Core.Events;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Seed;
using GogoGaga.Data.Services;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Services;
using Xunit;

namespace GogoGaga.UnitTests;

public sealed class CompanionFeaturesUnitTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStorageRepository _repo;
    private readonly SettingsService _settings;

    public CompanionFeaturesUnitTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_u_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _repo = new SqliteStorageRepository(Path.Combine(_tempDir, "unit.db"));
        _repo.InitializeAsync().GetAwaiter().GetResult();
        _settings = new SettingsService(_repo);
        _settings.LoadAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public void BuiltInDefaults_Contain_SixProfiles_And_EighteenMiniWidgets()
    {
        var profiles = BuiltInDefaults.GetDefaultPersonalizationProfiles();
        Assert.Equal(6, profiles.Count);
        Assert.Contains(profiles, p => p.Name == "Study");
        Assert.Contains(profiles, p => p.Name == "Gaming");
        Assert.Contains(profiles, p => p.Name == "Work");
        Assert.Contains(profiles, p => p.Name == "Relax");
        Assert.Contains(profiles, p => p.Name == "Presentation");

        var widgets = BuiltInDefaults.GetDefaultMiniWidgets();
        Assert.Equal(18, widgets.Count);
    }

    [Fact]
    public async Task MascotReactionService_Respects_Reaction_Toggles()
    {
        var bus = new ActivityBus();
        var controller = new GogoGaga.Mascot.Engine.MascotEngineController(bus);
        using var reactionSvc = new MascotReactionService(_settings, bus, controller);

        var eye = new EyePreset();
        var prof = _settings.Current.Clone();
        prof.ReactOnMusic = false;
        await _settings.SaveAsync(prof);

        bus.Publish(new AppActivityEvent("Music", "Playing Track", MascotExpression.MusicListening, 2000));
        controller.Step(0.016, eye, 100, 50, 140, 50, 120, 50);
        Assert.NotEqual(MascotExpression.MusicListening, controller.State.ActiveExpression);

        prof.ReactOnMusic = true;
        await _settings.SaveAsync(prof);
        bus.Publish(new AppActivityEvent("Music", "Playing Track", MascotExpression.MusicListening, 2000));
        controller.Step(0.016, eye, 100, 50, 140, 50, 120, 50);
        Assert.Equal(MascotExpression.MusicListening, controller.State.ActiveExpression);
    }

    [Fact]
    public async Task FileShelf_ExpirationPolicy_And_Safety_Never_Delete_DiskFiles()
    {
        var diskFile = Path.Combine(_tempDir, "keep_me.txt");
        await File.WriteAllTextAsync(diskFile, "important user data");

        var bus = new ActivityBus();
        var vm = new FileShelfViewModel(_repo, bus);
        vm.TargetCollection = "Work";
        vm.SelectedExpirationPolicy = FileExpirationPolicy.OneHour;
        await vm.AddFilesAsync([diskFile]);

        Assert.Single(vm.Items);
        Assert.Equal("Work", vm.Items[0].Model.CollectionName);
        Assert.NotNull(vm.Items[0].Model.ExpiresAtUtc);

        await vm.ClearAllAsync();
        Assert.Empty(vm.Items);
        Assert.True(File.Exists(diskFile));
    }

    [Fact]
    public void SystemMonitorService_Reads_Real_Processes_And_Protects_Critical()
    {
        var svc = new SystemMonitorService();
        var procs = svc.SampleTopProcesses("Memory", 15);
        Assert.NotEmpty(procs);
        Assert.True(procs.All(p => p.Pid >= 0));
        Assert.True(SystemMonitorService.IsProtectedSystemProcess("csrss", 500));
        Assert.True(SystemMonitorService.IsProtectedSystemProcess("explorer", 1200));
    }

    [Fact]
    public async Task PerformanceOptimizer_Adapts_Rates_By_Mode()
    {
        var sysMon = new SystemMonitorService();
        using var optimizer = new PerformanceOptimizationService(_settings, sysMon);

        var prof = _settings.Current.Clone();
        prof.AutoBatteryOptimization = false;
        prof.PowerMode = PowerOptimizationMode.Performance;
        await _settings.SaveAsync(prof);
        Assert.Equal(60, optimizer.EffectiveMascotFps);

        prof.PowerMode = PowerOptimizationMode.BatterySaver;
        await _settings.SaveAsync(prof);
        Assert.Equal(20, optimizer.EffectiveMascotFps);
        Assert.Equal(4000, optimizer.EffectiveMonitorIntervalMs);
    }

    [Fact]
    public async Task CommandPaletteService_Evaluates_Math_And_Finds_BuiltIn_Commands()
    {
        var bus = new ActivityBus();
        var notify = new SmartNotificationService(_repo, _settings, bus);
        var audio = new WindowsAudioService();
        var sysMon = new SystemMonitorService();
        var svc = new CommandPaletteService(_repo, bus, notify, audio, sysMon);

        var math = await svc.SearchAsync("12 * (5 + 3)");
        Assert.Contains(math, m => m.Kind == CommandItemKind.Calculator && m.Payload == "96");

        var timerCmd = await svc.SearchAsync("timer 15 minutes");
        Assert.Contains(timerCmd, m => m.ExecuteKey == "cmd:timer:15");

        var cpuCmd = await svc.SearchAsync("cpu status");
        var res = await svc.ExecuteAsync(cpuCmd.First(c => c.ExecuteKey == "cmd:cpu"));
        Assert.Contains("CPU:", res);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
