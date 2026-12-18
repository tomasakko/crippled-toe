#!/usr/bin/env bash
# Copies the cyber design tokens (Dart output of ../design-system) into the app
# and formats them. CI runs this and fails if the copy is out of date.
#
#   cd app && tool/sync_tokens.sh
set -euo pipefail
cd "$(dirname "$0")/.."
src=../design-system/build-sample/dart
dst=lib/core/theme/tokens
mkdir -p "$dst"
cp "$src/tokens.dart" "$src/cyber_colors.dart" "$dst/"
dart format "$dst" >/dev/null
