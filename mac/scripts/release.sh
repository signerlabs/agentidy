#!/bin/bash
# Builds AgenTidy for other Macs: signed with Developer ID, notarized by Apple, in a DMG,
# with the signed update feed that tells installed copies about it.
#
# Usage:
#   scripts/release.sh               archive, sign, notarize, DMG, feed, verify
#   NOTARIZE=0 scripts/release.sh    rehearsal without Apple's notary service
#   BUILD_SETTINGS="KEY=VALUE ..."   extra build settings, for test builds
#   SITE=http://127.0.0.1:8788       the site the feed's download address points at,
#                                    for trying an update against a site on this Mac
#
# Installed copies compare build numbers, not version names. Raise CURRENT_PROJECT_VERSION
# in project.yml for every build that is published, or nobody who has the one before is
# offered it.
#
# Needs:
#   - DEVELOPMENT_TEAM in Signing.local.xcconfig, or TEAM_ID in the environment.
#   - A "Developer ID Application" certificate of that team in the keychain. Without one,
#     Xcode signs with the team's cloud-managed certificate, through the account signed in to it.
#   - An App Store Connect API key for the notary service: ASC_KEY (path of the .p8 file),
#     ASC_KEY_ID and ASC_ISSUER in the environment.
#   - The private key that signs updates: SPARKLE_KEY (path of the file) in the environment.
#     Its public half is SUPublicEDKey in AgenTidy/Info.plist. A fork needs its own pair,
#     from Sparkle's generate_keys, and its own SUFeedURL.
#   - xcodegen.
#
# Output in build/release/: the DMG, appcast.xml (the update feed for exactly that DMG, to be
# published together with it), the app that went into the DMG, and logs/.
set -euo pipefail
cd "$(dirname "$0")/.."

