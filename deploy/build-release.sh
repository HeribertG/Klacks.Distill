#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds one Distill release for linux-x64 on the build runner (never on the Distill server): the UI (production build into the API's
# wwwroot), the API (dotnet publish, framework-dependent: the server's aspnetcore-runtime-10.0 runs it), the WhatsApp helper
# (Go, linux/amd64, the flags of Klacks.Distill.Helpers/scripts/build-release.ps1, with the toolchain pinned in go.mod, downloaded
# into the work folder and checked against go.dev's SHA-256), and Klacks.Stt at the tag of deploy/stt-version. The result is
# <work>/out/distill-<version>.tar.gz plus a .sha256 file; RELEASE inside names the commit, the versions and the SHA-256 of the
# helper; INSTALL-WITH-AI.md (the guide for an AI assistant that helps with an installation) lies at the top of the archive.
# The channel vault's browser extension is built (npm ci --ignore-scripts, npm run build) and packed as
# api/vault-extension/distill-vault-extension.zip (manifest.json at the top of the zip, outside wwwroot, so only the owner's route
# GET /api/vault/extension hands it out); RELEASE names its SHA-256. Klacks.Stt must be exactly the commit of deploy/stt-commit (a
# moved tag stops the build). The UI packages install with
# --ignore-scripts (no install script of a dependency runs on the runner). The Go archive is checked against the SHA-256 that go.dev
# lists (trust in go.dev, not a pinned hash). Called by deploy/deploy.ps1 under the runner's heavy lock; the source comes from a git bundle (the branch is never pushed).
# The Signal helper distill-sm is not built here: deploy.ps1 brings the linux-amd64 binary and its notices from the sm-build
# release named in deploy/distill-sm.pin; both must match the SHA-256 values pinned there for the bundled commit.
#
# Usage: build-release.sh <work-folder> <bundle-file> <commit> <distill-sm-binary> <distill-sm-notices>

set -euo pipefail
umask 022

readonly work="${1:?work folder}"
readonly bundle="${2:?git bundle}"
readonly commit="${3:?commit}"
readonly sm_binary="${4:?distill-sm binary}"
readonly sm_notices="${5:?distill-sm notices}"
readonly stt_repository="https://github.com/HeribertG/Klacks.Stt.git"
readonly go_downloads="https://go.dev/dl"

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NG_CLI_ANALYTICS=false

src="$work/src"
out="$work/out"
rm -rf "$src" "$out" "$work/stt-src"
mkdir -p "$out"
git clone --quiet "$bundle" "$src"
git -C "$src" -c advice.detachedHead=false checkout --quiet "$commit"

