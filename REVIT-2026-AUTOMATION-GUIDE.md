# Revit 2026 Automated Build Guide

## Prerequisites
- Windows VM/machine with Revit 2026 installed
- .NET 8.0 SDK
- PowerShell 5.0+
- Administrator access for certificate installation

## Migration from Revit 2023 to 2026

### Project File Changes
```xml
<!-- Old (.NET Framework 4.8) -->
<TargetFrameworkVersion>v4.8</TargetFrameworkVersion>

<!-- New (.NET 8.0) -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <UseWindowsForms>true</UseWindowsForms>
    <LangVersion>latest</LangVersion>
    <PlatformTarget>x64</PlatformTarget>
    <OutputType>Library</OutputType>
  </PropertyGroup>
```

### Package References
```xml
<ItemGroup>
  <PackageReference Include="Revit_All_Main_Versions_API_x64" Version="2026.0.0" />
</ItemGroup>
```

### Add-in Manifest Location
- Deploy to: `%APPDATA%\Autodesk\REVIT\Addins\2026\`

## Automation Approach

### DBApplication Method (Recommended)
Use `IExternalDBApplication` instead of journal playback:

```csharp
public class AutomationDBApp : IExternalDBApplication
{
    public ExternalDBApplicationResult OnStartup(ControlledApplication app)
    {
        app.ApplicationInitialized += OnApplicationInitialized;
        app.DocumentOpened += OnDocumentOpened;
        return ExternalDBApplicationResult.Succeeded;
    }
}
```

### Add-in Manifest Entry
```xml
<AddIn Type="DBApplication">
    <Name>AutomationDBApp</Name>
    <Assembly>MyRevit.dll</Assembly>
    <ClientId>deadbeef-dead-beef-dead-beefdeadbeef</ClientId>
    <FullClassName>MyRevit.AutomationDBApp</FullClassName>
    <VendorId>ADSK</VendorId>
</AddIn>
```

## Code Signing

### Create Self-Signed Certificate
```powershell
$cert = New-SelfSignedCertificate `
    -Subject "CN=MyRevit Plugin, O=MyCompany, C=US" `
    -CertStoreLocation Cert:\CurrentUser\My `
    -Type CodeSigningCert `
    -KeyUsage DigitalSignature `
    -KeyAlgorithm RSA `
    -KeyLength 2048 `
    -NotAfter (Get-Date).AddYears(5)
```

### Install Certificate to Trusted Stores
```powershell
$certPath = "temp_cert.cer"
Export-Certificate -Cert $cert -FilePath $certPath | Out-Null
Import-Certificate -FilePath $certPath -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
Import-Certificate -FilePath $certPath -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
Remove-Item $certPath -Force
```

### Sign DLL
```powershell
Set-AuthenticodeSignature -FilePath "MyRevit.dll" -Certificate $cert -TimestampServer "http://timestamp.digicert.com"
```

## CI Pipeline Script

### Full Pipeline Structure
```powershell
# working-ci-pipeline.ps1
$ErrorActionPreference = "Stop"
$outputPath = "$env:USERPROFILE\Desktop\revit"

# 1. Clean
Remove-Item "$outputPath\*" -Force -Recurse -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
Get-Process -Name "Revit" -ErrorAction SilentlyContinue | Stop-Process -Force

# 2. Build
& dotnet build -c Debug

# 3. Sign
$cert = Get-ChildItem -Path Cert:\CurrentUser\My -CodeSigningCert | 
    Where-Object {$_.Subject -like "*MyRevit*"} | Select-Object -First 1
Set-AuthenticodeSignature -FilePath "bin\Debug\net8.0-windows\MyRevit.dll" -Certificate $cert

# 4. Deploy
$addinPath = "$env:APPDATA\Autodesk\REVIT\Addins\2026"
Copy-Item "bin\Debug\net8.0-windows\MyRevit.dll" -Destination "$addinPath\" -Force
Copy-Item "MyRevit.addin" -Destination "$addinPath\" -Force

# 5. Run
$revitProcess = Start-Process "C:\Program Files\Autodesk\Revit 2026\Revit.exe" -PassThru

# 6. Monitor
$maxWait = 30
$waited = 0
while ($waited -lt $maxWait) {
    Start-Sleep -Seconds 2
    $waited += 2
    if (Test-Path "$outputPath\AUTOMATION_COMPLETE.txt") {
        break
    }
}

# 7. Kill
if (-not $revitProcess.HasExited) {
    $revitProcess | Stop-Process -Force
}
```

## Output Organization

### Desktop Output Folder
All generated files saved to: `%USERPROFILE%\Desktop\revit\`
- `automated_building.rvt` - Generated Revit project
- `FloorPlan*.jpg` - Exported floor plan images
- `*.txt` - Log files and status markers

### Status Markers
- `AUTOMATION_COMPLETE.txt` - Indicates successful completion
- `dbapp_started.txt` - DBApplication initialization log
- `walls_created.txt` - Geometry creation confirmation
- `export_success.txt` - Export operation confirmation

## Known Issues and Workarounds

### Issue: Journal Playback Not Working in Revit 2026
**Status:** Broken/Changed in Revit 2026
**Workaround:** Use DBApplication approach instead of journal files

### Issue: Security Dialog Blocks Automation
**Solution:** Sign DLL with certificate installed in TrustedPublisher and Root stores

### Issue: Document Creation Fails in DBApplication
**Solution:** Create document in ApplicationInitialized event:
```csharp
private void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
{
    Application app = sender as Application;
    Document doc = app.NewProjectDocument(UnitSystem.Imperial);
}
```

### Issue: Export Functions Require Transaction
**Solution:** Wrap all Revit API calls in transactions:
```csharp
using (Transaction trans = new Transaction(doc, "Export"))
{
    trans.Start();
    // Export operations
    trans.Commit();
}
```

### Issue: PowerShell Path Variables in Strings
**Solution:** Define path variable at script start:
```powershell
$outputPath = "$env:USERPROFILE\Desktop\revit"
# Use $outputPath throughout script
```

## Testing Commands

### Verify DLL Signature
```powershell
Get-AuthenticodeSignature "C:\Users\Administrator\AppData\Roaming\Autodesk\REVIT\Addins\2026\MyRevit.dll"
```

### Check Revit Journal for Errors
```powershell
$jpath = "$env:LOCALAPPDATA\Autodesk\Revit\Autodesk Revit 2026\Journals"
$latest = Get-ChildItem $jpath -Filter "*.txt" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Get-Content $latest.FullName | Select-String "error|Error|exception"
```

### List Output Files
```powershell
Get-ChildItem "$env:USERPROFILE\Desktop\revit" | Format-Table Name, Length, LastWriteTime
```

## Required Files

1. **MyRevit.csproj** - SDK-style project file targeting .NET 8.0
2. **MyRevit.addin** - Add-in manifest with DBApplication entry
3. **SimplifiedDBApp.cs** - DBApplication implementation
4. **working-ci-pipeline.ps1** - Automated CI/CD script

## Environment Variables
- `APPDATA` - Revit add-in deployment location
- `USERPROFILE` - Desktop output folder location
- `LOCALAPPDATA` - Revit journal location

## Success Criteria
- No manual intervention required
- No security dialogs
- RVT file generated
- Floor plans exported
- All files in Desktop\revit folder
- Exit code 0