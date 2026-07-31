using System.IO;
using System.Windows;

namespace Overlaid.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, eventArgs) =>
        {
            WriteCrashLog(eventArgs.Exception);
            MessageBox.Show(
                $"예기치 못한 오류가 발생했습니다.\n\n{eventArgs.Exception.Message}",
                "Overlaid 오류",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            eventArgs.Handled = true;
        };

        base.OnStartup(e);
    }

    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Overlaid",
                "logs");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"crash-{DateTime.UtcNow:yyyyMMdd-HHmmss}.log");
            File.WriteAllText(path, exception.ToString());
        }
        catch
        {
            // A crash logger must never cause a second crash.
        }
    }
}
