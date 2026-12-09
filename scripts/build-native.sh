#!/usr/bin/env bash
# 네이티브 라이브러리(wordchain-jni → libwordchain_jni.so)를 빌드한다.
#   docs/ffi-contract.md §14.9, ADR-0043·0047 (NDK·산출물: ADR-0015·0017·0023)
#
# 사용법:
#   ./scripts/build-native.sh android   기기용 arm64-v8a (NDK r29) → android/app/src/main/jniLibs/arm64-v8a/
#   ./scripts/build-native.sh host      개발 PC(Linux)용 — JVM 단위 시험이 불러오는 .so (앱에는 들어가지 않는다)
#
# 하는 일: 빌드 → 검사(내보낸 기호가 계약의 11개뿐인가, android는 16KB 정렬) → 복사(android만) → 크기·SHA-256 출력.
# 하지 않는 일: 도구 설치(없으면 설치 명령을 알리고 멈춘다), 커밋(.so는 커밋하지 않는다).
#
# 환경 변수(선택):
#   ANDROID_NDK_HOME   NDK 위치. 기본값 ~/Android/Sdk/ndk/29.0.14206865. r29가 아니면 멈춘다.
#   WC_ANDROID_API     API 수준. 기본값은 android/gradle/libs.versions.toml 의 minSdk (지금 26).
#                      cargo-ndk의 기본값에 기대지 않는다(ADR-0047).
#
# 옛 방식(동결된 unity/ 용, unity/ 를 지울 때 함께 지운다 — ADR-0047):
#   ./scripts/build-native.sh editor    libwordchain_ffi.so → unity/.../Assets/Plugins/Editor/<호스트>/
#   Unity 기기용(Plugins/Android) 빌드는 없앴다. `android` 는 이제 네이티브 Android 앱용이다.
set -euo pipefail

readonly REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
readonly CORE_DIR="$REPO_ROOT/core"
readonly JNI_LIBS_DIR="$REPO_ROOT/android/app/src/main/jniLibs"
readonly VERSION_CATALOG="$REPO_ROOT/android/gradle/libs.versions.toml"
readonly CRATE="wordchain-jni"
readonly LIB_FILE="libwordchain_jni.so"
readonly PROFILE="ffi-release"
readonly NDK_MAJOR="29"
readonly DEFAULT_NDK="$HOME/Android/Sdk/ndk/29.0.14206865"
readonly ANDROID_TARGET="aarch64-linux-android"
readonly ANDROID_ABI="arm64-v8a"
# 내보내는 기호(docs/ffi-contract.md §14.6·§14.9·§15.4). 정렬된 순서로 둔다.
#   JNI 함수 5개 + C 함수 6개(ABI 4). wc_* 는 wordchain-ffi 를 rlib 으로 물어도 함께 내보내진다(2026-12-07 첫 빌드에서 확인).
#   Kotlin 은 JNI 함수 5개만 부른다.
readonly EXPECTED_SYMBOLS="Java_app_wordchain_bridge_NativeEngine_nativeAbiVersion
Java_app_wordchain_bridge_NativeEngine_nativeEngineApply
Java_app_wordchain_bridge_NativeEngine_nativeEngineFree
Java_app_wordchain_bridge_NativeEngine_nativeEngineNew
Java_app_wordchain_bridge_NativeEngine_nativeProgressApply
wc_abi_version
wc_engine_apply
wc_engine_free
wc_engine_new
wc_progress_apply
wc_string_free"
# 옛 Unity 에디터용 라이브러리(wordchain-ffi)가 내보내는 것: C 함수 6개뿐(ABI 4 — 동결된 Unity 쪽은 3을 기대하므로 쓰지 않는다).
readonly FFI_EXPECTED_SYMBOLS="wc_abi_version
wc_engine_apply
wc_engine_free
wc_engine_new
wc_progress_apply
wc_string_free"
readonly PLUGINS_DIR="$REPO_ROOT/unity/WordChainBattle/Assets/Plugins"

