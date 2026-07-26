#!/usr/bin/env sh
set -eu

if [ "$#" -ne 1 ]; then
    printf '%s\n' "usage: $0 <linux-x64-tar-gzip>" >&2
    exit 2
fi

archive_path=$1
script_root=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
package_root=$(mktemp -d)
test_root=$(mktemp -d)

cleanup()
{
    rm -rf -- "$package_root" "$test_root"
}
trap cleanup EXIT HUP INT TERM

tar -xzf "$archive_path" -C "$package_root"
test -x "$package_root/Shrink2Post/Shrink2Post"
test -x "$package_root/Shrink2Post/install-local.sh"

sh "$script_root/linux-shell-integration-test.sh" \
    "$package_root/Shrink2Post" \
    "$test_root"

printf '%s\n' "Linux release package test passed."
