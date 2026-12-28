#!/usr/bin/env bash
# Canonical build. Usage: scripts/build.sh [project-or-solution]
# Prints errors/warnings only; exit code mirrors dotnet build.
set -uo pipefail
cd "$(dirname "$0")/.."

target="${1:-WinContextMenuEditor.slnx}"

output=$(dotnet build "$target" --configuration Debug --nologo --verbosity quiet 2>&1)
code=$?

diagnostics=$(printf '%s\n' "$output" | grep -E ': (error|warning) [A-Za-z]+[0-9]+' | sed -E 's/ \[[^][]+\]\r?$//' | sort -u)
[ -n "$diagnostics" ] && printf '%s\n' "$diagnostics"

if [ $code -eq 0 ]; then
    echo "BUILD OK: $target"
else
    echo "BUILD FAILED: $target (exit $code)"
    # Failure without compiler diagnostics (restore/MSBuild issue) - show raw tail for context.
    [ -z "$diagnostics" ] && printf '%s\n' "$output" | tail -25
fi
exit $code
