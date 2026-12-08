---
name: ffi-contract
description: Rust↔Unity 경계 규칙. C ABI 함수 시그니처, 명령/이벤트 JSON 메시지 형식, 문자열 소유권·해제, catch_unwind 패닉 처리, ABI 버전, C# P/Invoke 바인딩(WordChainBridge/IWordChainEngine), Android 네이티브 빌드(.so, cargo-ndk)와 에디터용 호스트 빌드를 설계·구현·검토할 때 사용한다.
---

# FFI 계약 가이드

> 확정 계약은 **`docs/ffi-contract.md`**(2026-12-04 사용자 승인)다. 이 스킬은 요약이며, 다르면 문서가 이긴다.
> 계약을 바꾸면 ABI 버전을 올리고 ADR을 남긴다. 현재 **ABI 2**(ADR-0025: `reason`에 `dead_end_on_first_move` 추가, 사유 11종). Rust 상수와 C# 상수를 함께 고친다.
> Android: Unity는 `UnityWebRequest` 참조만으로 INTERNET 권한을 넣는다(추정, 실기 확인 필요). `Bridge/Editor/OfflineManifestPostprocessor.cs`가 지우고, 배포 APK는 `scripts/check-apk-permissions.sh` 통과가 출시 조건이다(ffi-contract.md §9.2·§10.1).

## 1. 경계 모양: "핸들 + JSON 한 통로"

함수 수를 최소로 유지하고, 의미는 JSON 메시지에 담는다.

```c
// 버전 확인 — Unity가 시작 시 호출, 기대값과 다르면 사용 중단
uint32_t wc_abi_version(void);

// 엔진 생성: 사전 DB **파일** 경로(UTF-8, persistentDataPath로 복사된 words.sqlite).
// 실패 시 NULL + *out_error에 에러 JSON(호출자가 wc_string_free). out_error가 NULL이 아니면 먼저 *out_error = NULL을 쓴다
WcEngine* wc_engine_new(const char* dict_db_path_utf8, char** out_error);

// 명령 1개(JSON) → 이벤트 배열 JSON. 항상 non-NULL 반환, 호출자가 wc_string_free
char* wc_engine_apply(WcEngine* engine, const char* command_json_utf8);

void wc_string_free(char* s);     // NULL 허용
void wc_engine_free(WcEngine* e); // NULL 허용, 이후 핸들 사용 금지
```

