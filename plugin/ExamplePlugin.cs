using System.Text.Json;
using Drift.Core.Interfaces;
using Drift.Core.Models;

namespace ExamplePlugin;

public sealed class ExamplePlugin : INotificationPlugin, IDisposable
{
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);
    private static readonly Dictionary<string, string> BuiltInDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enabled"] = "true",
        ["themeOverride"] = "drift"
    };

    private readonly TimeSpan _interval;
    private readonly string? _settingsDirectoryOverride;
    private readonly object _lifecycleLock = new();
    private IPluginHost? _host;
    private Action? _openSettingsAction;
    private Timer? _timer;
    private string? _settingsDirectory;
    private readonly object _settingsLock = new();
    private Dictionary<string, string> _settings = new();
    private bool _disposed;
    private int _timerGeneration;

    public ExamplePlugin()
        : this(DefaultInterval, settingsDirectoryOverride: null)
    {
    }

    internal ExamplePlugin(TimeSpan interval, string? settingsDirectoryOverride)
    {
        if (interval <= TimeSpan.Zero && interval != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(interval));
        }

        _interval = interval;
        _settingsDirectoryOverride = settingsDirectoryOverride;
    }

    public string Name => "ExamplePlugin";

    public void Initialize(IPluginHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localApp))
        {
            localApp = AppContext.BaseDirectory;
        }

        _settingsDirectory = _settingsDirectoryOverride ??
            Path.Combine(localApp, "Drift", "PluginSettings", "ExamplePlugin");

        Timer? previousTimer;
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            previousTimer = _timer;
            _timer = null;
            _timerGeneration++;
            _host = host;
            _openSettingsAction = host.GetOpenSettingsAction();
        }

        previousTimer?.Dispose();
        Directory.CreateDirectory(_settingsDirectory);
        LoadSettings();

        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var generation = ++_timerGeneration;
            _timer = new Timer(SendNotification, generation, _interval, _interval);
        }
    }

    public void Dispose()
    {
        Timer? timer;
        lock (_lifecycleLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timerGeneration++;
            timer = _timer;
            _timer = null;
            _openSettingsAction = null;
            _host = null;
        }

        timer?.Dispose();
    }

    public string? GetSettingsHtml()
    {
        var html = LoadPluginFile("settings.html");
        if (string.IsNullOrWhiteSpace(html))
        {
            html = @"
<form>
    <label for='enabled'>
        <input style='width: auto;' type='checkbox' id='enabled' name='enabled' {enabledChecked}>
        Example notifications
    </label>

</form>";
        }

        return PopulateSettingsHtml(html);
    }

    public void OnSettingsSaved(string settingsJson)
    {
        ArgumentNullException.ThrowIfNull(settingsJson);

        var updatedSettings = CreateDefaultSettings();
        OverlaySettings(updatedSettings, settingsJson);
        PersistSettings(updatedSettings);
        SetInMemorySettings(updatedSettings);
    }

    public PluginRuleOptions GetRuleOptions() => new()
    {
        NotificationTypes =
        [
            new RuleSelectOption("example", "Example notification")
        ]
    };

    public IReadOnlyList<PluginNotificationTheme> GetNotificationThemes()
    {
        return
        [
            CreateNotificationTheme("acrylic", "Acrylic", isDefault: true),
            CreateNotificationTheme("dark", "Dark"),
            CreateNotificationTheme("light", "Light"),
            CreateNotificationTheme(
                "purple",
                "Purple",
                appearance: new NotificationThemeAppearance
                {
                    Surface = NotificationSurfaceKind.Solid,
                    BackgroundColor = "#FF2D1943",
                    ForegroundColor = "#FFFFFFFF",
                    MutedColor = "#C7FFFFFF",
                    BorderColor = "#6BE6CDFF",
                    ImageBackgroundColor = "#303F245A",
                    StackBackgroundColor = "#FF3D205D"
                })
        ];
    }

    private void SendNotification(object? state)
    {
        if (state is not int generation)
        {
            return;
        }

        if (!GetBooleanSetting("enabled", defaultValue: true))
        {
            return;
        }

        var themeOverride = NormalizeThemeOverride(GetSetting("themeOverride", "drift"));

        lock (_lifecycleLock)
        {
            if (_disposed || generation != _timerGeneration || _host is null)
            {
                return;
            }

            try
            {
                _host.Send(new Notification
                {
                    Title = "Example from Drift",
                    Body = "This notification appears every 30 seconds.",
                    Source = "ExamplePlugin",
                    Type = "example",
                    ThemeOverrideId = themeOverride == "drift" ? null : themeOverride,
                    ClickAction = _openSettingsAction
                });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"ExamplePlugin failed to send a notification: {ex.Message}");
            }
        }
    }

    private static PluginNotificationTheme CreateNotificationTheme(
        string id,
        string displayName,
        bool isDefault = false,
        NotificationThemeAppearance? appearance = null) => new()
        {
            Id = id,
            DisplayName = displayName,
            IsDefault = isDefault,
            Layout = CreateNotificationLayout(),
            Appearance = appearance
        };

    private static NativeNotificationLayoutDefinition CreateNotificationLayout()
    {
        var title = NativeNotificationLayoutNode.Value(NativeNotificationField.Title);
        title.Expand = true;

        var dismiss = NativeNotificationLayoutNode.Value(NativeNotificationField.Dismiss);
        dismiss.MarginLeft = 4;
        dismiss.MarginTop = -4;
        dismiss.MarginRight = -4;

        var header = NativeNotificationLayoutNode.Row(title, dismiss);
        header.Spacing = 12;

        var body = NativeNotificationLayoutNode.Value(NativeNotificationField.Body);

        var source = NativeNotificationLayoutNode.Value(NativeNotificationField.Source);
        source.Expand = true;

        var time = NativeNotificationLayoutNode.Value(NativeNotificationField.RelativeTime);
        var footer = NativeNotificationLayoutNode.Row(source, time);
        footer.Spacing = 12;
        footer.MarginTop = 4;

        var content = NativeNotificationLayoutNode.Column(header, body, footer);
        content.Spacing = 8;
        content.VerticalAlignment = NativeNotificationAlignment.Start;

        return new NativeNotificationLayoutDefinition
        {
            PaddingLeft = 18,
            PaddingTop = 16,
            PaddingRight = 18,
            PaddingBottom = 16,
            Content = content
        };
    }

    private void LoadSettings()
    {
        var loadedSettings = CreateDefaultSettings();

        var settingsFile = GetSettingsFilePath();
        if (File.Exists(settingsFile))
        {
            try
            {
                OverlaySettings(loadedSettings, File.ReadAllText(settingsFile));
            }
            catch
            {
                // If loading fails, use defaults
            }
        }

        SetInMemorySettings(loadedSettings);

        try
        {
            PersistSettings(loadedSettings);
        }
        catch
        {
            // The in-memory settings remain usable if persistence is unavailable.
        }
    }

    private Dictionary<string, string> CreateDefaultSettings()
    {
        var settings = new Dictionary<string, string>(BuiltInDefaults, StringComparer.OrdinalIgnoreCase);
        OverlaySettings(settings, LoadPluginFile("settings.json"));
        return settings;
    }

    private void SetInMemorySettings(Dictionary<string, string> settings)
    {
        lock (_settingsLock)
        {
            _settings = settings;
        }
    }

    private void PersistSettings(IReadOnlyDictionary<string, string> settings)
    {
        var enabled = bool.TryParse(settings["enabled"], out var savedEnabled)
            ? savedEnabled
            : true;
        var themeOverride = NormalizeThemeOverride(settings["themeOverride"]);
        var json = JsonSerializer.Serialize(
            new { enabled, themeOverride },
            new JsonSerializerOptions { WriteIndented = true });
        var settingsFile = GetSettingsFilePath();
        var settingsDirectory = Path.GetDirectoryName(settingsFile);
        if (!string.IsNullOrWhiteSpace(settingsDirectory))
        {
            Directory.CreateDirectory(settingsDirectory);
        }

        var temporaryFile = $"{settingsFile}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryFile, json);
            File.Move(temporaryFile, settingsFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile))
            {
                File.Delete(temporaryFile);
            }
        }
    }

    private static void OverlaySettings(Dictionary<string, string> destination, string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
        if (parsed is null)
        {
            return;
        }

        foreach (var setting in parsed)
        {
            if (destination.ContainsKey(setting.Key))
            {
                destination[setting.Key] = setting.Value.ToString();
            }
        }
    }

    private string GetSettingsFilePath()
    {
        if (string.IsNullOrWhiteSpace(_settingsDirectory))
        {
            throw new InvalidOperationException("The plugin has not been initialized.");
        }

        return Path.Combine(_settingsDirectory, "settings.json");
    }

    private string GetSetting(string name, string defaultValue)
    {
        lock (_settingsLock)
        {
            return _settings.TryGetValue(name, out var value) ? value : defaultValue;
        }
    }

    private bool GetBooleanSetting(string name, bool defaultValue)
    {
        return bool.TryParse(GetSetting(name, defaultValue.ToString()), out var value)
            ? value
            : defaultValue;
    }

    private string PopulateSettingsHtml(string html)
    {
        return html
            .Replace("{enabledChecked}", GetBooleanSetting("enabled", defaultValue: true) ? "checked" : "")
            .Replace("{followThemeSelected}", SelectedTheme("drift"))
            .Replace("{acrylicThemeSelected}", SelectedTheme("acrylic"))
            .Replace("{darkThemeSelected}", SelectedTheme("dark"))
            .Replace("{lightThemeSelected}", SelectedTheme("light"))
            .Replace("{purpleThemeSelected}", SelectedTheme("purple"));
    }

    private string SelectedTheme(string value) => string.Equals(
        NormalizeThemeOverride(GetSetting("themeOverride", "drift")),
        value,
        StringComparison.OrdinalIgnoreCase)
            ? "selected"
            : "";

    private static string NormalizeThemeOverride(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "acrylic" => "acrylic",
        "dark" => "dark",
        "light" => "light",
        "purple" => "purple",
        _ => "drift"
    };

    private string? LoadPluginFile(string fileName)
    {
        try
        {
            var packagePath = _host?.GetPluginFilePath(fileName);
            return string.IsNullOrWhiteSpace(packagePath) ? null : File.ReadAllText(packagePath);
        }
        catch
        {
            return null;
        }
    }
}
