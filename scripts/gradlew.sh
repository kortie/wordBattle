#!/usr/bin/env bash
# android/gradlew 를 **격리된 Gradle 홈**으로 부른다 (ADR-0047).
#
# 사용법:
#   ./scripts/gradlew.sh :app:testDebugUnitTest
#   ./scripts/gradlew.sh :app:assembleDebug
#
# Gradle을 부르기 전에 android/app/libs 의 체크섬(SHA256SUMS)을 검사한다 — 맞지 않으면 멈춘다 (ADR-0055).
#
# Gradle은 항상 이 스크립트로 부른다. 사용자 홈의 ~/.gradle 은 읽지도 쓰지도 않는다
# (그 안의 gradle.properties 에 다른 프로젝트의 자격 증명이 있을 수 있다).
#
# 환경 변수(선택):
#   WC_GRADLE_USER_HOME   Gradle 홈의 위치. 지정하지 않으면 GRADLE_USER_HOME, 그것도 없으면
#                         ${XDG_CACHE_HOME:-~/.cache}/wordchain-gradle (저장소 밖이라 커밋될 일이 없다).
#                         ~/.gradle 을 가리키면 멈춘다.
#
# 사실: 첫 빌드는 Gradle 배포본과 의존성을 인터넷에서 받는다(개발 PC의 빌드 때 일 — 앱의 런타임 네트워크 금지와는 다르다).
# 받은 뒤에는 `--offline` 으로 빌드할 수 있다.
set -euo pipefail

readonly REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
readonly ANDROID_DIR="$REPO_ROOT/android"

fail() { printf '오류: %s\n' "$*" >&2; exit 2; }

[ -x "$ANDROID_DIR/gradlew" ] || fail "android/gradlew 가 없습니다: $ANDROID_DIR/gradlew"

gradle_home="${WC_GRADLE_USER_HOME:-${GRADLE_USER_HOME:-${XDG_CACHE_HOME:-$HOME/.cache}/wordchain-gradle}}"
mkdir -p "$gradle_home"
gradle_home="$(cd "$gradle_home" && pwd -P)"

# 사용자 홈의 ~/.gradle 은 쓰지 않는다(심볼릭 링크로 가리켜도 같다).
if [ -d "$HOME/.gradle" ] && [ "$gradle_home" = "$(cd "$HOME/.gradle" && pwd -P)" ]; then
    fail "Gradle 홈이 ~/.gradle 을 가리킵니다. WC_GRADLE_USER_HOME 으로 다른 폴더를 지정하세요."
fi
case "$gradle_home/" in
    "$HOME/.gradle/"*) fail "Gradle 홈이 ~/.gradle 안에 있습니다: $gradle_home" ;;
esac

# 라이브러리 파일(android/app/libs)의 체크섬을 먼저 본다. 맞지 않으면 빌드하지 않는다 (ADR-0055).
"$REPO_ROOT/scripts/check-libs-checksums.sh" > /dev/null \
    || fail "android/app/libs 의 체크섬 검사에 실패했습니다. ./scripts/check-libs-checksums.sh 로 확인하세요."

export GRADLE_USER_HOME="$gradle_home"
cd "$ANDROID_DIR"
exec ./gradlew "$@"