say()  { printf '%s\n' "$*"; }
fail() { printf '오류: %s\n' "$*" >&2; exit 1; }

usage() {
    say "사용법: $0 [android|host|editor]"
    say "  android  기기용 arm64-v8a 라이브러리 → android/app/src/main/jniLibs/arm64-v8a/"
    say "  host     개발 PC(Linux)용 라이브러리 (JVM 단위 시험용, 복사하지 않는다)"
    say "  editor   (옛 방식) 동결된 Unity 에디터용 libwordchain_ffi.so → Assets/Plugins/Editor/<호스트>/"
}

target_dir() {
    printf '%s' "${CARGO_TARGET_DIR:-$CORE_DIR/target}"
}

# 빌드한 사람의 폴더 이름이 라이브러리 안(패닉 위치 문자열)에 남지 않게 경로를 바꿔 넣는다.
# 같은 소스면 어느 PC에서 빌드해도 같은 문자열이 된다.
remap_flags() {
    local cargo_home="${CARGO_HOME:-$HOME/.cargo}"
    local rustup_home="${RUSTUP_HOME:-$HOME/.rustup}"
    printf '%s' "--remap-path-prefix=$REPO_ROOT=wordchain --remap-path-prefix=$cargo_home=cargo --remap-path-prefix=$rustup_home=rustup"
}

ndk_home() {
    printf '%s' "${ANDROID_NDK_HOME:-$DEFAULT_NDK}"
}

ndk_tool() { # $1 = 도구 이름(llvm-nm 등). 있으면 경로를 출력한다.
    local candidate
    for candidate in "$(ndk_home)"/toolchains/llvm/prebuilt/*/bin/"$1"; do
        if [ -x "$candidate" ]; then printf '%s' "$candidate"; return 0; fi
    done
    return 1
}

# 내보낸(동적) 기호 가운데 정의된 것의 이름을 정렬해 출력한다.
# 링커가 만드는 절대 기호(형 A: __bss_start, _end 등)는 코드가 내보낸 것이 아니므로 뺀다.
exported_symbols() { # $1 = .so
    local nm
    nm="$(ndk_tool llvm-nm || command -v llvm-nm || command -v nm || true)"
    [ -n "$nm" ] || fail "llvm-nm 또는 nm이 필요합니다."
    "$nm" -D --defined-only "$1" | awk '$(NF-1) != "A" { print $NF }' | sed 's/@.*//' | LC_ALL=C sort -u
}

check_symbols() { # $1 = .so, $2 = 기대 목록(없으면 JNI 라이브러리의 것)
    local actual expected="${2:-$EXPECTED_SYMBOLS}"
    actual="$(exported_symbols "$1")"
    if [ "$actual" != "$expected" ]; then
        say "내보낸 기호가 계약과 다릅니다." >&2
        say "--- 기대" >&2; say "$expected" >&2
        say "--- 실제" >&2; say "$actual" >&2
        exit 1
    fi
    say "기호 검사: 통과 (내보낸 기호 $(printf '%s\n' "$actual" | wc -l)개)"
}

# 모든 LOAD 구간의 정렬이 16KB(0x4000) 이상인지 본다(Android 15+의 16KB 페이지 기기).
check_16kb_alignment() { # $1 = .so
    local readelf aligns align
    readelf="$(ndk_tool llvm-readelf || command -v llvm-readelf || command -v readelf || true)"
    [ -n "$readelf" ] || fail "llvm-readelf 또는 readelf가 필요합니다."
    aligns="$("$readelf" -lW "$1" | awk '$1 == "LOAD" { print $NF }')"
    [ -n "$aligns" ] || fail "LOAD 구간을 찾지 못했습니다: $1"
    for align in $aligns; do
        if [ $((align)) -lt $((0x4000)) ]; then
            fail "16KB 정렬이 아닙니다 (LOAD 정렬 $align). 링커 인자 -Wl,-z,max-page-size=16384 를 확인하세요."
        fi
    done
    say "16KB 정렬 검사: 통과 (LOAD 정렬: $(printf '%s' "$aligns" | tr '\n' ' '))"
}

