$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$path = Join-Path ([Environment]::SystemDirectory) 'drivers\etc\hosts'
$entry = '118.68.80.196 steamcommunity.com # SteamCommunity-Direct'
# One-to-one byte mapping preserves unrelated comments in their original encoding.
$encoding = [Text.Encoding]::GetEncoding(28591)
function Get-CommunityEdit($contents, $action) {
    if ($contents.Contains([char]0)) { throw 'Неподдерживаемая кодировка hosts.' }
    $bom = $encoding.GetString([byte[]](239,187,191))
    $prefix = ''
    if ($contents.StartsWith($bom,[StringComparison]::Ordinal)) {
        $prefix = $bom
        $contents = $contents.Substring(3)
    }
    $owned = '(?im)^[ \t]*118\.68\.80\.196[ \t]+steamcommunity\.com[ \t]+#[ \t]*SteamCommunity-Direct[ \t]*(?:\r?\n|\z)'
    $rest = [regex]::Replace($contents,$owned,'')
    if ($rest -match '(?im)^[^#\r\n]*[ \t]steamcommunity\.com\.?(?=[ \t#\r\n]|$)') {
        throw 'В hosts уже есть другая запись для steamcommunity.com.'
    }
    $enabled = $contents -ne $rest
    if ($action -eq 'on' -and !$enabled) {
        if ($contents.Length -and !$contents.EndsWith("`n")) { $contents += "`r`n" }
        $contents += $entry + "`r`n"
        $enabled = $true
    } elseif ($action -eq 'off') { $contents = $rest; $enabled = $false }
    [pscustomobject]@{ Text=$prefix+$contents; Enabled=$enabled }
}
try {
    $original = $encoding.GetString([IO.File]::ReadAllBytes($path))
    $edit = Get-CommunityEdit $original $mode
    if ($edit.Text -cne $original) {
        $tmp = $path + '.' + [guid]::NewGuid() + '.tmp'
        try {
            [IO.File]::WriteAllBytes($tmp,$encoding.GetBytes($edit.Text))
            if ($encoding.GetString([IO.File]::ReadAllBytes($path)) -cne $original) { throw 'Файл hosts изменился. Повтори попытку.' }
            [IO.File]::Replace($tmp,$path,($path+'.SteamDNS.bak'))
        } finally { if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) } }
        Clear-DnsClientCache
    }
    $state = Get-CommunityEdit ($encoding.GetString([IO.File]::ReadAllBytes($path))) 'read'
    if ($state.Enabled) { 'ON' } else { 'OFF' }
} catch { [Console]::WriteLine($_.Exception.Message); exit 1 }
