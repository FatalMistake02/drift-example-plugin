# Example Plugin for Drift

A reference Drift plugin that sends a notification every 30 seconds and
demonstrates plugin settings, native notification themes and layouts,
rules, and notification click actions.

## Features

- Sends an `example` notification every 30 seconds.
- Can be enabled or disabled from its plugin settings page.
- Can follow Drift's global theme or override it with Acrylic, Dark, Light, or
  the plugin-only Purple theme.
- Defines native WinUI content layouts for Acrylic, Dark, Light, and Purple.
- Uses Drift's real blur surface for Acrylic and a native custom color palette
  for Purple.
- Opens its Drift settings page when its notification is clicked.
- Publishes `Example notification` as a notification type for Drift rules.

The notification contains:

- Title: `Example from Drift`
- Body: `This notification appears every 30 seconds.`
- Source: `ExamplePlugin`
- Type: `example`

## Project layout

```text
drift-example-plugin/
|-- LICENSE
|-- build-package.ps1
|-- tests/
|   `-- ExamplePlugin.Tests/
|-- plugin/
|   |-- ExamplePlugin.cs
|   |-- ExamplePlugin.csproj
|   |-- plugin.json
|   |-- settings.html
|   `-- settings.json
`-- package/
```

The project references Drift Core at
`O:\drift\Drift.Core\Drift.Core.csproj`.

## Build and package

From this directory, run:

```powershell
.\build-package.ps1
```

The script builds the plugin in Release mode, assembles the package under
`package\ExamplePlugin`, and creates the installable `ExamplePlugin.zip` in
this directory. Packaging is staged and only replaces the previous output after
the build succeeds and every required file is present.

To build without packaging:

```powershell
dotnet build .\plugin\ExamplePlugin.csproj -c Release
```

Run the zero-dependency automated checks with:

```powershell
dotnet run --project .\tests\ExamplePlugin.Tests\ExamplePlugin.Tests.csproj -c Release
```

## Install or update

Open Drift's Plugins page and add `ExamplePlugin.zip`. If ExamplePlugin is
already installed, Drift treats the ZIP as an update and preserves its saved
settings.

Only install plugins you trust. Drift plugins run code on your computer and
can perform actions such as opening links, applications, and files.

## Settings and defaults

The package includes these defaults:

```json
{
  "enabled": true,
  "themeOverride": "drift"
}
```

Drift stores the user's settings at:

```text
%LOCALAPPDATA%\Drift\PluginSettings\ExamplePlugin\settings.json
```

The settings page auto-saves changes using an atomic file replacement.
`themeOverride` accepts `drift`, `acrylic`, `dark`, `light`, or `purple`.

## Notification behavior

Clicking the notification dismisses it and runs the unload-safe action returned
by `IPluginHost.GetOpenSettingsAction()`, which opens Drift directly to
ExamplePlugin's settings page. Clicking the dismiss button removes the
notification without running that action.

## Make your own plugin from this example

### 1. Copy and rename the project

Copy this repository to a new directory. Generated `bin`, `obj`, `package`, and
ZIP files do not need to be copied.

Replace `ExamplePlugin` with your plugin's name in these places:

- Rename `ExamplePlugin.cs` and `ExamplePlugin.csproj`.
- Change the C# namespace, class name, `Name` property, and settings-data path.
- Change `<AssemblyName>` and keep `<Version>` synchronized with the manifest in
  the project file.
- Change `name`, `version`, and `description` in `plugin.json`.
- Set `license` in `plugin.json` and `<PackageLicenseExpression>` in the project
  file to the SPDX identifier or expression for your plugin.
- Change the project, DLL, output directory, and ZIP names in
  `build-package.ps1`.
- Change the settings-page heading and any example-specific CSS names.

Use one stable name throughout the plugin. Drift uses the manifest name for
installation and updates, and the C# `Name` property for the loaded plugin.
Changing it later makes Drift treat it as a different plugin.

The project references Drift Core at:

```xml
<ProjectReference Include="..\..\drift\Drift.Core\Drift.Core.csproj"
                  PrivateAssets="all"
                  Private="false" />
```

Update that relative path if your Drift repository is elsewhere. Keep
`Private="false"` so the plugin does not package its own `Drift.Core.dll`;
Drift supplies the shared copy.

### 2. Implement the plugin class

Drift discovers public classes that implement `INotificationPlugin`, creates
them, and calls `Initialize`:

```csharp
using Drift.Core.Interfaces;
using Drift.Core.Models;

namespace MyPlugin;

public sealed class MyPlugin : INotificationPlugin, IDisposable
{
    private IPluginHost? _host;
    private Action? _openSettingsAction;

    public string Name => "MyPlugin";

    public void Initialize(IPluginHost host)
    {
        _host = host;
        _openSettingsAction = host.GetOpenSettingsAction();
        // Start timers, connect to a service, or register callbacks here.
    }