# 열려 있는 라이브러리를 제자리에서 덮어쓰지 않는다: 같은 폴더의 임시 파일에 쓰고 이름을 바꾼다.
install_lib() { # $1 = 빌드된 .so, $2 = 대상 폴더
    local src="$1" dest_dir="$2" name tmp
    name="$(basename "$src")"
    mkdir -p "$dest_dir"
    tmp="$(mktemp "$dest_dir/.$name.XXXXXX")"
    cp "$src" "$tmp"
    chmod 644 "$tmp"
    mv -f "$tmp" "$dest_dir/$name"
    say "복사: $dest_dir/$name"
    say "크기: $(stat -c %s "$dest_dir/$name") 바이트"
    say "SHA-256: $(sha256sum "$dest_dir/$name" | awk '{ print $1 }')"
}

# API 수준: WC_ANDROID_API, 없으면 버전 목록의 minSdk. 한 곳(libs.versions.toml)에서 읽는다.
android_api() {
    local api="${WC_ANDROID_API:-}"
    if [ -z "$api" ]; then
        [ -f "$VERSION_CATALOG" ] || fail "버전 목록이 없습니다: $VERSION_CATALOG (WC_ANDROID_API 로 API 수준을 지정하세요)"
        api="$(sed -n 's/^minSdk *= *"\([0-9][0-9]*\)".*/\1/p' "$VERSION_CATALOG" | head -n 1)"
        [ -n "$api" ] || fail "버전 목록에서 minSdk 를 찾지 못했습니다: $VERSION_CATALOG"
    fi
    case "$api" in
        ''|*[!0-9]*) fail "API 수준이 숫자가 아닙니다: $api" ;;
    esac
    printf '%s' "$api"
}

build_host() {
    [ "$(uname -s)" = "Linux" ] || fail "호스트용 빌드는 지금 Linux 만 지원합니다."
    command -v cargo >/dev/null || fail "cargo가 필요합니다."
    local built
    say "== 호스트용 빌드 (linux-$(uname -m), profile $PROFILE) =="
    (cd "$CORE_DIR" && RUSTFLAGS="${RUSTFLAGS:-} $(remap_flags)" \
        cargo build --profile "$PROFILE" -p "$CRATE")
    built="$(target_dir)/$PROFILE/$LIB_FILE"
    [ -f "$built" ] || fail "빌드 산출물이 없습니다: $built"
    check_symbols "$built"
    say "산출물: $built"
    say "크기: $(stat -c %s "$built") 바이트"
    say "SHA-256: $(sha256sum "$built" | awk '{ print $1 }')"
    say "JVM 단위 시험은 이 파일을 절대 경로로 불러옵니다(앱에는 들어가지 않습니다)."
}

# 옛 방식: 동결된 Unity 프로젝트의 에디터 Play 모드용(libwordchain_ffi.so). unity/ 를 지울 때 함께 지운다.
build_editor() {
    [ "$(uname -s)" = "Linux" ] || fail "에디터용 빌드는 지금 Linux 호스트만 지원합니다."
    command -v cargo >/dev/null || fail "cargo가 필요합니다."
    [ -d "$PLUGINS_DIR" ] || fail "unity/ 가 없습니다(제거됐다면 이 방식도 지우세요): $PLUGINS_DIR"
    local built
    say "== (옛 방식) Unity 에디터용 빌드 (linux-$(uname -m), profile $PROFILE) =="
    (cd "$CORE_DIR" && RUSTFLAGS="${RUSTFLAGS:-} $(remap_flags)" \
        cargo build --profile "$PROFILE" -p wordchain-ffi)
    built="$(target_dir)/$PROFILE/libwordchain_ffi.so"
    [ -f "$built" ] || fail "빌드 산출물이 없습니다: $built"
    check_symbols "$built" "$FFI_EXPECTED_SYMBOLS"
    install_lib "$built" "$PLUGINS_DIR/Editor/linux-$(uname -m)"
}

