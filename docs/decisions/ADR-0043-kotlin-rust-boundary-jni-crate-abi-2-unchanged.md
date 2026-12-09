# ADR-0043: Kotlin ↔ Rust 경계 — 새 크레이트 `wordchain-jni`(`jni` 크레이트)가 기존 C 함수를 감싼다. JSON 계약과 ABI 2는 그대로, 사전은 앱 내부 저장소로 복사, `Tick`은 Kotlin 코루틴

- 상태: 승인(Accepted) — 보완 → [ADR-0064](ADR-0064-experience-points-and-levels.md)(JNI 함수 다섯, C 함수 여섯, ABI 4 — 2026-12-09). 2026-12-07 사용자 결정(JNI 크레이트 `wordchain-jni`). **제목과 본문의 "ABI 2 그대로"는 이 ADR만의 범위다 — 같은 날 승인된 [ADR-0050](ADR-0050-ai-opponent-wordchain-ai-crate-and-contract.md)으로 ABI 상수는 `3`이 된다**(JNI 함수 4개와 C 함수 5개의 모양은 이 ADR 그대로). 파일 이름의 `abi-2-unchanged`는 제안 때의 것이다. JNI 시그니처의 확정은 ② 계약(`ffi-contract.md` §14 — 제안)
- 날짜: 2026-12-07
- 결정자: 사용자 결정 (2026-12-07 승인, 오케스트레이터 전달 — 추천안 그대로. 시그니처는 ② 계약 단계에서 `ffi-bridge` 검토 뒤 확정)
- 관련 요구사항: R6
- 관련 ADR: [ADR-0041](ADR-0041-client-pivot-unity-to-native-android.md)(선회), [ADR-0002](ADR-0002-dictionary-storage-sqlite.md)(사전 번들·첫 실행 복사), [ADR-0007](ADR-0007-dependencies.md)(의존성 — `jni` 추가), [ADR-0023](ADR-0023-build-environment-ndk-r29-unity-version-artifacts-not-committed.md)(NDK r29), [ADR-0025](ADR-0025-no-dead-end-word-on-first-move.md)(ABI 2), [ADR-0045](ADR-0045-r1-change-single-balloon-battle.md)(`battle_mode` 값)

## 맥락

Unity는 P/Invoke로 C 함수 다섯 개(`wc_abi_version`, `wc_engine_new`, `wc_engine_apply`, `wc_string_free`, `wc_engine_free`)를 직접 불렀다. Kotlin(JVM/ART)은 C 함수를 직접 부를 수 없고 **JNI**를 거쳐야 한다. 그래서 얇은 층 하나가 더 필요하다.

지켜야 할 것: Rust 코어·사전·한글 크레이트는 바꾸지 않는다. 명령·이벤트 JSON(ABI 2)은 바꾸지 않는다. 경계에서 패닉이 넘어가지 않는다. Rust가 할당한 문자열은 Rust가 해제한다. 런타임 네트워크 호출이 없다.

## 결정 기준

- 계약(JSON, C 함수, ABI 2)과 이미 통과한 Rust 시험을 그대로 두는가
- 안전하지 않은 코드(`unsafe`, C)의 양과 그것을 시험할 수 있는가
- 새 의존성·새 도구의 수, 빌드의 단순함(산출물 `.so`의 수, Gradle이 NDK를 불러야 하는가)
- 문자열 인코딩의 함정(JNI의 변형 UTF-8)

## 대안 — Kotlin이 Rust를 부르는 방법

