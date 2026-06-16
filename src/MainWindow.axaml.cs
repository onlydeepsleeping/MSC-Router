using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;

namespace MSC_Router_UI;

public partial class MainWindow : Window
{
    public readonly AppSettings Settings = new(); // link to AppSettings class -> defines the settings data structure, provides locked variables for both window threads

    private readonly List<string> _consoleLog = new();
    private const int SysexOffset = 12;

    // Each clock tracks the moment its cue fired; the UI timer reads elapsed time from that
    // Clock A always shows the running cue, Clock B the last one
    private DateTime? _clockAStart;
    private DateTime? _clockBStart;

    // Cue numbers shown as labels under each clock
    private string _cueALabel = "";
    private string _cueBLabel = "";

    private DateTime _lastMessageTime = DateTime.MinValue;
    private readonly DispatcherTimer _uiTimer;
    private CancellationTokenSource  _cts = new();
    
    private WindowNotificationManager? _notificationManager;

    private Task? _listenTask;
    
    public MainWindow()
    {
        InitializeComponent();

        // Define UI tick to refresh the clock displays
        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.1) }; // increased refresh time from 1s to 0.1s to reduce delay of clock after trigger
        _uiTimer.Tick += OnUiTick;
        _uiTimer.Start();
        
        // Release the socket cleanly when the window is closed
        Closing += (_, _) => _cts.Cancel();

        // Listen for MSC packets on a background thread
        _listenTask = Task.Run(() => ListenLoop(_cts.Token));
    }
    
    // initialize _notificationManager after window is opened
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        Dispatcher.UIThread.Post(() =>
        {
            _notificationManager = new WindowNotificationManager(TopLevel.GetTopLevel(this))
            {
                Position = NotificationPosition.TopRight,
                MaxItems = 4
            };
        });
    }

    public void ShowSuccess(string title, string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_notificationManager == null)
            {
                // Fallback in case notificationManager still isn't ready
                AppendLog($"SUCCESS: {title} — {message}");
                return;
            }

            _notificationManager.Show(new Notification(
                title,
                message,
                NotificationType.Success,
                expiration: TimeSpan.FromSeconds(6)
            ));
        });
    }

    public void ShowInfo(string title, string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_notificationManager == null)
            {
                // Fallback in case notificationManager still isn't ready
                AppendLog($"INFO: {title} — {message}");
                return;
            }

            _notificationManager.Show(new Notification(
                title,
                message,
                NotificationType.Information,
                expiration: TimeSpan.FromSeconds(6)
            ));
        });
    }
    
    public void ShowError(string title, string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_notificationManager == null)
            {
                // Fallback in case notificationManager still isn't ready
                AppendLog($"ERROR: {title} — {message}");
                return;
            }

            _notificationManager.Show(new Notification(
                title,
                message,
                NotificationType.Error,
                expiration: TimeSpan.FromSeconds(6)
            ));
        });
    }
    
    public void RestartListenLoop()
    {
        _cts.Cancel(); // cancel current loop, exit cleanly (loop catches OperationCanceledException), release socket
        _cts.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        // wait for cancellation of old ListenLoop before opening a new one on a blocked port
        _listenTask = (_listenTask ?? Task.CompletedTask).ContinueWith(
                _ => ListenLoop(token),
                TaskScheduler.Default)
            .Unwrap();
    }
    
    // UDP LISTENER (runs on background thread)

    private async Task ListenLoop(CancellationToken ct)
    {
        UdpClient? udp = null;
        try
        {
            // Reclaim the port with ReuseAddress if a previous instance didn't release it cleanly
            udp = new UdpClient();
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, Settings.MscInPort));

            ShowInfo("Started UDP listener", $"Listening on port {Settings.MscInPort}");

            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult result = await udp.ReceiveAsync(ct);

                if (!IsGmaMscPacket(result.Buffer))
                    continue;

                MscMessage msg = ParseMscPayload(result.Buffer);

                // Run message through all filters before processing further
                if (IsWrongTrigger(msg))
                    continue;

                if (IsWrongPage(msg))
                    continue;

                if (IsWrongExec(msg))
                    continue;

                if (IsFilteredOut(msg))
                    continue;

                OnMessageReceived(msg, result.Buffer);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown, do nothing
            // ShowSuccess("Closed UPD listener", "Successfully closed UPD listener...");
        }

        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() => ShowError("Listener error", ex.Message));
        }
        finally
        {
            udp?.Close();
        }
    }

    // FILTER: return true if the message should be ignored (based on settings in UI)

    private bool IsWrongTrigger(MscMessage msg)
    {
        if (!Settings.FilterGoOnly) // If filter is disabled in UI, let all messages through
            return false;
        
        if (msg.Command is "GO" or "Timed GO") // Return true if the message is not "GO"
            return false;
        else
            return true;
    }
    
    private bool IsWrongPage(MscMessage msg)
    {
        if (!Settings.FilterPageEnabled)
            return false;

        // If no page is set in settings, let everything through
        if (string.IsNullOrEmpty(Settings.FilterPageValue))
            return false;

        // If the message has no page, block it when page filter is active
        if (string.IsNullOrEmpty(msg.CuePage))
            return true;

        return msg.CuePage != Settings.FilterPageValue;
    }
    
    private bool IsWrongExec(MscMessage msg)
    {
        if (!Settings.FilterExecEnabled)
            return false;

        // If no exec is set in settings, let everything through
        if (string.IsNullOrEmpty(Settings.FilterExecValue))
            return false;

        // If the message has no exec, block it when exec filter is active
        if (string.IsNullOrEmpty(msg.CueExec))
            return true;

        return msg.CueExec != Settings.FilterExecValue;
    }
    
    private bool IsFilteredOut(MscMessage msg)
    {
        if (!Settings.FilterNumberEnabled)
            return false;

        // Force invariant culture so "62.000": fixes bug with system locale (62.000 -> 62000)
        if (!double.TryParse(msg.CueNumber,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out double cueNum))
            return false;

        return cueNum >= Settings.FilterNumberLimit;
    }

    // MESSAGE PROCESSING: called on the background thread whenever a valid MSC message is received and passes all filters

    private void OnMessageReceived(MscMessage msg, byte[] rawData)
    {
        DateTime now = DateTime.Now;

        // Calculate elapsed time since the last message
        string elapsed;
        if (_lastMessageTime == DateTime.MinValue)
            elapsed = "--:--:--";
        else
            elapsed = (now - _lastMessageTime).ToString(@"hh\:mm\:ss");

        _lastMessageTime = now;

        // Build console log line
        string cueNumber;
        var pageInfo = "";
        var execInfo = "";
        
        if (double.TryParse(msg.CueNumber, NumberStyles.Number, CultureInfo.InvariantCulture, out double cueDouble))
            cueNumber = $"Cue {cueDouble.ToString(CultureInfo.InvariantCulture)}";
        else if (!string.IsNullOrEmpty(msg.CueNumber))
            cueNumber = $"Cue {msg.CueNumber}";
        else
            cueNumber = "no cue";

        if (!string.IsNullOrEmpty(msg.CuePage))
            pageInfo = $"Page {msg.CuePage}";
        
        if (!string.IsNullOrEmpty(msg.CueExec))
            execInfo = $"Exec {msg.CueExec}";
        
        if (!Settings.DetailedLogEnabled)
        {
            // Layout: [TIME] Command(02) | CueInfo(09) | Δt Elapsed
            AppendLog($"[{now:HH:mm:ss.fff}] {msg.Command,-02} | {cueNumber,-09} | Δt {elapsed}");
        }
        else
        {
            AppendLog($"[{now:HH:mm:ss.fff}] {msg.Command,-02} | {cueNumber,-09} | {pageInfo} / {execInfo} / {msg.CommandFormat,-08} | Δt {elapsed}");
        }
        
        // Forward the raw packet to the output port if sending is enabled and message isn't filtered out
        ForwardMscMessage(rawData);

        // Switch clocks on the UI thread
        Dispatcher.UIThread.Post(() =>
        {
            _clockBStart = _clockAStart;
            _cueBLabel   = _cueALabel;

            _clockAStart = now;

            if (!string.IsNullOrEmpty(msg.CueNumber))
                _cueALabel = cueNumber;
            else
                _cueALabel = "";

            // Immediately refresh so the clock switches to 00:00:00 for the new cue
            RefreshClocks();
        });
    }
    
    // FORWARD MESSAGE: raw GMA MSC packet to user-defined output port

    private void ForwardMscMessage(byte[] rawData)
    {
        if (!Settings.SendEnabled)
            return;

        try
        {
            IPAddress localIp = IPAddress.TryParse(Settings.SelectedNic, out IPAddress? parsed)
                ? parsed
                : IPAddress.Any;
            
            IPAddress outIp = IPAddress.Parse(GetBroadcastAddress(Settings.SelectedNic));
            
            Console.WriteLine("localIp is :" + localIp);
            Console.WriteLine("outIp is: " + outIp);
            
            using UdpClient sender = new UdpClient(new IPEndPoint(localIp, 0));
            sender.EnableBroadcast = true;
            sender.Send(rawData, rawData.Length, new IPEndPoint(outIp, Settings.MscOutPort));
        }
        catch (Exception ex)
        {
            AppendLog($"Error forwarding MSC message: {ex.Message}");
            AppendLog($"Selected NIC: {Settings.SelectedNic}");
        }
    }

    // UI timer tick

    private void OnUiTick(object? sender, EventArgs e)
    {
        RefreshClocks();
    }

    private void RefreshClocks()
    {
        DateTime now = DateTime.Now;

        // Clock A: counts up from the last GO, showing the elapsed time of the currently running cue
        if (_clockAStart.HasValue)
            ClockA.Text = (now - _clockAStart.Value).ToString(@"hh\:mm\:ss");
        else
            ClockA.Text = "--:--:--";

        CueA.Text = _cueALabel;

        // Clock B: stopped, showing the elapsed time of the last cue
        if (_clockBStart.HasValue && _clockAStart.HasValue)
            ClockB.Text = (_clockAStart.Value - _clockBStart.Value).ToString(@"hh\:mm\:ss");
        else
            ClockB.Text = "--:--:--";

        CueB.Text = _cueBLabel;
    }

    private async void SaveConsole_Click(object sender, RoutedEventArgs e)
    {
        // Snapshot the log under lock so the background thread can't modify it mid-save
        string[] lines;
        lock (_consoleLog)
            lines = _consoleLog.ToArray();

        if (lines.Length == 0)
        {
            ShowError("Error","Nothing to save — console log is empty!");
            return;
        }

        // Get the storage provider from the top level window
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null)
            return;

        // Open a save file dialog
        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            Title                  = "Save MSC-Router Log",
            DefaultExtension       = "txt",
            SuggestedFileName      = $"MSC_Router_Log_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}",
            FileTypeChoices        =
            [
                new Avalonia.Platform.Storage.FilePickerFileType("Text Files") { Patterns = ["*.txt"] },
                new Avalonia.Platform.Storage.FilePickerFileType("All Files")  { Patterns = ["*.*"] }
            ]
        });

        if (file == null) // User canceled
            return;

        try
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new System.IO.StreamWriter(stream);

            foreach (string line in lines)
                await writer.WriteLineAsync(line);

            ShowSuccess("Log saved successfully!",$"Console log saved as: {file.Name}");
        }
        catch (Exception ex)
        {
            ShowError("Error while saving",$"Error saving log: {ex.Message}");
        }
    }

    private async void SaveTimes_Click(object sender, RoutedEventArgs e)
    {
        // TODO: save times is not implemented yet!
    }
    
    private async void SettingsButton_Click(object sender, RoutedEventArgs e) // Open the settings window (non-modal)
    {
        var settingsWindow = new SettingsWindow(Settings, AppendLog, this);
        settingsWindow.Show(); // Non-modal: both windows remain interactive
    }

    // HELPERS

    private string GetBroadcastAddress(string ipString) // this function assumes a /24 subnet, otherwise it will produce wrong broadcast addresses!
    {
        if (ipString == "127.0.0.1" || string.IsNullOrEmpty(ipString))
            return "127.0.0.1";
    
        int lastDot = ipString.LastIndexOf('.');
        return ipString.Substring(0, lastDot) + ".255";
    }
    
    // Marshals a log line to the UI thread and appends it to the console TextBox
    private void AppendLog(string line)
    {
        lock (_consoleLog)
            _consoleLog.Add(line);
        
        Dispatcher.UIThread.Post(() =>
        {
            ConsoleOutput.Text += line + "\n";
            ConsoleOutput.CaretIndex = int.MaxValue;
        });
    }

    private bool IsGmaMscPacket(byte[] data)
    {
        if (data.Length < SysexOffset + 4) return false;
        if (data[0] != 'G' || data[1] != 'M' || data[2] != 'A' || data[3] != 0x00) return false;
        if (data[4] != 'M' || data[5] != 'S' || data[6] != 'C' || data[7] != 0x00) return false;
        if (data[SysexOffset]     != 0xF0) return false;
        if (data[SysexOffset + 1] != 0x7F) return false;
        if (data[SysexOffset + 3] != 0x02) return false;
        return true;
    }

    private MscMessage ParseMscPayload(byte[] data)
    {
        int cmdByte = data[SysexOffset + 5];
        var msg = new MscMessage
        {
            DeviceId      = data[SysexOffset + 2],
            CommandFormat = GetCommandFormatName(data[SysexOffset + 4]),
            Command       = GetCommandName((byte)cmdByte),
            CueNumber     = "",
            CueExec       = "",
            CuePage       = "",
        };

        // Timed GO (0x04) prepends 5 time bytes + a 0x00 separator before cue data. Skip to parse cue field from correct offset (otherwise filters fail)
        int dataStart = SysexOffset + 6;
        if (cmdByte == 0x04)
            dataStart += 5; // skip hh mm ss ff fps_type 0x00 that grandMA2 sends with a "Timed GO"

        var fields  = new List<string>();
        var current = new StringBuilder();

        for (int i = dataStart; i < data.Length && data[i] != 0xF7; i++)
        {
            if (data[i] == 0x00)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append((char)data[i]);
            }
        }
        if (current.Length > 0) fields.Add(current.ToString());

        if (fields.Count > 0) msg.CueNumber = fields[0];
        if (fields.Count > 1) msg.CueExec   = fields[1];
        if (fields.Count > 2) msg.CuePage   = fields[2];

        return msg;
    }

    private static string GetCommandName(byte cmd) => cmd switch
    {
        0x01 => "GO",
        0x02 => "STOP",
        0x03 => "Resume",
        0x04 => "Timed GO",
        0x05 => "Load",
        0x06 => "Set",
        0x07 => "Fire",
        0x08 => "All Off",
        0x09 => "Restore",
        0x0A => "Reset",
        0x0B => "GO Off",
        _    => $"0x{cmd:X2}"
    };

    private string GetCommandFormatName(byte fmt)
    {
        if (fmt == 0x01) return "Lighting";
        if (fmt == 0x02) return "Moving Lights";
        if (fmt == 0x7F) return "All Types";
        return $"0x{fmt:X2}";
    }
}

record struct MscMessage
{
    public byte   DeviceId;
    public string CommandFormat;
    public string Command;
    public string CueNumber;
    public string CueExec;
    public string CuePage;
}