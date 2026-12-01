#!/usr/bin/env bash
# Upload dist/QuickReseed to the Steam Workshop with SteamCMD.
#
#   ./package.sh                       # build + stage dist/QuickReseed first
#   STEAM_USER=<login> ./workshop/publish.sh
#
# Requires steamcmd (brew install --cask steamcmd) and a Steam account that owns Slay the Spire 2. SteamCMD will
# prompt for the password and Steam Guard code interactively; nothing is stored by this script.
#
# First run creates a NEW hidden item (publishedfileid 0, visibility 2). Steam prints the new id; this script
# writes it into workshop/published_id so later runs update that same item instead of creating duplicates.
set -euo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
: "${STEAM_USER:?set STEAM_USER to your Steam login name}"

[ -f "$HERE/dist/QuickReseed/QuickReseed.dll" ] || { echo "Run ./package.sh first." >&2; exit 1; }
[ -f "$HERE/workshop/preview.png" ] || { echo "Add workshop/preview.png (square, under 1 MB) first." >&2; exit 1; }

ID_FILE="$HERE/workshop/published_id"
PUBLISHED_ID="$(cat "$ID_FILE" 2>/dev/null || echo 0)"
VERSION="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["version"])' "$HERE/QuickReseed.json")"
CHANGENOTE="${CHANGENOTE:-$VERSION}"

VDF="$(mktemp -t quickreseed).vdf"
sed -e "s|__REPO__|$HERE|g" \
    -e "s|\"publishedfileid\"\t\"0\"|\"publishedfileid\"\t\"$PUBLISHED_ID\"|" \
    -e "s|\"changenote\".*|\"changenote\"\t\t\"$CHANGENOTE\"|" \
    "$HERE/workshop/item.vdf.template" > "$VDF"

if [ "$PUBLISHED_ID" != "0" ]; then
  # Updating: leave title/description/visibility as edited on the Workshop page.
  sed -i '' -e '/"title"/d' -e '/"description"/d' -e '/"visibility"/d' "$VDF"
fi

echo "Uploading $VERSION (publishedfileid=$PUBLISHED_ID) using $VDF"
LOG="$(mktemp -t quickreseed-steamcmd).log"
steamcmd +login "$STEAM_USER" +workshop_build_item "$VDF" +quit | tee "$LOG"

if [ "$PUBLISHED_ID" = "0" ]; then
  NEW_ID="$(grep -oE 'PublishFileID[^0-9]*[0-9]+' "$LOG" | grep -oE '[0-9]+$' | tail -1 || true)"
  if [ -n "$NEW_ID" ]; then
    echo "$NEW_ID" > "$ID_FILE"
    echo "Created Workshop item $NEW_ID (hidden). Saved to workshop/published_id - commit it."
    echo "Review: https://steamcommunity.com/sharedfiles/filedetails/?id=$NEW_ID"
  else
    echo "Could not find the new PublishFileID in steamcmd output; check $LOG and write it to $ID_FILE by hand." >&2
    exit 1
  fi
fi