stt_version="$(tr -d '[:space:]' < "$src/deploy/stt-version")"
[[ "$stt_version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "deploy/stt-version is not X.Y.Z." >&2; exit 1; }
stt_commit="$(tr -d '[:space:]' < "$src/deploy/stt-commit")"
[[ "$stt_commit" =~ ^[0-9a-f]{40}$ ]] || { echo "deploy/stt-commit is not a full commit hash." >&2; exit 1; }
version="$(git -C "$src" show -s --format=%cd --date=format-local:%Y%m%d-%H%M%S "$commit")-$(git -C "$src" rev-parse --short=10 "$commit")"
stage="$out/distill-$version"
mkdir -p "$stage/api" "$stage/helpers" "$stage/stt"

echo "== Go toolchain"
go_version="$(awk '/^toolchain /{print $2}' "$src/Klacks.Distill.Helpers/go.mod")"
[[ "$go_version" =~ ^go[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "No pinned Go toolchain in go.mod." >&2; exit 1; }
go_root="$work/go/$go_version"
if [[ ! -x "$go_root/bin/go" ]]; then
  archive="$go_version.linux-amd64.tar.gz"
  expected="$(curl -fsSL "$go_downloads/?mode=json&include=all" \
    | python3 -c "import json,sys; v=sys.argv[1]; a=sys.argv[2]; print(next(f['sha256'] for r in json.load(sys.stdin) if r['version']==v for f in r['files'] if f['filename']==a))" \
      "$go_version" "$archive")"
  curl -fsSL -o "$work/$archive" "$go_downloads/$archive"
  echo "$expected  $work/$archive" | sha256sum --check --quiet
  mkdir -p "$go_root"
  tar -xzf "$work/$archive" -C "$go_root" --strip-components=1
  rm -f "$work/$archive"
fi

echo "== UI"
( cd "$src/Klacks.Distill.Ui" && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error && npm run build --silent )
[[ -s "$src/Klacks.Distill.Api/wwwroot/index.html" ]] || { echo "The UI build left no index.html." >&2; exit 1; }

echo "== API"
dotnet publish "$src/Klacks.Distill.Api/Klacks.Distill.Api.csproj" -c Release -r linux-x64 --self-contained false \
  -p:UseAppHost=false -o "$stage/api" -v quiet -nologo
rm -f "$stage/api/appsettings.Development.json"

echo "== Vault extension"
extension_zip="$stage/api/vault-extension/distill-vault-extension.zip"
( cd "$src/Klacks.Distill.Extension" && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error && npm run build --silent )
[[ -s "$src/Klacks.Distill.Extension/dist/manifest.json" ]] || { echo "The extension build left no manifest.json." >&2; exit 1; }
mkdir -p "$(dirname "$extension_zip")"
python3 - "$src/Klacks.Distill.Extension/dist" "$extension_zip" <<'PY'
import os, sys, zipfile
root, target = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED) as archive:
    for folder, folders, files in os.walk(root):
        folders.sort()
        for name in sorted(files):
            path = os.path.join(folder, name)
            archive.write(path, os.path.relpath(path, root).replace(os.sep, '/'))
PY
extension_sha="$(sha256sum "$extension_zip" | cut -d' ' -f1)"

echo "== WhatsApp helper"
( cd "$src/Klacks.Distill.Helpers" \
  && env GOTOOLCHAIN=local CGO_ENABLED=0 GOFLAGS= GOOS=linux GOARCH=amd64 GOAMD64=v1 PATH="$go_root/bin:$PATH" \
       GOPATH="$work/gopath" GOCACHE="$work/gocache" \
       go build -trimpath -buildvcs=true -ldflags='-s -w -buildid=' -o "$stage/helpers/distill-wa" ./cmd/distill-wa )
helper_sha="$(sha256sum "$stage/helpers/distill-wa" | cut -d' ' -f1)"

echo "== Signal helper (prebuilt by sm-build)"
sm_pin_file="$src/deploy/distill-sm.pin"
[[ -f "$sm_pin_file" ]] || { echo "deploy/distill-sm.pin is missing." >&2; exit 1; }
sm_tag="$(awk '$1 == "tag" { print $2 }' "$sm_pin_file")"
sm_pin="$(awk '$1 == "sha256" { print $2 }' "$sm_pin_file")"
sm_notices_pin="$(awk '$1 == "notices-sha256" { print $2 }' "$sm_pin_file")"
[[ "$sm_tag" =~ ^distill-sm-v[0-9]{4}\.[0-9]{2}\.[0-9]+$ && "$sm_pin" =~ ^[0-9a-f]{64}$ && "$sm_notices_pin" =~ ^[0-9a-f]{64}$ ]] \
  || { echo "deploy/distill-sm.pin needs tag, sha256 and notices-sha256." >&2; exit 1; }
sm_sha="$(sha256sum "$sm_binary" | cut -d' ' -f1)"
[[ "$sm_sha" == "$sm_pin" ]] || { echo "distill-sm differs from deploy/distill-sm.pin." >&2; exit 1; }
[[ "$(sha256sum "$sm_notices" | cut -d' ' -f1)" == "$sm_notices_pin" ]] || { echo "The distill-sm notices differ from deploy/distill-sm.pin." >&2; exit 1; }
install -m 0755 "$sm_binary" "$stage/helpers/distill-sm"
install -m 0644 "$sm_notices" "$stage/helpers/THIRD-PARTY-NOTICES-distill-sm.txt"

echo "== Klacks.Stt $stt_version"
git clone --quiet --depth 1 --branch "v$stt_version" "$stt_repository" "$work/stt-src"
[[ "$(git -C "$work/stt-src" rev-parse HEAD)" == "$stt_commit" ]]   || { echo "Klacks.Stt v$stt_version is not the pinned commit of deploy/stt-commit." >&2; exit 1; }
dotnet publish "$work/stt-src/Klacks.Stt/Klacks.Stt.csproj" -c Release -r linux-x64 --self-contained false \
  -p:UseAppHost=false -o "$stage/stt" -v quiet -nologo
rm -f "$stage/stt/appsettings.Development.json"

install -m 0644 "$src/INSTALL-WITH-AI.md" "$stage/INSTALL-WITH-AI.md"

cat > "$stage/RELEASE" <<EOF
version $version
commit $(git -C "$src" rev-parse "$commit")
stt $stt_version
stt-commit $stt_commit
go $go_version
distill-wa-sha256 $helper_sha
distill-sm-tag $sm_tag
distill-sm-sha256 $sm_sha
vault-extension-sha256 $extension_sha
EOF

tar -C "$out" -czf "$out/distill-$version.tar.gz" "distill-$version"
( cd "$out" && sha256sum "distill-$version.tar.gz" > "distill-$version.tar.gz.sha256" )
rm -rf "$stage"
echo "RELEASE_FILE=$out/distill-$version.tar.gz"
