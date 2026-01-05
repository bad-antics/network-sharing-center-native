using System;
using System.Diagnostics;
using System.Threading.Tasks;
using NetworkSharingCenter.Models;

namespace NetworkSharingCenter.Services
{
    public class RemoteDesktopService
    {
        public async Task<bool> ConnectToDevice(NetworkDevice device, string username = "", string password = "")
        {
            try
            {
                // Use Windows built-in Remote Desktop Connection (mstsc.exe)
                var rdpFileName = CreateRdpFile(device.IPAddress, username);
                
                var processInfo = new ProcessStartInfo
                {
                    FileName = "mstsc.exe",
                    Arguments = $"\"{rdpFileName}\"",
                    UseShellExecute = true
                };

                Process.Start(processInfo);
                await Task.Delay(100); // Small delay to ensure process starts
                
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error connecting to device: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> ConnectViaVNC(string ipAddress, int port = 5900)
        {
            try
            {
                // Try to launch VNC viewer if installed
                // Common VNC viewers: RealVNC, TightVNC, UltraVNC
                var vncViewers = new[]
                {
                    "vncviewer.exe",
                    "tvnviewer.exe",
                    "vncviewer64.exe"
                };

                foreach (var viewer in vncViewers)
                {
                    try
                    {
                        var processInfo = new ProcessStartInfo
                        {
                            FileName = viewer,
                            Arguments = $"{ipAddress}::{port}",
                            UseShellExecute = true
                        };

                        Process.Start(processInfo);
                        await Task.Delay(100);
                        return true;
                    }
                    catch
                    {
                        // Try next viewer
                    }
                }

                // If no VNC viewer found, open browser-based VNC
                var webUrl = $"http://{ipAddress}:{port}";
                Process.Start(new ProcessStartInfo
                {
                    FileName = webUrl,
                    UseShellExecute = true
                });

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error connecting via VNC: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> OpenWebInterface(string ipAddress, int port = 80)
        {
            try
            {
                var url = $"http://{ipAddress}:{port}";
                
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });

                await Task.Delay(100);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening web interface: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> ConnectViaSSH(string ipAddress, string username = "root", int port = 22)
        {
            try
            {
                // Try to use Windows Terminal with SSH
                var processInfo = new ProcessStartInfo
                {
                    FileName = "wt.exe",
                    Arguments = $"ssh {username}@{ipAddress} -p {port}",
                    UseShellExecute = true
                };

                try
                {
                    Process.Start(processInfo);
                }
                catch
                {
                    // Fallback to PowerShell SSH
                    processInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = $"-NoExit -Command \"ssh {username}@{ipAddress} -p {port}\"",
                        UseShellExecute = true
                    };
                    Process.Start(processInfo);
                }

                await Task.Delay(100);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error connecting via SSH: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> OpenFileExplorer(string ipAddress, string shareName = "")
        {
            try
            {
                var path = string.IsNullOrEmpty(shareName) 
                    ? $"\\\\{ipAddress}" 
                    : $"\\\\{ipAddress}\\{shareName}";

                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = path,
                    UseShellExecute = true
                });

                await Task.Delay(100);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening file explorer: {ex.Message}");
                return false;
            }
        }

        public bool IsRemoteDesktopAvailable(string ipAddress)
        {
            try
            {
                // Check if RDP port (3389) is open
                using var client = new System.Net.Sockets.TcpClient();
                var result = client.BeginConnect(ipAddress, 3389, null, null);
                var success = result.AsyncWaitHandle.WaitOne(500);
                
                if (success)
                {
                    client.EndConnect(result);
                    return true;
                }
                
                return false;
            }
            catch
            {
                return false;
            }
        }

        public async Task<RemoteServiceInfo> DetectRemoteServices(string ipAddress)
        {
            var serviceInfo = new RemoteServiceInfo
            {
                IPAddress = ipAddress
            };

            // Check common ports
            var ports = new[]
            {
                (3389, "RDP"),
                (5900, "VNC"),
                (22, "SSH"),
                (80, "HTTP"),
                (443, "HTTPS"),
                (8080, "Web Alt"),
                (445, "SMB")
            };

            foreach (var (port, service) in ports)
            {
                try
                {
                    using var client = new System.Net.Sockets.TcpClient();
                    var result = client.BeginConnect(ipAddress, port, null, null);
                    var success = result.AsyncWaitHandle.WaitOne(200);
                    
                    if (success)
                    {
                        client.EndConnect(result);
                        serviceInfo.AvailableServices.Add($"{service} (Port {port})");
                        
                        // Set flags
                        if (service == "RDP") serviceInfo.HasRDP = true;
                        if (service == "VNC") serviceInfo.HasVNC = true;
                        if (service == "SSH") serviceInfo.HasSSH = true;
                        if (service == "SMB") serviceInfo.HasFileSharing = true;
                    }
                }
                catch
                {
                    // Port not available
                }
            }

            await Task.CompletedTask;
            return serviceInfo;
        }

        private string CreateRdpFile(string ipAddress, string username)
        {
            var tempPath = System.IO.Path.GetTempPath();
            var rdpFile = System.IO.Path.Combine(tempPath, $"remote_{ipAddress}.rdp");

            var rdpContent = $@"full address:s:{ipAddress}
username:s:{username}
screen mode id:i:2
desktopwidth:i:1920
desktopheight:i:1080
session bpp:i:32
compression:i:1
keyboardhook:i:2
audiocapturemode:i:0
videoplaybackmode:i:1
connection type:i:7
networkautodetect:i:1
bandwidthautodetect:i:1
displayconnectionbar:i:1
enableworkspacereconnect:i:0
disable wallpaper:i:0
allow font smoothing:i:1
allow desktop composition:i:1
disable full window drag:i:0
disable menu anims:i:0
disable themes:i:0
disable cursor setting:i:0
bitmapcachepersistenable:i:1
audiomode:i:0
redirectprinters:i:0
redirectcomports:i:0
redirectsmartcards:i:0
redirectclipboard:i:1
redirectposdevices:i:0
autoreconnection enabled:i:1
authentication level:i:0
prompt for credentials:i:1
negotiate security layer:i:1
remoteapplicationmode:i:0
alternate shell:s:
shell working directory:s:
gatewayhostname:s:
gatewayusagemethod:i:0
gatewaycredentialssource:i:0
gatewayprofileusagemethod:i:0
promptcredentialonce:i:1
use redirection server name:i:0
";

            System.IO.File.WriteAllText(rdpFile, rdpContent);
            return rdpFile;
        }
    }

    public class RemoteServiceInfo
    {
        public string IPAddress { get; set; } = string.Empty;
        public bool HasRDP { get; set; }
        public bool HasVNC { get; set; }
        public bool HasSSH { get; set; }
        public bool HasFileSharing { get; set; }
        public System.Collections.Generic.List<string> AvailableServices { get; set; } = new();
    }
}
