# Packs the Release program into an MSIX package.
#
# Build the Release program first (see the README), then, from the folder of the repository:
#   powershell -ExecutionPolicy Bypass -File Package\Build-Msix.ps1
# The package is written to Release\Otaku Millionaire Hot Seat.msix. (Git ignores that folder.)
#
# Windows installs a package only when it is signed with a certificate the computer trusts, and
# only when the Publisher in the package is exactly the subject of that certificate:
#   -Publisher 'CN=...'            the subject of the certificate, in place of the one in AppxManifest.xml
#   -CertificateThumbprint '...'   signs the package with this certificate of the current user's store
# Without -CertificateThumbprint the package is left unsigned, to be signed elsewhere.
#
# The Windows SDK supplies the tools (makeappx, makepri, signtool); Visual Studio installs it.

[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Output,
    [string]$Publisher,
    [string]$CertificateThumbprint
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$programName = 'Otaku Millionaire Hot Seat'
$buildDir = Join-Path $root "$programName\bin\CSharp\$Configuration"
$layout = Join-Path $PSScriptRoot 'obj\layout'
if (-not $Output) { $Output = Join-Path $root "Release\$programName.msix" }

function Invoke-Tool([string]$tool, [string[]]$arguments) {
    $text = & $tool @arguments 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $tool) ended with exit code $LASTEXITCODE.`n$text" }
}

# The tools of the newest Windows SDK that has them.
$kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$sdk = Get-ChildItem $kits -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^\d+(\.\d+){3}$' -and (Test-Path (Join-Path $_.FullName 'x64\makeappx.exe')) } |
    Sort-Object { [version]$_.Name } | Select-Object -Last 1
if (-not $sdk) { throw "No Windows SDK with makeappx.exe was found under $kits." }
$tools = Join-Path $sdk.FullName 'x64'

# The version is the program's own.
$info = Get-Content -Raw (Join-Path $root "$programName\Properties\AssemblyInfo.cs")
if ($info -notmatch 'AssemblyFileVersion\("(\d+\.\d+\.\d+\.\d+)"\)') { throw 'No AssemblyFileVersion in AssemblyInfo.cs.' }
$version = $Matches[1]

foreach ($file in "$programName.exe", "$programName.exe.config") {
    if (-not (Test-Path (Join-Path $buildDir $file))) {
        throw "$file was not found in $buildDir. Build the $Configuration program first."
    }
}
if (-not (Test-Path (Join-Path $PSScriptRoot 'Images\Square44x44Logo.png'))) {
    throw 'The Images folder is missing. Run Package\Make-Images.ps1.'
}

# The content of the package, laid out in a folder of its own.
if (Test-Path $layout) { Remove-Item -Recurse -Force $layout }
New-Item -ItemType Directory -Force $layout | Out-Null
Copy-Item (Join-Path $buildDir "$programName.exe") $layout
Copy-Item (Join-Path $buildDir "$programName.exe.config") $layout
Copy-Item (Join-Path $PSScriptRoot 'Images') $layout -Recurse

$manifest = New-Object System.Xml.XmlDocument
$manifest.PreserveWhitespace = $true
$manifest.Load((Join-Path $PSScriptRoot 'AppxManifest.xml'))
$manifest.Package.Identity.Version = $version
if ($Publisher) { $manifest.Package.Identity.Publisher = $Publisher }
$manifest.Save((Join-Path $layout 'AppxManifest.xml'))

# The index that tells Windows which picture is for which size.
$priConfig = Join-Path $PSScriptRoot 'obj\priconfig.xml'
Invoke-Tool (Join-Path $tools 'makepri.exe') @('createconfig', '/cf', $priConfig, '/dq', 'en-US', '/o')
# Without this the index would be split into one file for each size, which a single package cannot hold.
$config = New-Object System.Xml.XmlDocument
$config.Load($priConfig)
foreach ($node in @($config.SelectNodes('//packaging'))) { [void]$node.ParentNode.RemoveChild($node) }
$config.Save($priConfig)
Invoke-Tool (Join-Path $tools 'makepri.exe') @('new', '/pr', $layout, '/cf', $priConfig,
    '/mn', (Join-Path $layout 'AppxManifest.xml'), '/of', (Join-Path $layout 'resources.pri'), '/o')

New-Item -ItemType Directory -Force (Split-Path -Parent $Output) | Out-Null
Invoke-Tool (Join-Path $tools 'makeappx.exe') @('pack', '/d', $layout, '/p', $Output, '/o')

if ($CertificateThumbprint) {
    Invoke-Tool (Join-Path $tools 'signtool.exe') @('sign', '/fd', 'SHA256', '/sha1', $CertificateThumbprint, $Output)
    $signed = 'signed'
}
else {
    $signed = 'NOT signed: Windows will not install it as it is'
}

$size = [math]::Round((Get-Item $Output).Length / 1MB)
"Version $version, publisher $($manifest.Package.Identity.Publisher), $size MB, $signed."
"Package: $Output"
