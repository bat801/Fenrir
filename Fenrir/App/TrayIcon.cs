using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Fenrir.Core.App;

/// <summary>
/// Иконка Fenrir в системном трее. Живёт в отдельном STA-потоке
/// с собственным WinForms message loop, поэтому не блокирует консоль.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int MaxTooltipLength = 63;

    private readonly string _configPath;
    private readonly string _status;
    private readonly Action _exit;
    private readonly Action _showConsole;
    private readonly Action _hideConsole;
    private readonly Action? _listen;

    private Thread? _thread;
    private Form? _host;
    private NotifyIcon? _icon;
    private ToolStripMenuItem? _statusItem;
    private ApplicationContext? _context;
    private Icon? _ownedIcon;
    private volatile bool _disposed;

    public TrayIcon(
        string configPath,
        string status,
        Action exit,
        Action showConsole,
        Action hideConsole,
        Action? listen = null)
    {
        _configPath = configPath;
        _status = status;
        _exit = exit;
        _showConsole = showConsole;
        _hideConsole = hideConsole;
        _listen = listen;
    }

    public void Start()
    {
        if (_disposed || _thread is not null)
            return;

        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "Fenrir tray"
        };

        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public void SetStatus(string status)
    {
        if (_disposed)
            return;

        Form? host = _host;

        if (host is null || !host.IsHandleCreated)
            return;

        try
        {
            host.BeginInvoke(new Action(() =>
            {
                if (_icon is not null)
                    _icon.Text = TrimTooltip(status);

                if (_statusItem is not null)
                    _statusItem.Text = status;
            }));
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void Run()
    {
        if (_disposed)
            return;

        try
        {
            _context = new ApplicationContext();
            _host = new Form
            {
                ShowInTaskbar = false,
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000),
                Size = new Size(1, 1),
                ShowIcon = false,
                Opacity = 0
            };

            _ = _host.Handle;

            _icon = new NotifyIcon
            {
                Icon = LoadIcon(),
                Text = TrimTooltip(_status),
                Visible = true,
                ContextMenuStrip = BuildMenu()
            };

            _icon.DoubleClick += (_, _) => _showConsole();

            if (_disposed)
            {
                Cleanup();
                return;
            }

            Application.Run(_context);
        }
        finally
        {
            Cleanup();
        }
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        _statusItem = new ToolStripMenuItem(_status) { Enabled = false };
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());

        var listenItem = new ToolStripMenuItem("Слушать команду");
        listenItem.Enabled = _listen is not null;
        listenItem.Click += (_, _) => _listen?.Invoke();
        menu.Items.Add(listenItem);

        menu.Items.Add(new ToolStripMenuItem(
            "Открыть консоль",
            null,
            (_, _) => _showConsole()));

        menu.Items.Add(new ToolStripMenuItem(
            "Свернуть в трей",
            null,
            (_, _) => _hideConsole()));

        menu.Items.Add(new ToolStripMenuItem(
            "Настройки",
            null,
            (_, _) => OpenConfig()));

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(
            "Выход",
            null,
            (_, _) => ExitFromTray()));

        return menu;
    }

    private void OpenConfig()
    {
        try
        {
            Process.Start(new ProcessStartInfo(_configPath)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось открыть конфигурацию:\n{ex.Message}",
                "Fenrir",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void ExitFromTray()
    {
        _exit();
        _context?.ExitThread();
    }

    private Icon LoadIcon()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "fenrir.ico");

        if (File.Exists(path))
        {
            try
            {
                _ownedIcon = new Icon(path);
                return _ownedIcon;
            }
            catch
            {
            }
        }

        return SystemIcons.Application;
    }

    private void Cleanup()
    {
        if (_icon is not null)
        {
            _icon.Visible = false;
            _icon.ContextMenuStrip?.Dispose();
            _icon.Dispose();
            _icon = null;
        }

        _statusItem = null;
        _ownedIcon?.Dispose();
        _ownedIcon = null;
        _host?.Dispose();
        _host = null;
        _context?.Dispose();
        _context = null;
    }

    private static string TrimTooltip(string text)
        => text.Length <= MaxTooltipLength
            ? text
            : text[..(MaxTooltipLength - 3)] + "...";

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        Form? host = _host;
        ApplicationContext? context = _context;

        if (host is { IsHandleCreated: true } && context is not null)
        {
            try
            {
                host.BeginInvoke(new Action(() =>
                {
                    if (_icon is not null)
                        _icon.Visible = false;

                    context.ExitThread();
                }));
            }
            catch (InvalidOperationException)
            {
            }
        }

        if (_thread is { IsAlive: true })
            _thread.Join(TimeSpan.FromSeconds(2));
    }
}