build_android() {
    command -v cargo >/dev/null || fail "cargo가 필요합니다."
    local ndk missing=0
    ndk="$(ndk_home)"

    if [ ! -f "$ndk/source.properties" ]; then
        say "NDK를 찾지 못했습니다: $ndk" >&2
        say "  Android Studio의 SDK Manager에서 NDK 29.0.14206865 (r29)를 설치하거나," >&2
        say "  ANDROID_NDK_HOME으로 r29의 위치를 알려 주세요." >&2
        missing=1
    else
        local revision
        revision="$(sed -n 's/^Pkg\.Revision *= *//p' "$ndk/source.properties")"
        case "$revision" in
            "$NDK_MAJOR".*) say "NDK: $ndk (r$NDK_MAJOR, $revision)" ;;
            *) fail "NDK가 r$NDK_MAJOR가 아닙니다 ($revision, $ndk). ADR-0023은 r29를 씁니다." ;;
        esac
    fi
    if ! rustup target list --installed 2>/dev/null | grep -qx "$ANDROID_TARGET"; then
        say "Rust 타깃 $ANDROID_TARGET 이 설치돼 있지 않습니다. 설치 명령:" >&2
        say "  rustup target add $ANDROID_TARGET" >&2
        missing=1
    fi
    local use_cargo_ndk=1
    if ! cargo ndk --version >/dev/null 2>&1; then
        # cargo-ndk 없이도 NDK의 clang을 직접 링커·C 컴파일러로 써서 빌드한다(2026-12-04 사용자 결정: ~/Android/Sdk 사용).
        use_cargo_ndk=0
        say "cargo-ndk가 없어 NDK clang을 직접 씁니다."
    fi
    if [ "$missing" -ne 0 ]; then
        say "" >&2
        say "이 스크립트는 도구를 설치하지 않습니다. 위 명령을 실행한 뒤 다시 실행하세요." >&2
        exit 2
    fi

    local api built
    api="$(android_api)"
    say "== Android 빌드 ($ANDROID_ABI, API $api, profile $PROFILE) =="
    # 16KB 페이지 정렬을 링커에 명시한다(r28 이후 기본값이지만 기본값에 기대지 않는다).
    if [ "$use_cargo_ndk" -eq 1 ]; then
        (cd "$CORE_DIR" && ANDROID_NDK_HOME="$ndk" \
            RUSTFLAGS="${RUSTFLAGS:-} $(remap_flags) -C link-arg=-Wl,-z,max-page-size=16384" \
            cargo ndk --target "$ANDROID_ABI" --platform "$api" \
            build --profile "$PROFILE" -p "$CRATE")
    else
        local llvm_bin="$ndk/toolchains/llvm/prebuilt/linux-x86_64/bin"
        local clang="$llvm_bin/aarch64-linux-android${api}-clang"
        [ -x "$clang" ] || fail "NDK clang이 없습니다: $clang (WC_ANDROID_API=$api)"
        (cd "$CORE_DIR" && ANDROID_NDK_HOME="$ndk" \
            CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER="$clang" \
            CC_aarch64_linux_android="$clang" \
            AR_aarch64_linux_android="$llvm_bin/llvm-ar" \
            RUSTFLAGS="${RUSTFLAGS:-} $(remap_flags) -C link-arg=-Wl,-z,max-page-size=16384" \
            cargo build --target "$ANDROID_TARGET" --profile "$PROFILE" -p "$CRATE")
    fi
    built="$(target_dir)/$ANDROID_TARGET/$PROFILE/$LIB_FILE"
    [ -f "$built" ] || fail "빌드 산출물이 없습니다: $built"
    check_symbols "$built"
    check_16kb_alignment "$built"
    install_lib "$built" "$JNI_LIBS_DIR/$ANDROID_ABI"
    say "이 파일은 커밋하지 않습니다(.gitignore 에 android/app/src/main/jniLibs/ 가 있어야 합니다)."
}

case "${1:-}" in
    android) build_android ;;
    host)    build_host ;;
    editor)  build_editor ;;
    -h|--help|help) usage ;;
    *) usage >&2; exit 64 ;;
esac
