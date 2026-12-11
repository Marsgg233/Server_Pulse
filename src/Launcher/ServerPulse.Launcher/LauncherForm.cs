using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace ServerPulse.Launcher;

internal sealed class LauncherForm : Form
{
    private const string ServerExeName = "GameServerManager.WebAPI.exe";
    private const string ClientExeName = "GameServerManager.UI.exe";
    private const string HealthUrl = "http://127.0.0.1:5056/health";
    private const string PayloadResource = "ServerPulse.Launcher.payload.zip";
    private const string IconResource = "ServerPulse.Launcher.app.ico";

    private static readonly Color BackgroundColor = Color.FromArgb(11, 18, 32);
    private static readonly Color AccentColor = Color.FromArgb(78, 168, 255);
    private static readonly Color MutedColor = Color.FromArgb(150, 165, 190);
    private static readonly Color TextColor = Color.FromArgb(226, 234, 246);
    private static readonly Color ButtonColor = Color.FromArgb(25, 38, 58);

    private readonly string _dataRoot;
    private readonly string _logDir;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(2) };
    private readonly HttpClient _publicHttp = new() { Timeout = TimeSpan.FromSeconds(12) };
    private readonly System.Windows.Forms.Timer _tunnelWatchdog;
    private readonly ProcessJob _job = new();
    private readonly object _logLock = new();
    private readonly Icon _icon;
    private readonly Label _statusLabel;
    private readonly ProgressBar _progress;
    private readonly Button _clientButton;
    private readonly Button _publicButton;
    private readonly Button _folderButton;
    private readonly Button _trayButton;
    private readonly LinkLabel _urlLink;
    private readonly NotifyIcon _tray;

    private string? _appRoot;
    private Process? _serverProcess;
    private Process? _clientProcess;
    private Process? _tunnelProcess;
    private bool _serverOwned;
    private bool _exiting;
    private bool _started;
    private string? _publicUrl;
    private int _tunnelFailures;

    public LauncherForm()
    {
        _dataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ServerPulse");
        _logDir = Path.Combine(_dataRoot, "logs");
        Directory.CreateDirectory(_logDir);

        _icon = LoadIcon();

        Text = "ServerPulse";
        Icon = _icon;
        ClientSize = new Size(566, 400);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BackgroundColor;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9F);
        DoubleBuffered = true;

        var title = new Label
        {
            Text = "ServerPulse",
            Font = new Font("Segoe UI Semibold", 24F, FontStyle.Bold),
            ForeColor = AccentColor,
            AutoSize = true,
            Location = new Point(30, 22)
        };

        var subtitle = new Label
        {
            Text = "Панель управления игровыми серверами",
            Font = new Font("Segoe UI", 10F),
            ForeColor = MutedColor,
            AutoSize = true,
            Location = new Point(33, 68)
        };

        var exitButton = CreateButton("Остановить и выйти", Color.FromArgb(48, 26, 34), Color.FromArgb(240, 145, 145));
        exitButton.Location = new Point(390, 24);
        exitButton.Size = new Size(150, 32);
        exitButton.Font = new Font("Segoe UI", 9F);
        exitButton.Click += (_, _) => ExitApplication();

        _statusLabel = new Label
        {
            Text = "Подготовка...",
            Font = new Font("Segoe UI", 10F),
            ForeColor = TextColor,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(33, 112),
            Size = new Size(500, 24)
        };

        _progress = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Location = new Point(33, 144),
            Size = new Size(500, 12)
        };

        _clientButton = CreateButton("Открыть клиент", AccentColor, Color.FromArgb(8, 16, 30));
        _clientButton.Location = new Point(33, 178);
        _clientButton.Size = new Size(240, 38);
        _clientButton.Click += (_, _) => OpenClient();

        _publicButton = CreateButton("Публичная ссылка", AccentColor, Color.FromArgb(8, 16, 30));
        _publicButton.Location = new Point(283, 178);
        _publicButton.Size = new Size(250, 38);
        _publicButton.Click += (_, _) => StartPublicTunnel();

        _folderButton = CreateButton("Папка данных", ButtonColor, TextColor);
        _folderButton.Location = new Point(33, 226);
        _folderButton.Size = new Size(245, 38);
        _folderButton.Click += (_, _) => OpenFolder(_dataRoot);

        _trayButton = CreateButton("Свернуть в трей", ButtonColor, TextColor);
        _trayButton.Location = new Point(288, 226);
        _trayButton.Size = new Size(245, 38);
        _trayButton.Click += (_, _) => HideToTray(false);

        _urlLink = new LinkLabel
        {
            Text = string.Empty,
            Font = new Font("Segoe UI", 9.5F),
            LinkColor = AccentColor,
            ActiveLinkColor = Color.White,
            VisitedLinkColor = AccentColor,
            LinkBehavior = LinkBehavior.HoverUnderline,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(33, 278),
            Size = new Size(500, 24),
            Visible = false
        };
        _urlLink.Click += (_, _) => CopyPublicUrl();
        _urlLink.LinkClicked += (_, _) => CopyPublicUrl();

        var serverHint = new Label
        {
            Text = "Сервер: http://localhost:5056",
            Font = new Font("Segoe UI", 9F),
            ForeColor = MutedColor,
            AutoSize = true,
            Location = new Point(33, 316)
        };

        var trayHint = new Label
        {
            Text = "Закрытие приложения останавливает сервер. Для работы в фоне — «Свернуть в трей».",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = Color.FromArgb(110, 125, 150),
            AutoSize = true,
            Location = new Point(33, 344)
        };

        Controls.AddRange(new Control[]
        {
            title, subtitle, exitButton, _statusLabel, _progress, _clientButton, _publicButton,
            _folderButton, _trayButton, _urlLink, serverHint, trayHint
        });

        _tray = new NotifyIcon
        {
            Icon = _icon,
            Text = "ServerPulse — панель игровых серверов",
            Visible = true
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть ServerPulse", null, (_, _) => ShowLauncher());
        menu.Items.Add("Открыть клиент", null, (_, _) => OpenClient());
        menu.Items.Add("Открыть папку данных", null, (_, _) => OpenFolder(_dataRoot));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Публичная ссылка", null, (_, _) => StartPublicTunnel());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Остановить сервер и выйти", null, (_, _) => ExitApplication());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowLauncher();

        _tunnelWatchdog = new System.Windows.Forms.Timer { Interval = 60_000 };
        _tunnelWatchdog.Tick += async (_, _) => await CheckPublicTunnelAsync();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);

        if (_started)
        {
            return;
        }

        _started = true;
        await StartAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting)
        {
            _exiting = true;
            _tray.Visible = false;
            StopClient();
            StopTunnel();
            StopServer();
        }

        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _tray.Visible = false;
        _tray.Dispose();
        _tunnelWatchdog.Dispose();
        _http.Dispose();
        _publicHttp.Dispose();
        _icon.Dispose();
        _job.Dispose();
        base.OnFormClosed(e);
    }

    private async Task StartAsync()
    {
        try
        {
            SetStatus("Распаковка компонентов...");
            _appRoot = await EnsurePayloadExtractedAsync();

            SetStatus("Проверка сервера...");
            if (await ProbeHealthAsync())
            {
                _serverOwned = false;
                AppendServerLog("SYS", "An already running server was found on port 5056.");
            }
            else
            {
                SetStatus("Запуск сервера...");
                StartServer(_appRoot);

                SetStatus("Ожидание готовности сервера...");
                if (!await WaitForHealthAsync(TimeSpan.FromSeconds(90)))
                {
                    throw new InvalidOperationException(
                        "Сервер не ответил за 90 секунд. Откройте лог сервера, чтобы увидеть причину.");
                }
            }

            SetStatus("Запуск клиента...");
            StartClient(_appRoot);

            _progress.Visible = false;
            SetStatus("Готово. ServerPulse запущен.");
            await Task.Delay(900);

            if (!_exiting)
            {
                HideToTray(true);
            }
        }
        catch (Exception ex)
        {
            _progress.Visible = false;
            SetStatus("Ошибка запуска");
            ShowError(ex.Message);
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

            if (File.Exists(marker) && File.Exists(serverExe))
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
        process.Exited += (_, _) => OnServerExited(process);

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        AssignToJob(process, "server");
        _serverProcess = process;
        _serverOwned = true;
        AppendServerLog("SYS", $"Server started: {exe}");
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

        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => OnClientExited(process);
        AssignToJob(process, "client");
        _clientProcess = process;
    }

    private void OnServerExited(Process process)
    {
        AppendServerLog("SYS", $"Server exited with code {process.ExitCode}.");
        if (_exiting)
        {
            return;
        }

        BeginInvokeSafe(() =>
        {
            if (!_serverOwned || _serverProcess != process)
            {
                return;
            }

            _serverProcess = null;
            SetStatus("Сервер остановился. Откройте папку данных и посмотрите лог.");
            Notify("Сервер неожиданно остановился. Лог: " + Path.Combine(_logDir, "server.log"), ToolTipIcon.Error);
        });
    }

    private void OnClientExited(Process process)
    {
        if (_exiting)
        {
            return;
        }

        BeginInvokeSafe(() =>
        {
            if (_clientProcess != process)
            {
                return;
            }

            _clientProcess = null;
            SetStatus("Клиент закрыт. Останавливаю сервер...");
            ExitApplication();
        });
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

    private async Task<bool> ProbePublicHealthAsync(string url)
    {
        try
        {
            using HttpResponseMessage response =
                await _publicHttp.GetAsync(url.TrimEnd('/') + "/health");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private async Task CheckPublicTunnelAsync()
    {
        if (_exiting)
        {
            _tunnelWatchdog.Stop();
            return;
        }

        if (string.IsNullOrWhiteSpace(_publicUrl) ||
            _tunnelProcess is not { HasExited: false })
        {
            _tunnelWatchdog.Stop();
            return;
        }

        if (await ProbePublicHealthAsync(_publicUrl))
        {
            _tunnelFailures = 0;
            return;
        }

        _tunnelFailures++;
        AppendTunnelLog("SYS", $"Tunnel health check failed ({_tunnelFailures}/2).");
        SetStatus("Публичная ссылка не отвечает. Проверяю ещё раз...");

        if (_tunnelFailures < 2)
        {
            return;
        }

        _tunnelFailures = 0;
        _tunnelWatchdog.Stop();
        StopTunnel();
    }

    private async void StartPublicTunnel()
    {
        if (_tunnelProcess is { HasExited: false })
        {
            _publicButton.Enabled = false;
            SetStatus("Проверка текущей публичной ссылки...");

            bool alive = !string.IsNullOrWhiteSpace(_publicUrl) &&
                         await ProbePublicHealthAsync(_publicUrl);

            if (_exiting)
            {
                return;
            }

            if (alive)
            {
                _publicButton.Enabled = true;
                CopyPublicUrl();
                SetStatus("Публичная ссылка работает и скопирована в буфер обмена.");
                return;
            }

            AppendTunnelLog("SYS", "The active tunnel stopped responding; restarting it.");
            _tunnelWatchdog.Stop();
            _tunnelFailures = 0;

            Process? stale = _tunnelProcess;
            _tunnelProcess = null;
            try
            {
                if (stale is { HasExited: false })
                {
                    stale.Kill(entireProcessTree: true);
                    stale.WaitForExit(3000);
                }
            }
            catch
            {
                // The process may already be gone.
            }

            _publicUrl = null;
            _urlLink.Visible = false;
            _publicButton.Enabled = true;
            _publicButton.Text = "Публичная ссылка";
        }

        try
        {
            if (!await ProbeHealthAsync())
            {
                ShowError("Сервер ещё не запущен. Дождитесь запуска ServerPulse и повторите.");
                return;
            }

            if (_exiting)
            {
                return;
            }

            string ssh = FindSsh();
            _publicButton.Enabled = false;
            _publicButton.Text = "Подключение...";
            _urlLink.Visible = false;
            _publicUrl = null;
            SetStatus("Подключение публичного туннеля...");

            var startInfo = new ProcessStartInfo(ssh)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (string argument in new[]
            {
                "-T",
                "-o", "StrictHostKeyChecking=no",
                "-o", "UserKnownHostsFile=NUL",
                "-o", "ConnectTimeout=20",
                "-o", "ServerAliveInterval=30",
                "-o", "ServerAliveCountMax=3",
                "-o", "ExitOnForwardFailure=yes",
                "-R", "80:127.0.0.1:5056",
                "localhost.run",
                "--", "--output", "json"
            })
            {
                startInfo.ArgumentList.Add(argument);
            }

            var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.OutputDataReceived += OnTunnelOutput;
            process.ErrorDataReceived += (_, args) => AppendTunnelLog("ERR", args.Data);
            process.Exited += (_, _) => OnTunnelExited(process);

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            AssignToJob(process, "tunnel");
            _tunnelProcess = process;
            AppendTunnelLog("SYS", "Tunnel started via localhost.run.");
        }
        catch (Exception ex)
        {
            ResetPublicButton();
            _urlLink.Visible = false;
            SetStatus("Не удалось открыть публичный доступ.");
            ShowError(ex.Message);
        }
    }

    private void OnTunnelOutput(object? sender, DataReceivedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Data))
        {
            return;
        }

        AppendTunnelLog("OUT", args.Data);

        Match match = Regex.Match(args.Data, "\"address\"\\s*:\\s*\"([^\"]+)\"");
        if (!match.Success)
        {
            return;
        }

        string address = match.Groups[1].Value;
        string url = "https://" + address;
        BeginInvokeSafe(() => ApplyPublicUrl(url));
    }

    private void ApplyPublicUrl(string url)
    {
        if (_exiting)
        {
            return;
        }

        _publicUrl = url;
        _urlLink.Text = "Публичная ссылка: " + url;
        _urlLink.LinkArea = new LinkArea(0, _urlLink.Text.Length);
        _urlLink.Visible = true;
        _publicButton.Enabled = true;
        _publicButton.Text = "Скопировать ссылку";
        SetStatus("Ссылка готова и скопирована в буфер обмена.");

        _tunnelFailures = 0;
        _tunnelWatchdog.Stop();
        _tunnelWatchdog.Start();

        try
        {
            Clipboard.SetText(url);
        }
        catch
        {
            // Clipboard can be locked by another process; the URL is still shown.
        }

        try
        {
            File.WriteAllText(Path.Combine(_dataRoot, "public-url.txt"), url);
        }
        catch
        {
            // Not critical for the session.
        }
    }

    private void OnTunnelExited(Process process)
    {
        if (_exiting)
        {
            return;
        }

        BeginInvokeSafe(() =>
        {
            if (_tunnelProcess != process)
            {
                return;
            }

            _tunnelProcess = null;
            _publicUrl = null;
            _tunnelWatchdog.Stop();
            _tunnelFailures = 0;
            ResetPublicButton();
            _urlLink.Visible = false;
            SetStatus("Туннель закрыт. Нажмите «Публичная ссылка» ещё раз.");
            Notify("Публичный туннель закрыт. Ссылка больше не работает.", ToolTipIcon.Warning);
        });
    }

    private void ResetPublicButton()
    {
        _publicButton.Enabled = true;
        _publicButton.Text = "Публичная ссылка";
    }

    private void CopyPublicUrl()
    {
        if (string.IsNullOrWhiteSpace(_publicUrl))
        {
            return;
        }

        try
        {
            Clipboard.SetText(_publicUrl);
            SetStatus("Ссылка скопирована в буфер обмена.");
        }
        catch
        {
            SetStatus("Не удалось скопировать ссылку. Выделите её вручную.");
        }
    }

    private static string FindSsh()
    {
        string systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string bundled = Path.Combine(systemDirectory, "OpenSSH", "ssh.exe");
        if (File.Exists(bundled))
        {
            return bundled;
        }

        string? path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(directory.Trim('"'), "ssh.exe");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                    // Ignore malformed PATH entries.
                }
            }
        }

        throw new FileNotFoundException(
            "Не найден ssh.exe. Включите компонент Windows «Клиент OpenSSH» в дополнительных компонентах.");
    }

    private void OpenClient()
    {
        if (_clientProcess is { HasExited: false })
        {
            ShowLauncher();
            SetStatus("Клиент уже запущен.");
            return;
        }

        if (string.IsNullOrEmpty(_appRoot))
        {
            ShowLauncher();
            SetStatus("Компоненты ещё не распакованы.");
            return;
        }

        try
        {
            StartClient(_appRoot);
            ShowLauncher();
            SetStatus("Клиент запущен.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void HideToTray(bool firstTime)
    {
        if (_exiting)
        {
            return;
        }

        ShowInTaskbar = false;
        Hide();

        if (firstTime)
        {
            Notify("Приложение работает в трее. Двойной клик по иконке откроет это окно.", ToolTipIcon.Info);
        }
    }

    private void ShowLauncher()
    {
        if (_exiting)
        {
            return;
        }

        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void Announce(string message, ToolTipIcon icon)
    {
        if (Visible && !_exiting)
        {
            MessageBoxIcon messageBoxIcon = icon == ToolTipIcon.Error
                ? MessageBoxIcon.Error
                : icon == ToolTipIcon.Warning
                    ? MessageBoxIcon.Warning
                    : MessageBoxIcon.Information;

            MessageBox.Show(this, message, "ServerPulse", MessageBoxButtons.OK, messageBoxIcon);
            return;
        }

        Notify(message, icon);
    }

    private void Notify(string message, ToolTipIcon icon)
    {
        try
        {
            _tray.ShowBalloonTip(4000, "ServerPulse", message, icon);
        }
        catch
        {
            // Balloons are best-effort.
        }
    }

    private void ShowError(string message)
    {
        AppendServerLog("SYS", "ERROR: " + message);
        Announce($"{message}{Environment.NewLine}{Environment.NewLine}Логи: {_logDir}", ToolTipIcon.Error);
    }

    private void OpenFolder(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"")
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Explorer is not critical.
        }
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _tray.Visible = false;

        StopClient();
        StopTunnel();
        StopServer();

        Close();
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

    private void StopTunnel()
    {
        _tunnelWatchdog.Stop();
        _tunnelFailures = 0;

        try
        {
            if (_tunnelProcess is { HasExited: false })
            {
                _tunnelProcess.Kill(entireProcessTree: true);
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

    private void AppendTunnelLog(string kind, string? line)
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
                    Path.Combine(_logDir, "tunnel.log"),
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
                // компоненты будут извлечены заново. Если файлы заняты другим
                // экземпляром, удаление просто не сработает.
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

    private static Button CreateButton(string text, Color backColor, Color foreColor)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = foreColor,
            Font = new Font("Segoe UI", 9.5F),
            Height = 38,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };

        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(backColor, 0.15f);
        button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(backColor, 0.1f);
        return button;
    }

    private static Icon LoadIcon()
    {
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResource);
        if (stream is null)
        {
            return SystemIcons.Application;
        }

        return new Icon(stream);
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetStatus(text)));
            return;
        }

        _statusLabel.Text = text;
    }

    private void BeginInvokeSafe(Action action)
    {
        if (_exiting || IsDisposed)
        {
            return;
        }

        try
        {
            if (InvokeRequired)
            {
                BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
        catch (ObjectDisposedException)
        {
            // Form is closing.
        }
        catch (InvalidOperationException)
        {
            // Handle is not created or form is closing.
        }
    }
}
