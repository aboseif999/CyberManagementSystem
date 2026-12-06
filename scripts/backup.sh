#!/usr/bin/env bash
# Daily backup (NFR Backup) for Linux / macOS. Same idea as backup.ps1.
# Cron example (every day at 03:00):  0 3 * * * /path/to/cyber-management-system/scripts/backup.sh
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
PROJECT="$HERE/../CyberManagementSystem"
TARGET="$HERE/../backups/$(date +%Y-%m-%d_%H%M)"
mkdir -p "$TARGET"

cp -f "$PROJECT"/cyber.db* "$TARGET"/ 2>/dev/null || true
[ -d "$PROJECT/logs" ] && cp -r "$PROJECT/logs" "$TARGET/logs"

# keep 14 days
find "$HERE/../backups" -mindepth 1 -maxdepth 1 -type d -mtime +14 -exec rm -rf {} +
echo "Backup done: $TARGET"
