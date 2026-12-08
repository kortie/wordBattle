#!/usr/bin/env bash
# scripts/check-libs-checksums.sh 의 시험 (ADR-0055: "파일을 한 바이트 바꾸면 빌드 실패").
#
# 사용법:
#   ./scripts/tests/check-libs-checksums-test.sh
#
# 임시 폴더에 가짜 라이브러리 파일을 만들어 본다. 저장소의 android/app/libs 는 건드리지 않는다.
# 종료 코드: 0 모두 통과, 1 실패한 시험이 있음.
set -euo pipefail

readonly REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
readonly CHECK="$REPO_ROOT/scripts/check-libs-checksums.sh"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
passed=0
failed=0

fresh() { # 새 폴더에 파일 둘 + 맞는 SHA256SUMS
    local d; d="$(mktemp -d -p "$work")"
    printf 'aaaa' > "$d/a-0.1.0.aar"
    printf 'bbbb' > "$d/b-0.1.0.jar"
    (cd "$d" && sha256sum a-0.1.0.aar b-0.1.0.jar > SHA256SUMS)
    printf '%s' "$d"
}
expect() { # <이름> <기대 종료 코드> <폴더>
    local rc=0
    "$CHECK" "$3" > "$work/out.txt" 2>&1 || rc=$?
    if [ "$rc" -eq "$2" ]; then printf '통과  %s\n' "$1"; passed=$((passed + 1))
    else printf '실패  %s — 종료 코드 %s (기대 %s)\n' "$1" "$rc" "$2"; cat "$work/out.txt"; failed=$((failed + 1)); fi
}

d="$(fresh)";                                         expect "맞는 파일 → 통과" 0 "$d"
d="$(fresh)"; printf 'aaab' > "$d/a-0.1.0.aar";       expect "한 바이트 바뀐 파일 → 실패" 1 "$d"
d="$(fresh)"; rm "$d/b-0.1.0.jar";                    expect "적힌 파일이 없음 → 실패" 1 "$d"
d="$(fresh)"; printf 'cccc' > "$d/c-9.9.9.aar";       expect "적히지 않은 .aar → 실패" 1 "$d"
d="$(fresh)"; printf 'cccc' > "$d/c-9.9.9.jar";       expect "적히지 않은 .jar → 실패" 1 "$d"
d="$(fresh)"; rm "$d/SHA256SUMS";                     expect "SHA256SUMS 없음 → 실패" 1 "$d"
d="$(fresh)"; : > "$d/SHA256SUMS";                    expect "SHA256SUMS 비어 있음 → 실패" 1 "$d"
d="$(fresh)"; printf '깨진 줄\n' >> "$d/SHA256SUMS";  expect "SHA256SUMS 에 깨진 줄 → 실패" 1 "$d"
d="$(fresh)"; printf '문서\n' > "$d/README.md";        expect "문서 파일(.md)은 적히지 않아도 통과" 0 "$d"
                                                      expect "폴더 없음 → 통과" 0 "$work/없는폴더"
                                                      expect "저장소의 android/app/libs → 통과" 0 "$REPO_ROOT/android/app/libs"

printf '\n시험 %s개: 통과 %s, 실패 %s\n' "$((passed + failed))" "$passed" "$failed"
[ "$failed" -eq 0 ]
