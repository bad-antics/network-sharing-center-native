using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using NetworkSharingCenter.Models;

namespace NetworkSharingCenter.Services
{
    public class NetworkDiscoveryService
    {
        public async Task<List<NetworkDevice>> DiscoverDevicesAsync()
        {
            var devices = new List<NetworkDevice>();

            try
            {
                // Get all active network interfaces (including wireless)
                var activeInterfaces = GetAllActiveNetworkInterfaces();
                var scannedSubnets = new HashSet<string>();

                foreach (var (ipAddress, interfaceType) in activeInterfaces)
                {
                    var subnet = GetSubnetPrefix(ipAddress);
                    
                    // Skip if we've already scanned this subnet
                    if (scannedSubnets.Contains(subnet))
                        continue;
                    
                    scannedSubnets.Add(subnet);

                    // Get subnet range and scan
                    var subnetRange = GetSubnetRange(ipAddress);
                    var pingTasks = new List<Task<NetworkDevice?>>();
                    
                    foreach (var ip in subnetRange)
                    {
                        pingTasks.Add(PingAndDiscoverDeviceAsync(ip));
                    }

                    var results = await Task.WhenAll(pingTasks);
                    devices.AddRange(results.Where(d => d != null).Select(d => d!));

                    // Add local machine for this interface
                    var localMac = GetMacAddressForInterface(ipAddress.ToString());
                    devices.Add(new NetworkDevice
                    {
                        DeviceName = $"{Environment.MachineName} ({interfaceType})",
                        IPAddress = ipAddress.ToString(),
                        MacAddress = localMac,
                        IsOnline = true
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error discovering devices: {ex.Message}");
            }

            return devices;
        }

        private List<(IPAddress, string)> GetAllActiveNetworkInterfaces()
        {
            var interfaces = new List<(IPAddress, string)>();

            try
            {
                var networkInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.OperationalStatus == OperationalStatus.Up
                              && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback
                              && ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel);

                foreach (var ni in networkInterfaces)
                {
                    var ipProps = ni.GetIPProperties();
                    var unicastAddresses = ipProps.UnicastAddresses
                        .Where(addr => addr.Address.AddressFamily == AddressFamily.InterNetwork
                                    && !IPAddress.IsLoopback(addr.Address));

                    foreach (var addr in unicastAddresses)
                    {
                        var interfaceType = ni.NetworkInterfaceType switch
                        {
                            NetworkInterfaceType.Wireless80211 => "WiFi",
                            NetworkInterfaceType.Ethernet => "Ethernet",
                            _ => ni.NetworkInterfaceType.ToString()
                        };
                        
                        interfaces.Add((addr.Address, interfaceType));
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting network interfaces: {ex.Message}");
            }

            return interfaces;
        }

        private string GetSubnetPrefix(IPAddress ipAddress)
        {
            var ipParts = ipAddress.ToString().Split('.');
            return $"{ipParts[0]}.{ipParts[1]}.{ipParts[2]}";
        }

        private string GetMacAddressForInterface(string ipAddress)
        {
            try
            {
                var networkInterface = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(ni => ni.OperationalStatus == OperationalStatus.Up
                                       && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback
                                       && ni.GetIPProperties().UnicastAddresses
                                           .Any(addr => addr.Address.ToString() == ipAddress));

                if (networkInterface != null)
                {
                    return BitConverter.ToString(networkInterface.GetPhysicalAddress().GetAddressBytes());
                }
            }
            catch
            {
                // Ignore errors
            }

            return "N/A";
        }

        private async Task<NetworkDevice?> PingAndDiscoverDeviceAsync(string ipAddress)
        {
            try
            {
                // Try multiple ping attempts for better discovery
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(ipAddress, 500); // Increased timeout

                if (reply.Status == IPStatus.Success)
                {
                    var device = new NetworkDevice
                    {
                        IPAddress = ipAddress,
                        IsOnline = true,
                        MacAddress = GetMacAddress(ipAddress)
                    };

                    // Try to resolve hostname with timeout
                    try
                    {
                        var hostTask = Dns.GetHostEntryAsync(ipAddress);
                        if (await Task.WhenAny(hostTask, Task.Delay(1000)) == hostTask)
                        {
                            var hostEntry = await hostTask;
                            device.DeviceName = hostEntry.HostName;
                        }
                        else
                        {
                            device.DeviceName = $"Device-{ipAddress.Split('.').Last()}";
                        }
                    }
                    catch
                    {
                        device.DeviceName = $"Device-{ipAddress.Split('.').Last()}";
                    }

                    return device;
                }
                else
                {
                    // Even if ping fails, try ARP table lookup (some devices block ICMP)
                    var macAddr = GetMacAddress(ipAddress);
                    if (!string.IsNullOrEmpty(macAddr) && macAddr != "N/A")
                    {
                        var device = new NetworkDevice
                        {
                            IPAddress = ipAddress,
                            IsOnline = true,
                            MacAddress = macAddr,
                            DeviceName = $"Device-{ipAddress.Split('.').Last()}"
                        };
                        
                        // Try hostname lookup
                        try
                        {
                            var hostEntry = await Dns.GetHostEntryAsync(ipAddress);
                            device.DeviceName = hostEntry.HostName;
                        }
                        catch { }
                        
                        return device;
                    }
                }
            }
            catch
            {
                // Try ARP table as fallback
                var macAddr = GetMacAddress(ipAddress);
                if (!string.IsNullOrEmpty(macAddr) && macAddr != "N/A")
                {
                    return new NetworkDevice
                    {
                        IPAddress = ipAddress,
                        IsOnline = true,
                        MacAddress = macAddr,
                        DeviceName = $"Device-{ipAddress.Split('.').Last()}"
                    };
                }
            }

            return null;
        }

        private IPAddress? GetLocalIPAddress()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                return host.AddressList
                    .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork 
                                       && !IPAddress.IsLoopback(ip));
            }
            catch
            {
                return null;
            }
        }

        private List<string> GetSubnetRange(IPAddress localIP)
        {
            var ipParts = localIP.ToString().Split('.');
            var subnet = $"{ipParts[0]}.{ipParts[1]}.{ipParts[2]}";
            
            var ipList = new List<string>();
            
            // Scan common range (1-254)
            for (int i = 1; i <= 254; i++)
            {
                var ip = $"{subnet}.{i}";
                if (ip != localIP.ToString()) // Skip local IP
                {
                    ipList.Add(ip);
                }
            }
            
            return ipList;
        }

        private string GetMacAddress(string ipAddress)
        {
            try
            {
                // Try to get MAC from ARP table
                var macAddr = GetMacFromArpTable(ipAddress);
                if (!string.IsNullOrEmpty(macAddr))
                {
                    return macAddr;
                }

                // If local IP, get from network interfaces
                var localIP = GetLocalIPAddress();
                if (localIP?.ToString() == ipAddress)
                {
                    var networkInterface = NetworkInterface.GetAllNetworkInterfaces()
                        .FirstOrDefault(ni => ni.OperationalStatus == OperationalStatus.Up
                                           && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback
                                           && ni.GetIPProperties().UnicastAddresses
                                               .Any(addr => addr.Address.Equals(localIP)));

                    if (networkInterface != null)
                    {
                        return BitConverter.ToString(networkInterface.GetPhysicalAddress().GetAddressBytes());
                    }
                }
            }
            catch
            {
                // Ignore errors
            }

            return "N/A";
        }

        private string GetMacFromArpTable(string ipAddress)
        {
            try
            {
                // First, try to ping the device to populate ARP cache
                using (var ping = new Ping())
                {
                    try { ping.Send(ipAddress, 100); } catch { }
                }

                var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "arp",
                        Arguments = "-a",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                // Parse ARP output - look for the specific IP
                var lines = output.Split('\n');
                foreach (var line in lines)
                {
                    if (line.Contains(ipAddress) && !line.Contains("incomplete"))
                    {
                        var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        // Find MAC address pattern (xx-xx-xx-xx-xx-xx)
                        foreach (var part in parts)
                        {
                            if (part.Contains("-") && part.Length >= 17)
                            {
                                return part.Replace('-', ':').ToUpperInvariant();
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore errors
            }

            return string.Empty;
        }

        public async Task<List<NetworkDevice>> DiscoverDevicesAdvanced()
        {
            var devices = new List<NetworkDevice>();
            var discoveredIPs = new HashSet<string>();

            // Method 1: Standard network scan
            var standardDevices = await DiscoverDevicesAsync();
            foreach (var device in standardDevices)
            {
                if (discoveredIPs.Add(device.IPAddress))
                {
                    devices.Add(device);
                }
            }

            // Method 2: Parse ARP cache for all devices
            try
            {
                var arpDevices = GetDevicesFromArpCache();
                foreach (var device in arpDevices)
                {
                    if (discoveredIPs.Add(device.IPAddress))
                    {
                        devices.Add(device);
                    }
                }
            }
            catch { }

            // Method 3: Check DHCP leases (requires admin)
            try
            {
                var dhcpDevices = await GetDHCPLeases();
                foreach (var device in dhcpDevices)
                {
                    if (discoveredIPs.Add(device.IPAddress))
                    {
                        devices.Add(device);
                    }
                }
            }
            catch { }

            return devices;
        }

        private List<NetworkDevice> GetDevicesFromArpCache()
        {
            var devices = new List<NetworkDevice>();

            try
            {
                var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "arp",
                        Arguments = "-a",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                var lines = output.Split('\n');
                foreach (var line in lines)
                {
                    // Look for lines with IP addresses and MAC addresses
                    var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    
                    if (parts.Length >= 2)
                    {
                        string? ipAddress = null;
                        string? macAddress = null;

                        foreach (var part in parts)
                        {
                            // Check if it's an IP address
                            if (IPAddress.TryParse(part, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork)
                            {
                                ipAddress = part;
                            }
                            // Check if it's a MAC address
                            else if (part.Contains("-") && part.Length >= 17)
                            {
                                macAddress = part.Replace('-', ':').ToUpperInvariant();
                            }
                        }

                        if (ipAddress != null && macAddress != null && !macAddress.StartsWith("FF:FF"))
                        {
                            var device = new NetworkDevice
                            {
                                IPAddress = ipAddress,
                                MacAddress = macAddress,
                                IsOnline = true,
                                DeviceName = $"Device-{ipAddress.Split('.').Last()}"
                            };

                            // Try to get hostname
                            try
                            {
                                var hostEntry = Dns.GetHostEntry(ipAddress);
                                device.DeviceName = hostEntry.HostName;
                            }
                            catch { }

                            devices.Add(device);
                        }
                    }
                }
            }
            catch { }

            return devices;
        }

        private async Task<List<NetworkDevice>> GetDHCPLeases()
        {
            var devices = new List<NetworkDevice>();
            // This would require parsing DHCP server logs or using netsh
            // Simplified implementation
            await Task.CompletedTask;
            return devices;
        }

        public async Task<List<string>> ScanNetworkPortsAsync(string ipAddress, int[] ports)
        {
            var openPorts = new List<string>();

            foreach (var port in ports)
            {
                try
                {
                    using var client = new TcpClient();
                    var connectTask = client.ConnectAsync(ipAddress, port);
                    
                    if (await Task.WhenAny(connectTask, Task.Delay(500)) == connectTask)
                    {
                        if (client.Connected)
                        {
                            openPorts.Add($"Port {port} is open");
                        }
                    }
                }
                catch
                {
                    // Port is closed or unreachable
                }
            }

            return openPorts;
        }
    }
}
