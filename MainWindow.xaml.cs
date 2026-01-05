using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using NetworkSharingCenter.Models;
using NetworkSharingCenter.Services;

namespace NetworkSharingCenter
{
    public partial class MainWindow : Window
    {
        private readonly NetworkDiscoveryService _discoveryService;
        private readonly FileSharingService _sharingService;
        private readonly RemoteDesktopService _remoteDesktopService;
        private readonly ObservableCollection<NetworkDevice> _devices;
        private readonly ObservableCollection<NetworkDevice> _allDevices;
        private readonly ObservableCollection<SharedResource> _sharedResources;
        private bool _isServerRunning = false;
        private DateTime _lastScanTime;

        public MainWindow()
        {
            InitializeComponent();
            
            _discoveryService = new NetworkDiscoveryService();
            _sharingService = new FileSharingService();
            _remoteDesktopService = new RemoteDesktopService();
            _devices = new ObservableCollection<NetworkDevice>();
            _allDevices = new ObservableCollection<NetworkDevice>();
            _sharedResources = new ObservableCollection<SharedResource>();
            
            DevicesListView.ItemsSource = _devices;
            SharedResourcesListView.ItemsSource = _sharedResources;
            
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LogMessage("═══════════════════════════════════════════════════════");
            LogMessage("Network Sharing Center - Professional Edition v1.0");
            LogMessage("═══════════════════════════════════════════════════════");
            await LoadLocalIPAddress();
            await LoadExistingShares();
            UpdateStatistics();
        }

        private async Task LoadLocalIPAddress()
        {
            try
            {
                var localIP = await Task.Run(() =>
                {
                    var host = Dns.GetHostEntry(Dns.GetHostName());
                    return host.AddressList
                        .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork)
                        ?.ToString() ?? "Unknown";
                });
                
                LocalIPText.Text = $"Local IP: {localIP}";
                NetworkTypeText.Text = "Network: Active";
                LogMessage($"✓ Local IP address detected: {localIP}");
            }
            catch (Exception ex)
            {
                LogMessage($"✗ Error getting local IP: {ex.Message}");
            }
        }

        private async Task LoadExistingShares()
        {
            try
            {
                var shares = await _sharingService.GetExistingShares();
                _sharedResources.Clear();
                foreach (var share in shares)
                {
                    _sharedResources.Add(share);
                }
                LogMessage($"✓ Loaded {shares.Count} existing network shares");
                UpdateShareStatistics();
            }
            catch (Exception ex)
            {
                LogMessage($"✗ Error loading shares: {ex.Message}");
            }
        }

        private async void ScanNetwork_Click(object sender, RoutedEventArgs e)
        {
            await PerformScan(false);
        }

        private async void DeepScan_Click(object sender, RoutedEventArgs e)
        {
            await PerformScan(true);
        }

