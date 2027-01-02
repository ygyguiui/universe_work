# BuildItVR LAN firewall fix (run elevated by fix-lan-firewall.bat)
# 1) Remove auto-created inbound BLOCK rules for python.exe on Public profile
#    (created when a Windows Firewall prompt was cancelled; they silently drop
#     every inbound connection to uvicorn when the network is Public, e.g. the
#     PC mobile-hotspot / campus Wi-Fi adapter)
# 2) Allow inbound TCP 8000 from the local subnet (covers Wi-Fi LAN and the PC mobile hotspot)
$ErrorActionPreference = 'Continue'

Write-Host '[fix-lan] 1/3 removing python.exe inbound block rules...'
try {
    Get-NetFirewallRule -Direction Inbound -ErrorAction SilentlyContinue | Where-Object {
        $_.Action -eq 'Block' -and $_.DisplayName -match 'python' -and ((($_ | Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue).Program -like '*python*.exe'))
    } | ForEach-Object {
        Write-Host ("  remove block rule: " + $_.DisplayName)
        Remove-NetFirewallRule -Name $_.Name -ErrorAction SilentlyContinue
    }
} catch { Write-Host ("  warn: " + $_.Exception.Message) }

Write-Host '[fix-lan] 2/3 allowing inbound TCP 8000...'
Get-NetFirewallRule -DisplayName 'BuildItVR Backend 8000*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue
New-NetFirewallRule -DisplayName 'BuildItVR Backend 8000' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 8000 -Profile Any -RemoteAddress LocalSubnet | Out-Null
Write-Host '  added: BuildItVR Backend 8000 (allow TCP 8000 from local subnet, all profiles)'

Write-Host '[fix-lan] 3/3 current network profiles:'
Get-NetConnectionProfile -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host ("  {0} | {1} | {2} | {3}" -f $_.InterfaceAlias, $_.Name, $_.NetworkCategory, $_.IPv4Connectivity)
}