    public void Dispose()
    {
        // Stop timers and release connections here.
        _openSettingsAction = null;
    }
}
```

Plugins run inside Drift's process. Clean up timers, connections, and callbacks
in `Dispose` so they do not remain active after a reload or removal.

### 3. Send a notification

Call the host when your plugin receives something the user should see:

```csharp
_host?.Send(new Notification
{
    Title = "Build finished",
    Body = "owner/project completed successfully.",
    Source = "MyPlugin",
    Type = "build-success",
    Priority = NotificationPriority.Normal,
    ClickAction = _openSettingsAction
});
```

Common notification fields are:

- `Title`, `Body`, `Source`, and `Type`
- `Priority`: `Low`, `Normal`, `High`, or `Critical`
- `IconUrl`, displayed when the selected plugin layout includes `Image`
- `Timestamp` and optional `DurationMilliseconds`
- `CustomAttributes` and `SubAttributes` for rules
- `ThemeOverrideId` for a plugin-only theme selection
- `ClickAction` for an action when the notification is clicked

Drift always removes a clicked notification and then runs `ClickAction` if one
exists. The dismiss button removes it without running the action. Cache
`host.GetOpenSettingsAction()` when a notification should open plugin settings;
the returned callback does not keep an unloaded plugin alive. Other click
actions can call plugin code or use normal .NET APIs to open a browser,
application, or file.

### 4. Define notification themes

Plugins supply their native presentations through `GetNotificationThemes()`.
Use the IDs `acrylic`, `dark`, and `light` to follow Drift's global theme.
Other IDs, such as the example's `purple`, remain plugin-only and can be
selected through `Notification.ThemeOverrideId`.

The example demonstrates:

- Native Acrylic, Dark, and Light presentations using one plugin-defined
  layout and Drift's corresponding appearance.
- An additional native Purple theme using `NotificationThemeAppearance`.

Layouts use a bounded, XAML-like component tree. Drift creates the actual WinUI
controls; plugins do not load raw XAML and notification WebViews are not used.
Supported layout nodes are `Row`, `Column`, and `Value`. Supported values are:

```text
Title Body Source RelativeTime Image Dismiss
```

For example:

```csharp
var title = NativeNotificationLayoutNode.Value(NativeNotificationField.Title);
title.Expand = true;

var layout = new NativeNotificationLayoutDefinition
{
    Content = NativeNotificationLayoutNode.Column(
        NativeNotificationLayoutNode.Row(
            title,
            NativeNotificationLayoutNode.Value(NativeNotificationField.Dismiss)),
        NativeNotificationLayoutNode.Value(NativeNotificationField.Body),
        NativeNotificationLayoutNode.Row(
            NativeNotificationLayoutNode.Value(NativeNotificationField.Source),
            NativeNotificationLayoutNode.Value(NativeNotificationField.RelativeTime)))
};

return
[
    new PluginNotificationTheme
    {
        Id = "acrylic",
        DisplayName = "Acrylic",
        IsDefault = true,
        Layout = layout
    },
    new PluginNotificationTheme
    {
        Id = "purple",
        DisplayName = "Purple",
        Layout = layout,
        Appearance = new NotificationThemeAppearance
        {
            Surface = NotificationSurfaceKind.Solid,
            BackgroundColor = "#FF2D1943",
            ForegroundColor = "#FFFFFFFF",
            MutedColor = "#C7FFFFFF",
            BorderColor = "#6BE6CDFF"
        }
    }
];
```

Each theme can instead provide a different layout. Set node spacing, margins,
alignment, width, height, font size, text tone, text weight, and maximum lines
with the properties on `NativeNotificationLayoutNode`. Set `Expand = true` to
consume the remaining space in a row or column.

Built-in theme IDs inherit Drift's appearance. A plugin-only appearance can
choose `Theme`, `Acrylic`, or `Solid` and override its background, foreground,
muted text, border, image background, and stack-button colors. Colors accept
`#RGB`, `#RRGGBB`, or `#AARRGGBB`.

### 5. Add auto-saving settings

`GetSettingsHtml()` returns the plugin's settings UI. Drift automatically saves
named controls from the first `<form>` whenever they change, then passes their
values as JSON to `OnSettingsSaved`.

```html
<form>
  <label for="enabled">Enable notifications</label>
  <input type="checkbox" id="enabled" name="enabled" {enabledChecked}>
</form>
```

The example replaces `{enabledChecked}` before displaying the page and saves
the result under:

```text
%LOCALAPPDATA%\Drift\PluginSettings\ExamplePlugin\settings.json
```

When adding a setting:

1. Add a built-in default in the C# code.
2. Add the same default to `settings.json`.
3. Add a named form control to `settings.html`.
4. Populate its current checked/selected value in `GetSettingsHtml()`.
5. Read and apply it after `OnSettingsSaved` reloads the settings.

Settings-page links open in the default browser. Password fields are cleared
after submission. A one-shot checkbox can use `data-one-shot="true"`.

