param([switch]$Test,[switch]$Examples,[switch]$Package)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path $compiler)) { throw 'The Windows .NET Framework x64 compiler is required.' }
    New-Item -ItemType Directory -Force build | Out-Null
    function Invoke-LeafCompiler {
        & $compiler /nologo /platform:x64 /optimize+ /warnaserror+ /r:System.Web.Extensions.dll @args
        if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    }
    if ($Examples) {
        Invoke-LeafCompiler /out:build\Logo.exe tools\Logo.cs
        & .\build\Logo.exe
        if ($LASTEXITCODE -ne 0) { throw 'Logo generation failed.' }
        Invoke-LeafCompiler /main:Examples /out:build\Examples.exe src\*.cs tools\Examples.cs
        & .\build\Examples.exe
        if ($LASTEXITCODE -ne 0) { throw 'Example generation failed.' }
    }
    Invoke-LeafCompiler /target:winexe /win32icon:assets\leaf.ico /out:build\QuotaLeaf.exe src\*.cs
    if ($Test -or $Package) {
        Invoke-LeafCompiler /main:Checks /out:build\Checks.exe src\*.cs tests\Checks.cs
        & .\build\Checks.exe
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
    if ($Package) {
        $zip = 'QuotaLeaf-v0.1.0-win-x64.zip'
        Compress-Archive -LiteralPath 'build\QuotaLeaf.exe','LICENSE','USAGE.txt' -DestinationPath "build\$zip" -Force
        $sha = (Get-FileHash -LiteralPath "build\$zip" -Algorithm SHA256).Hash.ToLowerInvariant()
        "$sha  $zip" | Set-Content -Encoding ascii build\SHA256SUMS.txt
    }
} finally { Pop-Location }
