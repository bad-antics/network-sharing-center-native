using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetworkSharingCenter.Models;

namespace NetworkSharingCenter.Services
{
    public class FileSharingService
    {
        private TcpListener? _listener;
        private CancellationTokenSource? _cancellationTokenSource;
        private bool _isRunning = false;

        public async Task<List<SharedResource>> GetExistingShares()
        {
            var shares = new List<SharedResource>();

            try
            {
                // Query WMI for shared folders
                using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Share");
                var collection = searcher.Get();

                foreach (ManagementObject share in collection)
                {
                    var shareName = share["Name"]?.ToString() ?? string.Empty;
                    var sharePath = share["Path"]?.ToString() ?? string.Empty;
                    var shareType = share["Type"]?.ToString() ?? string.Empty;

                    // Skip administrative shares
                    if (shareName.EndsWith("$"))
                        continue;

                    shares.Add(new SharedResource
                    {
                        Name = shareName,
                        Type = GetShareType(shareType),
                        Path = sharePath,
                        IsActive = true
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting shares: {ex.Message}");
            }

            return shares;
        }

        public bool ShareFolder(string folderPath, string shareName)
        {
            try
            {
                if (!Directory.Exists(folderPath))
                {
                    throw new DirectoryNotFoundException($"Folder not found: {folderPath}");
                }

                // Create share using WMI
                using var shareClass = new ManagementClass("Win32_Share");
                var inParams = shareClass.GetMethodParameters("Create");
                inParams["Path"] = folderPath;
                inParams["Name"] = shareName;
                inParams["Type"] = 0; // Disk drive
                inParams["Description"] = $"Shared by Network Sharing Center";
                inParams["MaximumAllowed"] = null; // No limit

                var outParams = shareClass.InvokeMethod("Create", inParams, null);
                var returnValue = Convert.ToUInt32(outParams["ReturnValue"]);

                return returnValue == 0; // 0 = Success
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sharing folder: {ex.Message}");
                return false;
            }
        }

        public bool RemoveShare(string shareName)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher($"SELECT * FROM Win32_Share WHERE Name = '{shareName}'");
                var collection = searcher.Get();

                foreach (ManagementObject share in collection)
                {
                    var result = share.InvokeMethod("Delete", null);
                    var returnValue = Convert.ToUInt32(result);
                    return returnValue == 0;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error removing share: {ex.Message}");
            }

            return false;
        }

        public async Task StartServerAsync(int port)
        {
            if (_isRunning)
            {
                throw new InvalidOperationException("Server is already running");
            }

            _cancellationTokenSource = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            _isRunning = true;

            // Start accepting connections in background
            _ = Task.Run(async () => await AcceptClientsAsync(_cancellationTokenSource.Token));

            await Task.CompletedTask;
        }

        public void StopServer()
        {
            if (!_isRunning)
            {
                return;
            }

            _cancellationTokenSource?.Cancel();
            _listener?.Stop();
            _isRunning = false;
        }

        private async Task AcceptClientsAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested && _listener != null)
                {
                    try
                    {
                        var client = await _listener.AcceptTcpClientAsync();
                        _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        if (!cancellationToken.IsCancellationRequested)
                        {
                            Console.WriteLine($"Error accepting client: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Server error: {ex.Message}");
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
        {
            try
            {
                using (client)
                using (var stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                using (var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
                {
                    // Read request
                    var request = await reader.ReadLineAsync();
                    
                    if (string.IsNullOrEmpty(request))
                        return;

                    // Simple protocol: LIST, GET filename, PUT filename
                    var parts = request.Split(' ');
                    var command = parts[0].ToUpperInvariant();

                    switch (command)
                    {
                        case "LIST":
                            await HandleListCommand(writer);
                            break;
                        case "GET":
                            if (parts.Length > 1)
                            {
                                await HandleGetCommand(parts[1], stream, writer);
                            }
                            break;
                        case "PUT":
                            if (parts.Length > 1)
                            {
                                await HandlePutCommand(parts[1], stream, reader);
                            }
                            break;
                        case "PING":
                            await writer.WriteLineAsync("PONG");
                            break;
                        default:
                            await writer.WriteLineAsync("ERROR: Unknown command");
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling client: {ex.Message}");
            }
        }

        private async Task HandleListCommand(StreamWriter writer)
        {
            try
            {
                var shares = await GetExistingShares();
                await writer.WriteLineAsync($"OK {shares.Count}");
                
                foreach (var share in shares)
                {
                    await writer.WriteLineAsync($"{share.Name}|{share.Type}|{share.Path}");
                }
            }
            catch (Exception ex)
            {
                await writer.WriteLineAsync($"ERROR: {ex.Message}");
            }
        }

        private async Task HandleGetCommand(string filename, NetworkStream stream, StreamWriter writer)
        {
            try
            {
                // This is a simplified implementation
                // In production, you'd want to validate paths and implement proper security
                await writer.WriteLineAsync($"ERROR: GET command not fully implemented");
            }
            catch (Exception ex)
            {
                await writer.WriteLineAsync($"ERROR: {ex.Message}");
            }
        }

        private async Task HandlePutCommand(string filename, NetworkStream stream, StreamReader reader)
        {
            try
            {
                // This is a simplified implementation
                // In production, you'd want to validate paths and implement proper security
                Console.WriteLine($"PUT command received for {filename} (not fully implemented)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in PUT: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        private string GetShareType(string typeCode)
        {
            return typeCode switch
            {
                "0" => "Disk Drive",
                "1" => "Print Queue",
                "2" => "Device",
                "3" => "IPC",
                _ => "Unknown"
            };
        }

        public async Task<bool> TestConnection(string ipAddress, int port)
        {
            try
            {
                using var client = new TcpClient();
                await client.ConnectAsync(ipAddress, port);
                
                if (client.Connected)
                {
                    using var stream = client.GetStream();
                    using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                    using var reader = new StreamReader(stream, Encoding.UTF8);

                    await writer.WriteLineAsync("PING");
                    var response = await reader.ReadLineAsync();
                    
                    return response == "PONG";
                }
            }
            catch
            {
                // Connection failed
            }

            return false;
        }
    }
}
