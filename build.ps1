param(
    [Parameter(Mandatory=$true)][string]$ApiPath
)
$ErrorActionPreference = "Stop"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "Cannot find .NET Framework csc.exe at $csc" }
New-Item -ItemType Directory -Force -Path "$PSScriptRoot\bin" | Out-Null
$sources = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { $_.FullName }
& $csc /nologo /target:library /optimize+ `
    "/out:$PSScriptRoot\bin\GTA5DroneFPV.dll" `
    "/r:$ApiPath" `
    "/r:System.dll" "/r:System.Core.dll" "/r:System.Drawing.dll" "/r:System.Windows.Forms.dll" `
    $sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
