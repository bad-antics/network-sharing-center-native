# Network Sharing Center - Build Guide

## Build Instructions

### Prerequisites

- Visual Studio 2022 or later (with .NET desktop development workload)
- .NET 8.0 SDK or later
- Windows 10/11
- Administrator privileges (for network share management)

### Quick Build

```powershell
# Navigate to project directory
cd network-sharing-center-native

# Restore dependencies
dotnet restore

# Build debug version
dotnet build

# Build release version
dotnet build -c Release

# Run the application
dotnet run
```

### Visual Studio Build

1. Open `NetworkSharingCenter.csproj` in Visual Studio 2022
2. Select Release configuration
3. Build → Build Solution (Ctrl+Shift+B)
4. The executable will be in `bin\Release\net8.0-windows\NetworkSharingCenter.exe`

### Publishing a Standalone Executable

To create a single-file executable that doesn't require .NET to be installed:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

The output will be in `bin\Release\net8.0-windows\win-x64\publish\`

### NuGet Packages

The project uses the following packages:
- `System.Management` (v8.0.0) - For WMI access to manage Windows shares
- `System.ServiceModel.Syndication` (v8.0.0) - For network services

These are automatically restored during build.

## Running the Application

### As Administrator

Network share management requires administrator privileges:

```powershell
# Run as administrator
Start-Process "bin\Release\net8.0-windows\NetworkSharingCenter.exe" -Verb RunAs
```

Or right-click the executable and select "Run as Administrator"

### First Launch

1. The application will display your local IP address
2. Click "SCAN NETWORK" to discover devices
3. Use "SHARE FOLDER" to create network shares (requires admin)
4. Use "START SERVER" to enable the file sharing server

## Debugging

### Enable Debug Output

The application logs to the Activity Log panel. For more detailed debugging:

1. Build in Debug configuration
2. Run from Visual Studio (F5)
3. Check the Output window for additional diagnostics

### Common Issues

**Build Error: "System.Management not found"**
```powershell
dotnet restore --force
```

**Runtime Error: "Access Denied"**
- Run as Administrator
- Check Windows User Account Control (UAC) settings

**Network Discovery Finds No Devices**
- Windows Firewall may be blocking ICMP
- Run: `netsh advfirewall firewall add rule name="ICMP Allow" protocol=icmpv4:8,any dir=in action=allow`

## Performance Optimization

### Release Build Optimizations

The Release build includes:
- Code optimization
- Debug symbol removal
- Assembly trimming (if publishing self-contained)

### Network Scan Performance

Network scanning can be CPU-intensive. The default implementation:
- Scans 254 IP addresses in the local subnet
- Uses 100ms timeout per ping
- Runs ping operations in parallel

To modify scan range, edit `NetworkDiscoveryService.cs`:

```csharp
// Change scan range (default 1-254)
for (int i = 1; i <= 254; i++)
{
    // ...
}
```

## Deployment

### Installer Creation (Optional)

You can create an installer using:
- WiX Toolset
- Inno Setup
- NSIS

### Portable Version

The application is portable by default. Simply copy the entire output folder.

## Testing

### Manual Testing Checklist

- [ ] Network scan discovers local devices
- [ ] Can create a network share (as admin)
- [ ] Share appears in Windows Explorer
- [ ] Can remove a network share
- [ ] Server starts on port 8080
- [ ] Server responds to PING command
- [ ] Server stops cleanly
- [ ] Activity log records all operations

### Network Testing

Test the server from another machine:

```powershell
# Test connection
Test-NetConnection -ComputerName <IP> -Port 8080

# Test protocol (using telnet or custom client)
telnet <IP> 8080
PING
# Should respond: PONG
```

## Build Output

After a successful build, you'll have:

```
bin/Release/net8.0-windows/
├── NetworkSharingCenter.exe
├── NetworkSharingCenter.dll
├── NetworkSharingCenter.pdb (debug symbols)
├── System.Management.dll
└── [other dependencies]
```

## Version Information

Update version in `NetworkSharingCenter.csproj`:

```xml
<PropertyGroup>
    <Version>1.0.0</Version>
</PropertyGroup>
```

## Clean Build

To perform a clean build:

```powershell
dotnet clean
dotnet build -c Release
```

Or delete `bin/` and `obj/` directories manually.
