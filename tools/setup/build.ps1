# Packs published files (dotnet publish plus both taskbar helpers) into one setup program. Needs NSIS 3.
#   tools\setup\build.ps1 -Package publish -Output dist
param([Parameter(Mandatory)][string]$Package, [Parameter(Mandatory)][string]$Output, [switch]$Probe,
      [string]$MakeNsis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$package = (Resolve-Path $Package).Path
foreach ($file in 'IDX-Menu.exe', 'IdxMenu.TaskbarTap.dll', 'Assets\idx.ico', 'de\IdxMenu.Core.resources.dll') {
    if (-not (Test-Path "$package\$file")) { throw "The package lacks $file." }
}
$version = ([xml](Get-Content "$root\Directory.Build.props" -Raw)).Project.PropertyGroup.Version
$output = (New-Item -ItemType Directory -Force $Output).FullName

# The picture at the left of the first and last page, drawn for 200 % scaling.
Add-Type -AssemblyName System.Drawing
$image = Join-Path ([IO.Path]::GetTempPath()) "shimsho-setup-$PID.bmp"
$bitmap = New-Object Drawing.Bitmap 328, 628, ([Drawing.Imaging.PixelFormat]::Format24bppRgb)
$logo = [Drawing.Image]::FromFile("$root\src\IdxMenu.App\Assets\idx.png")
$g = [Drawing.Graphics]::FromImage($bitmap)
$g.Clear([Drawing.Color]::FromArgb(0x1b, 0x1b, 0x1f))
$g.InterpolationMode = 'HighQualityBicubic'
$g.DrawImage($logo, 64, 200, 200, 200)
$g.Dispose(); $logo.Dispose()
$bitmap.Save($image, [Drawing.Imaging.ImageFormat]::Bmp); $bitmap.Dispose()

$name = if ($Probe) { "Shimsho-Shell-Setup-$version-Probe.exe" } else { "Shimsho-Shell-Setup-$version.exe" }
$options = @('/V2', '/WX', "/DPACKAGE=$package", "/DVERSION=$version", "/DIMAGE=$image", "/DOUTFILE=$output\$name")
if ($Probe) { $options += '/DPROBE' }
try { & $MakeNsis @options "$PSScriptRoot\setup.nsi"; if ($LASTEXITCODE) { throw 'makensis' } }
finally { Remove-Item $image -ErrorAction SilentlyContinue }
Get-Item "$output\$name" | Select-Object FullName, Length
