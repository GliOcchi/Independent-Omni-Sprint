param([string]$GameAssembly, [string]$OptionsAssembly)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $cachePath = Join-Path $PSScriptRoot '.packages'
    dotnet restore src/IndependentOmniSprint.csproj --locked-mode --packages $cachePath
    if ($LASTEXITCODE -ne 0) { throw 'Dependency restore failed.' }
    dotnet build src/IndependentOmniSprint.csproj -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    if ($GameAssembly) {
        dotnet restore verification/Verify.csproj --locked-mode --packages $cachePath
        if ($LASTEXITCODE -ne 0) { throw 'Verification restore failed.' }
        $optionsPath = if ($OptionsAssembly) { $OptionsAssembly } else { '-' }
        $verificationArgs = @($GameAssembly, $optionsPath, (Resolve-Path src/bin/Release/netstandard2.1/IndependentOmniSprint.dll).Path)
        dotnet run --project verification/Verify.csproj -c Release --no-restore -- @verificationArgs
        if ($LASTEXITCODE -ne 0) { throw 'Offline verification failed.' }
    }
    $destination = Join-Path $PSScriptRoot 'artifacts'
    New-Item -ItemType Directory -Force $destination | Out-Null
    Copy-Item src/bin/Release/netstandard2.1/IndependentOmniSprint.dll $destination -Force
    Copy-Item src/bin/Release/netstandard2.1/IndependentOmniSprint.pdb $destination -Force
    Get-FileHash (Join-Path $destination 'IndependentOmniSprint.dll') -Algorithm SHA256
} finally { Pop-Location }
