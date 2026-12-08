#!/usr/bin/env bash
# scripts/check-apk-permissions.sh 의 시험 (architecture.md §12.11.7 B1 행, ADR-0054·0060).
#
# 사용법:
#   ./scripts/tests/check-apk-permissions-test.sh
#
# 하는 일: manifest 만 든 작은 APK를 aapt2 로 만들어(임시 폴더) 검사 스크립트의 종료 코드와 출력을 본다.
#   진짜 aapt 출력으로 시험하므로 aapt 출력 형식이 바뀌어도 여기서 잡힌다.
# 하지 않는 일: 도구 설치. aapt2·android.jar 가 없으면 위치를 알려 달라고 하고 멈춘다(종료 코드 2).
#
# 환경 변수(선택):
#   AAPT2         aapt2 실행 파일. 없으면 Android SDK build-tools 의 가장 높은 버전.
#   ANDROID_JAR   android.jar. 없으면 Android SDK platforms 의 가장 높은 버전.
#   AAPT          검사 스크립트가 쓰는 aapt (그 스크립트의 설명 참고).
#
# 종료 코드: 0 모두 통과, 1 실패한 시험이 있음, 2 도구 오류.
set -euo pipefail

readonly REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
readonly CHECK="$REPO_ROOT/scripts/check-apk-permissions.sh"
readonly SDK="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Android/Sdk}}"

fail_tool() { printf '오류: %s\n' "$*" >&2; exit 2; }

aapt2_bin="${AAPT2:-$(ls -d "$SDK"/build-tools/*/aapt2 2>/dev/null | sort -V | tail -n 1 || true)}"
[ -n "$aapt2_bin" ] && [ -x "$aapt2_bin" ] || fail_tool "aapt2를 찾을 수 없습니다. AAPT2=<aapt2 경로> 로 알려 주세요."
android_jar="${ANDROID_JAR:-$(ls -d "$SDK"/platforms/*/android.jar 2>/dev/null | sort -V | tail -n 1 || true)}"
[ -n "$android_jar" ] && [ -f "$android_jar" ] || fail_tool "android.jar를 찾을 수 없습니다. ANDROID_JAR=<경로> 로 알려 주세요."

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

readonly PKG="test.wordchain.perm"
readonly SCAN_OK='<uses-permission android:name="android.permission.BLUETOOTH_SCAN" android:usesPermissionFlags="neverForLocation"/>'
readonly SCAN_BARE='<uses-permission android:name="android.permission.BLUETOOTH_SCAN"/>'
readonly ADVERTISE='<uses-permission android:name="android.permission.BLUETOOTH_ADVERTISE"/>'
readonly CONNECT='<uses-permission android:name="android.permission.BLUETOOTH_CONNECT"/>'
readonly BILLING='<uses-permission android:name="com.android.vending.BILLING"/>'
readonly BLE_THREE="$SCAN_OK $ADVERTISE $CONNECT"
perm() { printf '<uses-permission android:name="%s"/>' "$1"; }

passed=0
failed=0

# case_apk <이름> <기대 종료 코드> <출력에 있어야 할 글(없으면 "")> <manifest 안에 넣을 요소들>
case_apk() {
    local name="$1" want_rc="$2" want_text="$3" body="$4"
    local dir="$work/$((passed + failed))" out rc=0
    mkdir -p "$dir"
    printf '<manifest xmlns:android="http://schemas.android.com/apk/res/android" package="%s">%s<application/></manifest>\n' \
        "$PKG" "$body" > "$dir/AndroidManifest.xml"
    if ! "$aapt2_bin" link --manifest "$dir/AndroidManifest.xml" -I "$android_jar" -o "$dir/t.apk" > "$dir/aapt2.log" 2>&1; then
        cat "$dir/aapt2.log" >&2
        fail_tool "시험용 APK를 만들지 못했습니다: $name"
    fi
    out="$("$CHECK" "$dir/t.apk" 2>&1)" || rc=$?
    if [ "$rc" -ne "$want_rc" ]; then
        printf '실패  %s — 종료 코드 %s (기대 %s)\n%s\n' "$name" "$rc" "$want_rc" "$out"
        failed=$((failed + 1)); return
    fi
    if [ -n "$want_text" ] && ! printf '%s\n' "$out" | grep -qF -- "$want_text"; then
        printf '실패  %s — 출력에 "%s" 가 없습니다\n%s\n' "$name" "$want_text" "$out"
        failed=$((failed + 1)); return
    fi
    printf '통과  %s\n' "$name"
    passed=$((passed + 1))
}

# --- 허용 ---
case_apk "권한 없음 → 통과"                         0 "(권한 없음)" ""
case_apk "블루투스 셋 → 통과"                       0 "BLUETOOTH_SCAN (neverForLocation)  허용" "$BLE_THREE"
case_apk "블루투스 셋 + BILLING → 통과"             0 "com.android.vending.BILLING  허용" "$BLE_THREE $BILLING"
case_apk "BILLING 만 → 통과"                        0 "" "$BILLING"
case_apk "앱 내부 권한(자기 패키지) → 통과"         0 "허용(앱 내부 권한)" \
    "$BLE_THREE $(perm "$PKG.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION")"

