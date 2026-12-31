using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace DnsEasySwitchit.Services;

public static class PowerShellRunner
{
    public static async Task<string> RunAsync(string script, CancellationToken cancellationToken = default)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        startInfo.ArgumentList.Add("-NoLogo");
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-EncodedCommand");
        startInfo.ArgumentList.Add(encoded);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("No se pudo iniciar PowerShell.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // El proceso ya terminó.
            }

            throw;
        }

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            var message = CleanError(stderr);
            if (string.IsNullOrWhiteSpace(message))
            {
                message = CleanError(stdout);
            }

            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(message)
                    ? "PowerShell terminó con un error."
                    : message);
        }

        return stdout.Trim();
    }

    private static string CleanError(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var text = raw.Trim();

        if (text.StartsWith("#< CLIXML", StringComparison.OrdinalIgnoreCase))
        {
            var start = text.IndexOf('\n');
            if (start >= 0)
            {
                text = text[(start + 1)..];
            }

            text = Regex.Replace(text, "<[^>]+>", " ");
            text = text.Replace("_x000D__x000A_", Environment.NewLine, StringComparison.Ordinal);
            text = text.Replace("_x000D_", string.Empty, StringComparison.Ordinal);
            text = text.Replace("_x000A_", Environment.NewLine, StringComparison.Ordinal);
            text = Regex.Replace(text, @"[ \t]+", " ");
            text = Regex.Replace(text, @"(\r?\n){2,}", Environment.NewLine).Trim();
        }

        return text.Length > 900 ? text[..900] + "…" : text;
    }
}
