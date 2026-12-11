using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

namespace ServerPulse.Launcher;

/// <summary>
/// Скрытый запуск без окон и трея: распаковка компонентов, старт WebAPI,
/// ожидание /health, запуск клиента и остановка сервера после закрытия клиента.
/// </summary>
internal sealed class LauncherContext : IDisposable
{
    private const string ServerExeName = "GameServerManager.WebAPI.exe";
    private const string ClientExeName = "GameServerManager.UI.exe";
    private const string HealthUrl = "http://127.0.0.1:5056/health";
    private const string PayloadResource = "ServerPulse.Launcher.payload.zip";

    private readonly string _dataRoot;
    private readonly string _logDir;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(2) };
    private readonly ProcessJob _job = new();
    private readonly object _logLock = new();
    private static readonly object LauncherLogLock = new();

    private Process? _serverProcess;
    private Process? _clientProcess;
    private bool _serverOwned;

    public LauncherContext()
    {
        _dataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ServerPulse");
        _logDir = Path.Combine(_dataRoot, "logs");
        Directory.CreateDirectory(_logDir);
    }

    /// <summary>Пишет диагностику запуска в %LOCALAPPDATA%\ServerPulse\launcher.log.</summary>
    internal static void WriteLauncherLog(string message)
    {
        try
        {
            string dataRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ServerPulse");
            Directory.CreateDirectory(dataRoot);

            lock (LauncherLogLock)
            {
                File.AppendAllText(
                    Path.Combine(dataRoot, "launcher.log"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Лог не должен мешать запуску.
        }
    }

    public async Task<int> RunAsync()
    {
        WriteLauncherLog($"Launcher start. Version={Assembly.GetExecutingAssembly().GetName().Version}, data={_dataRoot}");

        try
        {
            string appRoot = await EnsurePayloadExtractedAsync();
            WriteLauncherLog($"Components ready: {appRoot}");

            if (await ProbeHealthAsync())
            {
                _serverOwned = false;
                WriteLauncherLog("External server already responds on port 5056; keeping it running.");
                AppendServerLog("SYS", "An already running server was found on port 5056.");
            }
            else
            {
                StartServer(appRoot);
                WriteLauncherLog("Server process started; waiting for /health.");

                if (!await WaitForHealthAsync(TimeSpan.FromSeconds(90)))
                {
                    WriteLauncherLog("ERROR: server did not respond within 90 seconds.");
                    AppendServerLog("SYS", "ERROR: server did not respond within 90 seconds.");
                    return 1;
                }

                WriteLauncherLog("Server health check succeeded.");
            }

            StartClient(appRoot);

            Process client = _clientProcess
                ?? throw new InvalidOperationException("Не удалось запустить клиент.");

            WriteLauncherLog($"Client process started. PID={client.Id}; waiting for exit.");
            await client.WaitForExitAsync();
            WriteLauncherLog($"Client exited. ExitCode={client.ExitCode}.");
            AppendServerLog("SYS", $"Client exited with code {client.ExitCode}.");
            return 0;
        }
        catch (Exception ex)
        {
            WriteLauncherLog("FATAL: " + ex);
            AppendServerLog("SYS", "ERROR: " + ex);
            return 1;
        }
        finally
        {
            WriteLauncherLog("Stopping launcher-owned processes.");
            StopClient();
            StopServer();
        }
    }

    private async Task<string> EnsurePayloadExtractedAsync()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        await using Stream? payload = assembly.GetManifestResourceStream(PayloadResource);

        if (payload is null)
        {
            throw new InvalidOperationException(
                "В этот файл не вложены сервер и клиент. Соберите ServerPulse.exe через Build-Release.ps1.");
        }

        string tempDirectory = Path.Combine(Path.GetTempPath(), "ServerPulse");
        Directory.CreateDirectory(tempDirectory);
        string tempZip = Path.Combine(tempDirectory, $"payload-{Guid.NewGuid():N}.zip");

        try
        {
            await using (FileStream file = File.Create(tempZip))
            {
                await payload.CopyToAsync(file);
            }

            string hash;
            await using (FileStream file = File.OpenRead(tempZip))
            {
                hash = Convert.ToHexString(await SHA256.HashDataAsync(file))[..12].ToLowerInvariant();
            }

            string appRoot = Path.Combine(_dataRoot, "app");
            string target = Path.Combine(appRoot, hash);
            string marker = Path.Combine(target, ".ready");
            string serverExe = Path.Combine(target, "server", ServerExeName);
            string clientExe = Path.Combine(target, "client", ClientExeName);

            if (File.Exists(marker) && File.Exists(serverExe) && File.Exists(clientExe))
            {
                CleanupOldVersions(appRoot, hash);
                return target;
            }

            Directory.CreateDirectory(appRoot);
            string staging = Path.Combine(appRoot, $"{hash}-{Guid.NewGuid():N}.tmp");
            Directory.CreateDirectory(staging);

            await Task.Run(() => ZipFile.ExtractToDirectory(tempZip, staging, overwriteFiles: true));
            File.WriteAllText(Path.Combine(staging, ".ready"), DateTime.UtcNow.ToString("O"));

            try
            {
                Directory.Move(staging, target);
            }
            catch (IOException)
            {
                if (!File.Exists(marker))
                {
                    throw;
                }

                TryDeleteDirectory(staging);
            }

            CleanupOldVersions(appRoot, hash);
            return target;
        }
        finally
        {
            TryDeleteFile(tempZip);
        }
    }

    private void StartServer(string appRoot)
    {
        string serverDirectory = Path.Combine(appRoot, "server");
        string exe = Path.Combine(serverDirectory, ServerExeName);
        string dataDirectory = Path.Combine(_dataRoot, "data");
        Directory.CreateDirectory(dataDirectory);

        if (!File.Exists(exe))
        {
            throw new FileNotFoundException("Не найден файл сервера.", exe);
        }

        var startInfo = new ProcessStartInfo(exe)
        {
            WorkingDirectory = serverDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // База и ключ подписи живут вне распакованной версии,
        // поэтому данные сохраняются при обновлении exe и переносе папки.
        startInfo.Environment["ConnectionStrings__Default"] =
            "Data Source=" + Path.Combine(dataDirectory, "serverpulse.db");
        startInfo.Environment["Jwt__Key"] = EnsureJwtKey();

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, args) => AppendServerLog("OUT", args.Data);
        process.ErrorDataReceived += (_, args) => AppendServerLog("ERR", args.Data);

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        AssignToJob(process, "server");
        _serverProcess = process;
        _serverOwned = true;
        AppendServerLog("SYS", $"Server started: {exe}");
        WriteLauncherLog($"Server started. PID={process.Id}, exe={exe}");
    }

    private void StartClient(string appRoot)
    {
        if (_clientProcess is { HasExited: false })
        {
            return;
        }

        string clientDirectory = Path.Combine(appRoot, "client");
        string exe = Path.Combine(clientDirectory, ClientExeName);

        if (!File.Exists(exe))
        {
            throw new FileNotFoundException("Не найден файл клиента.", exe);
        }

        var startInfo = new ProcessStartInfo(exe)
        {
            WorkingDirectory = clientDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить клиент.");

        AssignToJob(process, "client");
        _clientProcess = process;
        WriteLauncherLog($"Client started. PID={process.Id}, exe={exe}");
    }

    private void AssignToJob(Process process, string name)
    {
        if (!_job.Assign(process))
        {
            AppendServerLog("SYS", $"WARN: {name} process could not be added to the job object.");
        }
    }

    private string EnsureJwtKey()
    {
        string configDirectory = Path.Combine(_dataRoot, "config");
        Directory.CreateDirectory(configDirectory);
        string keyPath = Path.Combine(configDirectory, "jwt.key");

        if (File.Exists(keyPath))
        {
            string existing = File.ReadAllText(keyPath).Trim();
            if (existing.Length >= 32)
            {
                return existing;
            }
        }

        string key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        File.WriteAllText(keyPath, key);
        return key;
    }

    private async Task<bool> ProbeHealthAsync()
    {
        try
        {
            using HttpResponseMessage response = await _http.GetAsync(HealthUrl);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private async Task<bool> WaitForHealthAsync(TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (_serverProcess is { HasExited: true })
            {
                return false;
            }

            if (await ProbeHealthAsync())
            {
                return true;
            }

            await Task.Delay(500);
        }

        return false;
    }

    private void StopClient()
    {
        try
        {
            if (_clientProcess is not { HasExited: false })
            {
                return;
            }

            if (!_clientProcess.CloseMainWindow() || !_clientProcess.WaitForExit(3000))
            {
                _clientProcess.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // The process may already be gone.
        }
    }

    private void StopServer()
    {
        if (!_serverOwned)
        {
            return;
        }

        try
        {
            if (_serverProcess is { HasExited: false })
            {
                _serverProcess.Kill(entireProcessTree: true);
                _serverProcess.WaitForExit(5000);
                WriteLauncherLog($"Server stopped. PID={_serverProcess.Id}.");
            }
        }
        catch
        {
            // The process may already be gone.
        }
    }

    private void AppendServerLog(string kind, string? line)
    {
        if (line is null)
        {
            return;
        }

        try
        {
            lock (_logLock)
            {
                File.AppendAllText(
                    Path.Combine(_logDir, "server.log"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{kind}] {line}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never break the launcher.
        }
    }

    private void CleanupOldVersions(string appRoot, string currentHash)
    {
        try
        {
            foreach (string directory in Directory.GetDirectories(appRoot))
            {
                if (Path.GetFileName(directory) == currentHash)
                {
                    continue;
                }

                // Старые распаковки не нужны: при повторном запуске старого exe
                // компоненты будут извлечены заново.
                TryDeleteDirectory(directory);
            }
        }
        catch
        {
            // Old versions are cleaned up best-effort.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Files may be locked by a running process.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
            // Temporary file will be removed by the OS later.
        }
    }

    public void Dispose()
    {
        StopClient();
        StopServer();
        _http.Dispose();
        _job.Dispose();
    }
}