### A. 새 Rust 크레이트 `wordchain-jni` + `jni` 크레이트 (권장)
- `wordchain-jni`(cdylib)가 `wordchain-ffi`를 Rust 라이브러리(rlib)로 물고, JNI 함수(`Java_…`) 안에서 기존 `wc_*` 함수를 **그대로** 부른다. APK에는 `libwordchain_jni.so` 하나만 들어간다.
- 장점: C 코드가 없다. `wordchain-ffi`와 그 시험(패닉 차단, poison, 오류 JSON, 1 MiB 상한)이 한 글자도 바뀌지 않고 그대로 쓰인다. Gradle이 NDK·CMake를 부르지 않는다(지금처럼 `build-native.sh`가 `.so`를 만들어 넣는다). 개발 PC용으로도 빌드할 수 있어 **JVM 단위 시험에서 진짜 엔진을 불러 볼 수 있다**(Unity의 에디터용 빌드를 대신한다).
- 단점: 새 의존성 `jni`(+ 딸린 크레이트). 내보내는 기호 검사가 바뀐다(`wc_*` 다섯 개 → JNI 함수 포함).

### B. 손으로 쓴 C JNI 끼움쇠(shim)를 기존 `libwordchain_ffi.so` 위에
- 장점: Rust 쪽 새 의존성이 없다. `libwordchain_ffi.so`와 기호 검사가 그대로다.
- 단점: 저장소에 C가 들어온다(`#![forbid(unsafe_code)]`의 정신과 반대 방향, 시험 수단이 없다). Gradle이 CMake·NDK를 불러야 해서 "Rust는 r29, Gradle은 무엇"이라는 문제가 다시 생긴다(ADR-0023의 보충과 같은 종류). `.so`가 둘이 되고 불러오는 순서를 맞춰야 한다.

### C. `jni` 크레이트 없이 Rust로 JNI 함수 표를 직접 선언
- 장점: 의존성 없음.
- 단점: `JNIEnv`의 함수 표(200개가 넘는 칸의 순서)를 손으로 옮겨 적어야 하고 틀리면 조용히 깨진다. **채택하지 않는다.**

### D. JNA(Java Native Access)로 C 함수를 직접 부름
- 장점: 끼움쇠 코드가 아예 없다.
- 단점: 새 Android 의존성이 자기 네이티브 라이브러리를 함께 싣는다. 라이선스 조건을 확인해야 한다(`⚠️ 확인 필요`). 리플렉션 기반이라 코드 줄이기 설정이 필요하다.

### E. UniFFI 등 바인딩 생성기
- 단점: JSON 한 통로라는 계약 자체를 바꾼다. 도구와 생성 코드가 는다. **채택하지 않는다.**

## 결정

**권장안: A.**

### 1. 층

```
Kotlin (android/)
  ui  ──▶  game(BattleSession 등)  ──▶  bridge.WordChainEngine (인터페이스)
                                          ├─ NativeWordChainEngine ──▶ NativeEngine(external fun) ─┐
                                          └─ FakeWordChainEngine (시험용)                           │ JNI
Rust (core/)                                                                                        │
  wordchain-jni  (새 크레이트, cdylib: libwordchain_jni.so, JNI 함수만) ◀──────────────────────────┘
      └─ wordchain-ffi (rlib — wc_* 다섯 함수, 그대로)
            ├─ wordchain-core ─ wordchain-hangul
            └─ wordchain-dict
```

- `wordchain-jni`에는 **판정도 JSON 해석도 없다.** 하는 일은 바이트 배열 ↔ C 문자열 변환과 `wc_*` 호출뿐이다(P5 "FFI는 얇게").
- `#![forbid(unsafe_code)]`의 예외는 `wordchain-ffi`와 `wordchain-jni` 둘이 된다(`CLAUDE.md` §5 문구 변경 — ADR-0047). lint는 `wordchain-ffi`와 같은 것을 둔다(`ffi-contract.md` §1.1의 표).
- 의존 방향: `wordchain-jni → wordchain-ffi`. `wordchain-jni`의 의존성 트리에 `quick-xml`·`sha2`·`clap`이 없어야 한다(`architecture.md` §3.2 규칙 2와 같은 검사).

### 2. JNI 함수 [제안 — ② 계약 단계에서 확정]

Kotlin 쪽 선언(브리지 패키지 안, 다른 곳에서 부르지 않는다):

