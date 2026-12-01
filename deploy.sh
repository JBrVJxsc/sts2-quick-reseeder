#!/usr/bin/env bash
# Build QuickReseed and copy it into the Steam Deck's local mods folder.
#   ./deploy.sh                 # deck@steamdeck.local
#   DECK=deck@<deck-ip> ./deploy.sh
set -euo pipefail

DECK="${DECK:-deck@steamdeck.local}"
REMOTE_DIR='.local/share/Steam/steamapps/common/Slay the Spire 2/mods/QuickReseed'
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="$HERE/bin/Release/net9.0"

export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build "$HERE/QuickReseed.csproj" -c Release

# COPYFILE_DISABLE stops macOS tar emitting ._* AppleDouble files. The mod loader recurses the mods folder for
# *.json, so a stray ._QuickReseed.json would be parsed as a broken manifest.
COPYFILE_DISABLE=1 tar --no-xattrs -czf - -C "$OUT" QuickReseed.dll QuickReseed.json QuickReseed.pdb \
  | ssh -o BatchMode=yes "$DECK" "mkdir -p \"\$HOME/$REMOTE_DIR\" && tar xzf - -C \"\$HOME/$REMOTE_DIR\" && ls -la \"\$HOME/$REMOTE_DIR\" && sha256sum \"\$HOME/$REMOTE_DIR/QuickReseed.dll\""

shasum -a 256 "$OUT/QuickReseed.dll"
echo "Deployed. Restart Slay the Spire 2 to load it."
