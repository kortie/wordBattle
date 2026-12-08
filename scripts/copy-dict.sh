#!/usr/bin/env bash
# 빌드된 사전 DB를 Android 앱의 assets/dict/ 로 복사한다 (docs/ffi-contract.md §14.9, ADR-0047).
#
# 사용법:
#   ./scripts/copy-dict.sh [원본 폴더 [대상 폴더]]
#
# 원본 폴더(기본값): unity/WordChainBattle/Assets/StreamingAssets/dict  — dict-builder 의 산출물
#   (`/dict-db-rebuild` 로 다시 만든다. dict-builder 의 출력 경로가 android/ 로 바뀌면 이 스크립트는 필요 없다.)
# 대상 폴더(기본값): android/app/src/main/assets/dict/  (words.sqlite, manifest.json, DATA_LICENSE.txt)
#
# 하는 일: manifest 의 크기·SHA-256 과 원본 DB 를 견준다 → 복사(임시 파일에 쓰고 이름 바꾸기) → 크기·해시 출력.
# 하지 않는 일: 사전 빌드, 커밋(사전 DB 는 커밋하지 않는다 — ADR-0023).
set -euo pipefail

readonly REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
readonly SRC_DIR="${1:-$REPO_ROOT/core/data/build/dict}"
readonly DEST_DIR="${2:-$REPO_ROOT/android/app/src/main/assets/dict}"
readonly MANIFEST="manifest.json"
readonly LICENSE="DATA_LICENSE.txt"

say()  { printf '%s\n' "$*"; }
fail() { printf '오류: %s\n' "$*" >&2; exit 1; }

[ -f "$SRC_DIR/$MANIFEST" ] || fail "manifest 가 없습니다: $SRC_DIR/$MANIFEST (먼저 dict-builder 로 사전을 빌드하세요)"
[ -f "$SRC_DIR/$LICENSE" ]  || fail "라이선스 파일이 없습니다: $SRC_DIR/$LICENSE (출처 표시 의무 — docs/dictionary-data.md)"
command -v python3 >/dev/null || fail "python3 가 필요합니다(manifest 읽기)."

# manifest 의 db.file / db.bytes / db.sha256 (계약 §9.1)
manifest_values="$(python3 -I - "$SRC_DIR/$MANIFEST" <<'PY'
import json, sys
db = json.load(open(sys.argv[1], encoding="utf-8"))["db"]
name = db["file"]
if "/" in name or "\\" in name or name.startswith("."):
    sys.exit("db.file is not a plain file name")
print(name); print(int(db["bytes"])); print(db["sha256"].lower())
PY
)" || fail "manifest 를 읽을 수 없습니다: $SRC_DIR/$MANIFEST"
db_file="$(sed -n 1p <<<"$manifest_values")"
db_bytes="$(sed -n 2p <<<"$manifest_values")"
db_sha256="$(sed -n 3p <<<"$manifest_values")"

[ -f "$SRC_DIR/$db_file" ] || fail "사전 DB 가 없습니다: $SRC_DIR/$db_file"
actual_bytes="$(stat -c %s "$SRC_DIR/$db_file")"
actual_sha256="$(sha256sum "$SRC_DIR/$db_file" | awk '{ print $1 }')"
[ "$actual_bytes" = "$db_bytes" ]   || fail "DB 크기가 manifest 와 다릅니다 ($actual_bytes ≠ $db_bytes). 사전을 다시 빌드하세요."
[ "$actual_sha256" = "$db_sha256" ] || fail "DB 의 SHA-256 이 manifest 와 다릅니다. 사전을 다시 빌드하세요."

install_file() { # $1 = 파일 이름
    local tmp
    tmp="$(mktemp "$DEST_DIR/.$1.XXXXXX")"
    cp "$SRC_DIR/$1" "$tmp"
    chmod 644 "$tmp"
    mv -f "$tmp" "$DEST_DIR/$1"
}

mkdir -p "$DEST_DIR"
# 앱은 manifest 를 보고 DB 를 고른다: DB 를 먼저, manifest 를 마지막에 둔다.
install_file "$db_file"
install_file "$LICENSE"
install_file "$MANIFEST"

say "복사: $DEST_DIR/"
say "  $db_file  $db_bytes 바이트  SHA-256 $db_sha256"
say "  $MANIFEST, $LICENSE"
say "이 폴더는 커밋하지 않습니다(.gitignore 에 android/app/src/main/assets/dict/ 가 있어야 합니다)."
