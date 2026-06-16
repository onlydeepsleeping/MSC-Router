using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls.Notifications;
using Avalonia.Threading;
using Avalonia.Input;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MSC_Router_UI;

public partial class SettingsWindow : Window, INotifyPropertyChanged
{
    private readonly AppSettings _settings;
    private readonly Action<string> _log;
    private readonly MainWindow     _mainWindow;
    
    private WindowNotificationManager? _notificationManager;
    private Button? _applyButton;
    
    private ObservableCollection<NetworkAdapterInfo> _adapters = new();
    private NetworkAdapterInfo _selectedAdapter;
    
    public ObservableCollection<NetworkAdapterInfo> Adapters
    {
        get => _adapters;
        set
        {
            if (_adapters != value)
            {
                _adapters = value;
                OnPropertyChanged();
            }
        }
    }
    
    public NetworkAdapterInfo SelectedAdapter
    {
        get => _selectedAdapter;
        set
        {
            if (_selectedAdapter != value)
            {
                _selectedAdapter = value;
                OnPropertyChanged();
            }
        }
    }

    public new event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    // DEBUGGING ONLY: this is necessary for the XAML-preview to work
    public SettingsWindow()
    {
        InitializeComponent();
        _settings = new AppSettings(); // or null
        _log = _ => { }; // no-op action
    }
    
    public SettingsWindow(AppSettings settings, Action<string> log, MainWindow mainWindow)
    {
        // Set this window as its own DataContext
        this.DataContext = this;
        
        _settings = settings;
        _log = log;
        _mainWindow = mainWindow;
        InitializeComponent();
        
        LoadNetworkAdapters();
        LoadSettings();
        
        Console.WriteLine($"DEBUG: Loaded {Adapters.Count} network adapters");
    }
    
    private void Window_Loaded(object? sender, RoutedEventArgs e)   // part of code to apply settings by pressing Enter-key
    {
        // Set focus to the ApplySettings button when the window opens
        _applyButton = this.FindControl<Button>("ApplyButton");
        _applyButton?.Focus();
    }
    
