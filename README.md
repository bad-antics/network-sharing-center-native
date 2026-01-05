# Network Sharing Center

A native Windows desktop application for managing home network file sharing and device discovery.

## Features

- **Network Discovery**: Automatically scan and discover all devices on your local network
- **File Sharing**: Create and manage Windows network shares with a simple interface
- **Built-in Server**: Run a lightweight file sharing server on any port
- **Device Information**: View IP addresses, MAC addresses, and hostnames of network devices
- **Real-time Monitoring**: Activity log showing all network operations
- **Hacker-Themed UI**: Dark green terminal-style interface

## Screenshots

The application provides:
- Network device scanning with IP and MAC address detection
- Share management interface for creating and removing network shares
- Built-in file sharing server for custom file transfer protocols
- Activity logging for all operations

## Requirements

- Windows 10/11
- .NET 8.0 Runtime
- Administrator privileges (for creating network shares)

## Installation

### Option 1: Build from Source

1. Clone the repository
2. Open the project in Visual Studio 2022 or later
3. Restore NuGet packages
4. Build the solution

```powershell
cd network-sharing-center-native
dotnet restore
dotnet build
```

### Option 2: Run Pre-built Binary

Download the latest release from the releases page and run `NetworkSharingCenter.exe`.

## Usage

### Scanning the Network

1. Click **SCAN NETWORK** to discover all devices on your local network
2. The app will ping all IP addresses in your subnet and display online devices
3. Hostnames, IP addresses, and MAC addresses are automatically detected

### Sharing Folders

1. Click **SHARE FOLDER** to open a folder selection dialog
2. Select the folder you want to share
3. The folder will be shared using Windows SMB protocol
4. Other devices can access it via `\\YourComputerName\ShareName`

**Note**: You need administrator privileges to create network shares.

### Starting the File Sharing Server

1. Click **START SERVER** to start the built-in file sharing server
2. The server listens on port 8080 by default
3. Other instances of the app can connect to transfer files
4. Click **STOP SERVER** when done

### Managing Shares

- View all active shares in the **SHARED RESOURCES** panel
- Select a share and click **Remove Share** to stop sharing
- The app shows existing Windows shares on startup

## Network Protocol

The built-in server supports a simple text-based protocol:

- `LIST` - List all shared resources
- `PING` - Test connection (responds with PONG)
- `GET filename` - Download a file (future implementation)
- `PUT filename` - Upload a file (future implementation)

## Security Considerations

⚠️ **Important Security Notes**:

1. This application requires administrator privileges to create network shares
2. Network shares are accessible to anyone on your local network
3. The built-in server uses unencrypted connections
4. This tool is designed for home networks - NOT for production use
5. Always use strong passwords and firewall rules

## Building

Build the application:

```powershell
dotnet build -c Release
```

The executable will be in `bin/Release/net8.0-windows/`.

## Architecture

### Services

- **NetworkDiscoveryService**: Scans the network using ICMP ping and ARP
- **FileSharingService**: Manages Windows shares via WMI and runs the TCP server

### Models

- **NetworkDevice**: Represents a discovered network device
- **SharedResource**: Represents a shared folder or resource

## Troubleshooting

### "Access Denied" when creating shares

Run the application as Administrator (Right-click → Run as Administrator)

### Network scan finds no devices

- Check Windows Firewall settings
- Ensure ICMP (ping) is enabled on your network
- Some devices may not respond to ping requests

### Server won't start

- Check if port 8080 is already in use
- Ensure Windows Firewall allows the application
- Try a different port (requires code modification)

## Future Enhancements

- [ ] File transfer implementation for GET/PUT commands
- [ ] Encryption for network communications
- [ ] User authentication for file sharing
- [ ] Custom port selection in UI
- [ ] Remote device control features
- [ ] Bandwidth monitoring
- [ ] Network speed tests between devices

## License

This project is part of the BlackFlag toolkit.

## Credits

Built with WPF and .NET 8.0

## Contributing

Contributions are welcome! Please submit pull requests or open issues for bugs and feature requests.
