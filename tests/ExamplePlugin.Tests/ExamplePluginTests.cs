using System.Text.Json;
using Drift.Core.Interfaces;
using Drift.Core.Models;

namespace ExamplePlugin.Tests;

public sealed class ExamplePluginTests
{
    [Fact]
    public void InitializeCreatesNormalizedDefaultsAndPopulatesSettingsHtml()
    {
        using var directory = new TemporaryDirectory();
        using var plugin = new global::ExamplePlugin.ExamplePlugin(Timeout.InfiniteTimeSpan, directory.Path);

        plugin.Initialize(new FakePluginHost());

        var settings = ReadSettings(directory.Path);
        Assert.True(settings.GetProperty("enabled").GetBoolean());
        Assert.Equal("drift", settings.GetProperty("themeOverride").GetString());
        Assert.Contains("name=\"enabled\" checked", plugin.GetSettingsHtml());
        Assert.Contains("value=\"drift\" selected", plugin.GetSettingsHtml());
    }

    [Fact]
    public void SaveNormalizesKnownSettingsAndDropsUnknownValues()
    {
        using var directory = new TemporaryDirectory();
        using var plugin = new global::ExamplePlugin.ExamplePlugin(Timeout.InfiniteTimeSpan, directory.Path);
        plugin.Initialize(new FakePluginHost());

        plugin.OnSettingsSaved("""{"enabled":false,"themeOverride":" DARK ","unknown":"value"}""");

        var settings = ReadSettings(directory.Path);
        Assert.False(settings.GetProperty("enabled").GetBoolean());
        Assert.Equal("dark", settings.GetProperty("themeOverride").GetString());
        Assert.False(settings.TryGetProperty("unknown", out _));
        Assert.Contains("value=\"dark\" selected", plugin.GetSettingsHtml());
    }

    [Fact]
    public void SavePropagatesInvalidJson()
    {
        using var directory = new TemporaryDirectory();
        using var plugin = new global::ExamplePlugin.ExamplePlugin(Timeout.InfiniteTimeSpan, directory.Path);
        plugin.Initialize(new FakePluginHost());

        Assert.Throws<JsonException>(() => plugin.OnSettingsSaved("not-json"));
    }

    [Fact]
    public void SavePropagatesPersistenceFailures()
    {
        using var directory = new TemporaryDirectory();
        Directory.CreateDirectory(Path.Combine(directory.Path, "settings.json"));
        using var plugin = new global::ExamplePlugin.ExamplePlugin(Timeout.InfiniteTimeSpan, directory.Path);
        plugin.Initialize(new FakePluginHost());

        Assert.Throws<UnauthorizedAccessException>(() =>
            plugin.OnSettingsSaved("""{"enabled":false,"themeOverride":"dark"}"""));
    }

    [Fact]
    public async Task DisposePreventsNotificationsAfterItReturns()
    {
        using var directory = new TemporaryDirectory();
        var host = new FakePluginHost();
        var plugin = new global::ExamplePlugin.ExamplePlugin(TimeSpan.FromMilliseconds(10), directory.Path);
        plugin.Initialize(host);

        await host.FirstNotification.Task.WaitAsync(TimeSpan.FromSeconds(2));
        plugin.Dispose();
        var countAfterDispose = host.NotificationCount;

        await Task.Delay(75);

        Assert.Equal(countAfterDispose, host.NotificationCount);
    }

    [Fact]
    public async Task NotificationUsesTheHostsUnloadSafeSettingsAction()
    {
        using var directory = new TemporaryDirectory();
        var host = new FakePluginHost();
        using var plugin = new global::ExamplePlugin.ExamplePlugin(TimeSpan.FromMilliseconds(10), directory.Path);
        plugin.Initialize(host);

        var notification = await host.FirstNotification.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Same(host.OpenSettingsAction, notification.ClickAction);
        notification.ClickAction!();
        Assert.Equal(1, host.OpenSettingsCount);
    }

    [Fact]
    public void ThemesProvideNativeLayoutsAndCustomAppearance()
    {
        using var directory = new TemporaryDirectory();
        using var plugin = new global::ExamplePlugin.ExamplePlugin(Timeout.InfiniteTimeSpan, directory.Path);
        plugin.Initialize(new FakePluginHost());

        var themes = plugin.GetNotificationThemes().ToDictionary(theme => theme.Id);

        Assert.Equal(4, themes.Count);
        foreach (var theme in themes.Values)
        {
            Assert.True(theme.Layout.Content.Children.Count > 0);
        }
        Assert.True(themes["acrylic"].IsDefault);
        Assert.True(themes["dark"].Appearance is null);
        Assert.True(themes["light"].Appearance is null);
        Assert.Equal(NotificationSurfaceKind.Solid, themes["purple"].Appearance?.Surface);
        Assert.Equal("#FF2D1943", themes["purple"].Appearance?.BackgroundColor);
    }

    [Fact]
    public void ManifestAndAssemblyVersionsMatch()
    {
        var manifestPath = Path.Combine(AppContext.BaseDirectory, "plugin.json");
        using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var manifestVersion = Version.Parse(manifest.RootElement.GetProperty("version").GetString()!);
        var assemblyVersion = typeof(global::ExamplePlugin.ExamplePlugin).Assembly.GetName().Version!;

        Assert.Equal(manifestVersion, new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    private static JsonElement ReadSettings(string settingsDirectory)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(settingsDirectory, "settings.json")));
        return document.RootElement.Clone();
    }

    private sealed class FakePluginHost : IPluginHost
    {
        private int _notificationCount;
        private int _openSettingsCount;

        public FakePluginHost()
        {
            OpenSettingsAction = OpenSettings;
        }

        public NotificationTheme NotificationTheme => NotificationTheme.Acrylic;

        public int NotificationCount => Volatile.Read(ref _notificationCount);

        public int OpenSettingsCount => Volatile.Read(ref _openSettingsCount);

        public Action OpenSettingsAction { get; }

        public TaskCompletionSource<Notification> FirstNotification { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Send(Notification notification)
        {
            Interlocked.Increment(ref _notificationCount);
            FirstNotification.TrySetResult(notification);
        }

        public Task<IReadOnlyList<INotificationPlugin>> GetLoadedPluginsAsync() =>
            Task.FromResult<IReadOnlyList<INotificationPlugin>>([]);

        public string? GetPluginFilePath(string relativePath)
        {
            var candidate = Path.Combine(AppContext.BaseDirectory, relativePath);
            return File.Exists(candidate) ? candidate : null;
        }

        public string? AddSound(string relativePath, string? preferredFileName = null) => null;

        public void OpenSettings() => Interlocked.Increment(ref _openSettingsCount);

        public Action GetOpenSettingsAction() => OpenSettingsAction;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"ExamplePlugin.Tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