    private void Window_KeyDown(object? sender, KeyEventArgs e)     // part of code to apply settings by pressing Enter-key
    {
        if (e.Key == Key.Return)
        {
            ApplySettingsClose();
            e.Handled = true; // Prevents further processing
        }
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
                MaxItems = 3
            };
        });
    }

    private void ShowWarning(string title, string message)
    {
        if (_notificationManager == null)
        {
            // Fallback in case notificationManager still isn't ready
            _log($"Warning: {title} — {message}");
            return;
        }

        _notificationManager.Show(new Notification(
            title,
            message,
            NotificationType.Warning,
            expiration: TimeSpan.FromSeconds(6)
        ));
    }
    
    public void LoadNetworkAdapters()
    {
        var adapters = NetworkHelper.GetNetworkAdapters();
        
        Console.WriteLine($"DEBUG: NetworkHelper returned {adapters.Count} adapters");
        
        if (adapters.Count == 0)
        {
            Console.WriteLine("No network adapters found");
            return;
        }
        
        // Clear existing adapters
        Adapters.Clear();
        
        foreach (var adapter in adapters)
        {
            Console.WriteLine($"DEBUG: Found adapter - Name: {adapter.Name}, IP: {adapter.IpAddress}");
            Adapters.Add(adapter);
        }
        
        Console.WriteLine($"DEBUG: Adapters collection now has {Adapters.Count} items");
        
        // Select the previously saved adapter if it exists
        if (!string.IsNullOrEmpty(_settings.SelectedNic))
        {
            var selectedAdapter = adapters.FirstOrDefault(a => a.IpAddress == _settings.SelectedNic);
            if (selectedAdapter != null)
            {
                SelectedAdapter = selectedAdapter;
                Console.WriteLine($"DEBUG: Selected saved adapter: {selectedAdapter.DisplayName}");
            }
            else if (Adapters.Count > 0)
            {
                SelectedAdapter = Adapters.Last();
                Console.WriteLine($"DEBUG: Saved adapter not found, selected last: {SelectedAdapter.DisplayName}");
            }
        }
        else if (Adapters.Count > 0)
        {
            SelectedAdapter = Adapters.Last();
            Console.WriteLine($"DEBUG: No saved adapter, selected last: {SelectedAdapter.DisplayName}");
        }
    }

    private void ApplySettingsClose()
    {
        if (_settings.MscInPort is <= 0 or > 65535)
        {
            ShowWarning("Invalid Input", "MSC input port must be a number between 1 and 65535.");
            return;
        }

        if (_settings.MscOutPort is <= 0 or > 65535)
        {
            ShowWarning("Invalid Input", "MSC output port must be a number between 1 and 65535.");
            return;
        }
        
        _settings.Apply(
            filterGoOnly: FilterGoOnly.IsChecked == true,
            filterNumberEnabled: FilterNumber.IsChecked == true,
            filterNumberLimit: double.TryParse(
                FilterValue.Text,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out double lim)
                ? lim
                : 1000,
            filterExecEnabled: FilterExec.IsChecked == true,
            filterExecValue: FilterExecValue.Text ?? "",
            filterPageEnabled: FilterPage.IsChecked == true,
            filterPageValue: FilterPageValue.Text ?? "",
            sendEnabled: MscSendEnable.IsChecked == true,
            mscInPort: int.TryParse(MscInPort.Text, out int inPort) ? inPort : 6004,
            mscOutPort: int.TryParse(MscOutPort.Text, out int outPort) ? outPort : 6005,
            selectedNic: _selectedAdapter?.IpAddress ?? "127.0.0.1",
            detailedLogEnabled: DetailedLog.IsChecked == true
        );
        
        
        _mainWindow.ShowSuccess("Applied settings successfully", "");                                                               // TODO; IMPLEMENT: only print this if settings were actually changed? Or say settings weren't changed?
        
        _mainWindow.RestartListenLoop();
        _mainWindow.ShowInfo("Restarting UDP listener...", $"Listening on port {_settings.MscInPort}");
        
        Close();
    }

    private void ApplySettingsButton_Click(object sender, RoutedEventArgs e)
    {
        ApplySettingsClose();
    }
    
    // load settings from AppSettings.cs to apply to the UI (otherwise defaults are loaded again and settings overwritten)
    public void LoadSettings()
    {
        FilterGoOnly.IsChecked      = _settings.FilterGoOnly;
        FilterNumber.IsChecked      = _settings.FilterNumberEnabled;
        FilterValue.Text            = _settings.FilterNumberLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        FilterExec.IsChecked        = _settings.FilterExecEnabled;
        FilterExecValue.Text        = _settings.FilterExecValue;
        FilterPage.IsChecked        = _settings.FilterPageEnabled;
        FilterPageValue.Text        = _settings.FilterPageValue;
        MscSendEnable.IsChecked     = _settings.SendEnabled;
        MscInPort.Text              = _settings.MscInPort.ToString();
        MscOutPort.Text             = _settings.MscOutPort.ToString();
        DetailedLog.IsChecked       = _settings.DetailedLogEnabled;
    }
}
    
public class NetworkAdapterInfo
{
    public string Name { get; set; }
    public string IpAddress { get; set; }
    public string DisplayName => $"{Name} ({IpAddress})";
}

public static class NetworkHelper
{
    public static List<NetworkAdapterInfo> GetNetworkAdapters()
    {
        var adapters = new List<NetworkAdapterInfo>();
        
        try
        {
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            Console.WriteLine($"Total network interfaces found: {interfaces.Length}");
            
            foreach (var networkInterface in interfaces)
            {
                Console.WriteLine($"Interface: {networkInterface.Name}, Status: {networkInterface.OperationalStatus}");
                
                if (networkInterface.OperationalStatus != OperationalStatus.Up)
                    continue;
                
                var ipv4Address = networkInterface.GetIPProperties()
                    .UnicastAddresses
                    .FirstOrDefault(addr => addr.Address.AddressFamily == AddressFamily.InterNetwork)
                    ?.Address.ToString();
                
                Console.WriteLine($"  -> IP: {ipv4Address}");
                
                if (string.IsNullOrEmpty(ipv4Address))
                    continue;
                
                adapters.Add(new NetworkAdapterInfo
                {
                    Name = networkInterface.Name,
                    IpAddress = ipv4Address
                });
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error retrieving network adapters: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
        }
        
        return adapters;
    }
}