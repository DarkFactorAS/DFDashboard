<#
.SYNOPSIS
    Installs Node.js (which includes npm) on Windows.

.DESCRIPTION
    Does nothing when node and npm are already installed, unless -Force is given.
    Uses winget (Node.js LTS) when it is available; otherwise, or with -Method Msi, downloads the
    official installer from nodejs.org, checks its SHA-256 against the published SHASUMS256.txt and
    runs it. Windows asks for administrator approval (UAC) during the install.
    Afterwards the PATH of the current session is refreshed and the node and npm versions are printed.

.PARAMETER Method
    Auto (default): winget if available, else the MSI. Winget or Msi forces one of them.

.PARAMETER Major
    Node.js major version for the MSI method, e.g. 22 (the version the Dockerfile builds with).
    Default: the newest LTS release. Giving -Major implies -Method Msi.

.PARAMETER Force
    Install even if node and npm are already on the PATH.

.EXAMPLE
    .\scripts\install-node.ps1
.EXAMPLE
    .\scripts\install-node.ps1 -Major 22
#>
[CmdletBinding()]
param(
    [ValidateSet("Auto", "Winget", "Msi")]
    [string]$Method = "Auto",
    [ValidateRange(18, 99)]
    [int]$Major = 0,
    [switch]$Force
)

$ErrorActionPreference = "Stop"
# Windows PowerShell 5.1 may default to TLS 1.0, which nodejs.org refuses.
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

function Update-SessionPath {
    $machine = [Environment]::GetEnvironmentVariable("Path", "Machine")
    $user = [Environment]::GetEnvironmentVariable("Path", "User")
    $env:Path = (@($machine, $user) | Where-Object { $_ }) -join ";"
}

function Get-InstalledVersions {
    $node = Get-Command node -ErrorAction SilentlyContinue
    $npm = Get-Command npm -ErrorAction SilentlyContinue
    if (-not $node -or -not $npm) {
        return $null
    }
    return [pscustomobject]@{ Node = (& node --version); Npm = (& npm --version) }
}

function Install-WithWinget {
    Write-Host "Installing Node.js LTS with winget..."
    & winget install --id OpenJS.NodeJS.LTS --exact --source winget --accept-source-agreements --accept-package-agreements
    # -1978335189 (0x8A15002B): no newer version available, i.e. already installed.
    if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne -1978335189) {
        throw "winget failed with exit code $LASTEXITCODE."
    }
}

function Install-WithMsi([int]$MajorVersion) {
    $arch = switch ($env:PROCESSOR_ARCHITECTURE) {
        "AMD64" { "x64" }
        "ARM64" { "arm64" }
        "x86" { "x86" }
        default { throw "Unsupported processor architecture: $env:PROCESSOR_ARCHITECTURE" }
    }

    Write-Host "Looking up Node.js releases on nodejs.org..."
    $releases = Invoke-RestMethod -Uri "https://nodejs.org/dist/index.json" -UseBasicParsing
    $candidates = $releases | Where-Object { $_.lts -and ($_.files -contains "win-$arch-msi") }
    if ($MajorVersion -gt 0) {
        $candidates = $candidates | Where-Object { $_.version -like "v$MajorVersion.*" }
    }
    # index.json lists the newest release first.
    $release = $candidates | Select-Object -First 1
    if (-not $release) {
        $wanted = if ($MajorVersion -gt 0) { "Node.js $MajorVersion LTS" } else { "an LTS release" }
        throw "Could not find $wanted with a Windows $arch installer."
    }

    $version = $release.version
    $fileName = "node-$version-$arch.msi"
    $baseUrl = "https://nodejs.org/dist/$version"
    $msiPath = Join-Path ([IO.Path]::GetTempPath()) $fileName

    Write-Host "Downloading $fileName..."
    Invoke-WebRequest -Uri "$baseUrl/$fileName" -OutFile $msiPath -UseBasicParsing

    Write-Host "Verifying the SHA-256 checksum..."
    $sums = (Invoke-WebRequest -Uri "$baseUrl/SHASUMS256.txt" -UseBasicParsing).Content
    $line = ($sums -split "`n") | Where-Object { $_ -match "\s$([regex]::Escape($fileName))\s*$" } | Select-Object -First 1
    if (-not $line) {
        throw "$fileName is not listed in SHASUMS256.txt."
    }
    $expected = ($line -split "\s+")[0].ToLowerInvariant()
    $actual = (Get-FileHash -Path $msiPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($expected -ne $actual) {
        Remove-Item $msiPath -Force
        throw "Checksum mismatch for $fileName (expected $expected, got $actual). The download was deleted."
    }

    Write-Host "Installing Node.js $version (approve the administrator prompt)..."
    $process = Start-Process -FilePath "msiexec.exe" -ArgumentList @("/i", "`"$msiPath`"", "/passive", "/norestart") -Wait -PassThru
    Remove-Item $msiPath -Force -ErrorAction SilentlyContinue
    # 3010: success, restart required.
    if ($process.ExitCode -ne 0 -and $process.ExitCode -ne 3010) {
        throw "The Node.js installer failed with exit code $($process.ExitCode)."
    }
}

$existing = Get-InstalledVersions
if ($existing -and -not $Force) {
    Write-Host "Node.js $($existing.Node) and npm $($existing.Npm) are already installed. Use -Force to install anyway."
    exit 0
}

if ($Major -gt 0 -and $Method -eq "Winget") {
    throw "-Major works with the MSI method only; winget installs the newest LTS."
}

$useWinget = $Method -eq "Winget" -or
    ($Method -eq "Auto" -and $Major -eq 0 -and (Get-Command winget -ErrorAction SilentlyContinue))
if ($Method -eq "Winget" -and -not (Get-Command winget -ErrorAction SilentlyContinue)) {
    throw "winget is not available. Run with -Method Msi instead."
}

if ($useWinget) {
    Install-WithWinget
} else {
    Install-WithMsi -MajorVersion $Major
}

Update-SessionPath
$installed = Get-InstalledVersions
if (-not $installed) {
    Write-Warning "Node.js was installed, but node or npm is not on the PATH yet. Open a new terminal and run 'node --version'."
    exit 1
}

Write-Host ""
Write-Host "Installed: Node.js $($installed.Node), npm $($installed.Npm)."
Write-Host "Open a new terminal (and restart VS Code) so they pick up the new PATH."
