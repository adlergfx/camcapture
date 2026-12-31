using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace CamCapture.core;

/// <summary>
/// Reserves the server URL for normal users by running elevate-permissions.ps1 elevated.
/// Required once per port, the reservation survives reboots.
/// </summary>
static class UrlReservation
{
    private const string SCRIPT = "elevate-permissions.ps1";
    private const int ERROR_CANCELLED = 1223;   // user declined the UAC prompt

    /// <returns>true if the URL has been reserved</returns>
    public static async Task<bool> Request(int port)
    {
        string url = $"http://+:{port}/";       // has to match the prefix used in HTTPServer.Start
        string script = Path.Combine(AppContext.BaseDirectory, SCRIPT);
        if (!File.Exists(script))
        {
            Log.Error($"{SCRIPT} not found");
            return false;
        }

        ProcessStartInfo info = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" -Url \"{url}\"",
            UseShellExecute = true,     // required for runas
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };

        try
        {
            using Process? process = Process.Start(info);
            if (process == null)
            {
                Log.Error("Could not start permission script");
                return false;
            }
            await process.WaitForExitAsync();
            if (process.ExitCode == 0) return true;
            Log.Error($"Reserving {url} failed");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_CANCELLED)
        {
            Log.Error("Permission request was cancelled");
        }
        catch (Exception ex)
        {
            Log.Error($"Reserving {url} failed: {ex.Message}");
        }
        return false;
    }
}