# --- 금지: 네트워크·위치·옛 블루투스 ---
case_apk "INTERNET → 실패"                          1 "android.permission.INTERNET  ✗ 네트워크 권한" \
    "$BLE_THREE $(perm android.permission.INTERNET)"
case_apk "ACCESS_NETWORK_STATE → 실패"              1 "네트워크 권한" \
    "$BLE_THREE $BILLING $(perm android.permission.ACCESS_NETWORK_STATE)"
case_apk "ACCESS_WIFI_STATE → 실패"                 1 "네트워크 권한" "$(perm android.permission.ACCESS_WIFI_STATE)"
case_apk "CHANGE_WIFI_MULTICAST_STATE → 실패"       1 "네트워크 권한" "$(perm android.permission.CHANGE_WIFI_MULTICAST_STATE)"
case_apk "ACCESS_FINE_LOCATION → 실패"              1 "위치 권한" "$BLE_THREE $(perm android.permission.ACCESS_FINE_LOCATION)"
case_apk "ACCESS_COARSE_LOCATION → 실패"            1 "위치 권한" "$BLE_THREE $(perm android.permission.ACCESS_COARSE_LOCATION)"
case_apk "ACCESS_BACKGROUND_LOCATION → 실패"        1 "위치 권한" "$(perm android.permission.ACCESS_BACKGROUND_LOCATION)"
case_apk "옛 BLUETOOTH → 실패"                      1 "옛 블루투스 권한" "$BLE_THREE $(perm android.permission.BLUETOOTH)"
case_apk "옛 BLUETOOTH_ADMIN → 실패"                1 "옛 블루투스 권한" "$BLE_THREE $(perm android.permission.BLUETOOTH_ADMIN)"

# --- 모르는 권한 ---
case_apk "모르는 권한(POST_NOTIFICATIONS) → 실패"   1 "허용 목록에 없는 권한" \
    "$BLE_THREE $(perm android.permission.POST_NOTIFICATIONS)"
case_apk "모르는 권한(CAMERA) → 실패"               1 "허용 목록에 없는 권한" "$(perm android.permission.CAMERA)"
case_apk "지어낸 이름의 권한 → 실패"                1 "허용 목록에 없는 권한" "$BLE_THREE $(perm com.example.SOMETHING_NEW)"
case_apk "다른 패키지의 내부 권한 → 실패"           1 "허용 목록에 없는 권한" \
    "$(perm other.app.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION)"
case_apk "uses-permission-sdk-23 의 금지 권한 → 실패" 1 "네트워크 권한" \
    "$BLE_THREE <uses-permission-sdk-23 android:name=\"android.permission.INTERNET\"/>"

# --- neverForLocation ---
case_apk "BLUETOOTH_SCAN 에 neverForLocation 없음 → 실패" 1 "neverForLocation 표시가 없습니다" \
    "$SCAN_BARE $ADVERTISE $CONNECT"
case_apk "BLUETOOTH_SCAN 두 번(하나는 표시 없음) → 실패"  1 "neverForLocation 표시가 없습니다" \
    "$SCAN_OK $SCAN_BARE $ADVERTISE $CONNECT"
case_apk "neverForLocation 이 다른 권한에만 → 실패"       1 "neverForLocation 표시가 없습니다" \
    "$SCAN_BARE <uses-permission android:name=\"android.permission.BLUETOOTH_CONNECT\" android:usesPermissionFlags=\"neverForLocation\"/>"

# --- 블루투스 하드웨어 필수 알림(실패 아님) ---
case_apk "bluetooth_le required=false → 알림 없이 통과" 0 "통과:" \
    "$BLE_THREE <uses-feature android:name=\"android.hardware.bluetooth_le\" android:required=\"false\"/>"
case_apk "bluetooth_le 필수 → 통과하되 알림"            0 "알림: android.hardware.bluetooth_le" \
    "$BLE_THREE <uses-feature android:name=\"android.hardware.bluetooth_le\"/>"

# --- 사용법·도구 오류 ---
rc=0; "$CHECK" > /dev/null 2>&1 || rc=$?
if [ "$rc" -eq 2 ]; then printf '통과  인자 없음 → 종료 코드 2\n'; passed=$((passed + 1))
else printf '실패  인자 없음 — 종료 코드 %s (기대 2)\n' "$rc"; failed=$((failed + 1)); fi
rc=0; "$CHECK" "$work/없는파일.apk" > /dev/null 2>&1 || rc=$?
if [ "$rc" -eq 2 ]; then printf '통과  없는 APK → 종료 코드 2\n'; passed=$((passed + 1))
else printf '실패  없는 APK — 종료 코드 %s (기대 2)\n' "$rc"; failed=$((failed + 1)); fi

printf '\n시험 %s개: 통과 %s, 실패 %s\n' "$((passed + failed))" "$passed" "$failed"
[ "$failed" -eq 0 ]
