$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$domain = 'store.steampowered.com'
$label = 'SteamStore-Direct'
if ($service -eq 'Discord') {
    $domain = @('discord.com','.discord.com','discord.gg','.discord.gg','discordapp.com','.discordapp.com','discordapp.net','.discordapp.net','discord.media','.discord.media')
    $label = 'Discord-Direct'
}
function Read-Rule {
    foreach ($r in Get-DnsClientNrptRule) {
        $shared = @($r.Namespace | Where-Object { $domain -contains $_ })
        if ($r.DisplayName -eq $label -or $shared.Count) {
            if ($r.DisplayName -ne $label -or (Compare-Object @($domain) @($r.Namespace)) -or (@($r.NameServers) -join ',') -ne '8.8.8.8') {
                throw 'Для этого сервиса найдено другое DNS-правило.'
            }
            $r
        }
    }
}
try {
    $rules = @(Read-Rule)
    if ($mode -eq 'on' -and !$rules.Count) {
        Add-DnsClientNrptRule -Namespace $domain -NameServers '8.8.8.8' -DisplayName $label
        Clear-DnsClientCache
    }
    if ($mode -eq 'off' -and $rules.Count) {
        foreach ($r in $rules) { Remove-DnsClientNrptRule -Name $r.Name -Force }
        Clear-DnsClientCache
    }
    if (@(Read-Rule).Count) { 'ON' } else { 'OFF' }
} catch { [Console]::WriteLine($_.Exception.Message); exit 1 }
