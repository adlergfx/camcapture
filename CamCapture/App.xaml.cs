using System.Configuration;
using System.Data;
using System.IO;
using System.Windows;

namespace CamCapture;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    // Settings file, stored next to the exe (independent of the working directory)
    private static readonly string _filename = Path.Combine(AppContext.BaseDirectory, "App.data");

    public App()
    {
    }

    private void App_Startup(object sender, StartupEventArgs e)
    {
        // Restore application-scope properties
        try
        {
            if (!File.Exists(_filename)) return;

            foreach (string line in File.ReadAllLines(_filename))
            {
                // Split only at the first comma, values (e.g. paths) may contain commas
                string[] keyValue = line.Split(',', 2);
                if (keyValue.Length == 2)
                    Properties[keyValue[0]] = keyValue[1];
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings not readable, continue with defaults
        }
    }

    private void App_Exit(object sender, ExitEventArgs e)
    {
        // Persist application-scope properties
        try
        {
            using StreamWriter writer = new StreamWriter(_filename);
            foreach (string key in Properties.Keys)
                writer.WriteLine("{0},{1}", key, Properties[key]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Folder not writable, settings are not saved
        }
    }
}
