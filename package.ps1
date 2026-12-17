param(
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')][string]$Version='v0.3.0',
    [string]$Msi,
    [string]$NativeClient,
    [string]$TestPattern,
    [string]$Destination=(Join-Path $PSScriptRoot 'dist')
)
$ErrorActionPreference='Stop'
$notes=Join-Path $PSScriptRoot "releases\$Version\README.md"
if (!(Test-Path -LiteralPath $notes)) { throw 'Add release notes first.' }
$out=Join-Path $Destination $Version
if (Test-Path -LiteralPath $out) { throw 'Use a new version or a fresh destination.' }
$out=(New-Item -ItemType Directory -Path $out).FullName
$layout=Join-Path $out 'layout'
if (!$Msi) {
    $Msi=Join-Path $out 'Freefall-windows-x64.msi'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/walidboulanouar/freefall/releases/download/v0.3.0/Freefall-windows-x64.msi' -OutFile $Msi
}
$Msi=(Resolve-Path -LiteralPath $Msi).Path
if ((Get-FileHash -LiteralPath $Msi -Algorithm SHA256).Hash -ne '3d8e58fe9de50db96f83176f8855cac56ed002b3a0c885660820832f03c96da9') {
    throw 'Unexpected upstream v0.3.0 MSI checksum.'
}
$argsMsi='/a "{0}" TARGETDIR="{1}" /qn /norestart' -f $Msi,$layout
$p=Start-Process msiexec.exe -ArgumentList $argsMsi -Wait -PassThru -WindowStyle Hidden
if ($p.ExitCode) { throw "Windows Installer extraction failed ($($p.ExitCode))" }
$runtime=Join-Path $out 'Freefall-Windows'
Move-Item -LiteralPath (Join-Path $layout 'PFiles64\Freefall') -Destination $runtime
if (!$NativeClient) {
    & "$PSScriptRoot\native\build.ps1" -Destination $out
    $NativeClient = "$out\target\release\freefall-session.exe"
}
Copy-Item -LiteralPath $NativeClient -Destination "$runtime\bin\freefall-session.exe"
& "$PSScriptRoot\build.ps1" -Runtime $runtime
$testArgs = @('-v')
if ($TestPattern) { $testArgs += @('-k',$TestPattern) }
& "$runtime\brain\python\python.exe" -I -B -X utf8 "$PSScriptRoot\test_desktop.py" @testArgs
if ($LASTEXITCODE) { throw 'Offline tests failed.' }
Copy-Item -LiteralPath $notes -Destination "$runtime\README.txt"
Copy-Item -LiteralPath $notes -Destination "$out\README.md"
Copy-Item -LiteralPath "$PSScriptRoot\NOTICE.md" -Destination $runtime
Add-Type -AssemblyName System.IO.Compression.FileSystem
$file="Freefall-Windows-x64-$Version.zip"
$zip=Join-Path $out $file
[IO.Compression.ZipFile]::CreateFromDirectory($runtime,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $file" | Set-Content -LiteralPath "$out\SHA256SUMS" -Encoding ascii
Write-Output $zip
