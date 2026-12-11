$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /r:System.Net.Http.dll /r:System.IO.Compression.FileSystem.dll /target:winexe /win32manifest:src\app.manifest /resource:src\rule.ps1,rule.ps1 /resource:src\community.ps1,community.ps1 /resource:src\flowseal.ps1,flowseal.ps1 /out:dist\Steam-Discord.exe src\app.cs src\package.cs src\scope.cs src\dashboard.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
} finally { Pop-Location }