        private async Task PerformScan(bool deepScan)
        {
            try
            {
                StatusText.Text = deepScan ? "Performing deep scan..." : "Scanning network...";
                StatusIndicator.Fill = (System.Windows.Media.Brush)FindResource("WarningBrush");
                ScanProgress.Visibility = Visibility.Visible;
                LogMessage($"\n▶ Starting {(deepScan ? "DEEP" : "QUICK")} network scan...");
                
                var stopwatch = Stopwatch.StartNew();
                _devices.Clear();
                _allDevices.Clear();
                
                var devices = deepScan 
                    ? await _discoveryService.DiscoverDevicesAdvanced()
                    : await _discoveryService.DiscoverDevicesAsync();
                
                stopwatch.Stop();
                
                foreach (var device in devices.OrderBy(d => d.IPAddress))
                {
                    _devices.Add(device);
                    _allDevices.Add(device);
                }
                
                _lastScanTime = DateTime.Now;
                DeviceCountText.Text = $"{devices.Count} device(s) discovered";
                ScanTimeText.Text = $"Scan completed in {stopwatch.Elapsed.TotalSeconds:F1}s";
                StatusText.Text = "Scan completed successfully";
                StatusIndicator.Fill = (System.Windows.Media.Brush)FindResource("SuccessBrush");
                TimestampText.Text = $"Last update: {DateTime.Now:HH:mm:ss}";
                
                LogMessage($"✓ Scan complete: Found {devices.Count} device(s) in {stopwatch.Elapsed.TotalSeconds:F1} seconds");
                
                if (devices.Count > 0)
                {
                    foreach (var device in devices.Take(10))
                    {
                        LogMessage($"  • {device.DeviceName} - {device.IPAddress} ({device.MacAddress})");
                    }
                    if (devices.Count > 10)
                    {
                        LogMessage($"  ... and {devices.Count - 10} more devices");
                    }
                }
                else
                {
                    LogMessage("  ⚠ No devices found. Try 'Deep Scan' for better detection.");
                }
                
                UpdateStatistics();
                ScanProgress.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Scan failed";
                StatusIndicator.Fill = (System.Windows.Media.Brush)FindResource("ErrorBrush");
                ScanProgress.Visibility = Visibility.Collapsed;
                LogMessage($"✗ Scan error: {ex.Message}");
                MessageBox.Show($"Failed to scan network:\n{ex.Message}", "Scan Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var searchText = SearchTextBox.Text.ToLowerInvariant();
            _devices.Clear();
            
            if (string.IsNullOrWhiteSpace(searchText))
            {
                foreach (var device in _allDevices)
                {
                    _devices.Add(device);
                }
            }
            else
            {
                foreach (var device in _allDevices)
                {
                    if (device.DeviceName.ToLowerInvariant().Contains(searchText) ||
                        device.IPAddress.Contains(searchText) ||
                        device.MacAddress.ToLowerInvariant().Contains(searchText))
                    {
                        _devices.Add(device);
                    }
                }
            }
        }

        private void UpdateStatistics()
        {
            TotalDevicesText.Text = _allDevices.Count.ToString();
            OnlineDevicesText.Text = _allDevices.Count(d => d.IsOnline).ToString();
            ShareCountText.Text = _sharedResources.Count.ToString();
            
            // Update RDP count (will be set during service detection)
            RDPDevicesText.Text = "0";
        }

        private void UpdateShareStatistics()
        {
            ShareCountText.Text = _sharedResources.Count.ToString();
            ShareStatusText.Text = _sharedResources.Count > 0 
                ? $"{_sharedResources.Count} share(s) active" 
                : "No active shares";
        }

        private void ShareFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFolderDialog
                {
                    Title = "Select Folder to Share",
                    Multiselect = false
                };

                if (dialog.ShowDialog() == true)
                {
                    var folderPath = dialog.FolderName;
                    var shareName = System.IO.Path.GetFileName(folderPath);
                    
                    LogMessage($"▶ Creating share for: {folderPath}");
                    var result = _sharingService.ShareFolder(folderPath, shareName);
                    
                    if (result)
                    {
                        var share = new SharedResource
                        {
                            Name = shareName,
                            Type = "Folder",
                            Path = folderPath
                        };
                        _sharedResources.Add(share);
                        LogMessage($"✓ Share created successfully: '{shareName}'");
                        LogMessage($"  Access via: \\\\{Environment.MachineName}\\{shareName}");
                        UpdateShareStatistics();
                        MessageBox.Show($"Folder '{shareName}' is now shared!\n\nAccess it from other devices using:\n\\\\{Environment.MachineName}\\{shareName}", 
                            "Share Created", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        LogMessage($"✗ Failed to create share. Run as Administrator.");
                        MessageBox.Show("Failed to create share. Make sure you're running as Administrator.", 
                            "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"✗ Share error: {ex.Message}");
                MessageBox.Show($"Error: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void StartServer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                StatusText.Text = "Starting file server...";
                LogMessage("▶ Starting file sharing server on port 8080...");
                
                await _sharingService.StartServerAsync(8080);
                
                _isServerRunning = true;
                StopServerButton.IsEnabled = true;
                StatusText.Text = "Server running on port 8080";
                ServerStatusText.Text = "ONLINE";
                ServerStatusText.Foreground = (System.Windows.Media.Brush)FindResource("SuccessBrush");
                LogMessage("✓ File sharing server started successfully");
                LogMessage("  Server listening on port 8080");
                MessageBox.Show("File sharing server is now running on port 8080\n\nOther devices can connect to this computer's file server.", 
                    "Server Started", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                StatusText.Text = "Failed to start server";
                LogMessage($"✗ Server start failed: {ex.Message}");
                MessageBox.Show($"Failed to start server: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StopServer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _sharingService.StopServer();
                _isServerRunning = false;
                StopServerButton.IsEnabled = false;
                StatusText.Text = "Server stopped";
                ServerStatusText.Text = "OFFLINE";
                ServerStatusText.Foreground = (System.Windows.Media.Brush)FindResource("ErrorBrush");
                LogMessage("✓ File sharing server stopped");
                MessageBox.Show("File sharing server has been stopped", "Server Stopped", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LogMessage($"✗ Error stopping server: {ex.Message}");
                MessageBox.Show($"Error stopping server: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RemoveShare_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (SharedResourcesListView.SelectedItem is SharedResource share)
                {
                    var result = MessageBox.Show($"Remove share '{share.Name}'?", "Confirm Removal", 
                        MessageBoxButton.YesNo, MessageBoxImage.Question);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        LogMessage($"▶ Removing share: {share.Name}");
                        if (_sharingService.RemoveShare(share.Name))
                        {
                            _sharedResources.Remove(share);
                            LogMessage($"✓ Share removed: {share.Name}");
                            UpdateShareStatistics();
                            MessageBox.Show($"Share '{share.Name}' removed successfully", "Success", 
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        else
                        {
                            LogMessage($"✗ Failed to remove share: {share.Name}");
                            MessageBox.Show("Failed to remove share. Run as Administrator.", "Error", 
                                MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                }
                else
                {
                    MessageBox.Show("Please select a share to remove", "No Selection", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                LogMessage($"✗ Error removing share: {ex.Message}");
                MessageBox.Show($"Error: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DevicesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                LogMessage($"Selected: {device.DeviceName} ({device.IPAddress})");
            }
        }

        private async void DevicesListView_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                await ShowRemoteConnectionOptions(device);
            }
        }

        private async void ConnectRDP_Click(object sender, RoutedEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                LogMessage($"▶ Initiating RDP connection to {device.DeviceName}...");
                var success = await _remoteDesktopService.ConnectToDevice(device);
                
                if (success)
                {
                    LogMessage($"✓ RDP connection launched for {device.IPAddress}");
                }
                else
                {
                    LogMessage($"✗ RDP connection failed for {device.IPAddress}");
                    MessageBox.Show("Failed to initiate RDP connection. Ensure Remote Desktop is enabled on the target device.", 
                        "Connection Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            else
            {
                MessageBox.Show("Please select a device first", "No Device Selected", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void ConnectVNC_Click(object sender, RoutedEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                LogMessage($"▶ Initiating VNC connection to {device.DeviceName}...");
                var success = await _remoteDesktopService.ConnectViaVNC(device.IPAddress);
                
                if (success)
                {
                    LogMessage($"✓ VNC connection launched for {device.IPAddress}");
                }
                else
                {
                    LogMessage($"✗ VNC connection failed for {device.IPAddress}");
                }
            }
            else
            {
                MessageBox.Show("Please select a device first", "No Device Selected", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void ConnectSSH_Click(object sender, RoutedEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                LogMessage($"▶ Opening SSH terminal for {device.DeviceName}...");
                var success = await _remoteDesktopService.ConnectViaSSH(device.IPAddress);
                
                if (success)
                {
                    LogMessage($"✓ SSH terminal opened for {device.IPAddress}");
                }
                else
                {
                    LogMessage($"✗ SSH connection failed for {device.IPAddress}");
                }
            }
            else
            {
                MessageBox.Show("Please select a device first", "No Device Selected", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void OpenFiles_Click(object sender, RoutedEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                LogMessage($"▶ Opening file explorer for {device.DeviceName}...");
                var success = await _remoteDesktopService.OpenFileExplorer(device.IPAddress);
                
                if (success)
                {
                    LogMessage($"✓ File explorer opened: \\\\{device.IPAddress}");
                }
                else
                {
                    LogMessage($"✗ Failed to open file explorer for {device.IPAddress}");
                }
            }
            else
            {
                MessageBox.Show("Please select a device first", "No Device Selected", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void DetectServices_Click(object sender, RoutedEventArgs e)
        {
            if (DevicesListView.SelectedItem is NetworkDevice device)
            {
                await ShowRemoteConnectionOptions(device);
            }
            else
            {
                MessageBox.Show("Please select a device first", "No Device Selected", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async Task ShowRemoteConnectionOptions(NetworkDevice device)
        {
            StatusText.Text = "Detecting remote services...";
            LogMessage($"▶ Scanning services on {device.DeviceName} ({device.IPAddress})...");
            
            var services = await _remoteDesktopService.DetectRemoteServices(device.IPAddress);
            
            var message = $"Device: {device.DeviceName}\nIP: {device.IPAddress}\nMAC: {device.MacAddress}\n\nAvailable Services:\n";
            
            if (services.AvailableServices.Count > 0)
            {
                foreach (var service in services.AvailableServices)
                {
                    message += $"✓ {service}\n";
                    LogMessage($"  ✓ {service}");
                }
                
                message += "\nSelect connection method:";
                
                var result = MessageBox.Show(
                    message + "\n\nYes = Connect RDP\nNo = Browse Files\nCancel = Close",
                    "Remote Services Available",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes && services.HasRDP)
                {
                    await _remoteDesktopService.ConnectToDevice(device);
                    LogMessage($"✓ RDP connection initiated to {device.IPAddress}");
                }
                else if (result == MessageBoxResult.No && services.HasFileSharing)
                {
                    await _remoteDesktopService.OpenFileExplorer(device.IPAddress);
                    LogMessage($"✓ File explorer opened for {device.IPAddress}");
                }
            }
            else
            {
                LogMessage($"  ⚠ No remote services detected on {device.IPAddress}");
                MessageBox.Show($"No remote services detected on {device.DeviceName}.\n\nCommon remote ports (RDP, VNC, SSH, SMB) are not accessible.\nThe device may have a firewall enabled.",
                    "No Services Available",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            
            StatusText.Text = "Ready";
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadLocalIPAddress();
            await LoadExistingShares();
            UpdateStatistics();
            LogMessage("✓ Data refreshed");
        }

        private async void RefreshShares_Click(object sender, RoutedEventArgs e)
        {
            await LoadExistingShares();
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveDialog = new SaveFileDialog
                {
                    Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                    DefaultExt = ".csv",
                    FileName = $"network_devices_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Device Name,IP Address,MAC Address,Status");
                    
                    foreach (var device in _allDevices)
                    {
                        sb.AppendLine($"{device.DeviceName},{device.IPAddress},{device.MacAddress},{device.Status}");
                    }
                    
                    System.IO.File.WriteAllText(saveDialog.FileName, sb.ToString());
                    LogMessage($"✓ Device list exported to: {saveDialog.FileName}");
                    MessageBox.Show($"Device list exported successfully to:\n{saveDialog.FileName}", 
                        "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                LogMessage($"✗ Export failed: {ex.Message}");
                MessageBox.Show($"Failed to export: {ex.Message}", "Export Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CopyLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(LogTextBox.Text);
                LogMessage("✓ Log copied to clipboard");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to copy log: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearLog_Click(object sender, RoutedEventArgs e)
        {
            LogTextBox.Clear();
            LogMessage("Log cleared");
        }

        private void LogMessage(string message)
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss");
            Dispatcher.Invoke(() =>
            {
                LogTextBox.AppendText($"[{timestamp}] {message}\n");
                LogTextBox.ScrollToEnd();
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_isServerRunning)
            {
                _sharingService.StopServer();
            }
            base.OnClosed(e);
        }
    }
}
