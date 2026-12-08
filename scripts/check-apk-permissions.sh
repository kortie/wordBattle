#!/usr/bin/env bash
# 빌드한 APK의 권한이 허용 목록 안에 있는지 확인한다 (ADR-0054, ADR-0060으로 개정, docs/ffi-contract.md §14.9).
#   "오프라인" = 인터넷 없음. 블루투스 세 권한과 Play 결제 권한만 허용하고, 그 밖의 권한이 하나라도 있으면 실패한다.
#
# 사용법:
#   ./scripts/check-apk-permissions.sh <APK 경로>
#
# 허용:
#   android.permission.BLUETOOTH_SCAN        (neverForLocation 표시가 있어야 한다)
#   android.permission.BLUETOOTH_ADVERTISE
#   android.permission.BLUETOOTH_CONNECT
#   com.android.vending.BILLING              (Play 결제 — 'coffee' 후원, ADR-0060)
#   <앱 패키지>.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION   (androidx가 넣는 앱 내부 권한 — 다른 앱·기기 기능에 닿지 않는다.
#                                             앱 패키지 이름은 APK의 manifest 에서 읽는다)
# 실패: 위 밖의 uses-permission 이 하나라도 있다(INTERNET, ACCESS_NETWORK_STATE, 위치, 옛 BLUETOOTH 등은 까닭을 적어 알린다.
#       결제 라이브러리가 딸려 넣는 네트워크 권한도 실패다),
#       BLUETOOTH_SCAN 에 neverForLocation 이 없다.
# 권한이 하나도 없는 APK는 통과한다(BLE 대결을 넣기 전).
# 알림(실패 아님): 블루투스 하드웨어(uses-feature android.hardware.bluetooth*)가 필수로 선언돼 있으면 한 줄로 알린다.
# 시험: ./scripts/tests/check-apk-permissions-test.sh
#
# **디버그 APK와 배포용 APK 둘 다** 통과가 출시 조건이다.
#
# 하는 일: `aapt dump xmltree <apk> AndroidManifest.xml` 로 병합된 manifest 를 읽는다
#   (`aapt dump permissions` 는 neverForLocation 표시를 보여 주지 않는다).
# 하지 않는 일: 도구 설치, APK 빌드. aapt가 없으면 위치를 알려 달라고 하고 멈춘다.
#
# 환경 변수(선택):
#   AAPT   aapt 실행 파일. 지정하지 않으면 ~/Android/Sdk/build-tools 의 가장 높은 버전을 쓴다.
#
# 종료 코드: 0 통과, 1 권한 위반, 2 사용법·도구 오류.
set -euo pipefail

readonly ALLOWED="android.permission.BLUETOOTH_SCAN
android.permission.BLUETOOTH_ADVERTISE
android.permission.BLUETOOTH_CONNECT
com.android.vending.BILLING"
readonly SCAN="android.permission.BLUETOOTH_SCAN"
readonly INTERNAL_SUFFIX=".DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"
# android:usesPermissionFlags 의 neverForLocation 비트
readonly NEVER_FOR_LOCATION=$((0x10000))

say()  { printf '%s\n' "$*"; }
fail() { printf '오류: %s\n' "$*" >&2; exit 2; }

find_aapt() {
    if [ -n "${AAPT:-}" ]; then printf '%s' "$AAPT"; return; fi
    local sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Android/Sdk}}" candidate
    candidate="$(ls -d "$sdk"/build-tools/*/aapt 2>/dev/null | sort -V | tail -n 1 || true)"
    if [ -n "$candidate" ]; then printf '%s' "$candidate"; return; fi
    command -v aapt 2>/dev/null || true
}

# 자주 섞여 들어오는 금지 권한의 까닭.
why_forbidden() { # $1 = 권한 이름
    case "$1" in
        android.permission.INTERNET|android.permission.ACCESS_NETWORK_STATE|\
        android.permission.ACCESS_WIFI_STATE|android.permission.CHANGE_WIFI_MULTICAST_STATE)
            printf '네트워크 권한 — 이 앱은 인터넷을 쓰지 않는다(R6)' ;;
        android.permission.ACCESS_FINE_LOCATION|android.permission.ACCESS_COARSE_LOCATION|\
        android.permission.ACCESS_BACKGROUND_LOCATION)
            printf '위치 권한 — 위치를 수집하지 않는다(ADR-0054)' ;;
        android.permission.BLUETOOTH|android.permission.BLUETOOTH_ADMIN)
            printf '옛 블루투스 권한 — API 31 이상의 세 권한만 쓴다(ADR-0053·0054)' ;;
        *)
            printf '허용 목록에 없는 권한' ;;
    esac
}

