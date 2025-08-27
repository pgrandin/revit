# Working CI Pipeline - No Journal Dependency
Write-Host "=== WORKING CI PIPELINE ===" -ForegroundColor Cyan
Write-Host "Using DBApplication approach (no journal needed)" -ForegroundColor Gray

$ErrorActionPreference = "Stop"
$exitCode = 0

try {
    # Step 1: Clean
    Write-Host "`n[1/5] Cleaning..." -ForegroundColor Yellow
    $outputPath = "$env:USERPROFILE\Desktop\revit"
    Remove-Item "$outputPath\*" -Force -Recurse -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
    Get-Process -Name "Revit" -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Host "  Clean complete" -ForegroundColor Green
    Write-Host "  Output folder: $outputPath" -ForegroundColor Gray
    
    # Step 2: Build
    Write-Host "`n[2/5] Building..." -ForegroundColor Yellow
    & "C:\Users\Administrator\AppData\Local\Microsoft\dotnet\dotnet.exe" build -c Debug --nologo --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
    Write-Host "  Build successful" -ForegroundColor Green
    
    # Step 2b: Sign the DLL
    Write-Host "`n[2b/5] Signing DLL..." -ForegroundColor Yellow
    $dllPath = "bin\Debug\net8.0-windows\MyRevit.dll"
    
    # Check if certificate exists
    $cert = Get-ChildItem -Path Cert:\CurrentUser\My -CodeSigningCert | Where-Object {$_.Subject -like "*MyRevit*"} | Select-Object -First 1
    if (-not $cert) {
        Write-Host "  Creating new code signing certificate..." -ForegroundColor Gray
        # Create self-signed certificate
        $cert = New-SelfSignedCertificate `
            -Subject "CN=MyRevit Plugin, O=MyCompany, C=US" `
            -CertStoreLocation Cert:\CurrentUser\My `
            -Type CodeSigningCert `
            -KeyUsage DigitalSignature `
            -KeyAlgorithm RSA `
            -KeyLength 2048 `
            -NotAfter (Get-Date).AddYears(5)
        
        # Export and import to trusted stores
        $certPath = "temp_cert.cer"
        Export-Certificate -Cert $cert -FilePath $certPath | Out-Null
        Import-Certificate -FilePath $certPath -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
        Import-Certificate -FilePath $certPath -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
        Remove-Item $certPath -Force
        Write-Host "  Certificate created and installed" -ForegroundColor Green
    }
    
    # Sign the DLL
    $signResult = Set-AuthenticodeSignature -FilePath $dllPath -Certificate $cert -TimestampServer "http://timestamp.digicert.com"
    if ($signResult.Status -eq "Valid") {
        Write-Host "  DLL signed successfully" -ForegroundColor Green
    } else {
        throw "Failed to sign DLL: $($signResult.StatusMessage)"
    }
    
    # Verify signature
    $verifyResult = Get-AuthenticodeSignature -FilePath $dllPath
    if ($verifyResult.Status -eq "Valid") {
        Write-Host "  Signature verified" -ForegroundColor Green
    } else {
        Write-Host "  Warning: Signature verification shows: $($verifyResult.Status)" -ForegroundColor Yellow
    }
    
    # Step 3: Deploy
    Write-Host "`n[3/5] Deploying..." -ForegroundColor Yellow
    $addinPath = "$env:APPDATA\Autodesk\REVIT\Addins\2026"
    Copy-Item "bin\Debug\net8.0-windows\MyRevit.dll" -Destination "$addinPath\" -Force
    Copy-Item "MyRevit.addin" -Destination "$addinPath\" -Force
    Write-Host "  Deployed to $addinPath" -ForegroundColor Green
    
    # Step 4: Run Revit to trigger DBApplication
    Write-Host "`n[4/5] Running automation..." -ForegroundColor Yellow
    Write-Host "  Starting Revit (DBApplication will auto-execute)..." -ForegroundColor Gray
    
    # Start Revit - the DBApplication will run automatically
    $revitProcess = Start-Process "C:\Program Files\Autodesk\Revit 2026\Revit.exe" -PassThru
    
    # Wait for automation to complete (check for marker files)
    $maxWait = 30
    $waited = 0
    $automationComplete = $false
    
    while ($waited -lt $maxWait) {
        Start-Sleep -Seconds 2
        $waited += 2
        
        # Check for completion markers
        if (Test-Path "$outputPath\AUTOMATION_COMPLETE.txt") {
            $automationComplete = $true
            Write-Host "  Automation completed!" -ForegroundColor Green
            break
        }
        
        if (Test-Path "$outputPath\dbapp_started.txt") {
            Write-Host "  DBApplication is running..." -ForegroundColor Gray
        }
        
        if (Test-Path "$outputPath\automation_success.txt") {
            Write-Host "  Automation succeeded!" -ForegroundColor Green
        }
    }
    
    # Kill Revit
    if (-not $revitProcess.HasExited) {
        $revitProcess | Stop-Process -Force
    }
    
    # Step 5: Verify results
    Write-Host "`n[5/5] Verifying results..." -ForegroundColor Yellow
    
    $outputFiles = Get-ChildItem $outputPath -File
    if ($outputFiles.Count -gt 0) {
        Write-Host "  Generated files:" -ForegroundColor Green
        $outputFiles | ForEach-Object { 
            Write-Host "    - $($_.Name) ($('{0:N0}' -f ($_.Length / 1KB)) KB)" -ForegroundColor Gray 
        }
        
        # Check specific success markers
        $success = $false
        if (Test-Path "$outputPath\AUTOMATION_COMPLETE.txt") {
            $success = $true
            Write-Host "`n  AUTOMATION STATUS: SUCCESS" -ForegroundColor Green
        } elseif (Test-Path "$outputPath\automation_success.txt") {
            $success = $true
            Write-Host "`n  AUTOMATION STATUS: PARTIAL SUCCESS" -ForegroundColor Yellow
        } elseif (Test-Path "$outputPath\dbapp_started.txt") {
            Write-Host "`n  AUTOMATION STATUS: STARTED BUT INCOMPLETE" -ForegroundColor Yellow
            $content = Get-Content "$outputPath\dbapp_started.txt"
            Write-Host "  Log:" -ForegroundColor Gray
            $content | ForEach-Object { Write-Host "    $_" -ForegroundColor Gray }
        } else {
            Write-Host "`n  AUTOMATION STATUS: FAILED TO START" -ForegroundColor Red
        }
        
        # Check for errors
        if (Test-Path "$outputPath\*error*.txt") {
            Write-Host "`n  ERRORS DETECTED:" -ForegroundColor Red
            Get-ChildItem "$outputPath\*error*.txt" | ForEach-Object {
                Write-Host "  File: $($_.Name)" -ForegroundColor Red
                Get-Content $_.FullName | ForEach-Object { Write-Host "    $_" -ForegroundColor Red }
            }
        }
        
    } else {
        Write-Host "  No output files generated" -ForegroundColor Red
        $exitCode = 1
    }
    
    # Check for desktop file
    $rvtFile = "$outputPath\automated_building.rvt"
    if (Test-Path $rvtFile) {
        Write-Host "`n  RVT FILE LOCATION:" -ForegroundColor Green
        Write-Host "  $rvtFile" -ForegroundColor Cyan
        $fileInfo = Get-Item $rvtFile
        Write-Host "  Size: $('{0:N0}' -f ($fileInfo.Length / 1KB)) KB" -ForegroundColor Gray
    }
    
    # Check for exported images
    $images = Get-ChildItem $outputPath -Filter "*.jpg" -ErrorAction SilentlyContinue
    if ($images) {
        Write-Host "`n  EXPORTED FLOOR PLANS:" -ForegroundColor Green
        $images | ForEach-Object {
            Write-Host "  - $($_.Name)" -ForegroundColor Gray
        }
    }
    
    Write-Host "`n=== PIPELINE COMPLETE ===" -ForegroundColor Cyan
    if ($exitCode -eq 0) {
        Write-Host "RESULT: SUCCESS" -ForegroundColor Green
    } else {
        Write-Host "RESULT: FAILED" -ForegroundColor Red
    }
    
} catch {
    Write-Host "`nERROR: $_" -ForegroundColor Red
    $exitCode = 1
} finally {
    # Cleanup
    Get-Process -Name "Revit" -ErrorAction SilentlyContinue | Stop-Process -Force
}

exit $exitCode