NOTARIZE=${NOTARIZE:-1}
SITE=${SITE:-https://agentidy.app}
TEAM_ID=${TEAM_ID:-$(awk -F' *= *' '/^DEVELOPMENT_TEAM/ { print $2 }' Signing.local.xcconfig 2>/dev/null || true)}
OUT="$PWD/build/release"
WORK="$OUT/work"
LOGS="$OUT/logs"

step() { printf '\n== %s\n' "$*"; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }

MOUNT=""
cleanup() { if [ -n "$MOUNT" ]; then hdiutil detach "$MOUNT" -quiet || true; fi; }
trap cleanup EXIT

[ -n "$TEAM_ID" ] || die "set DEVELOPMENT_TEAM in Signing.local.xcconfig, or TEAM_ID"
if [ "$NOTARIZE" = 1 ]; then
  [ -f "${ASC_KEY:-}" ] && [ -n "${ASC_KEY_ID:-}" ] && [ -n "${ASC_ISSUER:-}" ] || die "set ASC_KEY, ASC_KEY_ID and ASC_ISSUER, or NOTARIZE=0"
fi
[ -f "${SPARKLE_KEY:-}" ] || die "set SPARKLE_KEY to the file with the key that signs updates"
IDENTITY=$(security find-identity -v -p codesigning | awk -v team="($TEAM_ID)" '/"Developer ID Application: / && index($0, team) && !seen { print $2; seen = 1 }')

# Sends a file to Apple and waits for the answer.
notarize() {
  local file=$1 log="$LOGS/notary-$2.json" id status
  xcrun notarytool submit "$file" --key "$ASC_KEY" --key-id "$ASC_KEY_ID" --issuer "$ASC_ISSUER" --wait --timeout 30m --output-format json > "$log" || true
  id=$(plutil -extract id raw -o - "$log" 2>/dev/null || true)
  status=$(plutil -extract status raw -o - "$log" 2>/dev/null || true)
  if [ "$status" != Accepted ]; then
    [ -z "$id" ] || xcrun notarytool log "$id" --key "$ASC_KEY" --key-id "$ASC_KEY_ID" --issuer "$ASC_ISSUER" >&2 || true
    die "notarization of $2: ${status:-no answer} (see $log)"
  fi
  echo "   accepted"
}

step "Archive"
rm -rf "$OUT"
mkdir -p "$WORK/dmg" "$LOGS"
xcodegen generate -q
# The updater is taken at exactly the revision in Package.resolved. BUILD_SETTINGS is a list of words.
# shellcheck disable=SC2086
if ! xcodebuild archive -project AgenTidy.xcodeproj -scheme AgenTidy -configuration Release -destination 'generic/platform=macOS' \
    -derivedDataPath build/dd-release -onlyUsePackageVersionsFromResolvedFile -archivePath "$WORK/AgenTidy.xcarchive" \
    ARCHS="arm64 x86_64" ONLY_ACTIVE_ARCH=NO ${BUILD_SETTINGS:-} > "$LOGS/archive.log" 2>&1; then
  grep -E 'error:' "$LOGS/archive.log" >&2 || tail -30 "$LOGS/archive.log" >&2
  die "the archive failed (see $LOGS/archive.log)"
fi

step "Sign with Developer ID"
cat > "$WORK/ExportOptions.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>method</key><string>developer-id</string>
  <key>signingStyle</key><string>automatic</string>
  <key>teamID</key><string>$TEAM_ID</string>
</dict>
</plist>
PLIST
if ! xcodebuild -exportArchive -archivePath "$WORK/AgenTidy.xcarchive" -exportOptionsPlist "$WORK/ExportOptions.plist" \
    -exportPath "$WORK/export" -allowProvisioningUpdates > "$LOGS/export.log" 2>&1; then
  grep -E 'error:' "$LOGS/export.log" >&2 || tail -30 "$LOGS/export.log" >&2
  die "signing failed (see $LOGS/export.log). Without a certificate here, the account in Xcode needs access to the team's cloud-managed Developer ID certificate."
fi
APP="$OUT/AgenTidy.app"
ditto "$WORK/export/AgenTidy.app" "$APP"
codesign --verify --deep --strict "$APP"
SIGNATURE=$(codesign -dvv "$APP" 2>&1)
grep -q '^Authority=Developer ID Application: ' <<< "$SIGNATURE" || die "not signed with Developer ID"
grep -q 'flags=.*runtime' <<< "$SIGNATURE" || die "the hardened runtime is off"
# The updater's helpers arrive signed by nobody. Each must leave with the app's own signature.
AUTHORITY=$(awk '/^Authority=/ && !seen { print; seen = 1 }' <<< "$SIGNATURE")
HELPERS=0
while IFS= read -r -d '' file; do
  case "$(file -b "$file")" in *Mach-O*) ;; *) continue ;; esac
  DESCRIPTION=$(codesign -dvv "$file" 2>&1 || true)
  [ "$(awk '/^Authority=/ && !seen { print; seen = 1 }' <<< "$DESCRIPTION")" = "$AUTHORITY" ] || die "not signed like the app: $file"
  grep -q 'flags=.*runtime' <<< "$DESCRIPTION" || die "the hardened runtime is off: $file"
  case "$file" in */Sparkle.framework/*) HELPERS=$((HELPERS + 1)) ;; esac
done < <(find "$APP" -type f -print0)
[ "$HELPERS" -ge 5 ] || die "the updater has $HELPERS signed programs, not the 5 it needs"
[ -f "$APP/Contents/Library/LaunchAgents/com.signerlabs.agentidy.daily.plist" ] || die "the daily check is missing"
VERSION=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$APP/Contents/Info.plist")
BUILD=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleVersion' "$APP/Contents/Info.plist")
echo "   AgenTidy $VERSION ($BUILD), $(lipo -archs "$APP/Contents/MacOS/AgenTidy"), $(du -sh "$APP" | cut -f1 | tr -d ' ')"

if [ "$NOTARIZE" = 1 ]; then
  step "Notarize the app"
  ditto -c -k --keepParent "$APP" "$WORK/AgenTidy.zip"
  notarize "$WORK/AgenTidy.zip" app
  xcrun stapler staple -q "$APP"
fi

step "Build the DMG"
# A rehearsal is named apart, so nobody takes it for the one to publish.
if [ "$NOTARIZE" = 1 ]; then DMG="$OUT/AgenTidy-$VERSION.dmg"; else DMG="$OUT/AgenTidy-$VERSION-rehearsal.dmg"; fi
ditto "$APP" "$WORK/dmg/AgenTidy.app"
ln -s /Applications "$WORK/dmg/Applications"
hdiutil create -volname AgenTidy -srcfolder "$WORK/dmg" -fs HFS+ -format ULMO -ov "$DMG" > /dev/null
# The cloud-managed certificate can't sign disk images. The app inside carries its own ticket then.
if [ -n "$IDENTITY" ]; then
  codesign --force --timestamp --sign "$IDENTITY" "$DMG"
  if [ "$NOTARIZE" = 1 ]; then notarize "$DMG" dmg; xcrun stapler staple -q "$DMG"; fi
fi

# An installed copy reads the feed, downloads the DMG it names, and installs it only if the
# signature in the feed is valid for that exact file. So the DMG must not change from here on.
step "Sign the update and write its feed"
TOOLS=build/dd-release/SourcePackages/artifacts/sparkle/Sparkle/bin
[ -x "$TOOLS/generate_appcast" ] || die "the updater's tools are not in $TOOLS"
if [ "$NOTARIZE" = 1 ]; then FEED="$OUT/appcast.xml"; else FEED="$OUT/appcast-rehearsal.xml"; fi
# The download address is built from the file's name, so it gets the name it is published under.
mkdir -p "$WORK/feed"
ditto "$DMG" "$WORK/feed/AgenTidy-$VERSION.dmg"
if ! "$TOOLS/generate_appcast" --ed-key-file "$SPARKLE_KEY" --download-url-prefix "$SITE/download/" --link "$SITE" \
    --maximum-deltas 0 -o "$FEED" "$WORK/feed" < /dev/null > "$LOGS/appcast.log" 2>&1; then
  cat "$LOGS/appcast.log" >&2
  die "the feed could not be written"
fi
feed() { xmllint --xpath "string($1)" "$FEED"; }
[ "$(feed 'count(//item)')" = 1 ] || die "the feed should list one build"
[ "$(feed '//enclosure/@url')" = "$SITE/download/AgenTidy-$VERSION.dmg" ] || die "the feed downloads from $(feed '//enclosure/@url')"
[ "$(feed "//item/*[local-name()='version']")" = "$BUILD" ] || die "the feed is not for build $BUILD"
[ "$(feed "//item/*[local-name()='shortVersionString']")" = "$VERSION" ] || die "the feed is not for version $VERSION"
[ "$(feed '//enclosure/@length')" = "$(stat -f %z "$DMG")" ] || die "the feed is for a file of another size"
# The key inside this build is the one installed copies check with, and the one this build
# will check its own next update with.
for key in SUFeedURL SUPublicEDKey SUEnableAutomaticChecks; do
  /usr/libexec/PlistBuddy -c "Print :$key" "$APP/Contents/Info.plist" > /dev/null 2>&1 || die "Info.plist has no $key"
done
xcrun swift scripts/verify-ed25519.swift "$(/usr/libexec/PlistBuddy -c 'Print :SUPublicEDKey' "$APP/Contents/Info.plist")" "$DMG" \
    "$(feed "//enclosure/@*[local-name()='edSignature']")" || die "the update is not signed with the key that belongs to SUPublicEDKey"
echo "   build $BUILD, downloads from $(feed '//enclosure/@url')"

step "Check what people get"
hdiutil attach "$DMG" -nobrowse -readonly -noautoopen -mountpoint "$WORK/mount" > /dev/null
MOUNT="$WORK/mount"
ditto "$MOUNT/AgenTidy.app" "$WORK/installed/AgenTidy.app"
xattr -w com.apple.quarantine "0081;$(printf '%x' "$(date +%s)");Safari;" "$WORK/installed/AgenTidy.app"
codesign --verify --deep --strict "$WORK/installed/AgenTidy.app"
if [ "$NOTARIZE" = 1 ]; then
  xcrun stapler validate -q "$WORK/installed/AgenTidy.app"
  spctl -a -vv -t exec "$WORK/installed/AgenTidy.app"
fi
printf '\n%s\n%s\n%s\n' "$DMG" "$(shasum -a 256 "$DMG" | cut -d' ' -f1)" "$FEED"
