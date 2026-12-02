#!/usr/bin/env bash
# Upload dist/QuickReseed to the Steam Workshop with SteamCMD.
#
#   ./package.sh                                   # clean build + tests + stage dist/QuickReseed
#   STEAM_USER=<login> ./workshop/publish.sh       # first run: creates a PRIVATE item
#   STEAM_USER=<login> CHANGENOTE="..." ./workshop/publish.sh   # later runs: update that item
#   UPDATE_DESCRIPTION=1 ...                     # also replace the page description from description.bbcode
#
# Needs steamcmd and a Steam account that owns Slay the Spire 2. If steamcmd has no cached login it prompts for
# the password / Steam Guard code itself; this script never sees or stores credentials.
#
# The VDF keys map to ISteamUGC::SetItem*. Visibility: 0 public, 1 friends, 2 private, 3 unlisted. The first
# upload is private (2) so the page can be checked before going public. SteamCMD writes the new publishedfileid
# back into the VDF it was given; that id is saved to workshop/published_id so later runs update the same item.
# Tags cannot be set through workshop_build_item; set them on the item's web page.
set -euo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
: "${STEAM_USER:?set STEAM_USER to your Steam login name}"

CONTENT="$HERE/dist/QuickReseed"
PREVIEW="$HERE/workshop/preview.png"
DESCRIPTION_FILE="$HERE/workshop/description.bbcode"
ID_FILE="$HERE/workshop/published_id"

[ -f "$CONTENT/QuickReseed.dll" ] || { echo "Run ./package.sh first." >&2; exit 1; }
[ -f "$PREVIEW" ] || { echo "Missing $PREVIEW" >&2; exit 1; }
[ "$(stat -f%z "$PREVIEW" 2>/dev/null || stat -c%s "$PREVIEW")" -lt 1048576 ] || { echo "preview.png must be under 1 MB" >&2; exit 1; }

PUBLISHED_ID="$( { tr -d "[:space:]" < "$ID_FILE"; } 2>/dev/null || true)"
PUBLISHED_ID="${PUBLISHED_ID:-0}"
VERSION="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["version"])' "$HERE/QuickReseed.json")"
CHANGENOTE="${CHANGENOTE:-$VERSION}"

VDF="$(mktemp -t quickreseed).vdf"
trap 'rm -f "$VDF"' EXIT

python3 - "$VDF" "$PUBLISHED_ID" "$CONTENT" "$PREVIEW" "$DESCRIPTION_FILE" "$CHANGENOTE" "${UPDATE_DESCRIPTION:-0}" <<'PY'
import sys
vdf, published_id, content, preview, description_file, changenote, update_description = sys.argv[1:]

def q(value: str) -> str:
    # KeyValues strings: escape backslashes and quotes.
    return '"' + value.replace("\\", "\\\\").replace('"', '\\"') + '"'

fields = [
    ("appid", "2868840"),
    ("publishedfileid", published_id),
    ("contentfolder", content),
    ("previewfile", preview),
    ("changenote", changenote),
]
if published_id == "0":
    # Only on creation. Afterwards the title, description and visibility are owned by the Workshop page, so an
    # update never overwrites edits made there.
    fields += [
        ("visibility", "2"),
        ("title", "Quick Reseed"),
        ("description", open(description_file, encoding="utf-8").read().strip()),
    ]
elif update_description == "1":
    # Explicit opt-in (UPDATE_DESCRIPTION=1) for a release that changes what the mod does. This replaces the
    # description on the Workshop page, including any edits made there. Title and visibility stay page-owned.
    fields.append(("description", open(description_file, encoding="utf-8").read().strip()))

with open(vdf, "w", encoding="utf-8") as f:
    f.write('"workshopitem"\n{\n')
    for key, value in fields:
        f.write(f"\t{q(key)}\t{q(value)}\n")
    f.write("}\n")
PY

echo "Uploading $VERSION (publishedfileid=$PUBLISHED_ID)"
steamcmd +login "$STEAM_USER" +workshop_build_item "$VDF" +quit

NEW_ID="$(python3 - "$VDF" <<'PY'
import re, sys
text = open(sys.argv[1], encoding="utf-8").read()
m = re.search(r'"publishedfileid"\s+"(\d+)"', text)
print(m.group(1) if m else "")
PY
)"

if [ -z "$NEW_ID" ] || [ "$NEW_ID" = "0" ]; then
  echo "SteamCMD did not report a publishedfileid; the upload most likely failed. See the output above." >&2
  exit 1
fi

if [ "$PUBLISHED_ID" = "0" ]; then
  echo "$NEW_ID" > "$ID_FILE"
  echo "Created PRIVATE Workshop item $NEW_ID; saved to workshop/published_id (commit it)."
fi
echo "https://steamcommunity.com/sharedfiles/filedetails/?id=$NEW_ID"