- `wc_engine_apply`는 `Command → GameState::apply() → Vec<Event>`를 그대로 감싼다.
- 반환 JSON 최상위는 항상 같은 모양: 성공이면 `events` + `timer`(C# `EngineResponse { Events, Timer }`), 실패면 오류 `code`·`message`. 정확한 형태는 문서 §3.
- **스레드**: 한 핸들에 대한 호출이 겹치지 않으면 어느 스레드든 가능(핸들은 Send, Sync 아님). 종료자 스레드의 `wc_engine_free` 허용(문서 §8.1).
- 명령 JSON 전체 1 MiB 상한(넘으면 `invalid_command`). 패닉 뒤 핸들은 `engine_poisoned`.

## 2. JSON 메시지 규칙

- serde 태그 방식 고정: `#[serde(tag = "type", rename_all = "snake_case")]` 같은 **내부 태그**를 권장.
  예: `{"type":"submit_word","player":0,"word":"기차"}`, `{"type":"word_accepted","player":0,"word":"기차","next_chars":["차"],"next_player":1}`
- 필드명은 snake_case, enum 값도 snake_case 문자열(`"not_in_dictionary"`). 숫자 enum 금지(순서 변경 시 깨짐).
- `char`는 JSON 문자열 1글자로, `PlayerId`는 0/1 인덱스 또는 문자열 — 계약에서 하나로 확정.
- 시간은 정수 밀리초(`u32`), 부동소수 금지.
- 알 수 없는 필드는 무시, 알 수 없는 `type`은 에러 응답(패닉 아님). 오류 `code`만은 C#이 모르는 값을 일반 오류로 다룬다(예외 규칙).
- 거절 이벤트의 `word`는 "사전에 있고 금지어·금지 카테고리에 걸리지 않는 표기"이고, 명사 뜻이 있으면 그 종류가 이번 대결에서 켜져 있을 때만 싣고(인명 등 지명 외 고유명사는 항상 숨김), 아니면 `null`(ADR-0020·0024). `message`·로그에 입력 단어를 넣지 않는다.
- `docs/ffi-contract.md`에 **명령·이벤트마다 JSON 예시 1개 이상** 넣고, Rust 테스트가 그 예시를 그대로 파싱/생성하는지 검증한다(문서-코드 드리프트 방지).

## 3. 안전 규칙 (wordchain-ffi)

```rust
#[no_mangle]
pub unsafe extern "C" fn wc_engine_apply(engine: *mut WcEngine, cmd: *const c_char) -> *mut c_char {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        // SAFETY: null 검사 후, 한 핸들 호출이 겹치지 않는다는 계약(문서 §8.1)에 의존
        ...
    }));
    match result { Ok(json) => into_c_string(json), Err(_) => into_c_string(internal_error_json()) }
}
```

- 모든 `extern "C"` 본문은 `catch_unwind`. null 포인터·잘못된 UTF-8·잘못된 JSON은 에러 JSON.
- 문자열은 `CString::into_raw`로 넘기고 `wc_string_free`에서 `CString::from_raw`로만 회수.
- 내부 문자열에 NUL이 있으면 `CString::new`가 실패하므로 에러 처리(unwrap 금지).
- `unsafe` 블록마다 `// SAFETY:` 주석.
- `Cargo.toml`: `crate-type = ["cdylib", "rlib"]`(staticlib 없음 — Android 전용). 프로파일은 작업 공간 루트의 `[profile.ffi-release]`(`panic = "unwind"`), 크레이트에 `#[cfg(panic = "abort")] compile_error!`.
- 미리 만든 정적 `internal_error` 문자열은 `wc_string_free`가 알아보고 해제하지 않는다. 패닉 페이로드는 `mem::forget`, 메시지에는 위치만.

## 4. C# 바인딩 (Assets/Scripts/Bridge)

```csharp
public interface IWordChainEngine : IDisposable {
    EngineResponse Apply(WordChainCommand command);   // { Events, Timer }
}

internal static class Native {
    const string Lib = "wordchain_ffi";   // Android: libwordchain_ffi.so / 에디터: 호스트용 라이브러리
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr wc_engine_apply(IntPtr engine, byte[] commandUtf8NullTerminated);
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void wc_string_free(IntPtr s);
}
```

- 입력: `Encoding.UTF8.GetBytes(json + "\0")` → `byte[]`. (기본 string 마샬링은 UTF-8이 아닐 수 있음)
- 출력: `IntPtr` → UTF-8 문자열 복사 → **즉시** `wc_string_free` (`try/finally`).
- `DllImport` 시그니처는 `IntPtr`로 두고, `SafeHandle` 파생 클래스는 감싸기만 한다(IL2CPP 마샬링 미확인). 해제 뒤 재사용 방지는 C# 책임.
- JSON: Newtonsoft(`com.unity.nuget.newtonsoft-json`), 브리지 전용 설정, `type`으로 분기하는 `JsonConverter`, `TypeNameHandling` 금지, `hits`는 `int[]`, `seed`는 `ulong`. 리플렉션 대신 필드를 직접 읽고 쓰며 `[Preserve]`만 사용(`link.xml` 없음). `Apply` 겹친 호출은 `InvalidOperationException`.
- `DllNotFoundException`·`EntryPointNotFoundException`은 ABI 버전 불일치와 같은 경로로 처리.
- 테스트용 `FakeWordChainEngine`(스크립트화된 이벤트 반환)을 같이 제공한다.
- **사전 파일 경로 (결정: SQLite를 앱에 번들)**: Android에서 `StreamingAssets`는 APK 내부(`jar:file://...`)라
  SQLite가 직접 열 수 없다. 첫 실행 시(또는 `manifest.json`의 해시가 바뀌었을 때) `UnityWebRequest`로 읽어
  `Application.persistentDataPath/dict/`에 복사한 뒤, 그 **실제 파일 경로**를 `wc_engine_new`에 넘긴다.
  (`UnityWebRequest`는 APK 내부 주소 전용, http(s) 금지 — 런타임 네트워크 금지 원칙 유지)
- 복사 절차는 문서 §9.3(7단계): 이름 바꾸기가 기존 파일을 대체한다고 가정하지 않고, manifest를 마지막에 쓴다. 열 때 `application_id`("WCDB")·`user_version` 확인.

## 5. 빌드 (Android 전용 — 사용자 결정 2026-12-03)

| 용도 | Rust target | 산출물 | Unity 위치 | 비고 |
|---|---|---|---|---|
| 기기 (유일한 대상, ADR-0015) | `aarch64-linux-android` | `libwordchain_ffi.so` | `Plugins/Android/libs/arm64-v8a/` | 64비트 필수. NDK r29(`~/Android/Sdk/ndk/29.0.14206865`) + cargo-ndk |
| 에디터 Play 모드 (개발용) | 개발 PC 호스트 (예: `x86_64-unknown-linux-gnu`) | `libwordchain_ffi.so` 등 | `Plugins/Editor/linux-$(uname -m)/` (예: `linux-x86_64`) | 플러그인 Import 설정에서 Editor 전용으로 지정, 앱 빌드에 포함 안 됨 |

- `./scripts/build-native.sh android` (기기용), `./scripts/build-native.sh editor` (호스트용). `--profile ffi-release`.
- Unity 6000.6.11f1 고정. 스크립트는 `llvm-nm -D`로 내보낸 기호가 `wc_*` 5개뿐인지, 16KB 정렬을 검사한다.
- Unity 플레이어 설정: IL2CPP, Target Architecture ARM64만(32비트 미지원), 최소 API 레벨은 Unity 기본값 (ADR-0015). 앱 용량 목표 100MB 이하.
- SQLite는 `rusqlite`의 `bundled` 기능으로 C 소스를 함께 컴파일 → NDK의 C 컴파일러가 필요(cargo-ndk가 설정).
- 스크립트는 빌드 → 복사 → 해시·크기 출력까지. `Plugins/`는 손으로 편집하지 않는다.
- `.so`·`.meta`·사전 DB는 **커밋하지 않는다**(2026-12-04 사용자 결정, `.gitignore`). 스크립트와 `/dict-db-rebuild`로 재생성.

## 6. 계약 변경 체크리스트

- [ ] `docs/ffi-contract.md` 수정 + JSON 예시 갱신
- [ ] `wc_abi_version` 증가 (호환 깨지는 변경일 때)
- [ ] Rust 직렬화 테스트, C# 파싱 테스트 갱신
- [ ] ADR 작성(파괴적 변경)
