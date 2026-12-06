#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds distill-sm (the helper) and sm-probe (the offline probe) for linux/amd64 or linux/arm64 natively: libsignal_ffi.a with
# Rust, then vet, tests (with -race) and the guard against it, then both Go programs with cgo, then the probe's offline self-test.
#   $1  target architecture, amd64 or arm64 (must match the machine)
#   $2  fixed absolute build root (default /opt/dsm); every path that can reach an output lives under it; must be empty
#   $3  true (default) or false: embed the git commit, its time and the dirty flag in distill-sm (-buildvcs). The helper's
#       builtUtc is the commit time, so a build for use needs true and a clean tree (the script refuses a dirty one). false is for
#       a local loop on a drive where git is slow (WSL on /mnt/c); builtUtc is then 1970-01-01. sm-probe never embeds it.
# Needs on PATH: git, curl, unzip, sha256sum, gcc/g++, cmake, ninja, libclang (bindgen), zlib headers, Go (go.mod toolchain).
set -euo pipefail

arch="${1:?usage: build-linux.sh amd64|arm64 [root] [true|false]}"
root="${2:-/opt/dsm}"
buildvcs="${3:-true}"
case "$buildvcs" in true | false) ;; *) echo "buildvcs must be true or false, not $buildvcs" >&2; exit 2 ;; esac
sm_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
pins="$sm_dir/scripts/pins.txt"

require_clean_tree() {
  [ "$buildvcs" = true ] || return 0
  local dirty
  dirty="$(git -C "$sm_dir" status --porcelain)"
  if [ -n "$dirty" ]; then
    echo "working tree not clean ($1): vcs.modified would lie; pass false as the third argument for a local build" >&2
    printf '%s\n' "$dirty" >&2
    exit 1
  fi
}

pin() { awk -v n="$1" '$1 == n { print $2 }' "$pins"; }
pin_url() { awk -v n="$1" '$1 == n { print $3 }' "$pins"; }

case "$arch" in
  amd64) rust_arch=x86_64 ;;
  arm64) rust_arch=aarch64 ;;
  *) echo "unknown arch $arch" >&2; exit 2 ;;
esac
case "$(uname -m)" in
  x86_64) host_arch=amd64 ;;
  aarch64) host_arch=arm64 ;;
  *) host_arch="$(uname -m)" ;;
esac
[ "$host_arch" = "$arch" ] || { echo "native build only: host is $host_arch, target is $arch" >&2; exit 1; }
triple="$rust_arch-unknown-linux-gnu"
triple_us="${triple//-/_}"

if [ -d "$root" ] && [ -n "$(ls -A "$root")" ]; then echo "build root $root is not empty" >&2; exit 1; fi
require_clean_tree "checkout is dirty"
for d in dl tc src cargo rustup target gomod gocache out; do mkdir -p "$root/$d"; done

fetch() {
  local name="$1" url want file got
  want="$(pin "$name")"; url="$(pin_url "$name")"
  [ -n "$want" ] && [ -n "$url" ] || { echo "no download pin $name" >&2; exit 1; }
  file="$root/dl/$(basename "$url")"
  curl -fsSL --retry 3 -o "$file" "$url"
  got="$(sha256sum "$file" | cut -d' ' -f1)"
  [ "$got" = "$want" ] || { echo "sha256 mismatch for $name: got $got, pinned $want" >&2; exit 1; }
  echo "verified $name $got" >&2
  printf '%s\n' "$file"
}

protoc_zip="$(fetch "protoc_linux-$arch")"
unzip -q "$protoc_zip" -d "$root/tc/protoc"
# prost reads PROTOC; protobuf-parse (rust-protobuf) only searches PATH.
export PROTOC="$root/tc/protoc/bin/protoc" PATH="$root/tc/protoc/bin:$PATH"

export RUSTUP_HOME="$root/rustup" CARGO_HOME="$root/cargo"
rustup_init="$(fetch "rustup_$triple")"
chmod +x "$rustup_init"
"$rustup_init" -y --no-modify-path --profile minimal --default-toolchain none --default-host "$triple"
export PATH="$CARGO_HOME/bin:$PATH"

