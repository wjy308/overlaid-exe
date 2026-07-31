[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$publishDirectory = Join-Path $repositoryRoot "artifacts\publish\win-x64"

function Invoke-DotNet {
    param([Parameter(Mandatory)][string[]]$Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

Push-Location $repositoryRoot
try {
    $env:DOTNET_NOLOGO = "1"
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

    Invoke-DotNet -Arguments @("restore", "Overlaid.slnx", "--disable-build-servers")
    Invoke-DotNet -Arguments @(
        "run",
        "--project", "tests\Overlaid.Core.Tests\Overlaid.Core.Tests.csproj",
        "--configuration", "Release",
        "--no-restore",
        "--disable-build-servers",
        "-p:UseSharedCompilation=false"
    )
    if (Test-Path $publishDirectory) {
        Remove-Item $publishDirectory -Recurse -Force
    }

    Invoke-DotNet -Arguments @(
        "publish", "src\Overlaid.App\Overlaid.App.csproj",
        "--configuration", "Release",
        "--runtime", "win-x64",
        "--self-contained", "true",
        "--no-restore",
        "--disable-build-servers",
        "-p:UseSharedCompilation=false",
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:PublishReadyToRun=false",
        "-p:EnableCompressionInSingleFile=true",
        "-m:1",
        "--output", $publishDirectory
    )

    Write-Host ""
    Write-Host "Windows x64 publish completed:"
    Get-ChildItem $publishDirectory | Select-Object Name, Length
}
finally {
    Pop-Location
}
