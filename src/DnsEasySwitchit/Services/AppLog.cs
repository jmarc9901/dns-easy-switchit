using System.IO;
using System.Text;

namespace DnsEasySwitchit.Services;

/// <summary>
/// Registro de diagnóstico ligero en %LOCALAPPDATA%\DnsEasySwitchit\logs\app.log.
/// Solo guarda eventos de la aplicación y mensajes de error de Windows; nunca
/// contraseñas ni contenido de tráfico DNS.
/// </summary>
public static class AppLog
{
    private const long MaxFileBytes = 512 * 1024;

    private static readonly object Gate = new();

    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DnsEasySwitchit",
        "logs");

    private static readonly string LogPath = Path.Combine(LogDirectory, "app.log");

    public static string FilePath => LogPath;

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(LogDirectory);

                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > MaxFileBytes)
                {
                    var rotatedPath = LogPath + ".old";
                    File.Move(LogPath, rotatedPath, overwrite: true);
                }

                // ToString() incluye tipo, mensaje, excepciones internas y la pila.
                var body = exception is null ? message : $"{message}{Environment.NewLine}{exception}";
                var line = $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} [{level}] {body}{Environment.NewLine}";
                File.AppendAllText(LogPath, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }
        catch
        {
            // El registro de diagnóstico nunca debe romper la aplicación.
        }
    }
}