src="$root/src/libsignal"
commit="$(pin libsignal_commit)"
git init -q "$src"
git -C "$src" fetch -q --depth 1 https://github.com/signalapp/libsignal.git "$commit"
git -C "$src" checkout -q --detach FETCH_HEAD
[ "$(git -C "$src" rev-parse HEAD)" = "$commit" ] || { echo "libsignal is not at $commit" >&2; exit 1; }
toolchain="$(tr -d '[:space:]' < "$src/rust-toolchain")"
[ "$toolchain" = "$(pin rust_version)" ] || { echo "libsignal wants Rust $toolchain, pins.txt says $(pin rust_version)" >&2; exit 1; }
rustup toolchain install "$toolchain" --profile minimal

prefix_map="-ffile-prefix-map=$root=/b"
export CMAKE_GENERATOR=Ninja RUSTC_WRAPPER="" CARGO_INCREMENTAL=0
export SOURCE_DATE_EPOCH="$(pin source_date_epoch)"
export CARGO_TARGET_DIR="$root/target"
export RUSTFLAGS="-Ctarget-feature=-crt-static --print=native-static-libs --remap-path-prefix=$root=/b"
export "CFLAGS_$triple_us=$prefix_map" "CXXFLAGS_$triple_us=$prefix_map"

start=$SECONDS
(cd "$src" && cargo build -p libsignal-ffi --release --locked --target "$triple")
rust_seconds=$((SECONDS - start))
lib_dir="$CARGO_TARGET_DIR/$triple/release"
ffi="$lib_dir/libsignal_ffi.a"
[ -f "$ffi" ] || { echo "missing $ffi" >&2; exit 1; }

go_toolchain="$(awk '$1 == "toolchain" { print $2 }' "$sm_dir/go.mod")"
export GOTOOLCHAIN=local GOMODCACHE="$root/gomod" GOCACHE="$root/gocache" GOFLAGS=-mod=readonly
[ "$(go env GOVERSION)" = "$go_toolchain" ] || { echo "Go is $(go env GOVERSION), go.mod wants $go_toolchain" >&2; exit 1; }
export CGO_ENABLED=1 GOOS=linux GOARCH="$arch"
export CGO_CFLAGS="-O2 $prefix_map"
# cflags.go of libsignalgo adds -lsignal_ffi -ldl -lm -lz -lstdc++.
export CGO_LDFLAGS="-L$lib_dir"
bin="$root/out/distill-sm"
probe="$root/out/sm-probe"
(
  cd "$sm_dir"
  go mod download
  go mod verify
  go vet ./...
  # ./... includes ./guard (the Signal guard of E7, type-checked with cgo for this runner's own target).
  packages="$(go list ./...)"
  grep -qx 'github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/guard' <<<"$packages" || { echo "the guard package is not part of ./..." >&2; exit 1; }
  go test -race -count=1 ./...
  require_clean_tree "vet or tests left files"
  go build -trimpath -buildvcs="$buildvcs" -ldflags '-s -w -buildid=' -o "$bin" ./cmd/distill-sm
  go build -trimpath -buildvcs=false -ldflags '-s -w -buildid=' -o "$probe" ./cmd/sm-probe
)

self_test="$("$probe" --self-test)"
printf '%s\n' "$self_test"
grep -qxF "libsignal $(pin libsignal_version)" <<<"$self_test" || { echo "self-test does not report libsignal $(pin libsignal_version)" >&2; exit 1; }

{
  echo "target=linux-$arch"
  echo "ffi_sha256=$(sha256sum "$ffi" | cut -d' ' -f1)"
  echo "ffi_size=$(stat -c %s "$ffi")"
  echo "bin_sha256=$(sha256sum "$bin" | cut -d' ' -f1)"
  echo "bin_size=$(stat -c %s "$bin")"
  echo "probe_sha256=$(sha256sum "$probe" | cut -d' ' -f1)"
  echo "probe_size=$(stat -c %s "$probe")"
  echo "rust_seconds=$rust_seconds"
} > "$root/out/hashes.txt"
cat "$root/out/hashes.txt"
