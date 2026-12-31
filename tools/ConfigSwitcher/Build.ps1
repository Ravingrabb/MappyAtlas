$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    New-Item -ItemType Directory -Force bin | Out-Null
    & $compiler /nologo /target:exe /main:CheckProfiles /out:bin\CheckProfiles.exe Switcher.cs CheckProfiles.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & .\bin\CheckProfiles.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
    & $compiler /nologo /target:winexe /out:..\..\..\MappyAtlas-Config.exe Switcher.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
} finally { Pop-Location }
