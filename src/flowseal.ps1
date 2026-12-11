$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
try {
    $service = Get-Service -Name zapret -ErrorAction SilentlyContinue
    if (!$service) { 'MISSING'; exit }
    $config = Get-CimInstance Win32_Service -Filter "Name='zapret'"
    if ($config.PathName -notmatch '(?i)^\s*(?:"[^"]*\\winws2?\.exe"|[^"]*?\\winws2?\.exe)(?:\s|$)') {
        throw 'Служба zapret использует неизвестный исполняемый файл.'
    }
    if ($mode -eq 'on' -and $service.Status -eq 'Stopped') {
        $service.Start()
        $service.WaitForStatus('Running',[TimeSpan]::FromSeconds(15))
    }
    if ($mode -eq 'off' -and $service.Status -eq 'Running') {
        $service.Stop()
        $service.WaitForStatus('Stopped',[TimeSpan]::FromSeconds(15))
    }
    $service.Refresh()
    switch ($service.Status.ToString()) {
        Running { 'ON' }
        Stopped { 'OFF' }
        default { 'PENDING' }
    }
} catch { [Console]::WriteLine($_.Exception.Message); exit 1 }