### 6. Add plugin sounds

Plugins can include `.wav` files and copy them into Drift's shared sound
library during `Initialize`. `AddSound` returns the actual installed filename;
save that value and assign it to notifications that should use the sound:

```csharp
private IPluginHost? _host;
private string? _notificationSound;

public void Initialize(IPluginHost host)
{
    _host = host;
    _notificationSound = host.AddSound(
        "sounds/notification.wav",
        "My Plugin Notification.wav");
}

private void SendNotification()
{
    _host?.Send(new Notification
    {
        Title = "Something happened",
        Body = "This notification uses the plugin's sound by default.",
        Source = "MyPlugin",
        Type = "example",
        Sound = _notificationSound
    });
}
```

The source path is relative to `plugin.json` and must point to a packaged WAV.
The preferred filename is optional; Drift adds `.wav` if it is omitted. Add the
sound to the project output and `build-package.ps1`, for example:

```xml
<None Include="sounds\notification.wav"
      CopyToOutputDirectory="PreserveNewest" />
```

```powershell
Copy-Item (Join-Path $pluginDir "sounds\notification.wav") `
    (Join-Path $outputDir "sounds\notification.wav")
```

Drift never overwrites an existing sound. If the requested filename belongs to
a different WAV, Drift creates a plugin-prefixed filename and returns that
instead. Always use the returned value rather than assuming the requested name
was used.

The imported WAV appears on Drift's **Sounds** page and in the sound selector
for every rule, not only rules for that plugin. When no rule matches,
`Notification.Sound` is the default. A matching rule can select another sound
or **No sound**. Imported sounds are intentionally kept in Drift's sound
library when the plugin is updated or removed, and the user can remove them
later from the Sounds page.

This example does not include or install a sound; the code above is only a
template for plugins that need one.

### 7. Expose values to Drift rules

Return the notification types and selectable attributes your plugin supports:

```csharp
public PluginRuleOptions GetRuleOptions() => new()
{
    NotificationTypes =
    [
        new RuleSelectOption("build-success", "Successful build"),
        new RuleSelectOption("build-failure", "Failed build")
    ],
    Attributes =
    [
        new RuleAttributeOption
        {
            Key = "repository",
            DisplayName = "Repository",
            Scope = RuleAttributeScope.Notification,
            Values =
            [
                new RuleSelectOption("owner/project", "owner/project")
            ]
        }
    ]
};
```

For `RuleAttributeScope.Notification`, put the matching value in the sent
notification's `CustomAttributes`. Plugin-scoped fields use that plugin's entry
in `SubAttributes`. Return a current list when choices can change, such as
repositories, chats, or devices.

Notifications are sent by default when no rule matches. To require an explicit
Send rule, add:

```csharp
public NotificationRuleAction DefaultRuleAction => NotificationRuleAction.Block;
```

Action, visible duration, and sound each include **Don't change**. This allows
one matching rule to control Send or Block while another controls duration or
sound. Drift uses the first matching rule alphabetically that changes each
outcome. Sound also includes **No sound**, which explicitly silences a plugin
default. Users can therefore create Send, Block, or delivery-only rules.

### 8. Configure the manifest and updates

A minimal `plugin.json` is:

```json
{
  "name": "MyPlugin",
  "version": "1.0.0",
  "license": "MIT",
  "description": "Sends notifications from My Service."
}
```

It can also include a plugin settings icon and a public GitHub releases page:

```json
{
  "icon": "assets/icon.png",
  "releaseUrl": "https://github.com/owner/repository/releases"
}
```

The icon path is relative to `plugin.json`, so include the icon in the project
output and ZIP. For automatic updates, increment the manifest version and
attach the installable ZIP to the latest GitHub release. Naming the asset after
the plugin makes it unambiguous to Drift.

### 9. Package and test it

Adapt `build-package.ps1` to your new names, then run:

```powershell
.\build-package.ps1
```

The ZIP must contain `plugin.json`, the plugin DLL, its `.deps.json`, `LICENSE`,
settings page, and assets. These files belong at the ZIP root, as they are in
`ExamplePlugin.zip`. Do not include source, `bin`, `obj`, PDB files, or
`Drift.Core.dll`.

Install the ZIP from Drift's **Plugins** page. Installing another ZIP with the
same manifest name is treated as an update and preserves saved plugin data.
Before publishing, test:

- A fresh install, an update, disabling, removal, and a Drift restart.
- Every notification type under Acrylic, Dark, and Light.
- Clicking the card, clicking dismiss, and callback actions.
- Settings defaults and auto-save behavior.
- Send and Block rules for every exposed type and attribute.
- The automated test project and a deliberately failed package build.

Only install plugins you trust. Plugins can use the network, read or change
files, and open or run applications with the same Windows permissions as Drift.

## License

The example plugin is licensed under the [MIT License](LICENSE), so it can be
used as the starting point for open-source or proprietary plugins.