[ $# -eq 1 ] || { say "사용법: $0 <APK 경로>"; exit 2; }
readonly APK="$1"
[ -f "$APK" ] || fail "APK를 찾을 수 없습니다: $APK"

aapt_bin="$(find_aapt)"
[ -n "$aapt_bin" ] && [ -x "$aapt_bin" ] || fail "aapt를 찾을 수 없습니다. AAPT=<aapt 경로> 로 알려 주세요 (Android SDK build-tools 안에 있습니다)."

xmltree="$("$aapt_bin" dump xmltree "$APK" AndroidManifest.xml)" || fail "aapt 실행에 실패했습니다: $aapt_bin"

package="$(printf '%s\n' "$xmltree" | sed -n 's/^ *A: package="\([^"]*\)".*/\1/p' | head -n 1)"
[ -n "$package" ] || fail "manifest 에서 패키지 이름을 읽지 못했습니다(aapt 출력 형식이 바뀌었을 수 있습니다)."

# uses-permission / uses-permission-sdk-23 요소마다 "이름 플래그(16진수)" 한 줄. (mawk 에는 strtonum 이 없어 변환은 bash 가 한다.)
# 이름을 읽지 못한 요소는 "?" 로 적어 실패하게 한다(모르는 것을 통과시키지 않는다).
declared="$(printf '%s\n' "$xmltree" | awk '
    function flush() { if (inside) print (name == "" ? "?" : name), flags }
    /^ *E: / {
        flush(); inside = 0
        if ($2 == "uses-permission" || $2 == "uses-permission-sdk-23") { inside = 1; name = ""; flags = "0x0" }
        next
    }
    inside && /^ *A: android:name\(/ {
        if (match($0, /="[^"]*"/)) name = substr($0, RSTART + 2, RLENGTH - 3)
        next
    }
    inside && /^ *A: android:usesPermissionFlags\(/ {
        if (match($0, /\)0x[0-9a-fA-F]+ *$/)) { flags = substr($0, RSTART + 1); sub(/ *$/, "", flags) }
        next
    }
    END { flush() }
' | LC_ALL=C sort -u)"

say "== APK 권한 ($APK, 패키지 $package) =="
if [ -z "$declared" ]; then say "  (권한 없음)"; fi

violations=0
while read -r name flags; do
    [ -n "$name" ] || continue
    if [ "$name" = "$SCAN" ]; then
        if [ $(( flags & NEVER_FOR_LOCATION )) -eq 0 ]; then
            say "  $name  ✗ neverForLocation 표시가 없습니다"
            violations=1
        else
            say "  $name (neverForLocation)  허용"
        fi
    elif printf '%s\n' "$ALLOWED" | grep -qxF "$name"; then
        say "  $name  허용"
    elif [ "$name" = "$package$INTERNAL_SUFFIX" ]; then
        say "  $name  허용(앱 내부 권한)"
    else
        say "  $name  ✗ $(why_forbidden "$name")"
        violations=1
    fi
done <<< "$declared"

# 알림(실패 아님, ADR-0054 §2): 블루투스 하드웨어가 "필수"로 선언되면 BLE가 없는 기기에 앱이 깔리지 않는다(AI 대결도 못 한다).
# uses-feature 에 android:required 가 없으면 필수(true)다.
required_bt="$(printf '%s\n' "$xmltree" | awk '
    function flush() { if (inside && name ~ /^android\.hardware\.bluetooth/ && required) print name }
    /^ *E: / {
        flush(); inside = 0
        if ($2 == "uses-feature") { inside = 1; name = ""; required = 1 }
        next
    }
    inside && /^ *A: android:name\(/ {
        if (match($0, /="[^"]*"/)) name = substr($0, RSTART + 2, RLENGTH - 3)
        next
    }
    inside && /^ *A: android:required\(/ { if ($0 ~ /\)0x0 *$/) required = 0; next }
    END { flush() }
' | LC_ALL=C sort -u)"
if [ -n "$required_bt" ]; then
    while read -r feature; do
        say "  알림: $feature 가 필수(required)로 선언돼 있습니다 — BLE가 없는 기기에서 AI 대결도 할 수 없게 됩니다(ADR-0054)."
    done <<< "$required_bt"
fi

if [ "$violations" -ne 0 ]; then
    say "실패: 허용 목록(블루투스 세 권한 + Play 결제 권한) 밖의 권한이 있거나 BLUETOOTH_SCAN 에 neverForLocation 이 없습니다 (ADR-0054)." >&2
    exit 1
fi
say "통과: 권한이 허용 목록 안에 있습니다(네트워크·위치 권한 없음)."
