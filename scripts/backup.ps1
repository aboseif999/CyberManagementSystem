<#
 Daily backup (NFR Backup). Copies the SQLite database and the audit logs into backups\<date>\.
 Keeps the last 14 days.

 Run by hand:   powershell -ExecutionPolicy Bypass -File scripts\backup.ps1
 Run every day: schedule it with Windows Task Scheduler (see README, section "Daily backup").
#>
$project = Join-Path $PSScriptRoot "..\CyberManagementSystem"
$target  = Join-Path $PSScriptRoot ("..\backups\" + (Get-Date -Format "yyyy-MM-dd_HHmm"))
New-Item -ItemType Directory -Force -Path $target | Out-Null

foreach ($f in "cyber.db", "cyber.db-wal", "cyber.db-shm") {
    $src = Join-Path $project $f
    if (Test-Path $src) { Copy-Item $src $target }
}
$logs = Join-Path $project "logs"
if (Test-Path $logs) { Copy-Item $logs (Join-Path $target "logs") -Recurse }

# Delete backups older than 14 days
Get-ChildItem (Join-Path $PSScriptRoot "..\backups") -Directory |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-14) } |
    Remove-Item -Recurse -Force

Write-Host "Backup done: $target"
