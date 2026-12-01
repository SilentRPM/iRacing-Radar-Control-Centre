using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace iRacingRadar;

public partial class App : Application
{
    private static readonly string LogDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RPM Radar");

    private static readonly string LogPath = Path.Combine(LogDirectory, "startup.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterExceptionLogging();
        base.OnStartup(e);

        try
        {
            WriteLog("Starting RPM Radar.");
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
            WriteLog("Main window displayed successfully.");
        }
        catch (Exception ex)
        {
            WriteLog("FATAL: Main window failed to start.", ex);
            MessageBox.Show(
                $"RPM Radar could not start.\n\nA diagnostic log has been saved here:\n{LogPath}\n\nPlease send startup.log for investigation.\n\nError: {ex.Message}",
                "RPM Radar startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void RegisterExceptionLogging()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            WriteLog($"Unhandled application exception. IsTerminating={args.IsTerminating}", args.ExceptionObject as Exception);

        DispatcherUnhandledException += (_, args) =>
        {
            WriteLog("Unhandled WPF dispatcher exception.", args.Exception);
            MessageBox.Show(
                $"RPM Radar encountered an error. A diagnostic log is saved here:\n{LogPath}\n\n{args.Exception.Message}",
                "RPM Radar error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            WriteLog("Unobserved task exception.", args.Exception);
            args.SetObserved();
        };
    }

    private static void WriteLog(string message, Exception? exception = null)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var entry = new StringBuilder()
                .AppendLine($"[{DateTimeOffset.Now:O}] {message}");

            if (exception is not null)
                entry.AppendLine(exception.ToString());

            File.AppendAllText(LogPath, entry.AppendLine().ToString());
        }
        catch
        {
            // Logging must never prevent the application from reporting its original error.
        }
    }
}
