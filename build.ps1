$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /r:System.Net.Http.dll /target:winexe /win32manifest:src\app.manifest /resource:src\rule.ps1,rule.ps1 /resource:src\community.ps1,community.ps1 /out:dist\Steam-Discord.exe src\app.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
} finally { Pop-Location }
