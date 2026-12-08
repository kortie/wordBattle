#!/usr/bin/env bash
# android/app/libs/ 의 라이브러리 파일(BLE Proximity AAR·JAR)이 SHA256SUMS 와 같은지 확인한다 (ADR-0055).
#
# 사용법:
#   ./scripts/check-libs-checksums.sh [libs 폴더]      # 기본: android/app/libs
#
# scripts/gradlew.sh 가 Gradle 을 부르기 전에 이 검사를 돌린다. 맞지 않으면 빌드하지 않는다.
#
# 실패:
#   - SHA256SUMS 가 없다 / 비어 있다
#   - 적힌 파일이 없거나 체크섬이 다르다
#   - 폴더에 SHA256SUMS 에 적히지 않은 .aar·.jar 가 있다(확인되지 않은 파일이 빌드에 들어가지 않게)
# libs 폴더가 아예 없으면 통과한다(라이브러리를 넣기 전·뺀 뒤).
#
# 라이브러리를 올릴 때: 파일과 SHA256SUMS 를 함께 바꾼다(권한이나 딸린 의존성이 늘면 ADR 대상 — ADR-0055).
#   (cd android/app/libs && LC_ALL=C sha256sum *.aar *.jar > SHA256SUMS)
#
# 종료 코드: 0 통과, 1 체크섬 위반, 2 사용법·도구 오류.
set -euo pipefail

readonly REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
readonly LIBS_DIR="${1:-$REPO_ROOT/android/app/libs}"

command -v sha256sum > /dev/null 2>&1 || { printf '오류: sha256sum 을 찾을 수 없습니다.\n' >&2; exit 2; }

if [ ! -d "$LIBS_DIR" ]; then
    printf '라이브러리 폴더가 없습니다(검사할 것 없음): %s\n' "$LIBS_DIR"
    exit 0
fi

cd "$LIBS_DIR"
bad=0

if [ ! -s SHA256SUMS ]; then
    printf '실패: %s/SHA256SUMS 가 없거나 비어 있습니다.\n' "$LIBS_DIR" >&2
    exit 1
fi

if ! sha256sum --check --strict SHA256SUMS; then
    bad=1
fi

# SHA256SUMS 에 적히지 않은 .aar·.jar
listed="$(sed -E 's/^[0-9a-fA-F]+ [ *](\.\/)?//' SHA256SUMS)"
for f in *.aar *.jar; do
    [ -e "$f" ] || continue
    if ! printf '%s\n' "$listed" | grep -qxF -- "$f"; then
        printf '%s: SHA256SUMS 에 없는 파일\n' "$f"
        bad=1
    fi
done

if [ "$bad" -ne 0 ]; then
    printf '실패: android/app/libs 의 파일이 SHA256SUMS 와 맞지 않습니다 (ADR-0055). 빌드하지 않습니다.\n' >&2
    exit 1
fi
printf '통과: 라이브러리 파일이 SHA256SUMS 와 같습니다.\n'
