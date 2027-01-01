<#
.SYNOPSIS
  Baut Deneb für den Raspberry Pi (linux-arm64, self-contained) und legt alles für install.sh in einen Ordner.

.DESCRIPTION
  Ergebnis (Standard: artifacts\deploy\deneb, nicht versioniert):
    app\                Host mit .NET-Laufzeit und Angular-Build (wwwroot)
    install.sh          Installation bzw. Update auf dem Pi
    deneb.service       systemd-Dienst
    99-deneb-backlight.rules  udev-Regel: Dienst darf die Display-Helligkeit ändern
    50-deneb-poweroff.rules   polkit-Regel: Dienst darf das Gerät herunterfahren
    deneb.env.example   Vorlage für /etc/deneb/deneb.env
    kiosk-install.sh    Kiosk am Display (einmalig, als Desktop-Benutzer mit sudo)
    deneb-kiosk.sh      Start von Chromium im Vollbild

  Danach auf den Pi kopieren und installieren (Benutzer und Name des Pi anpassen):
    scp -r artifacts\deploy\deneb <benutzer>@<pi>:~/
    ssh -t <benutzer>@<pi> "sudo bash ~/deneb/install.sh"
    ssh -t <benutzer>@<pi> "sudo bash ~/deneb/kiosk-install.sh"   (nur beim ersten Mal)

.PARAMETER Output
  Zielordner; wird vorher geleert.

.PARAMETER SkipFrontend
  Angular nicht neu bauen, sondern das vorhandene src\Deneb.Host\wwwroot verwenden.
#>
param(
  [string] $Output = (Join-Path $PSScriptRoot '..\artifacts\deploy\deneb'),
  [switch] $SkipFrontend
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Output = [IO.Path]::GetFullPath($Output)

if ($SkipFrontend) {
  Write-Host '1/3 Frontend: vorhandenes wwwroot'
} else {
  Write-Host '1/3 Frontend (npm run build -> src\Deneb.Host\wwwroot)'
  npm --prefix (Join-Path $root 'web') run build
  if ($LASTEXITCODE -ne 0) { throw 'Frontend-Build fehlgeschlagen' }
}
if (-not (Test-Path (Join-Path $root 'src\Deneb.Host\wwwroot\index.html'))) {
  throw 'src\Deneb.Host\wwwroot\index.html fehlt – ohne -SkipFrontend bauen'
}

Write-Host '2/3 Backend (linux-arm64, self-contained)'
if (Test-Path $Output) { Remove-Item -Recurse -Force $Output }
dotnet publish (Join-Path $root 'src\Deneb.Host') -c Release -r linux-arm64 --self-contained -o (Join-Path $Output 'app') --nologo
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish fehlgeschlagen' }

Write-Host '3/3 Installationsdateien'
'install.sh', 'deneb.service', '99-deneb-backlight.rules', '50-deneb-poweroff.rules', 'deneb.env.example', 'kiosk-install.sh', 'deneb-kiosk.sh' | ForEach-Object { Copy-Item (Join-Path $PSScriptRoot $_) $Output }

# Lokale Daten dürfen nie mit auf den Pi (Verlauf, Zugangsdaten, Schlüssel).
$leaked = Get-ChildItem $Output -Recurse -File -Include '*.db', 'settings.dat*', 'key-*.xml'
if ($leaked) { throw "Nicht für den Pi bestimmt: $($leaked.FullName -join ', ')" }

Write-Host ''
Write-Host "Fertig: $Output"
Write-Host 'Weiter:  scp -r <Ordner> <benutzer>@<pi>:~/   und   ssh -t <benutzer>@<pi> "sudo bash ~/deneb/install.sh"'
