using System.IO;
using Overlaid.Core.Models;
using Overlaid.Core.Services;

namespace Overlaid.App.Services;

public sealed class AppSettingsStore
{
    private readonly string _settingsPath;

    public AppSettingsStore()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Overlaid");
        _settingsPath = Path.Combine(directory, "settings.json");
    }

    public string SettingsPath => _settingsPath;

    public AppSettings Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return DefaultSettingsFactory.Create();
        }

        try
        {
            return SettingsJson.Deserialize(File.ReadAllText(_settingsPath));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            var backupPath = _settingsPath + $".invalid-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
            File.Copy(_settingsPath, backupPath, true);
            return DefaultSettingsFactory.Create();
        }
    }

    public void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(_settingsPath) ??
            throw new InvalidOperationException("설정 폴더를 확인할 수 없습니다.");
        Directory.CreateDirectory(directory);

        var temporaryPath = _settingsPath + ".tmp";
        File.WriteAllText(temporaryPath, SettingsJson.Serialize(settings));
        File.Move(temporaryPath, _settingsPath, true);
    }
}