```kotlin
internal object NativeEngine {
    external fun nativeAbiVersion(): Int
    /** 성공: 0이 아닌 핸들. 실패: 0을 돌려주고 outError[0]에 오류 응답 JSON(UTF-8)을 넣는다. outError의 길이는 1. */
    external fun nativeEngineNew(dictDbPathUtf8: ByteArray, outError: Array<ByteArray?>): Long
    /** 응답 JSON(UTF-8). JNI 층 자체가 실패하면 null — 호출자는 internal_error로 다룬다. */
    external fun nativeEngineApply(handle: Long, commandJsonUtf8: ByteArray): ByteArray?
    external fun nativeEngineFree(handle: Long)
}
```

| C 함수 | JNI 함수 | 메모 |
|---|---|---|
| `wc_abi_version` | `nativeAbiVersion` | 값 그대로(지금 2) |
| `wc_engine_new` | `nativeEngineNew` | 핸들은 `Long`(포인터 값). 0은 실패 |
| `wc_engine_apply` | `nativeEngineApply` | |
| `wc_string_free` | **Kotlin에 내놓지 않는다** | JNI 층이 Java 배열로 복사한 뒤 같은 호출 안에서 해제한다 |
| `wc_engine_free` | `nativeEngineFree` | 0은 무시 |

- JNI 함수의 기호 이름은 Kotlin의 패키지·클래스 이름에서 정해진다(`Java_<패키지>_bridge_NativeEngine_…`). 패키지 이름은 `applicationId`와 함께 정한다(ADR-0047 §1). 정해진 뒤 계약 문서에 기호 이름을 적는다.
- **이것은 ABI 버전을 올리는 변경이 아니다**(권장). `ffi-contract.md` §7의 "C 함수 추가·삭제·시그니처 변경"은 `wc_*`에 대한 규칙이고, 그 다섯 개는 그대로다. JSON도 그대로다. JNI 함수 목록은 계약 문서에 새 절로 적고, JNI 함수의 추가·삭제·시그니처 변경에도 같은 +1 규칙을 **이제부터** 적용한다. 버전 검사(Kotlin의 기대값 상수 = `nativeAbiVersion()`)와 "라이브러리를 못 찾음(`UnsatisfiedLinkError`)은 버전 불일치와 같은 경로"도 그대로 옮긴다.

### 3. 문자열과 소유권

1. **문자열은 `String`이 아니라 UTF-8 `ByteArray`로 넘긴다.** JNI의 문자열 함수는 변형 UTF-8을 쓰므로(보충 문자와 NUL의 표현이 표준 UTF-8과 다르다) 아이가 그림 문자를 쳤을 때 Rust가 잘못된 바이트를 받는다. 바이트 배열이면 Kotlin이 표준 UTF-8로 바꾸고(`Charsets.UTF_8`) Rust는 지금처럼 UTF-8 검사를 한다.
2. 들어오는 배열: JNI 층이 바이트를 **복사**해 NUL을 붙인 C 문자열을 만든다. 안에 NUL(0) 바이트가 있으면 `wc_*`를 부르지 않고 `invalid_command` 오류 응답을 돌려준다(`ffi-contract.md` §2 "문자열 안에 NUL을 넣지 않는다").
3. 나가는 문자열: `wc_engine_apply`가 돌려준 포인터의 내용을 새 Java 바이트 배열로 복사하고, **성공하든 실패하든** `wc_string_free`로 해제한다(해제는 정리 구간에서 — 배열 만들기가 실패해도 새지 않게).
4. **Kotlin이 갖는 Rust 포인터는 엔진 핸들 하나뿐이다.** Rust가 준 문자열 포인터는 JNI 호출 밖으로 나가지 않는다 — "Rust가 할당한 것은 Rust가 해제"가 구조로 보장된다.
5. 핸들: `NativeWordChainEngine`이 `Long`을 감싸고 `close()`에서 한 번만 해제한다. 해제 뒤 호출은 예외. 종료자에 기대지 않는다(보관자가 수명을 관리한다 — §6). 해제한 핸들의 재사용을 Rust는 알아낼 수 없다는 것은 그대로다(`ffi-contract.md` §1.3).

