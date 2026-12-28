#!/bin/sh
# Turns guide.html into ../gridfinity-mk2-guide.pdf with a Chromium-based browser.
# Set BROWSER to use another one than Microsoft Edge on a Mac.
cd "$(dirname "$0")" || exit 1
browser=${BROWSER:-/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge}
out="$(cd .. && pwd)/gridfinity-mk2-guide.pdf"
profile=$(mktemp -d)
new="$profile/guide.pdf"
"$browser" --headless --disable-gpu --no-first-run --user-data-dir="$profile" --no-pdf-header-footer \
    --generate-pdf-document-outline --print-to-pdf="$new" "file://$PWD/guide.html" >/dev/null 2>&1 &
pid=$!
# The browser may keep running after it has written the file
i=0
while [ ! -s "$new" ] && [ $i -lt 60 ]; do sleep 1; i=$((i + 1)); done
sleep 1
kill $pid 2>/dev/null
wait $pid 2>/dev/null
if [ ! -s "$new" ]; then echo "The browser did not create a PDF." >&2; exit 1; fi
mv "$new" "$out"
rm -rf "$profile"
echo "$out"
