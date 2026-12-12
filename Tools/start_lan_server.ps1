# Starts the IRON CLASH match server for phones on this computer's Wi-Fi (home network only).
# It prints the address to type in the game: Play > Local match, or Friends > Play with a friend.
# The server has no encryption and no sign-in: never forward its port on the router or open it to the internet.
# Windows asks once whether to let it through the firewall: allow PRIVATE networks only.
#   powershell -ExecutionPolicy Bypass -File Tools/start_lan_server.ps1          two players fight each other
#   powershell -ExecutionPolicy Bypass -File Tools/start_lan_server.ps1 -Bot 15  a player alone gets an AI after 15 s
param([int]$Bot = 0)
$root = Split-Path -Parent $PSScriptRoot
$extra = @()
if ($Bot -gt 0) { $extra = @('--bot', $Bot) }
dotnet run -c Release --project (Join-Path $root 'DotNet/GameServer') -- --lan @extra