### 4. 패닉과 JNI 오류

- 모든 `Java_…` 함수의 본문 전체를 `catch_unwind`로 감싼다(안쪽 `wc_*`도 이미 감싸져 있다 — 이중이다). 패닉이 JVM으로 넘어가지 않는다.
- JNI 호출 자체의 실패(배열 만들기 실패, 대기 중인 Java 예외): `nativeEngineApply`는 `null`, `nativeEngineNew`는 0(+ `outError`는 채우지 못할 수 있다)을 돌려준다. Kotlin은 이를 `internal_error`와 같게 다뤄 **엔진을 버린다**(`ffi-contract.md` §6.3과 같은 경로). Rust에서 Java 예외를 새로 던지지 않는다.
- 프로파일은 지금과 같다: `[profile.ffi-release]`(`panic = "unwind"`), `wordchain-jni`에도 `#[cfg(panic = "abort")] compile_error!`.
- `message`·기록에 입력 단어를 넣지 않는 규칙(`ffi-contract.md` §6.4)은 JNI 층에도 적용한다. JNI 층은 Android 기록(logcat)에 아무것도 쓰지 않는다.

### 5. 라이브러리와 사전 불러오기

**라이브러리**: `System.loadLibrary("wordchain_jni")`를 브리지 한 곳에서 한 번. APK의 `lib/arm64-v8a/libwordchain_jni.so`에서 불린다(`android/app/src/main/jniLibs/arm64-v8a/` — ADR-0047). 실패(`UnsatisfiedLinkError`)는 버전 불일치와 같은 안내 화면으로.

**사전** — APK 안의 파일은 SQLite가 직접 열 수 없다는 사정은 Unity 때와 같다.

| 대안 | 평가 |
|---|---|
| **첫 실행 때(그리고 번들이 바뀌었을 때) 앱 내부 저장소로 복사 (권장)** | `ffi-contract.md` §9의 절차를 그대로 옮긴다. `UnityWebRequest`가 없어지고 플랫폼의 자산 읽기(`AssetManager`)로 흘려 읽는다 — "참조만으로 INTERNET 권한이 들어온다"는 문제의 원인이 사라진다. 설치 후 공간을 DB 한 벌만큼 더 쓴다(ADR-0017 — 재어 기록) |
| APK 안의 사전을 복사 없이 연다 | 자산을 압축하지 않고 넣은 뒤 파일 위치를 SQLite에 알려 주는 사용자 정의 VFS가 필요하다. `wordchain-dict`를 고쳐야 하고(이번에 바꾸지 않기로 한 크레이트) 위험이 크다. **채택하지 않는다** |

복사 절차(`ffi-contract.md` §9.2·§9.3의 7단계 — **순서와 뜻은 그대로**, 이름만 바뀐다):

