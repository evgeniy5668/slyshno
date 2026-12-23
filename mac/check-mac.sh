#!/bin/bash
# Developer smoke test on macOS, using only the bundled example.
set -euo pipefail
umask 077
app="${1:-/Applications/Слышно.app}"
/usr/bin/codesign --verify --deep --strict --verbose=2 "$app"
/usr/bin/lipo -archs "$app/Contents/MacOS/Slyshno"
"$app/Contents/MacOS/Slyshno" --check-audio
job="$(mktemp -d "$TMPDIR/slyshno.XXXXXXXX")"
echo "$job"
cp "$app/Contents/Resources/example.pcm" "$job/system.pcm"
dd if=/dev/zero of="$job/mic.pcm" bs=2 count=180640 2>/dev/null
printf %s "$job" > "$job/folder"
printf %s 180640 > "$job/ready"
printf %s example > "$job/date"
/usr/bin/time -l "$app/Contents/MacOS/Slyshno" --recognize "$job"
bin="$app/Contents/MacOS/Slyshno"
first="$(cat "$job/done")"
grep -F 'лукоморья' "$first"
# A finished job must not be published twice.
if "$bin" --recognize "$job"; then exit 1; else test "$?" -eq 4; fi
# A missing track requires explicit recovery. Original audio must remain intact.
partial="$(mktemp -d "$TMPDIR/slyshno.XXXXXXXX")"
cp "$job/system.pcm" "$job/ready" "$job/date" "$job/folder" "$partial/"
if "$bin" --recognize "$partial"; then exit 1; else test "$?" -eq 4; fi
test ! -e "$partial/done"
printf 1 > "$partial/partial"
"$bin" --recognize "$partial"
second="$(cat "$partial/done")"
test "$first" != "$second"
grep -F 'пропуски' "$second"
grep -F 'лукоморья' "$second"
cmp "$job/system.pcm" "$partial/system.pcm"
test ! -e "$partial/mic.pcm"
echo "PASS Core Media, example, recovery and duplicate names"
