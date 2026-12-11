# Windows Pagefile Manager

A small Windows Forms utility for configuring the Windows paging file:

- enable Windows-managed paging-file settings (recommended);
- or set the initial and maximum `pagefile.sys` size on a local fixed drive.

The app requests administrator approval through UAC and applies settings using Windows CIM. Restart Windows for changes to take effect. Existing paging-file settings on other drives are not removed in manual mode.

Windows manages paging memory itself; this app does not move individual application objects out of RAM. Heavy paging to an HDD can make the system significantly slower.

## Download

Download the latest Windows x64 package from [GitHub Releases](https://github.com/gryaznayashmara/windows-pagefile-manager/releases/latest).

The package requires the **.NET 8 Desktop Runtime**.

## Build

On Windows with the .NET 8 SDK:

```powershell
dotnet build PagefileManager.csproj -c Release
```

To publish a Windows x64 build:

```powershell
dotnet publish PagefileManager.csproj -c Release -r win-x64 --self-contained false -o publish
```