| Unity | Android |
|---|---|
| `StreamingAssets/dict/` | `android/app/src/main/assets/dict/`(`words.sqlite`, `manifest.json`, `DATA_LICENSE.txt` — `dict-builder` 산출물, 커밋하지 않음) |
| `Application.persistentDataPath/dict/` | **`Context.filesDir`/dict/** — 앱 전용 내부 저장소. 외부 저장소(`getExternalFilesDir`)는 쓰지 않는다 |
| `UnityWebRequest`(APK 안 주소) | `AssetManager.open()`의 흐름 읽기. 네트워크 API를 쓰지 않는다 |
| SHA-256 | 플랫폼의 `MessageDigest`(새 의존성 없음) |
| `closeEngineBeforeCopy` 콜백(필수) | 그대로 — 복사 전에 열린 엔진을 닫는다(엔진은 `immutable=1`로 연다 — §9.4) |
| manifest를 먼저 지우고 마지막에 쓴다, 임시 파일에 쓰고 크기·해시 확인 뒤 이름 바꾸기 | 그대로. "이름 바꾸기가 기존 파일을 대체한다"에 기대지 않는 것도 그대로 둔다 |

- 복사와 엔진 만들기는 백그라운드 스레드에서 하고 시작 화면에 진행 표시를 보인다. 핸들은 스레드 사이로 넘길 수 있다(`ffi-contract.md` §8.1 — `Send`).
- 이것으로 `ffi-contract.md` §9.3의 "`persistentDataPath`가 내부인지 외부인지" 확인 항목은 대상이 없어진다.
- 백업: 사전 복사본이 기기 백업에 들어가지 않게 한다(백업 제외 규칙 또는 백업 끔 — 구현 때 정한다). 개인정보는 없지만 수십 MB를 백업에 싣지 않는다.

> ⚠️ 확인 필요: Android 빌드 도구가 `assets/`의 `.sqlite`를 APK 안에서 압축하는지(용량 예산은 압축되지 않는 경우로 잡는다 — `architecture.md` §12.6), 실기기에서 복사에 걸리는 시간.

### 6. 스레드, `Tick`, 수명

- 계약(`ffi-contract.md` §8.1)은 그대로다: 한 핸들에 대한 호출이 겹치지 않으면 어느 스레드든 된다. **MVP는 모든 `apply`를 메인 스레드에서 동기로** 부른다. 겹친 호출은 Kotlin 브리지가 막는다(끝나기 전에 다시 불리면 네이티브를 부르지 않고 예외 — C#의 `InvalidOperationException`과 같은 자리).
- 브리지는 콜백을 주지 않고 `apply`의 반환값으로만 결과를 준다(재진입이 구조적으로 없다 — `ffi-contract.md` §3.1 그대로).

```kotlin
interface WordChainEngine : AutoCloseable {
    fun apply(command: WordChainCommand): EngineResponse   // { events, timer }
}
```

**`Tick`을 누가 어떻게 보내나**

| 대안 | 평가 |
|---|---|
| **보관자(ViewModel 수준)의 코루틴이 일정 간격으로 (권장)** | 화면과 무관하게 한 곳에서 돈다. 회전으로 화면이 다시 만들어져도 끊기지 않는다. 시계를 주입할 수 있어 JVM에서 시험된다. 간격은 100ms 이하(값은 `android-client`가 정한다) — 남은 시간은 초 단위 숫자와 막대라 프레임마다 보낼 까닭이 없다 |
| 프레임마다(`Choreographer` / Compose의 프레임 콜백) | Unity와 같은 방식. 초당 60번의 JSON 왕복. 화면 쪽 코드에 `Tick`이 들어가 회전·화면 전환 때 끊기기 쉽다 |

지킬 것(`ffi-contract.md` §4.4 "Unity가 지킬 것"을 옮긴 것 — `TickClock`):

1. 경과 시간은 **단조 시계**(`SystemClock.elapsedRealtime()` 수준)로 잰다. 벽시계를 쓰지 않는다. 시계는 인터페이스로 주입한다(시험).
2. 한 번에 보내는 경과 시간의 상한 250ms. 밀리초 미만의 나머지는 다음으로 넘긴다. 엔진에는 상한이 없다(그대로).
3. 앱이 앞에 있지 않은 동안(수명 주기가 `RESUMED`가 아님)에는 보내지 않고, 돌아온 뒤 첫 간격은 버린다.
4. 연출 중(대결 시작·타격·라운드 리셋·종료)에는 보내지 않는다. 거절 안내·확인 창이 떠 있는 동안에는 **계속 보낸다**.
5. 막대가 부드럽게 줄어 보이게 하는 것은 표시 쪽의 보간이다. **시간 초과는 엔진의 `attack_hit`으로만 안다**(P1).

코어는 여전히 시계를 읽지 않는다(P2). seed는 Kotlin이 만든다(`architecture.md` §7.3).

수명: 엔진 핸들은 앱에 하나, 회전에 살아남는 보관자가 갖는다. 프로세스가 죽으면 대결은 사라진다(`ffi-contract.md` §13의 7 그대로 — 대결 상태를 저장하지 않는다).

### 7. `battle_mode`

`start_match`의 `battle_mode`는 필수 필드이고 값은 네 종목 이름뿐이다. 풍선 대결(ADR-0045)에는 맞는 값이 없다. **권장: 계약을 바꾸지 않고 Android 클라이언트는 항상 `"tank"`를 보낸다**(엔진은 저장만 하고 규칙에 쓰지 않는다 — P4). 자세한 비교는 ADR-0045 §3.

## 결과

- 영향받는 문서: `docs/ffi-contract.md` — 승인 뒤 ② 계약 단계에서: 새 절(JNI 함수와 기호 이름), §1.3(소유권에 JNI 층), §2.1·§3.1(C# → Kotlin), §7(JNI 함수에도 +1 규칙, 고칠 상수 두 곳: Rust와 Kotlin), §8.1(겹친 호출 차단), §9(경로·읽기 방식), §10(산출물·기호 검사), §11(계약 시험). `docs/architecture.md` §12.3(반영함), §3.1·§3.2·§3.3(승인 뒤 `wordchain-jni`, `jni` 추가).
- 영향받는 코드/크레이트: 새 `core/crates/wordchain-jni`(`ffi-bridge`), `core/Cargo.toml`의 작업 공간 멤버(`rust-core`), `android/…/bridge/`(`ffi-bridge`), `scripts/build-native.sh`(ADR-0047). `wordchain-ffi`·`core`·`dict`·`hangul`은 바꾸지 않는다.
- 추가/수정할 테스트:
  - Rust(`wordchain-jni`): 개발 PC의 JVM 없이 시험할 수 있는 부분(바이트 → C 문자열 변환, NUL 거부)을 순수 함수로 떼어 시험.
  - Kotlin(JVM 단위 시험): 계약 문서의 JSON 예시를 그대로 읽고 쓰기(§11을 옮김), ABI 기대값, 오류 응답, 거절 사유 11종 대응, 가짜 엔진.
  - Kotlin(JVM, 개발 PC용 `.so`가 있을 때만): 진짜 엔진으로 `start_match` → `submit_word` 왕복, 그림 문자가 든 입력이 `invalid_input`으로 돌아오는지(UTF-8 경로 확인), 해제 뒤 호출 예외. 파일이 없으면 건너뛴다.
  - 기기: 사전 복사 → 엔진 생성 → 대결 1판 스모크(이전 단위 1).
  - 스크립트: 내보낸 기호가 정한 목록과 같은지, 16KB 정렬(그대로).
- 되돌리기 비용: 낮다. `wordchain-jni`를 지우고 B(C 끼움쇠)로 바꿔도 Kotlin의 `NativeEngine` 선언과 그 위는 같다.

> ⚠️ 확인 필요: `jni` 크레이트의 라이선스·현재 버전·유지 상태, 딸려 오는 크레이트(도입 시 `cargo tree`와 메타데이터로 확인해 `architecture.md` §3.3에 적는다). MIT/Apache-2.0으로 알려져 있으나 확인하지 않았다.
>
> ⚠️ 확인 필요: `wordchain-ffi`를 rlib으로 물었을 때 `#[no_mangle]`인 `wc_*` 다섯 개가 `libwordchain_jni.so`에서도 내보내지는지. 내보내지든 아니든 동작에는 영향이 없다 — 첫 빌드에서 실제 목록을 확인해 스크립트의 기대 목록(JNI 함수 4개 + 그때 확인된 것)을 고정한다. 그 밖의 기호(SQLite 등)가 나오면 실패다.
>
> ⚠️ 확인 필요: 개발 PC의 JVM 단위 시험이 호스트용 `.so`를 절대 경로로 불러올 수 있는지(Gradle 시험 작업의 설정), r29에서 `wordchain-jni`의 16KB 정렬, Android용 `.so`의 크기.
>
> ⚠️ 확인 필요: 실기기에서 `nativeEngineNew`·`start_match`가 걸리는 시간(개발 PC 값만 있다 — `ffi-contract.md` §8.2). 100ms를 넘으면 `start_match`만 백그라운드로 옮긴다(계약은 바뀌지 않는다).
