# FFI 계약 — Rust ↔ 클라이언트 (② 계약 단계. §1~§13은 확정본(ABI 2), §14는 ABI 3 승인본, §15는 ABI 3 → 4)

> **2026-12-09 — ABI 4 승인(사용자, 추천안 전부 — ADR-0061~0064)**: `wc_abi_version()` = **`4`**. §14(ABI 3 초안)도 이때 **승인**으로 닫았다(`CLAUDE.md` §8.1의 게이트 ②). 변경은 **§15**에 모았다: `ai_players[].level`에 `"expert"`, `word_accepted.dead_end`, 상태 없는 C 함수 `wc_progress_apply`(JNI `nativeProgressApply`). 제한시간은 **30초**(코어 상수, ADR-0061 — ABI 불변)라 JSON 예시의 `limit_ms`는 `30000`이다.

> **2026-12-07 — 먼저 읽을 것**: 클라이언트가 Unity에서 네이티브 Android(Kotlin)로 바뀌고 AI 상대·BLE 대결이 더해졌다(ADR-0041~0055, 2026-12-07 승인).
> 그에 따른 계약 변경은 **§14 "ABI 3 계약 초안"** 에 있고 **상태는 제안이다(게이트 ② — 사용자 승인 대기, `ffi-bridge` 검토 전)**.
> §1~§13은 승인된 ABI 2 계약 그대로 두었다(고치지 않았다). §14가 승인되면 §14가 우선하고, §1~§13 가운데 §14.1의 표에 "대신한다"로 적힌 곳(C#·Unity·빌드)은 기록이 된다.
> **명령·이벤트 JSON(§3~§6)은 §14가 더하는 두 가지(`ai_players`, `ai_controlled`)를 빼면 ABI 3에서도 글자 그대로다.**
> **2026-12-07 사용자 지시(ADR-0057~0060) — JSON 모양·함수·ABI는 바뀌지 않는다.** 바뀐 것은 값이다: Android 클라이언트는 늘 **`allow_dead_end_words: true`**(ADR-0057 — ADR-0049의 "늘 `false`"를 대체, §14.2),
> `banned_categories`의 유효 id에 **`metal`**(ADR-0058 — 앱 기본값으로 넣어 보낸다, §4.1의 주·§14.2), 코드 이름공간 `<PKG>` = **`app.wordchain`**·`applicationId` = `com.juanstudio.wordchainbattle`(ADR-0059, §14.6),
> 권한 허용 목록에 `com.android.vending.BILLING`(ADR-0060, §14.9).

> 상태: **승인(2026-12-04, 사용자 결정 — 오케스트레이터 전달)**. §13의 16개 항목은 추천안대로 모두 승인됐다.
> 2026-12-04 architect 작성, 같은 날 `ffi-bridge` 검토(수정 M1~M10)와 `dict-builder` 실측을 반영했다. ADR-0001~0023 반영.
> 이 문서는 Rust↔Unity 경계의 **확정 계약**이다. 바꾸려면 §7의 버전 규칙과 ADR을 따른다.
>
> 승인 뒤의 갱신(2026-12-04): ADR-0024(§5.3 — `wrong_start_char`의 단어 조건, ABI는 `1` 유지 — §7),
> `ffi-bridge` 구현 결과에 따른 정정(§1.2, §2.1, §6, §8, §9.3, §9.4, §10 — 내역은 §12.1).
> ADR-0025(§5.3 — 라운드의 첫 수로는 한방단어를 낼 수 없다. 새 `reason` 값 `dead_end_on_first_move`가 더해져 11종).
> **이 변경으로 ABI 버전이 `2`가 됐다**(§7, 사용자 결정 2026-12-04). ADR-0026(§9.4 — 사전 스키마 버전 3. ABI와 무관).
> 본문에 남은 "ABI 1"은 그때의 기록이다. 그 문장들이 말하는 것(없는 기능, 필수 필드 등)은 ABI 2에서도 같다.
> Unity 클라이언트 안전 검토 뒤의 사용자 결정(2026-12-04, **C 함수·JSON은 바뀌지 않았고 ABI는 `2` 그대로다**): Unity는 안전 프리셋을
> `banned_categories`에 적지 않는다(§4.1), 기권으로 끝난 대결의 화면 표시(§4.5·§5.7 — ADR-0027), INTERNET 권한 제거와 출시 조건(§9.2, §10). 내역은 §12.1.
>
> 본문의 **[제안]**·**[추천안]** 표시는 작성 때의 것이다. 승인으로 모두 확정됐다(표시는 근거를 찾기 쉽게 남겨 두었다).
> `⚠️ 확인 필요`는 승인과 무관하게 아직 확인되지 않은 사실이다.
>
> - 타입의 Rust 시그니처와 상태 머신: [`docs/architecture.md`](architecture.md) §4·§6
> - 규칙과 예시 표(어떤 이벤트가 어떤 순서로 나오는가): [`docs/game-rules.md`](game-rules.md)
> - 이 문서의 **JSON 예시는 테스트 입력**이다. Rust와 C# 테스트가 예시를 그대로 읽고 쓴다(§11).
>
> 표시: **[확정 ADR-NNNN]** 승인된 결정 / **[제안]** 이 문서에서 정한 것(문서 승인과 함께 확정) /
> **[추천안]** 사용자에게 고르도록 물을 항목의 추천(§13) / `⚠️ 확인 필요` 확인되지 않은 사실

---

## 1. C 함수

> **ABI 4(2026-12-09, ADR-0064)**: 아래 5개에 **여섯 번째 `wc_progress_apply`**(상태 없음, 엔진 핸들 불필요)가 더해진다 — §15.3.

### 1.1 시그니처 [제안]

```c
#include <stdint.h>

typedef struct WcEngine WcEngine;   /* 불투명 핸들 */

/* 이 라이브러리가 구현한 계약 버전(§7). 인자 없음, 실패하지 않는다. */
uint32_t wc_abi_version(void);

/* 엔진을 만든다. dict_db_path_utf8: 사전 DB 파일(words.sqlite)의 절대 경로, UTF-8, NUL 종료.
   out_error가 NULL이 아니면 Rust는 모든 경로에서 가장 먼저 *out_error = NULL을 쓴다(이전 값은 읽지 않는다).
   성공: 핸들을 돌려준다. *out_error는 NULL이다.
   실패: NULL을 돌려주고 *out_error에 오류 응답 JSON(§6)을 쓴다. 호출자가 wc_string_free로 해제한다.
   out_error가 NULL이면 오류 내용은 버려진다. */
WcEngine* wc_engine_new(const char* dict_db_path_utf8, char** out_error);

/* 명령 하나(JSON, UTF-8, NUL 종료, NUL 앞까지 1 MiB 이하)를 적용하고 응답 JSON(§3)을 돌려준다.
   항상 NULL이 아닌 문자열을 돌려준다. 호출자가 wc_string_free로 해제한다. */
char* wc_engine_apply(WcEngine* engine, const char* command_json_utf8);

/* Rust가 돌려준 문자열을 해제한다. NULL은 무시한다. 같은 포인터를 두 번 해제하면 안 된다. */
void wc_string_free(char* s);

/* 엔진을 해제한다. NULL은 무시한다. 해제한 핸들은 다시 쓰면 안 된다. */
void wc_engine_free(WcEngine* engine);
```

Rust 쪽 시그니처(`wordchain-ffi`, 구현은 `ffi-bridge`). 포인터를 받는 네 함수는 `unsafe`로 선언하고
`# Safety` 문서를 단다(C ABI는 같다):

```rust
#[no_mangle] pub extern "C" fn wc_abi_version() -> u32;
#[no_mangle] pub unsafe extern "C" fn wc_engine_new(dict_db_path_utf8: *const c_char, out_error: *mut *mut c_char) -> *mut WcEngine;
#[no_mangle] pub unsafe extern "C" fn wc_engine_apply(engine: *mut WcEngine, command_json_utf8: *const c_char) -> *mut c_char;
#[no_mangle] pub unsafe extern "C" fn wc_string_free(s: *mut c_char);
#[no_mangle] pub unsafe extern "C" fn wc_engine_free(engine: *mut WcEngine);

/// 핸들이 가리키는 것. 필드는 비공개. `Send`이고 `Sync`는 아니다(§8).
pub struct WcEngine {
    // dict: Box<dyn WordLookup + Send>   — 실제로는 wordchain-dict의 SqliteDictionary, 테스트에서는 가짜 사전
    // state: GameState
    // poisoned: bool
}
```

함수는 이 다섯 개뿐이다. 의미는 모두 JSON에 담는다(P5 "FFI는 얇게").

`wordchain-ffi`의 lint [제안]: 이 크레이트는 작업 공간 lint를 상속하지 않는다(`unsafe_code` 금지를 풀 수 없기 때문).
자체 `[lints]`에 다음을 둔다. 작업 공간 값을 복제한 것이므로 작업 공간 값이 바뀌면 함께 고친다.

| lint | 수준 |
|---|---|
| clippy `unwrap_used`, `expect_used`, `panic` | deny |
| clippy `undocumented_unsafe_blocks` | deny |
| rust `unsafe_op_in_unsafe_fn` | deny |

### 1.2 함수별 규칙

| 함수 | 규칙 |
|---|---|
| 모든 함수 | 본문 전체를 `catch_unwind`로 감싼다. 패닉이 C 쪽으로 넘어가지 않는다. 잡을 수 없는 실패는 §6.3 |
| `wc_abi_version` | Unity가 시작할 때 가장 먼저 부른다. 기대값과 다르면 엔진을 만들지 않는다(§7) |
| `wc_engine_new` | `out_error`가 NULL이 아니면 **먼저 `*out_error = NULL`** 을 쓴다. 경로가 NULL·잘못된 UTF-8 → 오류. DB를 **읽기 전용·불변(`immutable`)** 으로 열고 `application_id`, 스키마 버전, 필요한 표, 안전 프리셋 5종을 확인한다(§9.4). 대결은 시작하지 않는다(`Idle`) |
| `wc_engine_apply` | `engine`·`command_json_utf8`가 NULL, 잘못된 UTF-8, 1 MiB 초과, 잘못된 JSON → 오류 응답(§6). **NULL을 돌려주지 않는다** |
| `wc_string_free` | `wc_engine_new`의 `*out_error`와 `wc_engine_apply`의 반환값에만 쓴다. C# 쪽이 만든 메모리를 넘기면 안 된다. 미리 준비한 정적 오류 문자열(§6.3)의 주소가 오면 **해제하지 않고 돌아온다** |
| `wc_engine_free` | 사전 DB를 닫는다. **엔진이 열려 있는 동안에는 사전 파일을 바꾸거나 지우면 안 된다**(§9.4 — 엔진은 파일이 바뀌지 않는다고 믿고 연다). 사전 파일을 바꾸려면(§9.3의 1번) 먼저 이 함수로 엔진을 닫는다. 종료자 스레드에서 불러도 된다(§8) |

### 1.3 메모리 소유권

- Rust가 돌려준 문자열은 Rust가 할당했고 **Rust가 해제한다**(`wc_string_free`). C#은 내용을 복사한 뒤 곧바로 해제한다(`try/finally`).
- C#은 받은 버퍼의 내용을 **고치지 않는다**(Rust는 해제할 때 길이를 NUL까지 다시 센다).
- C#이 넘긴 문자열(`dict_db_path_utf8`, `command_json_utf8`)은 호출 동안만 유효하면 된다. Rust는 포인터를 보관하지 않는다.
- 핸들은 `wc_engine_new`로 만들고 `wc_engine_free`로 정확히 한 번 해제한다. **해제한 핸들을 다시 쓰는 것은 Rust가
  알아낼 수 없다.** 막는 책임은 C#(`SafeHandle`, 해제 뒤 `ObjectDisposedException`)에 있다.
- `wc_string_free`의 대상은 위 두 곳(`*out_error`, `wc_engine_apply`의 반환값)뿐이다.

### 1.4 사전 경로 [제안]

`wc_engine_new`는 **DB 파일의 경로**를 받는다(폴더가 아니다).

| 대안 | 평가 |
|---|---|
| **DB 파일 경로 (채택)** | 엔진이 파일 이름 규칙을 모른다. 엔진이 읽는 파일이 하나뿐이라는 것이 시그니처에 드러난다. 스키마 버전은 DB 안에서 읽는다. manifest 대조는 C#이 한다(§9) |
| 사전 폴더 경로 | 엔진이 `manifest.json`도 읽어 해시를 대조할 수 있다. 그러려면 `sha2`가 `wordchain-ffi`의 의존성 트리에 들어와 `architecture.md` §3.2 규칙 2와 충돌한다 |

- 경로는 **실제 파일 시스템의 절대 경로**여야 한다. Android의 `StreamingAssets`(APK 안, `jar:file://…`)는 넘길 수 없다(§9).
- 엔진은 이 파일에 쓰지 않는다.

### 1.5 입력 크기 [제안]

- **명령 JSON 전체가 1 MiB(1,048,576바이트, NUL 제외)를 넘으면 `invalid_command`** 다. JSON으로 읽지 않는다.
- `word`·`banned_words` 항목에는 따로 상한을 두지 않는다. 긴 `word`는 사전 조회 한 번 뒤 `not_in_dictionary`가 된다.
- 입력창의 글자 수 제한은 Unity가 둔다.

> ⚠️ 확인 필요: 입력창 상한은 사전의 가장 긴 표제어(음절 수)보다 짧으면 안 된다. 최대 음절 수는 `dictionary-data`가 알려 준다.

---

## 2. JSON 공통 규칙

| 항목 | 규칙 |
|---|---|
| 인코딩 | UTF-8, NUL 종료. 문자열 안에 NUL 문자를 넣지 않는다 |
| 태그 | 명령과 이벤트는 `"type"` 필드로 구분한다(내부 태그). serde: `#[serde(tag = "type", rename_all = "snake_case")]` |
| 이름 | 필드 이름과 enum 값은 모두 `snake_case` 문자열. 숫자 enum은 쓰지 않는다 |
| 플레이어 | 정수 `0` 또는 `1`. 그 밖의 값은 오류(`invalid_command`). 닉네임은 엔진에 보내지 않는다 |
| 글자(`char`) | 한 글자짜리 JSON 문자열(`"차"`) |
| 시간 | 정수 밀리초. 부동소수 금지 |
| 없음 | 값이 없을 수 있는 필드는 **항상 있고** 값이 `null`이다(필드를 생략하지 않는다). 해당 필드: `timer`, `word_rejected.word`, `match_ended.winner`. Rust는 `Option`에 `skip_serializing_if`를 쓰지 않는다 |
| 모르는 필드 | 무시한다(양쪽 모두) |
| 모르는 `type`·enum 값 | Rust: 오류 응답(`invalid_command`). C#: 예외(조용히 무시하지 않는다). **예외: 오류 `code`** — C#은 모르는 `code`를 일반 오류로 다룬다(§6, §7) |
| 빠진 필드 | 이 계약(ABI 2)의 필드는 **모두 필수**다. 빠지면 `invalid_command`. 기본값으로 채우지 않는다(오타가 조용히 기본값이 되는 것을 막는다) |
| 단어 | 이벤트에 실리는 단어는 **정규화된 표기**(NFC, 공백 제거)다. 명령의 `word`는 입력 그대로 보낸다(정규화는 Rust가 한다 — Unity는 하지 않는다) |
| 숫자 범위 | `seed`는 0 ~ 2^64−1의 정수(JSON 정수). C#은 `ulong`으로만 다루고 `double`을 거치지 않는다(§4.1의 경계 예시) |

### 2.1 C# 쪽 읽고 쓰기 규칙 [제안 — `ffi-bridge` 검토 반영]

구현은 `Scripts/Bridge`(`ffi-bridge`). 계약으로 고정하는 것만 적는다.

| 항목 | 규칙 |
|---|---|
| 다형 이벤트 | 변환기가 `type` 값으로 구체 형을 고른다. 모르는 `type`은 예외. 형 이름을 JSON에 싣는 기능(`TypeNameHandling`)은 쓰지 않는다 |
| 필수·null | `winner`·`word`·`timer`는 "있어야 하지만 null 허용", 나머지 필드는 "있어야 하고 null 불가"로 검사한다 |
| `hits` | 정수 배열(`int[]`)로 읽는다. 바이트 배열 형으로 두지 않는다(base64 문자열로 다뤄진다) |
| `next_chars` | 문자열 배열(`string[]`)로 읽는다 |
| enum | 문자열로만 읽는다. 정수 값은 받지 않는다 |
| 오류 `code` | 문자열로 둔다(enum으로 강제하지 않는다) |
| 날짜 추측 | 끈다(문자열을 날짜로 바꾸지 않는다) |
| 설정 | 전역 기본 설정에 기대지 않고 브리지 전용 직렬화 설정을 쓴다 |
| 코드 제거 | IL2CPP의 코드 제거로 DTO가 빠지지 않게 보존 표시를 한다 |

구현 메모(2026-12-04, `ffi-bridge` — `Scripts/Bridge/WordChainJson.cs`):

- DTO를 Newtonsoft의 **리플렉션으로 채우지 않는다.** JSON 토큰에서 필드를 하나씩 직접 읽고 쓴다
  (AOT의 코드 제거·제네릭 문제를 피하고, 위 표의 "필수·null" 검사를 필드마다 한다). Newtonsoft는 JSON을 읽고 쓰는 데만 쓴다.
- 보존 표시는 **`[Preserve]` 특성만** 쓴다. `link.xml`은 두지 않는다(리플렉션으로 찾는 형이 없다).

> ⚠️ 확인 필요: `com.unity.nuget.newtonsoft-json`의 IL2CPP(AOT) 동작과 `ulong` 최댓값 쓰기는 EditMode·실기기 테스트로 확인한다.
> `ulong` 쓰기가 정확하지 않으면 `seed`를 문자열로 바꾼다(승인 전이면 문서 수정, 승인 뒤면 §7의 +1).

---

## 3. 응답 형식

`wc_engine_apply`는 항상 다음 둘 중 하나를 돌려준다.

성공:

```json
{"ok":true,"events":[{"type":"word_accepted","player":0,"word":"차표","next_chars":["표"],"next_player":1,"dead_end":false}],"timer":{"player":1,"remaining_ms":30000,"limit_ms":30000}}
```

오류(§6):

```json
{"ok":false,"error":{"code":"invalid_command","message":"data error at line 1 column 23"}}
```

| 필드 | 뜻 |
|---|---|
| `ok` | `true`면 명령이 정상 처리됐다(거절·무시도 정상 처리다). `false`면 **상태가 바뀌지 않았다**(예외: `internal_error` — §6) |
| `events` | 이 명령으로 생긴 이벤트, 일어난 순서대로. 없으면 빈 배열 |
| `timer` | 명령을 적용한 **뒤**의 턴 타이머. 대결 중이 아니면 `null` |
| `timer.player` | 지금 턴을 가진 플레이어 |
| `timer.remaining_ms` | 그 턴의 남은 시간 |
| `timer.limit_ms` | 턴 제한시간(항상 `30000` — ADR-0061, 이전 `20000`은 ADR-0013). Unity는 이 값으로 시간 막대의 비율을 계산한다 |

`timer`를 두는 이유 [제안]: 제한시간은 설정 필드 없이 코어 상수이고(ADR-0061), 클라이언트는 30초라는 숫자도
"어느 이벤트에서 시간이 0으로 돌아가는가"도 따로 갖지 않아야 한다(P1). 이벤트가 아니라 응답의 한 칸이므로
`docs/game-rules.md` 예시 표의 이벤트 순서는 바뀌지 않는다.

| 대안 | 평가 |
|---|---|
| **응답에 `timer` (채택)** | Unity가 시간 규칙을 하나도 갖지 않는다. C# `Apply`의 반환형이 이벤트 목록 + 타이머가 된다(§3.1) |
| `Tick`마다 `TimerUpdated` 이벤트 | 이벤트 모델만으로 끝난다. 매 `Tick`에 이벤트가 생겨 이벤트 기록이 시끄럽고 예시 표의 "(없음)"이 전부 바뀐다 |
| `MatchStarted`에 `turn_time_ms`만 싣고 Unity가 자기가 보낸 `Tick`을 더해 표시 | 응답이 가장 작다. "타이머가 언제 0이 되는가"를 Unity가 한 번 더 구현하게 된다 |

`timer`는 **표시용**이다. 시간 초과를 Unity가 판단하지 않는다(판정은 `attack_hit` 이벤트로만 안다).

### 3.1 C# 인터페이스의 모양 [제안]

```csharp
public interface IWordChainEngine : IDisposable {
    EngineResponse Apply(WordChainCommand command);
}

public sealed class EngineResponse {
    public IReadOnlyList<WordChainEvent> Events { get; }
    public TurnTimer Timer { get; }          // 대결 중이 아니면 null
}
```

- 브리지는 C# 이벤트·콜백을 제공하지 않는다. `Apply`의 **반환값으로만** 결과를 준다. 그래서 이벤트를 처리하는 도중에
  엔진이 다시 불리는 일(재진입, §8)이 구조적으로 생기지 않는다.
- `ok:false`는 예외로 올린다. `no_start_word`만은 프로그램 오류가 아니므로 **전용 예외 형(또는 결과 형)** 으로 구분해
  설정 화면이 안내할 수 있게 한다.
- 매 프레임 `tick`의 JSON 왕복 비용(호출당 작은 할당 몇 번)은 계약을 바꾸지 않고 줄일 수 있다(고정 형식 문자열로 `tick` 쓰기 등).

> ⚠️ 확인 필요: 실기기 IL2CPP에서 `tick` 한 번의 시간과 할당량은 재지 않았다.

---

## 4. 명령

### 4.1 `start_match`

새 대결을 시작한다. 어느 상태에서든 보낼 수 있고, 진행 중이던 대결은 버려진다(그 대결의 `match_ended`는 나오지 않는다).

```json
{
  "type": "start_match",
  "config": {
    "battle_mode": "tank",
    "hits_to_win": 3,
    "banned_words": ["차표", "사탕"],
    "banned_categories": ["specialized"],
    "rules": {
      "dueum_forward": true,
      "dueum_reverse": false,
      "allow_dead_end_words": true,
      "allow_dialect": true,
      "allow_north_korean": true,
      "allow_archaic": true,
      "allow_opendict_only": true
    },
    "seed": 42
  }
}
```

`seed` 경계 예시(양쪽 테스트가 **값이 바뀌지 않고** 쓰이고 읽히는지 확인한다 — u64 최댓값, 그리고 `double`로는 정확히 표현되지 않는 2^53+1):

```json
{"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":18446744073709551615}}
```

```json
{"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":9007199254740993}}
```

| 필드 | 형 | 뜻·제약 |
|---|---|---|
| `battle_mode` | `"tank"` \| `"arm_wrestling"` \| `"tug_of_war"` \| `"robot_boxing"` | 저장만 한다. 규칙에 영향 없음 |
| `hits_to_win` | 정수 1~9 [추천안] | 승리에 필요한 공격 성공 횟수. 화면 기본값 3(R2). `0`과 `10`~`255` → `invalid_config`. 음수·256 이상·정수가 아닌 값 → `invalid_command`(형이 `u8`이라 읽는 단계에서 걸린다) |
| `banned_words` | 문자열 배열 | 금지어(R5). 엔진이 정규화한다. 정규화 뒤 완성형 한글이 아니거나 빈 항목은 버린다. 중복 허용 |
| `banned_categories` | 문자열 배열 | **추가로** 금지할 카테고리 id. 모르는 id → `invalid_config`. 유효한 id는 `docs/categories.md` §1(`dictionary-data` 소유)이 정한다. 2026-12-04 현재: `profanity`, `sexual`, `violence`, `hate`, `substance`, `specialized`, `religion`, `military`. **2026-12-07 추가: `metal`**(금속 이름, 비트 11 — ADR-0058. 선택 카테고리이며 엔진이 스스로 금지하지 않는다. `metal` 정의가 없는 옛 사전 DB에서는 모르는 id라 `invalid_config`다. id 목록은 ABI가 아니라 사전이 정하므로 ABI는 그대로다) |
| `rules.dueum_forward` | bool | 두음법칙 정방향(력→역). 화면 기본값 `true` [확정 ADR-0003] |
| `rules.dueum_reverse` | bool | 두음법칙 역방향(역→력·녁). 화면 기본값 `false` [확정 ADR-0003] |
| `rules.allow_dead_end_words` | bool | 한방단어 허용. 화면 기본값 `true` [확정 ADR-0005] |
| `rules.allow_dialect` | bool | 방언 허용. 화면 기본값 `true` [확정 ADR-0010, 이름은 제안] |
| `rules.allow_north_korean` | bool | 북한어 허용. 화면 기본값 `true` [확정 ADR-0010, 이름은 제안] |
| `rules.allow_archaic` | bool | 옛말 허용. 화면 기본값 `true` [확정 ADR-0010, 이름은 제안] |
| `rules.allow_opendict_only` | bool | 우리말샘에만 있는 일반어 허용. 화면 기본값 `true` [확정 ADR-0010, 이름은 제안] |
| `seed` | 정수(u64) | 난수 seed. 같은 사전·설정·seed·명령 순서 → 같은 이벤트. Unity는 값을 쓰기만 한다(어느 이벤트에도 실리지 않는다) |

- **제한시간 필드는 없다.** 30초는 코어 상수다(ADR-0061). 응답의 `timer.limit_ms`로 알 수 있다.
- **플레이어 목록·닉네임 필드는 없다.** 플레이어는 항상 `0`과 `1`이다.
- **기본 안전 프리셋 5종**(`profanity`, `sexual`, `violence`, `hate`, `substance`)은 **엔진이 항상 적용한다.**
  `banned_categories`에 적지 않아도 되고(적어도 된다), 이 계약에는 **끄는 방법이 없다.** [추천안 — §13의 1]
  - `CLAUDE.md` §6은 "기본 프리셋 해제는 설정 잠금 뒤에서만 가능"이라고 한다. 이 계약(ABI 1, 2 모두)에는 그 기능을 넣지 않았다.
    넣기로 하면 필드 추가와 함께 버전 규칙(§7)을 따른다.
  - **Unity는 안전 프리셋 5종을 `banned_categories`에 적지 않는다** [확정 — 2026-12-04, 추천안대로]. 엔진이 항상 적용하므로
    Unity의 `MatchSetup`은 교사가 **추가로** 고른 카테고리 id만 보낸다(지금 구현이 그렇다). 안전 프리셋이 걸리는지는 Unity가 보낸 값에 달려 있지 않다.
    엔진이 "적어도 된다"(적힌 프리셋 id를 받아들인다)는 것은 그대로다 — JSON의 모양과 ABI는 바뀌지 않는다.
- 화면의 "기본값"은 Unity 설정 화면의 초기값이다. JSON에서는 모든 필드를 보내야 한다(§2).

성공하면 `match_started` 하나가 나온다. 실패(`invalid_config`, `no_start_word`, `dict_error`)하면 상태는 호출 전 그대로다
(진행 중이던 대결이 있었다면 그대로 이어진다).

걸리는 시간은 §8.2를 본다.

### 4.2 `submit_word`

```json
{"type":"submit_word","player":0,"word":" 차 표 "}
```

| 필드 | 뜻 |
|---|---|
| `player` | 단어를 낸 플레이어 |
| `word` | 입력한 그대로의 문자열. 엔진이 정규화한다 |

결과: `word_accepted` / `word_rejected` / `command_ignored` 가운데 하나.

### 4.3 `give_up_turn` — '모르겠어요' [확정 ADR-0008]

```json
{"type":"give_up_turn","player":1}
```

지금 턴을 가진 플레이어가 보내면 즉시 턴 실패다: `attack_hit`(`cause: "gave_up"`) → `round_reset` 또는 `match_ended`.
턴이 아닌 플레이어가 보내면 `command_ignored`.

### 4.4 `tick`

```json
{"type":"tick","elapsed_ms":100}
```

| 필드 | 뜻 |
|---|---|
| `elapsed_ms` | 지난번 `tick` 뒤로 흐른 시간(정수 ms, 0 ~ 2^32−1). `0`이면 상태를 바꾸지 않고 현재 `timer`만 돌려준다. 음수·범위 밖 → `invalid_command` |

결과: 이벤트 없음 / `timer_warning` / `attack_hit`(`cause: "timeout"`) → `round_reset` 또는 `match_ended`.
대결 중이 아니면 이벤트 없이 무시된다(`"events":[]`, `"timer":null`).

엔진은 받은 `elapsed_ms`를 **그대로** 더한다(상한 없음). `docs/game-rules.md`의 예시(`Tick(30_000)` 등)와
`wordchain-cli`의 재생이 그대로 성립한다. 시계를 어떻게 재는지는 아래 Unity 쪽 규칙이 정한다.

**Unity가 지킬 것** [제안 — M5 반영]:

1. **시계**: 프레임 사이의 실제 경과 시간(시간 배율의 영향을 받지 않는 값, `Time.unscaledDeltaTime`)을 쓴다.
   밀리초 미만의 나머지는 버리지 말고 다음 `tick`으로 넘긴다.
2. 대결 중에는 매 프레임(또는 100ms 이하 간격으로) `tick`을 보낸다.
3. **한 번에 보내는 경과 시간의 상한** [추천안 — §13의 6]: 한 프레임의 경과 시간이 `250`ms를 넘으면 `250`ms만 보낸다
   (기기가 잠깐 멈춘 시간을 아이의 턴에서 깎지 않는다). 이 상한은 Unity의 **시계 쪽** 규칙이고 엔진은 모른다.
4. **시간을 멈춰야 할 때는 `tick`을 보내지 않는다.** 엔진에 일시 정지 명령은 없다.
   - 대결 시작 연출(`match_started` 뒤), 타격·라운드 리셋 연출(`attack_hit`·`round_reset` 뒤) 동안
   - 앱이 뒤로 가 있는 동안. **일시 정지는 `OnApplicationPause`로만 판단한다**(`OnApplicationFocus`는 쓰지 않는다 —
     화면 키보드가 뜰 때 포커스를 잃은 것으로 처리되면 입력 중에 타이머가 멈춘다).
   - 앱이 돌아온 뒤 **첫 프레임의 경과 시간은 버린다**(뒤로 가 있던 시간이 들어 있다).
5. **시간이 흘러야 할 때는 `tick`을 계속 보낸다.**
   - 거절 안내가 떠 있는 동안(ADR-0004), '모르겠어요'·"그만하기"를 한 번 더 묻는 동안(ADR-0008), 화면 키보드가 떠 있는 동안
6. 연출 중에는 입력도 받지 않는다(엔진은 연출을 모르므로, 그동안 온 `submit_word`를 정상 판정한다).

> ⚠️ 확인 필요: 대상 Unity 버전에서 화면 키보드가 포커스·일시 정지 콜백을 일으키는지 실기기에서 확인한다.
> 250ms는 제안값이다(초당 4프레임보다 느린 구간만 깎인다).

**대결 중 앱이 종료되면** [추천안 — §13의 7]: 엔진은 상태를 저장하지 않는다. Android가 프로세스를 끝내면 그 대결은 사라지고,
다시 켜면 처음 화면에서 시작한다. 상태를 다시 묻는 명령도 이 계약(ABI 2)에는 없다(Unity는 받은 이벤트로 화면 상태를 유지한다).

### 4.5 `forfeit` — "그만하기" [확정 ADR-0008]

```json
{"type":"forfeit","player":1}
```

대결 전체 기권. 어느 쪽 턴이든 보낼 수 있다. `match_ended`(`reason: "forfeit"`, 승자는 상대) 하나가 나온다. `attack_hit`은 없다.

Unity의 표시 [확정 ADR-0027 — 2026-12-04]: 이 `match_ended`를 받으면 **승자를 표시하지 않는다**(§5.7). 명령과 이벤트는 위 그대로다.

---

## 5. 이벤트

모든 이벤트는 `"type"`을 가진다. `hits`는 항상 `[플레이어 0의 공격 성공 횟수, 플레이어 1의 공격 성공 횟수]`다.

### 5.1 `match_started`

```json
{"type":"match_started","first_player":0,"start_word":"기차","next_chars":["차"],"hits_to_win":3}
```

| 필드 | 뜻 |
|---|---|
| `first_player` | 첫 라운드의 선공(seed로 정해진다 — ADR-0008) |
| `start_word` | 첫 라운드의 시작 단어(ADR-0018) |
| `next_chars` | 시작 단어를 이을 때 허용되는 첫 글자 목록. 순서: 끝글자 → 정방향 글자 → 역방향 글자(ㄹ, ㄴ) |
| `hits_to_win` | 설정에서 받은 값(화면 표시용) |

### 5.2 `word_accepted`

```json
{"type":"word_accepted","player":0,"word":"능력","next_chars":["력","역"],"next_player":1,"dead_end":false}
```

| 필드 | 뜻 |
|---|---|
| `player` | 단어를 낸 플레이어 |
| `word` | 정규화된 표기 |
| `next_chars` | 다음 단어의 허용 첫 글자 목록(1~3개). Unity는 계산하지 않고 이 값을 표시한다 |
| `next_player` | 다음 턴을 가진 플레이어(항상 상대) |
| `dead_end` | **(ABI 4, ADR-0063)** 이 단어의 끝글자 뒤로 이을 허용 단어가 없으면 `true`, 있으면 `false`. 이미 계산한 값의 표시이며 판정이 아니다. 아래 §15.2 |

이름은 `next_chars`(복수형)다. `CLAUDE.md` §2.3 초안의 `next_char`에서 바꿨다 [제안].

### 5.3 `word_rejected`

거절돼도 턴과 타이머는 그대로다(ADR-0004). 낸 플레이어가 다시 입력한다.

`reason`은 아래 **11종** 가운데 하나다. 표의 위에서 아래가 **판정 순서**이고, 먼저 걸린 것 하나만 나온다
[확정 ADR-0006, ADR-0016, ADR-0025].

| 순서 | `reason` | `word` | 뜻 |
|---|---|---|---|
| 1 | `invalid_input` | **`null`** | 완성형 한글이 아닌 글자가 있다 |
| 2 | `too_short` | **`null`** | 2음절 미만(사전 DB에는 2음절 이상만 있으므로 "사전에 있는 표기"가 될 수 없다) |
| 3 | `wrong_start_char` | 표기 **또는 `null`** | 첫 글자가 허용 첫 글자 목록에 없다 |
| 4 | `already_used` | 표기 | 이번 대결에서 이미 쓴 단어(이미 화면에 나왔던 단어다) |
| 5 | `banned_word` | **`null`** | 금지어 [확정 ADR-0014: 표시하지 않음] |
| 6 | `not_in_dictionary` | **`null`** | 사전 DB에 없다 |
| 7 | `not_noun` | 표기 **또는 `null`** | 명사 뜻이 없다. 의존 명사 뜻만 있는 표기도 여기에 든다 [추천안 — §13의 3, ADR-0019의 보완] |
| 8 | `excluded_word_kind` | **`null`** | 이번 대결에서 쓰지 않는 종류(끈 종류, 지명이 아닌 고유명사) [확정 ADR-0016] |
| 9 | `banned_category` | **`null`** | 금지 카테고리 [확정 ADR-0006: 표시하지 않음] |
| 10 | `dead_end_word` | 표기 | 한방단어(금지 설정일 때만). 여기까지 온 단어는 9번을 통과했다 |
| 11 | `dead_end_on_first_move` | 표기 | 한방단어 **허용** 설정에서 라운드의 첫 수로 낸 한방단어 [확정 ADR-0025 — 아래 "라운드의 첫 수"]. ABI 2에서 더해졌다 |

**단어를 싣는 조건** [확정 ADR-0020 — §13의 12. `kid-safety-reviewer` 검토 #1·#2 반영. 4번은 ADR-0024로 보완]:
엔진은 다음을 **모두** 만족하는 표기만 `word`에 싣는다. 하나라도 아니면 `null`이다. 판정 순서는 바뀌지 않는다.

1. 사전 DB에 있는 표기다.
2. 금지어가 아니다.
3. 금지 카테고리(기본 안전 프리셋 5종 + 추가 금지 카테고리)에 걸리지 않는다.
4. **이번 대결에서 쓰지 않는 종류가 아니다** [확정 ADR-0016, ADR-0024]. "쓰지 않는 종류"는 **명사 뜻이 있는데 이번 대결의
   필터에서 그 종류가 꺼져 있는 표기**다(`info.has_noun() && !filter.kind_allowed(&info)` — `architecture.md` §5.3).
   - 끈 종류(방언·북한어·옛말·우리말샘 전용)의 명사, 그리고 지명이 아닌 고유명사(인명 등 — 설정과 무관하게 늘 해당).
   - 사유가 `excluded_word_kind`일 때뿐 아니라 **`wrong_start_char`로 거절될 때도** 이 조건을 본다
     (ADR-0024 — 이전에는 "사유가 `excluded_word_kind`가 아니다"여서, 첫 글자만 틀리게 내면 이런 단어가 다시 떴다).
   - 명사 뜻이 없는 보통 말(`차갑다` 등)은 여기에 걸리지 않는다. 지금처럼 싣는다.

- 그래서 `wrong_start_char`와 `not_noun`은 단어에 따라 `null`일 수 있다. 예: 금지 카테고리 단어, 방언을 끈 대결의 방언 전용 단어,
  인명 전용 표기를 첫 글자만 틀리게 내면 `wrong_start_char`이지만 `word`는 `null`이다.
- 한 문장으로: **첫 글자가 맞았다면 단어가 숨겨졌을 표기는 첫 글자가 틀려도 숨긴다.**
- `not_in_dictionary`는 **항상 `null`** 이다. 사전에 없는 말에는 안전 필터가 닿지 않기 때문이다.
- 이를 위해 엔진은 `wrong_start_char`일 때도 사전을 한 번 조회한다(`architecture.md` §6.3). ADR-0024는 조회를 늘리지 않는다.
- `wrong_start_char`에서 `word`가 `null`이어도 문구("첫 글자가 달라요…")와 입력창(글자를 남긴다)은 같다. 입력창을 비우는 것은 아래 세 사유뿐이다.

사유별 예시(순서대로). 단어는 형식을 보이기 위한 것이고, 실제 판정 결과는 사전과 대결 상태에 따른다.

```json
{"type":"word_rejected","player":0,"reason":"invalid_input","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"too_short","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"wrong_start_char","word":"사과"}
```

```json
{"type":"word_rejected","player":0,"reason":"wrong_start_char","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"already_used","word":"차표"}
```

```json
{"type":"word_rejected","player":0,"reason":"banned_word","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"not_in_dictionary","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"not_noun","word":"차갑다"}
```

```json
{"type":"word_rejected","player":0,"reason":"excluded_word_kind","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"banned_category","word":null}
```

```json
{"type":"word_rejected","player":0,"reason":"dead_end_word","word":"차륜"}
```

```json
{"type":"word_rejected","player":0,"reason":"dead_end_on_first_move","word":"알루미늄"}
```

| 필드 | 뜻 |
|---|---|
| `player` | 단어를 낸 플레이어 |
| `reason` | 위 11종 가운데 하나 |
| `word` | 정규화된 표기 또는 `null`(위 표) |

- `word`가 `null`이면 **엔진이 단어를 돌려주지 않는다.** Unity가 실수로 표시하거나 이벤트 기록에 남는 것을 막는다.
  Unity는 `word`가 `null`인 거절에서 낸 단어를 **따로(큰 글씨로) 다시 띄우지 않는다.** 자신이 가진 입력 문자열로 대신 띄워도 안 된다.
- 입력창 [추천안]: `banned_word`·`excluded_word_kind`·`banned_category`에서는 **입력창을 비우고**, 그 문자열을 화면·기록 어디에도
  남기지 않는다. 그 밖의 사유에서는 아이가 친 글자를 **입력창에만** 남겨 고칠 수 있게 한다(`not_in_dictionary`의 오타 수정 등).
  자세한 것은 `docs/architecture.md` §9.4.
- 이 세 사유의 안내 문구는 **하나로 같다** [확정 ADR-0021]. 문구는 `docs/game-rules.md` §9.

#### 라운드의 첫 수 [확정 ADR-0025 — 사용자 결정 2026-12-04]

- 한방단어 허용 설정(`allow_dead_end_words: true`)이어도 **라운드의 첫 수**가 한방단어이면 `word_rejected`가 나온다.
  첫 수 = `match_started` 또는 `round_reset` 뒤 그 라운드에서 `word_accepted`가 한 번도 나오지 않은 상태에서의 제출
  (거절 뒤 다시 낸 단어 포함). 설정 필드는 없다 — `start_match`의 JSON은 바뀌지 않는다.
- 검사 위치는 판정 순서의 맨 끝(9번 `banned_category` 뒤)이다. `word`에는 표기를 싣는다(`dead_end_word`와 같은 이유).
- 턴·타이머는 다른 거절과 같다(그대로). "지금이 첫 수인가"는 엔진만 안다. Unity는 세지 않는다.
- `allow_dead_end_words: false`이면 첫 수에서도 지금처럼 `dead_end_word`다.

- 사유는 **`dead_end_on_first_move`**(위 표의 11번)다. 이 값이 더해져 **ABI 버전이 `2`가 됐다**(§7).
- C# 쪽 변경: `RejectReason`에 값 하나, 문구 표에 한 줄, 읽기 테스트, 기대 ABI 버전 상수 `2`. 그 밖의 형·필드는 그대로다.
- 안내 문구는 확정됐다(2026-12-04, `kid-safety-reviewer` 4차 검토 — `docs/game-rules.md` §9). 계약(JSON·ABI)에는 변화가 없다.

### 5.4 `timer_warning`

```json
{"type":"timer_warning","player":0,"remaining_ms":5000}
```

남은 시간이 **5000ms 이하로 처음 내려간** `tick`에서, 턴마다 한 번 나온다 [제안]. `remaining_ms`는 그 시점의 실제 남은 시간이다
(한 번에 큰 `tick`이 오면 5000보다 작을 수 있다). 같은 `tick`에서 시간 초과가 되면 나오지 않는다.

| 대안 | 평가 |
|---|---|
| **남은 5초 (채택)** | 한 단어를 더 입력해 볼 수 있는 시간으로 보았다(ADR-0061로 30초가 된 뒤에도 그대로 — 근거 문장의 "20초의 4분의 1"은 뺐다) |
| 남은 10초 | 턴의 절반이 "경고 상태"가 되어 경고의 뜻이 약해진다 |
| 경고 이벤트 없음(Unity가 `timer.remaining_ms`로 판단) | 이벤트가 하나 줄지만 "언제 경고하는가"라는 규칙 값이 Unity에 생긴다 |

> ⚠️ 확인 필요: 5초가 초등학생에게 알맞은지는 써 보고 확인해야 한다. 값은 코어 상수(`TIMER_WARNING_MS`)라서 바꾸기 쉽다.

### 5.5 `attack_hit`

```json
{"type":"attack_hit","attacker":0,"defender":1,"hits":[1,0],"cause":"timeout"}
```

| 필드 | 뜻 |
|---|---|
| `attacker` | 공격에 성공한 플레이어 |
| `defender` | 턴에 실패해 타격을 입은 플레이어 |
| `hits` | 이 타격을 **더한 뒤**의 값 |
| `cause` | `"timeout"`(시간 초과) \| `"gave_up"`('모르겠어요') |

같은 응답 안에서 바로 뒤에 `round_reset` 또는 `match_ended`가 온다.

| 대안 | 평가 |
|---|---|
| **`attack_hit`에 `cause` 필드 (채택)** | 이벤트 수와 순서가 예시 표 그대로다. 연출이 원인을 한 이벤트에서 안다 |
| 앞에 `turn_failed { player, cause }` 이벤트를 따로 냄 | "턴 실패"와 "타격"이 나뉘어 뜻은 분명하지만, 항상 붙어 다니는 이벤트 두 개가 된다 |

### 5.6 `round_reset`

```json
{"type":"round_reset","round":2,"first_player":1,"start_word":"녹차","next_chars":["차"]}
```

| 필드 | 뜻 |
|---|---|
| `round` | 새 라운드 번호(첫 라운드가 1이므로 2부터) |
| `first_player` | 새 라운드의 선공 = 방금 타격을 입은 플레이어 [확정 ADR-0008] |
| `start_word` | 새 시작 단어. 사용 단어 목록에 없던 단어다 |
| `next_chars` | 시작 단어를 이을 때의 허용 첫 글자 목록 |

### 5.7 `match_ended`

```json
{"type":"match_ended","winner":0,"reason":"hits_reached","hits":[3,1]}
```

```json
{"type":"match_ended","winner":0,"reason":"forfeit","hits":[1,2]}
```

```json
{"type":"match_ended","winner":null,"reason":"no_start_word","hits":[1,1]}
```

| 필드 | 뜻 |
|---|---|
| `winner` | 승자. `reason`이 `no_start_word`일 때만 `null` |
| `reason` | `"hits_reached"`(공격 성공 횟수 도달) \| `"forfeit"`(상대가 기권) \| `"no_start_word"`(새 시작 단어를 고를 수 없음) |
| `hits` | 최종 값. 기권이면 기권 시점의 값(기권으로 늘어나지 않는다) |

- `no_start_word`는 금지어·금지 카테고리가 지나치게 많아 시작 단어 후보가 바닥난 경우다(ADR-0018). 보통의 설정에서는 일어나지 않는다
  (기본 설정의 후보는 수천 개다 — `architecture.md` §5.5). Unity는 승패 없이 끝났다는 화면을 보여 준다. [추천안 — §13의 4]
- `forfeit`이면 `winner`에 상대가 실려 오지만 **Unity는 결과 화면과 스테이지 연출에서 승자를 표시하지 않는다** [확정 ADR-0027].
  "그만하기로 대결이 끝났어요"를 보이고 승리 연출을 하지 않는다. `hits`는 보여 줘도 된다(같은 강조로 — `architecture.md` §9.5).
  이것은 Unity의 표시 규칙이다. 이벤트의 필드와 값은 바뀌지 않았다(위 예시 그대로, ABI 2).

### 5.8 `command_ignored`

명령의 형식은 맞지만 **지금은 적용할 수 없어서** 상태를 바꾸지 않았다는 뜻이다. 오류가 아니다(`"ok":true`).

```json
{"type":"command_ignored","player":0,"reason":"not_your_turn"}
```

```json
{"type":"command_ignored","player":1,"reason":"no_match_in_progress"}
```

| `reason` | 언제 |
|---|---|
| `not_your_turn` | 대결 중, 턴이 아닌 플레이어의 `submit_word`·`give_up_turn` |
| `no_match_in_progress` | 대결 시작 전이거나 끝난 뒤의 `submit_word`·`give_up_turn`·`forfeit` |

- `submit_word`가 무시될 때 단어는 **판정하지 않고 이벤트에 싣지도 않는다.**
- 대결 중이 아닐 때의 `tick`은 `command_ignored`도 내지 않는다(매 프레임 오는 명령이라 이벤트가 쏟아진다).

| 대안 | 평가 |
|---|---|
| **이벤트 `command_ignored` (채택)** | 한 태블릿에서 두 아이가 누르는 상황에서는 차례가 아닌 입력이 정상적인 일이다. Unity가 "지금은 친구 차례예요"를 보여 줄 수 있다. `ok:false`는 프로그램 오류만 뜻하게 된다 |
| 오류 응답(`ok:false`, `not_your_turn`) | 이벤트 종류가 늘지 않는다. 정상적인 놀이 상황이 오류 기록에 섞인다 |
| 빈 이벤트 배열로 조용히 무시 | 가장 단순하지만 Unity가 왜 반응이 없는지 알 수 없다 |

### 5.9 응답 전체 예시

대결 시작:

```json
{"ok":true,"events":[{"type":"match_started","first_player":0,"start_word":"기차","next_chars":["차"],"hits_to_win":3}],"timer":{"player":0,"remaining_ms":30000,"limit_ms":30000}}
```

시간만 흐름(이벤트 없음):

```json
{"ok":true,"events":[],"timer":{"player":0,"remaining_ms":22000,"limit_ms":30000}}
```

수락(두음법칙 후보 2개, 턴이 상대에게 넘어가고 타이머가 새로 시작):

```json
{"ok":true,"events":[{"type":"word_accepted","player":0,"word":"능력","next_chars":["력","역"],"next_player":1,"dead_end":false}],"timer":{"player":1,"remaining_ms":30000,"limit_ms":30000}}
```

거절(턴은 그대로, 타이머는 이어서 흐른다):

```json
{"ok":true,"events":[{"type":"word_rejected","player":0,"reason":"wrong_start_char","word":"사과"}],"timer":{"player":0,"remaining_ms":19000,"limit_ms":30000}}
```

단어를 돌려주지 않는 거절:

```json
{"ok":true,"events":[{"type":"word_rejected","player":1,"reason":"excluded_word_kind","word":null}],"timer":{"player":1,"remaining_ms":25500,"limit_ms":30000}}
```

차례가 아닌 입력(상태 불변):

```json
{"ok":true,"events":[{"type":"command_ignored","player":0,"reason":"not_your_turn"}],"timer":{"player":1,"remaining_ms":25500,"limit_ms":30000}}
```

시간 초과 → 타격 → 라운드 리셋(한 응답):

```json
{"ok":true,"events":[{"type":"attack_hit","attacker":0,"defender":1,"hits":[1,0],"cause":"timeout"},{"type":"round_reset","round":2,"first_player":1,"start_word":"녹차","next_chars":["차"]}],"timer":{"player":1,"remaining_ms":30000,"limit_ms":30000}}
```

'모르겠어요' → 세 번째 타격 → 대결 종료(한 응답):

```json
{"ok":true,"events":[{"type":"attack_hit","attacker":0,"defender":1,"hits":[3,0],"cause":"gave_up"},{"type":"match_ended","winner":0,"reason":"hits_reached","hits":[3,0]}],"timer":null}
```

대결이 끝난 뒤의 `tick`:

```json
{"ok":true,"events":[],"timer":null}
```

---

## 6. 오류 응답

```json
{"ok":false,"error":{"code":"invalid_config","message":"hits_to_win must be between 1 and 9"}}
```

- `wc_engine_apply`의 오류와 `wc_engine_new`의 `*out_error`가 같은 모양이다.
- **`ok:false`이면 엔진 상태는 호출 전과 같다**(예외: `internal_error` — 아래).
- `code`는 프로그램이 분기하는 값(snake_case). C#은 문자열로 받고, **모르는 `code`는 일반 오류로 다룬다**(§2의 예외).
- `message`는 **개발자용**이다. 아이에게 보여 주지 않는다. 문구는 계약이 아니다(테스트는 `code`만 비교한다).

### 6.1 `code` 목록

| `code` | 어디서 | 뜻 | Unity의 처리 [제안] |
|---|---|---|---|
| `null_pointer` | new, apply | 인자가 NULL | 프로그램 오류. 기록하고 대결 중단 |
| `invalid_utf8` | new, apply | 인자가 UTF-8이 아니다 | 프로그램 오류 |
| `invalid_json` | apply | JSON으로 읽을 수 없다(문법 오류, 중간에 끝남) | 프로그램 오류 |
| `invalid_command` | apply | JSON이지만 계약과 다르다(모르는 `type`·enum 값, 빠진 필드, 형이 다름, 숫자가 형의 범위 밖, 플레이어가 0·1이 아님), 또는 명령이 1 MiB를 넘는다 | 프로그램 오류 |
| `invalid_config` | apply(`start_match`) | 설정 값이 범위 밖(`hits_to_win`이 0 또는 10~255), 모르는 카테고리 id | 프로그램 오류(설정 화면이 막아야 한다) |
| `no_start_word` | apply(`start_match`) | 이 설정으로는 시작 단어 후보가 없다(ADR-0018) | **프로그램 오류가 아니다.** 설정 화면으로 돌아가 "금지 설정이 너무 많아요"류의 안내(문구는 화면 설계) |
| `dict_open_failed` | new | 사전 파일을 열 수 없다(없음, 권한, SQLite 파일이 아님, `application_id`가 다름, 필요한 표가 없음, `meta.flags`에 안전 프리셋 5종 가운데 빠진 것이 있음 — §9.4) | 사전을 다시 복사(§9)한 뒤 한 번 더 시도. 그래도 실패하면 안내 화면 |
| `dict_schema_mismatch` | new | 사전 DB의 스키마 버전을 이 라이브러리가 모른다 | 빌드 오류(라이브러리와 사전이 맞지 않는다). 사전을 다시 복사해도 같으면 안내 화면 |
| `dict_error` | apply | 사전 조회 실패(대결 시작·대결 중), 사전에 안전 프리셋 카테고리가 없음(실제 사전은 열 때 걸러지므로 — §9.4 — 이 경로는 가짜 사전 등 다른 `WordLookup` 구현에서만 난다) | 엔진을 닫고 대결 중단. 다음 실행 때 사전을 다시 확인 |
| `engine_poisoned` | apply | 이전에 `internal_error`가 난 엔진이다 | 엔진을 닫고 새로 만든다 |
| `internal_error` | new, apply | 패닉을 잡았거나 있어서는 안 되는 상태 | 엔진을 닫고 새로 만든다. 대결은 이어 갈 수 없다 |

**규칙상의 거절·무시는 오류가 아니다.** `word_rejected`, `command_ignored`는 `ok:true`다.

### 6.2 오류 대응 표 (Rust 쪽 원인 → `code`) [제안 — M9]

| 원인 | `code` | 누가 정하나 |
|---|---|---|
| 포인터가 NULL | `null_pointer` | ffi |
| `CStr` → `str` 변환 실패 | `invalid_utf8` | ffi |
| 명령이 1 MiB 초과 | `invalid_command` | ffi(JSON으로 읽기 전에) |
| `serde_json` 오류, 분류가 문법(`Syntax`)·중간 끝(`Eof`) | `invalid_json` | ffi(`serde_json::Error::classify()`) |
| `serde_json` 오류, 분류가 데이터(`Data`) | `invalid_command` | ffi |
| `EngineError::InvalidConfig` | `invalid_config` | core |
| `LookupError::UnknownCategory` — `config.banned_categories`의 id | `invalid_config` | **core가 `EngineError::InvalidConfig`로 바꾼다**(ffi는 `EngineError`만 본다) |
| `LookupError::UnknownCategory` — `SAFETY_PRESET`의 id(사전과 라이브러리가 맞지 않는다) | `dict_error` | core가 `EngineError::Dictionary`로 올린다. 대결은 시작되지 않는다(안전 필터 없이 시작하지 않는다) |
| `EngineError::NoStartWord` | `no_start_word` | core |
| `EngineError::Dictionary(LookupError::Backend)` | `dict_error` | core |
| `EngineError::Internal` | `internal_error` + 엔진 poison | core |
| 잡은 패닉(`wc_engine_apply`) | `internal_error` + 엔진 poison | ffi |
| 잡은 패닉(`wc_engine_new`) | `internal_error`(엔진은 만들어지지 않는다) | ffi |
| `DictOpenError::Open`(안전 프리셋 5종이 `meta.flags`에 없는 경우 포함) | `dict_open_failed` | dict(`architecture.md` §5.7) |
| `DictOpenError::SchemaMismatch` | `dict_schema_mismatch` | dict |
| `poisoned`가 참인 엔진에 온 명령 | `engine_poisoned` | ffi |

`PlayerId`(0·1)와 `hits_to_win`(`u8`)의 형 검사는 읽는 단계(serde)에서 일어나므로 `invalid_command`다.
`hits_to_win`의 1~9 검사는 core가 하므로 `invalid_config`다.

### 6.3 `internal_error`와 poison [제안 — M7, 검토 항목 6]

- `internal_error`가 한 번 나면 그 엔진은 상태를 믿을 수 없으므로 이후의 모든 `wc_engine_apply`가 `engine_poisoned`를 돌려준다.
  `wc_engine_free`는 정상 동작한다.
- 구현 방식: `poisoned`는 `WcEngine`의 필드다. 코어를 부르기 **전에** `true`로 두고, 정상 반환(`Ok`, 또는 `Internal`이 아닌 `Err`)
  뒤에 `false`로 되돌린다. 패닉이나 `EngineError::Internal`이면 `true`로 남는다.
- 잡은 패닉의 내용물은 해제하지 않고 버린다(해제 중에 다시 패닉할 수 있다).
- **미리 준비한 오류 문자열**: 응답 문자열을 만드는 것 자체가 실패하는 경우(C 문자열 변환 실패 등)에도 NULL 대신
  **정적 상수로 둔 `internal_error` 응답**을 돌려준다. 이 문자열은 할당한 것이 아니므로 `wc_string_free`는 **주소로 알아보고
  해제하지 않는다.** C#은 구분하지 않고 평소처럼 `wc_string_free`를 부르면 된다.
- **잡을 수 없는 실패**: 메모리 할당 실패, 패닉 처리 중의 두 번째 패닉, 스택 넘침은 Rust에서 프로세스를 끝낸다.
  `catch_unwind`로 잡히지 않으며 이 계약이 다루지 않는다(앱이 종료된다).
- 릴리스 프로파일에 `panic = "abort"`가 들어오면 이 절 전체가 무력해진다. 빌드에서 막는다(§10).

### 6.4 `message`와 기록에 단어가 남지 않게 [제안 — M6]

- `message`에는 `word`·`banned_words`의 내용을 넣지 않는다.
- JSON을 읽다 난 오류의 원문(`serde_json`의 문구)에는 **입력 값이 들어갈 수 있다.** 그래서 릴리스 빌드의 `message`에는
  **분류와 위치(줄·열)만** 싣고, 원문 문구는 디버그 빌드(`debug_assertions`)에서만 싣는다.
- 같은 이유로 릴리스 빌드의 `message`에는 다음도 싣지 않는다(고정 문구만 싣고, 원문은 디버그 빌드에서만 싣는다)
  [`ffi-bridge` 구현 반영, 2026-12-04]:
  - `LookupError::Backend`의 원문(사전 백엔드의 오류 문구 — 조회하던 값이 섞일 수 있다).
  - `banned_categories`에 들어온 **모르는 카테고리 id**(호출자가 준 문자열이다).
  - 안전 프리셋의 id가 사전에 없다는 오류(`dict_error`)의 id는 라이브러리 상수이므로 그대로 싣는다.
- 패닉의 `message`에는 패닉 문구를 넣지 않고 **위치(파일:줄)만** 넣는다(문구에 단어가 섞일 수 있다).
- Rust는 로그를 남기지 않는다(로깅 의존성 없음). 진단은 `message`로만 나간다.
- **C# 브리지는 개발 빌드가 아니면 명령·응답 JSON을 로그로 남기지 않는다**(기기 로그에 아이의 입력과 금지어 목록이 남는다).

---

## 7. ABI 버전 규칙

- `wc_abi_version()`은 정수 하나를 돌려준다. **이 계약은 지금 `4`** 다(2026-12-09 — `2`는 ADR-0025, `3`은 ADR-0050, `4`는 ADR-0063·0064. 아래 변경 기록). 이 절의 나머지 "C#"·"Unity" 표현은 ABI 2 때의 것이고 Android에서는 Kotlin 브리지로 읽는다(§14.8).
  고칠 상수 두 곳: `wordchain-ffi`의 ABI 버전 상수(`wc_abi_version`이 돌려주는 값)와 C# `WordChainBridge`의 기대값 상수. 둘은 항상 같은 값이어야 한다.
- Unity(`WordChainBridge`)는 자신이 기대하는 값을 상수로 갖고, 시작할 때 비교한다. **다르면 엔진을 만들지 않고** 오류 화면을 보인다
  (옛 플러그인이 `Plugins/`에 남은 경우를 잡는다).
- 라이브러리를 찾지 못하거나(`DllNotFoundException`) 함수가 없는 경우(`EntryPointNotFoundException`)도 **버전 불일치와 같은 경로**로 처리한다.
- 이 계약은 **2026-12-04에 승인됐다. 지금부터 아래 규칙을 적용한다.**(승인 전에는 계약이 바뀌어도 `1`을 유지했다.)

| 변경 | 버전 | ADR |
|---|---|---|
| C 함수 추가·삭제·시그니처 변경 | **+1** | 필요 |
| 명령·이벤트·필드·enum 값의 삭제나 이름 변경, 형 변경 | **+1** | 필요 |
| **명령 종류 추가** | **+1** (새 C#이 옛 라이브러리를 만나면 `invalid_command`가 된다) | 필요 |
| 이벤트 종류 추가, 기존 enum에 값 추가(`reason`, `cause` 등) | **+1** (C#이 모르는 값을 받게 된다) | 필요 |
| 같은 명령에 대한 이벤트의 순서·뜻 변경, 판정 순서 변경 | **+1** | 필요 |
| 응답·이벤트에 **필드 추가**(받는 쪽은 모르는 필드를 무시한다) | 그대로 | 문서 갱신 |
| 명령에 **생략 가능한 필드 추가**(빠지면 이전과 같은 동작) | 그대로 | 문서 갱신 |
| `message` 문구, 코어 상수 값(`TURN_TIME_MS`, `TIMER_WARNING_MS`, `START_WORD_MIN_CONTINUATIONS`) | 그대로 | 값에 따라 ADR(ADR-0018, ADR-0061) |
| 오류 `code` 추가 | 그대로(C#은 모르는 코드를 일반 오류로 다룬다 — §2의 예외) | 문서 갱신 |

**승인 뒤 변경 기록:**

| 날짜 | 변경 | 버전 | 근거 |
|---|---|---|---|
| 2026-12-04 | `wrong_start_char`의 `word`가 `null`이 되는 경우가 늘었다(§5.3의 4번, ADR-0024) | **`1` 유지(예외)** | 위 표로는 "이벤트의 뜻 변경"이라 +1이다. 올리지 않은 이유: (1) 필드·형·enum 값·순서가 그대로이고 `word: null`은 ADR-0020부터 있던 값이라 C#은 고칠 것이 없다. (2) APK를 한 번도 빌드·배포하지 않았고 `.so`는 커밋하지 않으므로(ADR-0023), 버전 번호가 잡으려는 "옛 라이브러리와 새 C#의 어긋남"이 생길 배포물이 없다. **첫 APK를 기기에 배포한 뒤에는 이 예외를 쓰지 않는다**(같은 종류의 변경도 +1) |
| 2026-12-04 | `reason`에 `dead_end_on_first_move` 추가 — 한방단어 허용 설정에서도 라운드의 첫 수가 한방단어이면 거절한다(§5.3, ADR-0025) | **`1` → `2`** (사용자 결정) | 위 표의 "기존 enum에 값 추가"(+1) 그대로다. architect는 첫 배포 전 예외로 `1` 유지를 권했으나 사용자가 `2`를 골랐다. ADR-0024 때와 달리 C#을 고쳐야 하는 변경이고, 개발 PC에 옛 `.so`가 남은 경우를 실행 초기에 잡는다 |
| 2026-12-07 | `start_match.config.ai_players`, `command_ignored.reason`의 `ai_controlled`, `tick` 응답의 AI 수, JNI 함수 4개 (§14, ADR-0050·0043) | **`2` → `3`** | 위 표 |
| 2026-12-09 | 코어 상수 `TURN_TIME_MS` 20_000 → 30_000 (ADR-0061) | **그대로** | 위 표의 "코어 상수 값" |
| 2026-12-09 | `ai_players[].level`에 `"expert"`(ADR-0063), `word_accepted.dead_end` 필드(ADR-0063), C 함수 `wc_progress_apply`·JNI `nativeProgressApply` 추가(ADR-0064) (§15) | **`3` → `4`** | 위 표의 "enum 값 추가"·"C 함수 추가". 두 ADR을 한 배포에 실어 한 번만 올린다. 앱이 이미 빌드(1.1.0)돼 "첫 배포 전 예외"는 쓰지 않는다 |

- **사전 DB의 형식 버전은 별개**다(`PRAGMA user_version` / `meta.schema_version`, `docs/dictionary-data.md` §9.2). 라이브러리가 열 때 확인한다(§9.4).
- 네이티브 라이브러리와 C# 바인딩은 한 APK에 함께 들어가므로 버전이 어긋나는 것은 빌드 실수다. 버전 검사는 그 실수를 실행 초기에 드러내는 장치다.

---

## 8. 스레드 계약과 걸리는 시간

### 8.1 스레드 [추천안 — M1, §13의 9]

- **한 핸들에 대한 호출이 서로 겹치지 않으면 어느 스레드에서 불러도 된다.** 핸들은 한 스레드에서 다른 스레드로 넘길 수 있지만
  (`Send`), 두 스레드가 동시에 쓸 수는 없다(`Sync` 아님). 엔진은 내부에 잠금이 없다. 겹치지 않게 하는 책임은 C#에 있다.
- 그래서 `Dispose`를 놓쳤을 때 **종료자 스레드가 `wc_engine_free`를 부르는 것이 허용된다.**
- `wc_abi_version`과 `wc_string_free`는 핸들과 무관하므로 어느 스레드에서든 부를 수 있다.
- 재진입 금지: 이벤트를 처리하는 도중에 `wc_engine_apply`를 다시 부르지 않는다. 브리지가 반환값으로만 결과를 주므로(§3.1) 구조로 보장된다.
- **겹친 호출은 C# 브리지가 막는다** [`ffi-bridge` 구현 반영, 2026-12-04]: `WordChainBridge.Apply`가 끝나기 전에 `Apply`가 다시 불리면
  (다른 스레드에서든 재진입이든) 네이티브를 부르지 않고 `InvalidOperationException`을 낸다. 프로그램 오류로 다룬다.
- 엔진은 스레드를 만들지 않고, 콜백을 부르지 않으며, 호출이 끝나면 아무 일도 하지 않는다.
- 핸들은 앱에 하나만 둔다 [제안]. 여러 개를 만들어도 동작하지만 사전 DB를 그만큼 연다.
- **C# 선언**: `DllImport`의 핸들 인자는 `IntPtr`로 둔다. `SafeHandle` 파생 클래스는 그 `IntPtr`를 **감싸기만** 한다
  (해제 누락 방지, 해제 뒤 사용 차단). `SafeHandle`을 P/Invoke 인자로 직접 넘기지 않는다.
- MVP의 사용 방식은 **모든 `Apply`를 Unity 메인 스레드에서 동기로** 부르는 것이다(§8.2).

| 대안 | 평가 |
|---|---|
| **겹치지 않으면 어느 스레드든 (추천)** | 종료자 스레드의 해제가 계약 안에 들어온다. Rust 쪽 비용이 없다(사전 연결은 스레드 사이로 넘길 수 있다). 나중에 비동기 호출을 넣어도 계약이 바뀌지 않는다 |
| 메인 스레드 전용(이전 초안) | 말은 단순하지만 `SafeHandle` 종료자가 계약을 어긴다. 지키려면 종료자에서 해제를 포기해(누수) 야 한다 |

> ⚠️ 확인 필요: IL2CPP가 P/Invoke 인자의 `SafeHandle` 마샬링을 지원하는지 확인하지 않았다. 그래서 `IntPtr` 선언을 계약으로 했다.

### 8.2 걸리는 시간과 `start_match` [추천안 — M2, §13의 8]

- `submit_word`·`tick`·`give_up_turn`·`forfeit`은 사전 조회가 많아야 한 번이다(단어 조회 약 0.1ms, 개발 PC 실측 —
  `docs/dictionary-data.md` §14.4).
- `start_match`는 첫 글자별 허용 단어 수 표와 시작 단어 후보(약 6천 행), 금지어별 조회를 한다.
  표를 43만 행에서 직접 세면 메인 스레드가 눈에 띄게 멈출 수 있다(첫 글자 하나에 9~12ms, 개발 PC).

**추천안 (가): 첫 글자 요약 표를 빌드 때 만든다.** `dict-builder`가 `(첫 글자, 품사 비트, 어휘 구분 비트, 카테고리 비트) → 행 수`
요약 표를 앱 DB에 넣고, `wordchain-dict`는 대결 시작 때 그 표만 읽어 합산한다(`architecture.md` §5.4, §5.6의 D9).
`start_match`는 **동기 호출 그대로**이고 `IWordChainEngine`의 모양이 바뀌지 않는다. 표의 스키마는 `dictionary-data`가 정한다.

| 대안 | 평가 |
|---|---|
| **(가) 빌드 때 요약 표 (추천)** | 대결 시작이 수천~수만 행 읽기로 줄어든다. C# 인터페이스가 동기 하나로 남는다. 앱 DB가 조금 커지고 사전 스키마가 바뀐다 |
| (나) 비동기 호출(`StartMatchAsync`) | 사전을 고치지 않는다. C#이 `start_match`만 작업 스레드에서 부르고 전환 화면을 보여 준다. `IWordChainEngine`에 비동기 메서드가 생기고, 그동안 다른 호출이 겹치지 않게 막는 코드가 필요하다. §8.1의 스레드 계약 덕분에 **나중에 넣어도 ABI는 바뀌지 않는다** |
| 아무것도 하지 않음 | 대결 시작에 화면이 멈춘다. 저사양 태블릿에서 얼마나 걸릴지 모른다 |

- 목표 [제안]: 실기기에서 `start_match`가 **100ms 이하**면 동기 호출을 유지한다. 넘으면 (나)를 더한다.
- 측정: 개발 빌드에서 `Apply`를 감싸 명령별 시간을 기록하고, 실기기 확인 항목에 `wc_engine_new`·`start_match`·`tick` 시간을 넣는다.

**개발 PC 실측**(2026-12-04, `ffi-bridge` 보고. 요약 표를 넣은 앱 DB 기준):

| 항목 | 값 | 비고 |
|---|---|---|
| `start_match` 준비 | 약 **12 ms** | 요약 표를 넣기 전에는 268 ms였다 |
| `wc_engine_new`(사전 열기) | 2~44 ms | 요약 표(36,707행, 약 0.5 MiB — `docs/dictionary-data.md` §14.2)를 읽는 시간 포함 |
| 단어 조회 한 번 | 50~65 µs | |

**인덱스 `idx_words_first`를 뺀 뒤**(스키마 v3, ADR-0026. `dictionary-data` 측정 — `docs/dictionary-data.md` §14.4, 개발 PC, 중앙값):

| 항목 | 인덱스 있음(v2) | 없음(v3) |
|---|---|---|
| `start_match` 전체 | 약 22~23 ms | 약 **17.6~20 ms** |
| 사전 열기 | 약 31~35 ms | 약 30~32 ms |
| 단어 조회(파일 캐시가 데워진 상태) | 약 4.0~4.2 µs | 약 3.8~3.9 µs |
| 첫 글자 목록(기본키 범위) | 약 1.30~1.34 ms/글자 | 약 1.26~1.33 ms/글자 |
| 앱 DB 크기 | 27.5 MB | 14.3 MB |

- 이 표는 위 표와 측정 방법이 달라 값을 서로 견줄 수 없다(위 `start_match` 12 ms는 준비 구간, 위 단어 조회 50~65 µs는 캐시가 식은 상태).
  두 열의 비교에만 쓴다. 느려진 항목이 없다.
- **M2는 요약 표로 해소됐다.** 개발 PC에서는 목표(100 ms)의 5분의 1 이하다. (나) 비동기 호출은 넣지 않는다.
  실기기에서 목표를 넘으면 그때 더한다(ABI는 바뀌지 않는다).

> ⚠️ 확인 필요: Android 실기기에서 `start_match`와 `wc_engine_new`가 걸리는 시간은 재지 않았다. 위 값은 개발 PC의 것이다.

---

## 9. Android에서 사전 DB를 준비하는 절차 [확정 ADR-0002, 절차는 제안]

Android에서 `StreamingAssets`는 APK 안에 있어 SQLite가 직접 열 수 없다. 첫 실행 때(그리고 번들된 사전이 바뀌었을 때)
`Application.persistentDataPath`로 복사하고 그 **실제 경로**를 `wc_engine_new`에 넘긴다. 이 복사는 기기 안의 파일 읽기이며
네트워크 호출이 아니다. 구현은 `Scripts/Bridge`(`ffi-bridge`)에 둔다.

### 9.1 파일

| 위치 | 파일 | 누가 만드나 |
|---|---|---|
| `StreamingAssets/dict/` | `words.sqlite`, `manifest.json`, `DATA_LICENSE.txt` | `dict-builder`(빌드 산출물) |
| `persistentDataPath/dict/` | `words.sqlite`, `manifest.json` (복사본) | 앱(첫 실행) |

`manifest.json`에서 쓰는 값: 사전 DB의 파일 이름(`db.file`), 바이트 수(`db.bytes`), SHA-256(`db.sha256`).
2026-12-04에 빌드된 manifest에 이 세 필드가 있는 것을 `ffi-bridge`가 확인했다. 앱 DB는 약 24.7 MiB다(`docs/dictionary-data.md` §14.2).

### 9.2 실행할 때마다

1. `StreamingAssets/dict/manifest.json`을 읽는다(`UnityWebRequest`, APK 안의 주소).
   **`UnityWebRequest`는 `Application.streamingAssetsPath` 아래의 APK 내부 주소를 읽는 데만 쓴다. `http://`·`https://` 주소는
   금지다**(런타임 네트워크 호출 없음 — R6). 브리지가 주소를 검사하고 EditMode 테스트로 고정한다(§11).
2. `persistentDataPath/dict/manifest.json`을 읽는다(일반 파일).
3. 다음이 **모두** 참이면 복사하지 않고 5번으로 간다.
   - 기기 쪽 manifest가 있고, 그 SHA-256이 번들 manifest의 SHA-256과 같다.
   - `persistentDataPath/dict/words.sqlite`가 있고, 크기가 manifest의 바이트 수와 같다.
4. 아니면 복사한다(§9.3).
5. `persistentDataPath/dict/words.sqlite`의 절대 경로로 `wc_engine_new`를 부른다.

**`UnityWebRequest`와 INTERNET 권한** [2026-12-04 — `ffi-bridge` 확인, 사용자 결정: 추천안대로 유지]

1번의 `UnityWebRequest`는 APK 안의 파일을 읽는 데만 쓰고, 그 일에는 네트워크 권한이 필요 없다. 그런데 Unity의 Android 빌드가
스크립트의 `UnityWebRequest` 참조만으로 `android.permission.INTERNET`을 manifest에 넣는 것으로 보인다.

> ⚠️ 확인 필요: 위 "자동으로 넣는다"는 **빌드 도구 안의 문자열을 근거로 한 판단이고 실기(실제 APK)로 확인하지 않았다.**
> 아래 대책은 그것이 사실이든 아니든 해롭지 않게 짰다(권한이 없으면 지울 것이 없고, 검사는 그대로 통과한다).

대책(구현은 `ffi-bridge`):

- `Scripts/Bridge/Editor/OfflineManifestPostprocessor.cs`가 **Gradle 프로젝트가 만들어진 직후** `unityLibrary`와 `launcher`의
  `AndroidManifest.xml`에서 INTERNET 선언을 지우고, 라이브러리에서 병합돼 들어오는 선언도 지워지도록 launcher manifest에 제거 표시를 넣는다.
  manifest를 찾지 못하거나 고치지 못하면 **빌드를 실패시킨다**(권한이 든 APK가 조용히 나오지 않게).
- **Development Build에서는 권한을 남긴다**(프로파일러·스크립트 디버거가 소켓을 쓴다). Development Build로 만든 APK는 배포하지 않는다.
- `scripts/check-apk-permissions.sh <apk>`가 만들어진 APK의 권한을 읽어 네트워크 권한
  (`INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`)이 하나라도 있으면 실패한다.
- **배포용 APK(Development Build 끔)는 검사 스크립트 통과가 출시 조건이다**(§10).

### 9.3 복사 (중간에 꺼져도 깨진 DB를 쓰지 않게) [제안 — M4]

"이름 바꾸기가 기존 파일을 대체한다"에 기대지 않는다(Unity의 .NET에서 대상이 있는 이름 바꾸기는 실패한다).
manifest를 먼저 지우므로 원자적 대체가 필요 없다.

1. 엔진이 열려 있으면 먼저 `wc_engine_free`로 닫는다. **건너뛸 수 없는 단계다** — 엔진은 사전 파일이 바뀌지 않는다고 믿고
   열어 두므로(§9.4), 열린 채로 파일을 지우거나 바꾸면 결과를 보장할 수 없다(§1.2의 `wc_engine_free` 행).
   C# 복사기(`DictionaryInstaller`)는 생성할 때 **`closeEngineBeforeCopy` 콜백을 필수로 받고**(null이면 예외),
   복사가 필요하다고 판단하면 파일을 건드리기 전에 그 콜백을 부른다. 콜백은 열려 있는 엔진을 닫아야 한다(없으면 아무 일도 하지 않는다).
2. 기기 쪽 `manifest.json`을 **먼저 지운다**(이 뒤로 중단되면 다음 실행에서 다시 복사하게 된다).
3. 기기 쪽의 옛 `words.sqlite`와 남아 있는 `words.sqlite.tmp`를 지운다(필요한 빈 공간이 DB 1개 분량으로 준다).
4. 번들의 `words.sqlite`를 `persistentDataPath/dict/words.sqlite.tmp`에 **파일로 바로** 쓴다(전체를 메모리에 올리지 않는다).
5. 임시 파일의 크기와 SHA-256(파일을 흘려 읽으며 계산)이 번들 manifest와 같은지 확인한다. 다르면 임시 파일을 지우고 실패 처리한다.
6. 임시 파일을 디스크에 내려 쓴 뒤(flush), 이름을 `words.sqlite`로 바꾼다(대상이 없는 상태의 단순 이름 바꾸기).
7. **마지막에** manifest를 쓴다(임시 파일에 쓰고 내려 쓴 뒤 이름 바꾸기 — 2번에서 지웠으므로 대상이 없다).

- 실행할 때마다 DB 전체의 해시를 계산하지는 않는다(복사 직후 한 번만). 평소에는 manifest와 파일 크기만 본다.
- 저장 공간 부족은 미리 검사하지 않는다. 쓰기 실패와 5번의 크기·해시 불일치로 판단한다.
- 실패하면 엔진을 만들지 않고 안내 화면을 보인다. 문구는 화면 설계에서 정하되 아이를 탓하지 않고
  어른에게 알리도록 안내한다(`CLAUDE.md` §6).
- 복사는 시작 화면에서 진행 표시와 함께 한다.
- `DATA_LICENSE.txt`는 복사하지 않는다. 크레딧 화면은 번들의 것을 읽거나 같은 문구를 앱에 넣어 보여 준다.

> ⚠️ 확인 필요(실기기): 파일로 바로 받는 방식(`DownloadHandlerFile`)이 `jar:file://` 주소에서 동작하는지,
> IL2CPP 빌드에서 SHA-256 구현이 제거되지 않는지.
>
> ⚠️ 확인 필요: `Application.persistentDataPath`가 가리키는 곳이 내부 저장소인지 외부 앱 전용 저장소인지 확인하지 않았다.
> 외부라면 다른 경로로 파일이 바뀌거나 사라질 수 있다. 처리 방침은 §13의 10.

### 9.4 엔진이 여는 방법

[`ffi-bridge`·`dictionary-data` 구현 반영, 2026-12-04 — 이전 문구 "URI 형식은 쓰지 않는다"를 정정한다]

- 여는 방식: **`file:…?immutable=1` URI** + `SQLITE_OPEN_READ_ONLY | SQLITE_OPEN_NO_MUTEX | SQLITE_OPEN_URI`,
  연 뒤 `PRAGMA query_only = ON`.
  - `immutable=1`은 "이 파일은 바뀌지 않는다"고 SQLite에 알리는 것이다. SQLite가 파일 잠금과 변경 감지를 하지 않는다.
  - 그래서 **엔진이 열려 있는 동안 사전 파일을 바꾸거나 지우면 안 된다.** 어기면 조회 결과를 보장할 수 없다(잘못된 결과나 오류).
    지키는 책임은 C#에 있다: 파일을 건드리기 전에 `wc_engine_free`(§1.2), 복사 절차의 1번(§9.3).
  - 경로의 `%`·`?`·`#`는 엔진이 퍼센트 인코딩한다. 호출자는 평범한 절대 경로를 넘기면 된다(§1.4 그대로).
  - 엔진은 이 파일에 쓰지 않고 보조 파일(`-journal`, `-wal`)도 만들지 않는다.
- 확인 순서(`architecture.md` §5.7):
  1. 파일이 SQLite DB이고 `PRAGMA application_id`가 `0x57434442`("WCDB")인가. 아니면 `dict_open_failed`(다른 SQLite 파일을 걸러 낸다).
  2. `PRAGMA user_version`이 이 라이브러리가 아는 스키마 버전인가. 아니면 `dict_schema_mismatch`.
     **지금은 `3`이다**(`wordchain-dict`의 `SUPPORTED_SCHEMA_VERSION`). 인덱스 `idx_words_first`를 빼면서 2에서 올랐다
     [확정 ADR-0026]. `user_version`이 2인 옛 DB는 `dict_schema_mismatch`다. 숫자의 기준은 `docs/dictionary-data.md`이고, 이 숫자가 바뀌어도 ABI 버전(§7)은 그대로다.
  3. 필요한 표 3개(`words`, `first_char_summary`, `meta`)가 있는가. 없으면 `dict_open_failed`.
  4. `meta.flags`의 카테고리 목록에 **기본 안전 프리셋 5종**(`profanity`, `sexual`, `violence`, `hate`, `substance`)이 모두 있는가.
     없으면 `dict_open_failed`. 안전 필터를 걸 수 없는 사전으로는 엔진이 만들어지지 않는다.
- 앱 DB는 **롤백 저널 형식**이다(WAL이 아니다 — 2026-12-04 빌드 산출물에서 확인). 그래서 읽기 전용으로 열 때 보조 파일이 필요 없다.
  "앱 DB를 WAL로 만들지 않는다"는 `dictionary-data`가 테스트로 고정한다(`architecture.md` §5.6의 D10).

### 9.5 에디터(개발 PC)

에디터에서는 `Application.streamingAssetsPath`가 실제 폴더이므로 복사 없이
`StreamingAssets/dict/words.sqlite`의 경로를 그대로 넘긴다. 복사 절차의 테스트는 임시 폴더를 대상으로 한다.

에디터에서도 §9.4의 규칙은 같다. **Play 모드로 엔진이 열려 있는 동안 사전 DB를 다시 빌드(`/dict-db-rebuild`)하지 않는다.**
Play 모드를 끝낸 뒤 다시 빌드한다.

---

## 10. 빌드 산출물 [확정 ADR-0001, ADR-0015, ADR-0023, 세부는 제안 — M3]

| 용도 | Rust target | 산출물 | Unity 위치 |
|---|---|---|---|
| 기기 | `aarch64-linux-android` | `libwordchain_ffi.so` | `Assets/Plugins/Android/libs/arm64-v8a/` |
| 에디터 Play 모드 | 개발 PC 호스트(**우선 Linux만 지원**) | 호스트용 동적 라이브러리(`libwordchain_ffi.so`) | `Assets/Plugins/Editor/<호스트>/` (Editor 전용으로 지정). `<호스트>`는 `linux-$(uname -m)`, 지금 개발 PC에서는 **`linux-x86_64`** |

빌드 환경 [확정 ADR-0023 — 2026-12-04 사용자 결정]:

| 항목 | 값 |
|---|---|
| NDK(네이티브 라이브러리 빌드, `cargo-ndk`) | **r29** — 개발 PC에 설치된 `~/Android/Sdk/ndk/29.0.14206865`. Unity 내장 r27c는 쓰지 않는다. **r29는 `build-native.sh`에만 쓴다**(ADR-0023 보충, 2026-12-04). Unity의 APK 빌드가 쓰는 NDK는 정하지 않았다 |
| Unity 에디터 | **6000.6.11f1 고정** |
| `.so`와 그 `.meta` | **git에 커밋하지 않는다.** `./scripts/build-native.sh`로 다시 만든다 |
| 사전 DB(`StreamingAssets/dict/`) | **git에 커밋하지 않는다.** `/dict-db-rebuild`로 다시 만든다 |

- `.gitignore`에 반영됐다. 저장소를 받은 뒤에는 Unity를 열기 전에 위 두 가지를 실행한다.
- `.meta`를 커밋하지 않으므로 플러그인 가져오기 설정(대상 플랫폼·CPU, Editor 전용 여부)은 저장소에 남지 않는다.
  **`Scripts/Bridge/Editor/`의 스크립트가 가져올 때마다 설정을 적용한다**(아래 마지막 항목).
- 빌드 스크립트는 쓰는 NDK의 버전을 확인하고, r29가 아니면 알리고 멈춘다.

- 라이브러리 이름: `wordchain_ffi`.
- **`crate-type = ["cdylib", "rlib"]`**. `staticlib`은 뺀다(iOS용이며 Android는 동적 라이브러리만 쓴다 — ADR-0001).
  `rlib`은 `tests/`의 통합 테스트가 크레이트를 링크하는 데 필요하다.
- **프로파일은 작업 공간 루트(`core/Cargo.toml`)에만 둘 수 있다**(멤버 크레이트의 프로파일은 무시된다).
  루트에 `[profile.ffi-release]`(`inherits = "release"`, `panic = "unwind"`, 크기 줄이기 설정)를 두고,
  빌드 스크립트가 `--profile ffi-release`로 빌드한다. 루트 `Cargo.toml` 수정은 `rust-core`가 한다.
- `panic = "abort"`가 들어오면 `catch_unwind`가 무력해진다. 테스트로는 잡히지 않으므로 `wordchain-ffi`가
  `panic = "abort"` 빌드에서 **컴파일 오류**를 내게 한다.
- `./scripts/build-native.sh [android|editor]`가 빌드·복사하고 **크기와 SHA-256**을 출력한다(ADR-0017).
  `Plugins/`는 손으로 고치지 않는다. 스크립트가 하는 검사:
  - 내보낸 기호가 `wc_*` 다섯 개뿐인가.
  - (Android) 16KB 페이지 정렬인가.
  - (에디터) 열려 있는 라이브러리를 제자리에서 덮어쓰지 않는다(임시 파일에 쓰고 이름 바꾸기). 다시 빌드한 뒤에는 에디터를 다시 시작한다.
- Android용과 에디터용 파일 이름이 같으므로(`libwordchain_ffi.so`) 가져오기 설정이 겹치지 않게 고정한다(`Scripts/Bridge/Editor/`).

빌드해서 확인된 것(2026-12-04, `ffi-bridge` 보고):

| 항목 | 결과 |
|---|---|
| 에디터용 `.so`(`Plugins/Editor/linux-x86_64/libwordchain_ffi.so`) | **2.76 MB**. 기호 검사 통과 — 내보낸 기호는 `wc_*` 다섯 개뿐이다(번들 SQLite의 기호는 숨겨진다) |
| `.gitignore` | **해소.** 규칙이 하위 폴더까지 덮는다: `Assets/Plugins/Android/**/*.so`(와 `.so.meta`), `Assets/Plugins/Editor/**/*.so`(와 `.so.meta`) |

> ⚠️ 확인 필요: **Android용 `.so`** 의 크기와 기호, r29에서 16KB 정렬에 따로 링커 설정이 필요한지, 설치된 Rust 툴체인·`cargo-ndk`가
> r29를 지원하는지는 이 문서에 받은 결과가 없다. Linux 에디터가 플러그인 이름을 풀어 Play 모드에서 실제로 불러오는지도 같다.
>
> ⚠️ 확인 필요: Unity 6000.6.11f1의 APK 빌드(IL2CPP)가 r29로 만든 `.so`를 받아들이는지는 **첫 APK 빌드 때 확인한다**
> (ADR-0023 보충 — r29의 범위는 `build-native.sh`까지다).

### 10.1 배포용 APK의 출시 조건 [사용자 결정 2026-12-04]

**배포용 APK(Development Build 끔)는 검사 스크립트 통과가 출시 조건이다.**

| 순서 | 하는 일 | 통과 기준 |
|---|---|---|
| 1 | Unity에서 **Development Build를 끄고** APK를 만든다 | 빌드 중 `OfflineManifestPostprocessor`가 실패하지 않는다(§9.2) |
| 2 | `./scripts/check-apk-permissions.sh <apk>` | 종료 코드 0("통과: 네트워크 권한이 없습니다"). 1이면 금지한 권한이 들어 있다 — 출시하지 않는다. 2는 실행 오류(APK·`aapt`를 찾지 못함)이며 통과가 아니다 |

- Development Build로 만든 APK는 권한이 남아 있으므로 이 검사에서 실패한다. 개발용으로만 쓰고 배포하지 않는다.
- 스크립트는 Android SDK build-tools의 `aapt`를 쓴다(새 의존성 없음 — Android 빌드에 이미 필요한 도구다). 도구를 설치하지는 않는다.
- 검사 결과(통과 여부, APK 해시)는 용량 측정 기록(`architecture.md` §8.2)과 함께 남기는 것을 권한다.

> ⚠️ 확인 필요: 배포용 APK를 실제로 만들어 이 검사를 돌린 결과는 아직 이 문서에 없다(첫 APK 빌드 때 확인).

---

## 11. 계약 테스트

문서와 코드가 어긋나지 않게, 이 문서의 JSON 예시를 그대로 테스트에 쓴다.

| 테스트 | 위치 | 내용 |
|---|---|---|
| 명령 읽기 | `wordchain-core`(테스트) | §4의 예시가 `Command`로 읽히고, 다시 쓰면 같은 JSON 값이 된다. `seed` 경계 예시 2개 포함 |
| 이벤트 쓰기 | `wordchain-core`(테스트) | §5의 예시 각각(거절 사유 11종 포함 — `wrong_start_char`는 예시가 둘이다)을 `Event`로 읽고 다시 쓰면 같은 JSON 값이 된다 |
| 응답 쓰기 | `wordchain-ffi` | §3·§5.9·§6의 응답 모양. 오류는 `code`만 비교한다 |
| 경계 안전 | `wordchain-ffi` | NULL, 잘못된 UTF-8, 잘못된 JSON, 모르는 `type`, 빠진 필드, 플레이어 `2`, 1 MiB 초과, `hits_to_win` 0·10·256 → 각각 정해진 `code`, 상태 불변 |
| `out_error` | `wordchain-ffi` | 성공 때 `*out_error`가 NULL로 덮이는지, `out_error`가 NULL이어도 안전한지 |
| 패닉 | `wordchain-ffi` | 패닉하는 가짜 사전 → `internal_error`, 그 뒤 `engine_poisoned`. 정적 오류 문자열을 `wc_string_free`에 넘겨도 안전한지 |
| 사전 열기 | `wordchain-dict` | 없는 파일, SQLite가 아닌 파일, `application_id`가 다른 DB, `user_version`이 다른 DB, 필요한 표가 빠진 DB, `meta.flags`에 안전 프리셋이 빠진 DB → 정해진 오류(§9.4) |
| C# 읽기 | Unity EditMode | §5의 예시 전부와 §6의 오류를 C# 타입으로 읽는다. 모르는 `type` → 예외, 모르는 `code` → 일반 오류 |
| C# 쓰기 | Unity EditMode | §4의 명령을 쓴 결과가 예시와 같은 JSON 값인지. `seed` 경계값 2개 |
| 사전 복사 | Unity EditMode(임시 폴더) | 중단 뒤 다시 실행, 해시 불일치, manifest 변경. `http(s)` 주소를 넘기면 읽지 않고 실패하는지 |
| 단어 비표시 | `wordchain-core`(테스트) | 금지 카테고리 단어·금지어·사전에 없는 말을 `wrong_start_char`·`not_noun`·`not_in_dictionary`로 거절할 때 `word`가 `null`인지(§5.3). **끈 종류의 명사(스위치 네 개 각각)와 인명 전용 표기를 `wrong_start_char`로 거절할 때 `null`인지, 스위치가 켜져 있으면 실리는지, 명사가 아닌 보통 말은 실리는지**(ADR-0024) |
| 첫 수 규칙 | `wordchain-core`(테스트) | `docs/game-rules.md` 표 J: 허용 설정에서 첫 수의 한방단어 거절, 거절 뒤에도 첫 수, 수락 뒤 둘째 수는 수락, `round_reset` 뒤 다시 적용, 금지 설정에서는 `dead_end_word`, 허용 설정에서는 `dead_end_on_first_move`(ADR-0025) |
| ABI 버전 | `wordchain-ffi`, Kotlin(JVM) | `wc_abi_version()`이 `4`(ADR-0063·0064)이고 Kotlin의 기대값도 `4`인지 (이전 Unity 시험은 `2`) |
| 가짜 엔진 | Unity EditMode | `FakeWordChainEngine`이 같은 JSON 예시로 화면 테스트를 돌린다 |

비교는 문자열이 아니라 **JSON 값**으로 한다(공백·키 순서는 계약이 아니다).

FFI 테스트의 사전 [제안]: `WcEngine`은 사전을 `Box<dyn WordLookup + Send>`로 갖고, 테스트 전용 생성 경로로 가짜 사전
(패닉하는 것 포함)을 넣는다. 가짜 사전은 `wordchain-core`의 `test-support` 기능으로 내보낸다(`architecture.md` §10).
테스트 전용 경로는 C로 내보내지 않는다(C 함수는 다섯 개 그대로).

---

## 12. `ffi-bridge` 검토 결과와 반영 내역 (2026-12-04)

검토 결론은 "수정 후 승인(수정 10건)"이었다. 아래와 같이 반영했다.

| # | 수정 | 반영 | 위치 |
|---|---|---|---|
| M1 | 스레드 계약을 "겹치지 않으면 어느 스레드든"으로 | 반영(추천안). `DllImport`는 `IntPtr`, `SafeHandle`은 감싸기만 | §8.1, §1.3 |
| M2 | `start_match` 지연 대책 | 반영(추천안 가: 빌드 때 요약 표). 비동기 호출은 대안으로 남김. **해소** — 개발 PC 실측 268 ms → 약 12 ms | §8.2, `architecture.md` §5.4 |
| M3 | `staticlib` 제거, 프로파일 위치 | 반영 | §10 |
| M4 | 복사 절차가 "대체하는 이름 바꾸기"에 기대지 않게 | 반영 | §9.3 |
| M5 | `tick`의 시계, 복귀 뒤 첫 프레임, 일시 정지 기준 | 반영. 경과 상한은 추천안으로 사용자에게 묻는다 | §4.4 |
| M6 | `message`에 입력이 실리는 경로 차단, C# 기록 금지 | 반영 | §6.4 |
| M7 | 정적 `internal_error` 문자열의 해제 규칙, 잡을 수 없는 실패 | 반영 | §6.3, §1.2 |
| M8 | `pub unsafe extern "C" fn`, 자체 lint | 반영 | §1.1 |
| M9 | 오류 대응 표, `wordchain-dict` 열기 함수 | 반영 | §6.2, `architecture.md` §5.7 |
| M10 | 버전 표에 "명령 종류 추가", 오류 `code`는 예외 | 반영 | §7, §2 |

검토 요청 14개 항목의 결과:

| # | 항목 | 결과 |
|---|---|---|
| 1 | 사전 경로 = DB 파일 | 동의. `application_id` 확인 추가(§9.4) |
| 2 | 응답의 `timer` | 동의. C# 반환형 `EngineResponse`(§3.1) |
| 3 | `seed` u64 JSON 정수 | 조건부 동의. 경계 예시 2개로 고정(§4.1), 실패하면 문자열로 |
| 4 | 값 없는 필드는 `null` | 동의(§2, §2.1) |
| 5 | 스레드 | M1·M2 |
| 6 | `engine_poisoned` | 동의. 구현 방식 명시(§6.3) |
| 7 | `out_error`가 NULL | 초안 유지 + "먼저 NULL 기록"(§1.1) |
| 8 | 내부 태그와 C# 변환기 | 동의(§2.1) |
| 9 | 사전 복사 | M4 |
| 10 | 읽기 전용 열기 | 동의. 롤백 저널 확인됨(§9.4). **구현 뒤 정정**: 실제 방식은 `immutable=1` URI + `query_only` + 읽기 전용 + `NO_MUTEX`다. 그 대가로 "엔진이 열려 있는 동안 사전 파일을 바꾸거나 지우지 않는다"가 계약에 들어왔다(§1.2, §9.3의 1번, §9.4) |
| 11 | 입력 길이 상한 | 명령 전체 1 MiB 하나만(§1.5) |
| 12 | 빌드 설정 | M3 |
| 13 | ABI 버전 규칙 | 동의 + M10 |
| 14 | `wc_string_free`의 대상 | 동의 + M7 |

다른 담당이 확인할 것:

- `rust-core`: `Command`·`Event`의 serde 속성이 §2·§4·§5와 맞는지(`PlayerId`의 0·1 검사, `char` → 한 글자 문자열, `Option` → `null`).
  `UnknownCategory`의 변환(§6.2). 루트 `Cargo.toml`의 `[profile.ffi-release]`. `test-support` 기능.
- `dictionary-data`: 첫 글자 요약 표(§8.2), 열기 함수와 오류 형(`architecture.md` §5.7), WAL 금지 테스트, 가장 긴 표제어의 음절 수(§1.5).
- `unity-client`: §4.4의 `tick` 규칙, §5.3의 단어 비표시, §5.8의 차례 안내, `no_start_word` 안내 화면.
- `kid-safety-reviewer` 검토(2026-12-04, 이슈 15건) 가운데 계약에 닿는 것을 반영했다:
  단어를 싣는 조건을 좁힘(#1·#2 → §5.3, ADR-0020), 시작 단어는 허용 목록·원어 구분 규칙으로 풀린 단어를 쓰지 않음(#6 → `architecture.md` §5.5, ADR-0022),
  숨김 사유 3종의 문구 통일과 `NotNoun` 문구(#11·#12 → `game-rules.md` §9, ADR-0021), 닉네임(#9)·안내 유지 시간(#13) →
  `architecture.md` §9, 프리셋을 끄는 방법 없음 유지(#14 → §4.1), `UnityWebRequest` 용도 제한(#15 → §9.2).
  사전 데이터 쪽 이슈(#3~#5, #7, #8, #10)는 `dictionary-data`의 몫이다(처리 방침은 ADR-0022).
- **빌드 환경**(2026-12-04 사용자 결정, ADR-0023 → §10): `ffi-bridge`는 `build-native.sh`가 NDK r29
  (`~/Android/Sdk/ndk/29.0.14206865`)를 쓰게 하고, `.so`·`.meta`를 커밋하지 않는 전제에서 플러그인 가져오기 설정을
  스크립트로 적용한다. `unity-client`는 Unity 6000.6.11f1로 프로젝트를 만든다.

스킬·`CLAUDE.md`와 달라진 곳(architect는 고치지 않는다 — 오케스트레이터가 반영):

| 위치 | 지금 | 이 계약 |
|---|---|---|
| `ffi-contract` 스킬 §1 | `dict_dir_utf8`(폴더), "단일 스레드(메인 스레드에서만)" | `dict_db_path_utf8`(파일), §8.1 |
| 같은 스킬 §2, `hangul-wordchain-rules` 스킬 §3.3, `CLAUDE.md` §2.3 | `next_char`, `next_player` 없음 | `next_chars`, `next_player` |
| `ffi-contract` 스킬 §3 | `crate-type`에 `staticlib` | `["cdylib", "rlib"]` |
| 같은 스킬 §4 | `Apply`가 이벤트 목록만 반환, `SafeHandle`을 인자로 | `EngineResponse`, `IntPtr` 선언 |
| `CLAUDE.md` §6, `docs/categories.md` §1 | "기본 프리셋 해제는 보호자 잠금 뒤 가능" | ABI 1에는 해제 수단 없음(§13의 1, 승인) |
| `CLAUDE.md` §8, `adr-writer` 스킬 §5 | ADR-0016 문구 "쓰지 않는 종류의 단어예요", 산출물 커밋 여부 미결정 | 문구 통일(ADR-0021), 커밋하지 않음(ADR-0023) |
| `ffi-contract` 스킬 §5 | "산출물을 git에 커밋할지 여부는 ADR" | ADR-0023: 커밋하지 않음, NDK r29, Unity 6000.6.11f1 |
| `docs/dictionary-data.md` §9.2 | "런타임 기본 설정(방언·북한어·옛말·우리말샘 전용 OFF)" | 화면 기본값은 네 종류 모두 허용(`CLAUDE.md` §1.1, ADR-0010). `dictionary-data`가 문구를 확인해야 한다 |
| `ffi-contract` 스킬 §2 | 거절 이벤트의 `word` 조건에 종류 검사 없음 | §5.3의 4번(ADR-0024) |
| 같은 스킬 §4 | "`[Preserve]`/`link.xml`", `Plugins/Editor/<호스트>/` | `[Preserve]`만(§2.1), `linux-x86_64`(§10) |
| `docs/dictionary-data.md` §13의 D10 | "`idx_words_first` 유지 여부 — 사용자 결정 필요" | 결정됨: 측정해서 나빠지지 않으면 뺀다(`architecture.md` §5.6의 D17). `dictionary-data`가 고친다 |

### 12.1 승인 뒤 정정 내역 (2026-12-04, `ffi-bridge` 구현 결과와 ADR-0024)

| 위치 | 정정 | 종류 |
|---|---|---|
| §5.3, §7, §11 | `wrong_start_char`의 단어 조건에 종류 검사 추가(ADR-0024). ABI `1` 유지(§7의 변경 기록) | 사용자 결정 |
| §9.4, §1.2, §9.3의 1번, §9.5 | 여는 방식을 실제 구현으로 정정(`immutable=1` URI + `query_only`). "열려 있는 동안 사전 파일을 바꾸거나 지우지 않는다" 명시. 복사기의 `closeEngineBeforeCopy` 콜백 | 구현 반영 — **호출자 의무가 하나 늘었다** |
| §9.4, §6.1, §6.2, §11 | 열 때 확인하는 것: `application_id`, `user_version`(지금 2), 표 3개, `meta.flags`의 안전 프리셋 5종. 프리셋이 없으면 `dict_open_failed` | 구현 반영 |
| §8.2 | 개발 PC 실측 추가. M2 해소 | 측정 |
| §10 | 호스트 폴더 `linux-x86_64`, `.gitignore` 확인 해소, 에디터 `.so` 2.76 MB·기호 검사 통과, r29의 범위(ADR-0023 보충) | 측정·사용자 결정 |
| §6.4 | 릴리스 `message`에 `LookupError::Backend` 원문과 모르는 카테고리 id를 싣지 않음 | 구현 반영 |
| §2.1, §8.1 | C#은 필드를 직접 읽고 씀, `[Preserve]`만, 겹친 `Apply`는 `InvalidOperationException` | 구현 반영 |

이 가운데 C 함수·JSON의 형을 바꾸는 것은 없다. ABI 버전은 `1` 그대로다.

그 뒤(2026-12-04): ADR-0025 — §5.3에 `dead_end_on_first_move`(11번)와 "라운드의 첫 수" 절, JSON 예시 하나, §7 변경 기록, §11 테스트 행.
**이 변경은 JSON의 enum 값을 늘리므로 ABI 버전이 `2`가 됐다**(사용자 결정). 위 문장의 "`1` 그대로"는 ADR-0024까지의 기록이다.
§5의 이벤트 예시가 하나 늘었으므로 예시 수를 세는 core의 계약 테스트는 `rust-core`가 구현 때 맞춘다.

ADR-0026 — §9.4의 스키마 버전 `2` → `3`(`idx_words_first` 삭제), §8.2에 실측 추가. 위 표의 "`user_version`(지금 2)"는 그때의 값이다. ABI와 무관하다.

Unity 클라이언트 안전 검토 뒤(2026-12-04, 사용자 결정). **셋 다 C 함수·JSON의 형과 값을 바꾸지 않는다. ABI는 `2` 그대로다.**

| 위치 | 내용 | 종류 |
|---|---|---|
| §4.1 | Unity는 안전 프리셋 5종을 `banned_categories`에 적지 않는다(엔진이 항상 적용). 엔진이 받아들이는 범위는 그대로 | 사용자 결정(추천안) |
| §4.5, §5.7 | `reason: "forfeit"`이면 Unity가 승자를 표시하지 않는다(ADR-0027). 이벤트는 그대로 | 사용자 결정 |
| §9.2, §10.1 | INTERNET 권한을 빌드 때 지우고 APK를 검사한다. 배포용 APK는 검사 스크립트 통과가 출시 조건 | 구현 반영 + 사용자 결정 |

---

## 13. 사용자 결정 — 16개 항목 모두 추천안대로 승인 (2026-12-04)

각 항목의 "추천"이 이 문서에 적힌 내용이고, **사용자가 16개 모두 추천안을 승인했다**(2026-12-04, 오케스트레이터 전달).
"다른 선택"은 채택하지 않은 대안의 기록이다. 이제부터 바꾸려면 §7의 버전 규칙과 ADR을 따른다.

| # | 결정 | 항목 | 추천(= 확정) | 이유 | 다른 선택(채택 안 함) | 위치 |
|---|---|---|---|---|---|---|
| 1 | 승인(2026-12-04) | 기본 안전 프리셋을 끄는 기능 | **ABI 1에는 넣지 않는다**(엔진이 항상 적용) | 끌 길이 없으면 실수나 버그로 꺼질 일도 없다. 필요해지면 필드 추가로 넣을 수 있다 | 지금 넣는다(보호자 확인 뒤 해제 — `CLAUDE.md` §6의 문구대로) | §4.1 |
| 2 | 승인(2026-12-04) | UX 수치 | **제안값을 임시 기준으로 승인**: 글자 하한 18dp·안내 24dp, 터치 48dp·주요 버튼 64dp | 근거 자료를 확인하지 못한 값이라, 실제 태블릿에서 써 본 뒤 고치는 조건으로 둔다 | 써 보기 전까지 미정으로 둔다 | `architecture.md` §9 |
| 3 | 승인(2026-12-04) | 의존 명사 뜻만 있는 표기의 거절 사유 | **`not_noun`** | ADR-0019가 의존 명사를 명사로 치지 않으므로 같은 안내("이름을 나타내는 말이 아니에요")가 맞다 | `excluded_word_kind` | §5.3 |
| 4 | 승인(2026-12-04) | 시작 단어를 고를 수 없을 때 | **대결 시작 때는 오류 `no_start_word`(설정 화면 안내), 대결 중에는 승자 없이 종료** | 이미 쓴 단어를 다시 내면 R4와 어긋난다 | 쓴 단어를 다시 써서 이어 간다 | §5.7, §6 |
| 5 | 승인(2026-12-04) | `hits_to_win`의 범위 | **1~9**(화면 기본값 3) | 짧은 연습 대결과 긴 대결을 계약 변경 없이 할 수 있다. 한 자리 수라 화면 표시가 단순하다 | 3으로 고정(필드 없음) | §4.1 |
| 6 | 승인(2026-12-04) | `tick` 한 번의 경과 시간 상한 | **둔다. Unity의 시계 쪽에서 250ms** (엔진은 상한 없음) | 기기가 멈춘 시간을 아이의 턴에서 깎지 않는다. 엔진에 두면 규칙 예시(`Tick(30_000)`)와 CLI 재생이 깨진다 | 상한 없음 / 엔진에 상한 | §4.4 |
| 7 | 승인(2026-12-04) | 대결 중 앱이 종료되면 | **그 대결은 버린다**(상태 저장 없음) | 저장하면 사용 단어 목록이 기기에 남고 복원 규칙이 필요하다. 한 대결이 짧다 | 대결 상태를 저장하고 이어 한다(새 설계 필요) | §4.4 |
| 8 | 승인(2026-12-04) | `start_match` 지연 대책 | **(가) 빌드 때 첫 글자 요약 표** | 대결 시작이 동기 호출 하나로 남고 화면 코드가 단순하다 | (나) 비동기 호출 / 둘 다 | §8.2 |
| 9 | 승인(2026-12-04) | 스레드 계약 | **겹치지 않으면 어느 스레드든** | 종료자 스레드의 해제가 계약 안에 들어오고 Rust 쪽 비용이 없다 | 메인 스레드 전용 | §8.1 |
| 10 | 승인(2026-12-04) | `persistentDataPath`가 외부 저장소로 확인되면 | **MVP는 Unity 기본 경로를 그대로 쓴다.** 파일이 바뀌거나 사라지면 실행 때의 검사(§9.2)와 `dict_open_failed` 뒤 재복사로 복구한다 | 내부 저장소 경로를 얻는 방법을 확인하지 못했고, 사전에는 개인정보가 없다 | 내부 저장소로 옮긴다(방법 확인 뒤 ADR) | §9.3 |
| 11 | 승인(2026-12-04) | 시작 단어의 "이을 단어 수" 기준값 | **100**(이전 임시값 20. `architecture.md` §4.1의 상수에 반영함) | 실측에서 초급+중급 후보 6,036개 가운데 5,624개(93%)가 남는다 | 20 유지 / 다른 값 | `architecture.md` §4.1, §5.5 |
| 12 | 승인(2026-12-04) | 거절된 단어를 다시 보여 주는 범위 | **사전에 있고 금지어·금지 카테고리에 걸리지 않는 단어만.** 사전에 없는 말은 입력창에만 남긴다 | 지금 순서로는 나쁜 말이 첫 글자만 틀려도, 사전에 없어도 큰 글씨로 다시 뜬다 | 이전 초안 유지(사유로만 정함) | §5.3, ADR-0020 |
| 13 | 승인(2026-12-04) | 숨김 사유 3종(`banned_word`·`excluded_word_kind`·`banned_category`)의 문구 | **하나로 통일**: "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요" | 문구가 다르면 아이가 "이건 진짜 나쁜 말"을 가려낼 수 있다. "쓰지 않는 종류"는 저학년에게 어렵다 | 사유별 문구 유지(ADR-0016 그대로) | `game-rules.md` §9, ADR-0021 |
| 14 | 승인(2026-12-04) | 시작 단어(와 나중의 AI 단어) 후보 | **허용 목록으로 구제된 단어는 쓰지 않는다**(구제 전에도 안전 비트가 0인 단어만). 같은 날 ADR-0022로 "원어 구분 규칙(B안)으로 풀린 단어"도 여기에 포함됐다 | 아이가 치는 말과 앱이 먼저 띄우는 말은 기준이 달라야 한다 | 구제된 단어도 후보로 쓴다 | `architecture.md` §5.5 |
| 15 | 승인(2026-12-04) | 플레이어 이름 | **자유 입력 없음.** 목록에서 고르거나 "1번 선수·2번 선수" | 실명이나 나쁜 말을 넣을 길이 없어진다 | 자유 입력 + 같은 안전 필터 | `architecture.md` §9.5 |
| 16 | 승인(2026-12-04) | 거절 안내가 떠 있는 시간 | **다음 입력을 시작할 때까지 유지**(3초 뒤 사라짐을 없앤다) | 시간에 쫓기는 저학년이 두 줄을 읽기에 3초가 짧을 수 있다 | 3초 뒤 사라짐 | `architecture.md` §9.4 |

문서 승인과 함께 확정된 것(2026-12-04):
자기 턴이 아닌 명령은 이벤트 `command_ignored`(§5.8), 남은 시간은 응답의 `timer`(§3), 경고는 남은 5초(§5.4),
진행 중 `start_match`는 새 대결로 대체(§4.1), 이름 `next_chars`와 `next_player` 추가(§5.2), 명령 1 MiB 상한(§1.5).

빌드 환경도 같은 날 결정됐다(ADR-0023 → §10): NDK r29(`~/Android/Sdk/ndk/29.0.14206865`), Unity 6000.6.11f1 고정,
`.so`·`.meta`·사전 DB는 커밋하지 않음.

같은 날 뒤이어 결정된 것: 항목 12의 조건에 종류 검사를 더함(ADR-0024 → §5.3의 4번), r29는 `build-native.sh`에만 씀(ADR-0023 보충 → §10).

남은 것은 결정이 아니라 **확인**이다: 이 문서의 `⚠️ 확인 필요` 항목(실기기 시간 측정, IL2CPP 동작, `persistentDataPath`의 위치,
r29 관련 빌드 확인 등). 확인 결과가 계약을 바꾸게 되면 §7을 따른다.

---

## 14. ABI 3 계약 — AI 상대, JNI, 근접 대결 메시지 [**승인 — 2026-12-09, 사용자(ABI 4 추천안과 함께). 게이트 ② 닫힘.** ABI 상수는 §15로 `4`]

> 상태: **승인(2026-12-09).** 이전: 제안(2026-12-07, architect 작성, `ffi-bridge` 검토 전). 아래 본문의 "ABI 3"·"제안"·"사용자 승인 대기" 표현은 작성 때의 것이고, ABI 상수와 JNI 함수 수는 §15가 우선한다.
> 근거가 되는 결정은 승인됐다(ADR-0041~0055, 2026-12-07). 이 절은 그 결정을 **JSON·시그니처·메시지 형식**으로 옮긴 것이고, 옮기면서 architect가 정한 세부는 §14.10에 결정 항목으로 모았다.
> 이 절이 승인되기 전에는 이 절을 보고 구현하지 않는다. 시그니처 스텁(`todo!()`)까지만 만든다(`rust-core`, `ffi-bridge`).
> 이 절의 Rust·Kotlin 코드 블록은 **시그니처 명세**다. 비공개 필드와 내부 구조는 구현자가 정한다.

### 14.1 무엇이 바뀌고 무엇이 그대로인가

| 주제 | ABI 2 (§1~§13) | ABI 3 (이 절) | 근거 |
|---|---|---|---|
| ABI 상수 | `2` | **`3`** — `wc_abi_version()`, Kotlin 브리지의 기대값 | ADR-0050 |
| C 함수 5개(`wc_*`, §1) | — | **그대로**(이름·시그니처·소유권). 부르는 쪽이 C#이 아니라 `wordchain-jni`다 | ADR-0043 |
| 응답 형태·`timer`(§3), 오류 `code`(§6) | — | **그대로** | — |
| `start_match.config` (§4.1) | 모든 필드 필수 | 생략 가능한 **`ai_players`** 가 더해진다(§14.2). 나머지 필드는 그대로 필수 | ADR-0050 |
| (ABI 4 — §15) | — | 상수 `4`, `"expert"`, `word_accepted.dead_end`, C 함수 6개·JNI 함수 5개(`wc_progress_apply`) | ADR-0063·0064 |
| `submit_word`·`give_up_turn`·`forfeit`·`tick` (§4.2~§4.5) | — | 모양 그대로. `tick`의 응답에 **AI의 수**가 실릴 수 있다(§14.4) | ADR-0050 |
| 이벤트(§5) | — | 모양 그대로. `command_ignored.reason`에 **`ai_controlled`** 가 더해진다(§14.3). 거절 사유는 11종 그대로 | ADR-0050 |
| `rules.allow_dead_end_words` | 화면 기본값 허용 | 필드는 그대로. **Android 클라이언트는 늘 `true`를 보낸다**(§14.2 — 첫 수만 `dead_end_on_first_move`로 막힌다). 이전 초안의 "늘 `false`"(ADR-0049)는 대체됐다 | **ADR-0057** |
| `banned_categories`의 유효 id | 8종 | **`metal`** 이 더해진다(사전 DB의 비트 — §4.1의 주). Android 클라이언트의 기본값에 들어간다(§14.2) | ADR-0058 |
| `battle_mode` | 4종 | 값 4종 그대로. Android 클라이언트는 늘 `"tank"`(§14.10의 2) | ADR-0045 |
| 클라이언트 쪽 규칙(§2.1 C#, §3.1 C# 인터페이스) | Unity | **§14.6(JNI)·§14.8(Kotlin)이 대신한다** | ADR-0041·0043 |
| 스레드(§8) | — | 규칙 그대로("겹치지 않으면 어느 스레드든"). Kotlin 쪽은 호출을 하나의 실행 흐름으로 줄 세운다(§14.6) | — |
| 사전 복사(§9) | `StreamingAssets` → `persistentDataPath` | 절차 7단계 그대로, 자리만 `assets/dict/` → 앱 내부 저장소(§14.9) | ADR-0043 |
| 빌드(§10) | Unity `Plugins/` | **§14.9가 대신한다** | ADR-0047 |
| 권한 검사(§10.1) | 네트워크 권한 금지 목록 | **허용 목록 방식**(§14.9) | ADR-0054 |
| 근접(BLE) 대결의 메시지 | 없음 | **§14.7** — 엔진 계약이 아니라 앱끼리의 형식이다. ABI와 따로 센다 | ADR-0052 |

§7의 변경 기록에 더할 줄(승인되면): "`3` — `start_match.config.ai_players` 추가, `command_ignored.reason`에 `ai_controlled` 추가, `tick` 응답에 AI의 수(ADR-0050). JNI 함수 4개가 계약에 들어옴(ADR-0043)."

### 14.2 `start_match` — `ai_players`와 Android 클라이언트의 고정값

```json
{
  "type": "start_match",
  "config": {
    "battle_mode": "tank",
    "hits_to_win": 3,
    "banned_words": [],
    "banned_categories": [],
    "rules": {
      "dueum_forward": true,
      "dueum_reverse": false,
      "allow_dead_end_words": true,
      "allow_dialect": true,
      "allow_north_korean": true,
      "allow_archaic": true,
      "allow_opendict_only": true
    },
    "seed": 42,
    "ai_players": [ { "player": 1, "level": "easy" } ]
  }
}
```

| 필드 | 형 | 설명 |
|---|---|---|
| `ai_players` | 배열, **생략 가능** | AI가 앉는 자리. 없거나 `[]`이면 두 자리 모두 바깥 명령으로 둔다(ABI 2와 같은 동작) |
| `ai_players[].player` | `0` \| `1` | AI의 자리 |
| `ai_players[].level` | `"easy"` \| `"normal"` \| `"hard"` \| **`"expert"`**(ABI 4, ADR-0063) | 난이도. 조절값은 JSON에 없다 — `wordchain-ai`의 표에만 있다(`architecture.md` §12.11.3) |

규칙:

1. `ai_players`는 이 계약에서 **처음으로 생략할 수 있는 필드**다(§2의 "모든 필드 필수"의 예외). 까닭: `wordchain-cli`와 기존 시험의 `start_match`가 그대로 읽힌다. **Kotlin 브리지는 생략하지 않고 늘 적는다**(AI가 없으면 `[]`) — 빠뜨림과 "AI 없음"이 섞이지 않게.
2. 같은 자리가 두 번 나오면 `ok:false`, `code: "invalid_config"`. 원소가 3개 이상이어도 같다.
3. 모르는 `level`, 범위 밖의 `player`, 원소에 모르는 필드 → `code: "invalid_command"`(§2의 "모르는 값은 오류" 규칙 그대로).
4. 두 자리 모두 AI여도 된다(시험·시뮬레이션용). 그때 바깥에서 오는 것은 `tick`뿐이다.
5. `ai_players`가 있어도 **첫 선공과 시작 단어는 같은 seed에서 같다**(AI의 난수는 별도 흐름 — `architecture.md` §12.11.2). `match_started`의 모양도 같다 — 어느 자리가 AI인지는 이벤트에 싣지 않는다(클라이언트가 자기가 보낸 값을 안다).
6. AI는 대결이 바뀌면(`start_match`가 다시 오면) 새로 만들어진다. 이전 대결의 AI 상태는 남지 않는다.

**Android 클라이언트가 보내는 값**(화면 설정과 무관하게 고정):

| 필드 | 값 | 근거 |
|---|---|---|
| `rules.allow_dead_end_words` | **늘 `true`** — 설정 화면에 스위치가 없다. 엔진은 `false`도 그대로 받는다(CLI·시험용). **이전 초안은 "늘 `false`"(ADR-0049)였다 — 위 예시 JSON의 값도 `true`로 고쳤다(2026-12-07)** | **ADR-0057** |
| `rules.dueum_forward` | **늘 `true`** — 설정 화면에 스위치가 없다(역방향만 있다). 엔진은 `false`도 그대로 받는다(CLI·시험용) | ADR-0056 |
| `battle_mode` | 늘 `"tank"` | ADR-0045 |
| `banned_categories` | 안전 프리셋 5종을 적지 않는다(§4.1 그대로). **기본값은 `["metal"]`**(금속 이름 막기 켜짐) — 설정 화면에서 끄면 빠지고, 어른이 고른 선택 카테고리(`specialized`·`religion`·`military`)가 더해진다. 위 예시 JSON의 `[]`는 금속 막기를 끈 경우다(예시는 사전 픽스처와 무관하게 읽히도록 그대로 두었다) | ADR-0058 |
| `ai_players` | AI 대결: `[{"player":1,"level":<고른 난이도>}]`(기본 `"easy"`). BLE 대결(호스트): `[]` | ADR-0048 |
| `seed` | 기기에서 만든 값. BLE 대결은 호스트가 만들고 상대에게 보내지 않는다 | ADR-0052 |

`allow_dead_end_words: true`일 때 **`dead_end_word`는 나오지 않는다**. 라운드의 첫 수가 한방단어이면 `dead_end_on_first_move`로 거절되고 둘째 수부터는 수락된다(§5.3의 순서 그대로 — ADR-0025·0057). 사유 11종은 계약에 그대로 남고 Kotlin 브리지도 11종을 모두 읽는다(엔진이 `false`를 받으면 `dead_end_word`를 낸다).

> 이 절의 예시 JSON은 계약 시험의 입력이다(§11). `allow_dead_end_words`의 값을 고쳤으므로 **이 예시를 글자 그대로 읽는 시험**(`wordchain-ffi`·Kotlin 브리지)은 예시를 다시 옮겨야 한다. 응답의 모양은 같다.

### 14.3 `command_ignored` — 새 값 `ai_controlled`

```json
{"type":"command_ignored","player":1,"reason":"ai_controlled"}
```

| `reason` | 뜻 |
|---|---|
| `not_your_turn` | 그대로 |
| `no_match_in_progress` | 그대로 |
| **`ai_controlled`** | AI가 앉은 자리의 `player`로 `submit_word`·`give_up_turn`·`forfeit`이 왔다. 상태는 바뀌지 않는다 |

먼저 걸린 것 하나만 낸다: `no_match_in_progress` → **`ai_controlled`** → `not_your_turn`. (AI 자리로 온 명령은 그 자리의 차례이든 아니든 `ai_controlled`다.)

- AI 자리의 `forfeit`도 무시한다 — AI는 기권하지 않는다. 사람이 그만두면 사람의 자리로 `forfeit`을 보낸다.
- 화면: 이 값은 정상 사용에서 나오지 않는다(클라이언트의 잘못). 아이에게 문구를 띄우지 않는다. 디버그 빌드에서만 기록한다(단어는 적지 않는다).

### 14.4 AI의 수 — `tick`의 응답으로 나온다

클라이언트는 AI를 위해 새 명령을 보내지 않는다. 지금처럼 `tick`만 보내고, AI가 둔 수는 **그 `tick`의 응답에 기존 이벤트로** 실린다.

```json
{"ok":true,"events":[{"type":"word_accepted","player":1,"word":"차표","next_chars":["표"],"next_player":0,"dead_end":false}],"timer":{"player":0,"remaining_ms":30000,"limit_ms":30000}}
```

AI가 포기한 `tick`의 응답(이벤트 순서는 사람이 `give_up_turn`을 보냈을 때와 같다 — §4.3, §5.5~§5.7):

```json
{"ok":true,"events":[{"type":"attack_hit","attacker":0,"defender":1,"hits":[1,0],"cause":"gave_up"},{"type":"round_reset","start_word":"나무","next_chars":["무"],"first_player":1,"round":2}],"timer":{"player":1,"remaining_ms":30000,"limit_ms":30000}}
```

> ⚠️ 확인 필요: 위 두 예시의 필드 구성은 §5의 승인된 이벤트 모양을 옮겨 적은 것이다. `ffi-bridge`가 §5.2·§5.5·§5.6의 예시와 글자 단위로 맞춰 본 뒤 계약 시험의 기대값으로 쓴다(어긋나면 §5가 맞고 이 예시를 고친다).

`tick { elapsed_ms: e }`의 처리(운전기 `MatchDriver` — §14.5):

1. 지금 차례가 AI가 아니면 `Tick(e)`를 core에 그대로 준다(ABI 2와 같다).
2. 지금 차례가 AI이고 그 차례의 계획이 `think_ms = T`, 이 차례에 이미 흐른 시간이 `a`이면 `need = T − a`.
   - `e < need`: `Tick(e)`를 준다. 이벤트는 없다(보통).
   - `e ≥ need`: `Tick(need)`를 주고, 이어서 AI의 명령(`SubmitWord` 또는 `GiveUpTurn`)을 core에 준다. **`e`의 나머지(`e − need`)는 버린다.** 두 결과의 이벤트를 순서대로 한 응답에 싣는다.
3. 한 번의 `tick`에서 AI는 **많아야 한 번** 둔다. 두 자리 모두 AI여도 같다(다음 AI의 수는 다음 `tick`에서).

| 규칙 | 내용 |
|---|---|
| 계획을 세우는 때 | 차례가 AI 자리로 넘어온 순간(`match_started`·`word_accepted`·`round_reset`의 결과로). 계획 = 생각하는 시간 + 낼 단어 또는 포기. 같은 seed·설정·명령 순서 → 같은 계획 |
| 30초 | `think_ms` < 15,000이다(값 그대로 — ADR-0061). AI 차례에는 **`timer_warning`이 나오지 않고 시간 초과도 없다**(남은 시간이 5초 이하로 내려가기 전에 둔다). 못 이으면 포기한다(`cause: "gave_up"`) |
| 포기의 까닭 | 확률로 포기했는지 낼 단어가 없었는지는 **응답에 싣지 않는다**(Rust 안의 통계에만 — `simulate`용). 화면은 둘을 구분하지 않는다 |
| AI의 단어가 거절되면 | 일어나면 안 되는 일이다(AI는 낼 수 있는 단어만 고른다). 일어나면 운전기가 바로 `GiveUpTurn`을 주고, **`word_rejected`는 응답에 싣지 않는다**. 운전기의 통계에 센다 — 시험·`simulate`는 이 수가 0인지 본다 |
| `timer` | AI 차례에도 평소처럼 실린다(`player`가 AI 자리). 클라이언트가 AI 차례에 남은 시간을 보일지는 화면의 몫이다 |
| 연출·뒤로 감 | 클라이언트가 `tick`을 보내지 않는 동안 AI는 생각하지 않는다(§4.4의 규칙 그대로 — 연출 중에는 `tick`을 보내지 않는다, 한 번에 250ms 상한) |
| 클라이언트가 지킬 것 | `tick`의 응답에 `word_accepted`·`attack_hit`·`round_reset`·`match_ended`가 올 수 있다고 보고 **모든 응답의 이벤트를 같은 길로 처리한다**(ABI 2에서 `tick`의 응답에 오던 것은 `timer_warning`과 시간 초과의 이벤트뿐이었다) |

### 14.5 Rust 시그니처 (스텁 대상 — `rust-core`, `ffi-bridge`)

**`wordchain-core`에 더하는 읽기 전용 조회**(판정·상태 머신은 바뀌지 않는다. AI가 core의 판정을 다시 구현하지 않게 하려는 것이다):

```rust
impl GameState {
    /// 진행 중인 대결을 읽기 전용으로 본다. 대결이 없으면 None.
    pub fn match_view(&self) -> Option<MatchView<'_>>;
}

/// 진행 중인 대결의 읽기 전용 창. 상태를 바꾸는 메서드가 없다.
pub struct MatchView<'a> { /* 비공개 */ }

impl<'a> MatchView<'a> {
    /// (ABI 4, ADR-0063) 지금 차례의 제출이 이 라운드의 첫 수인가(그 라운드에서 아직 수락된 단어가 없다 — ADR-0025의 정의 그대로).
    pub fn is_first_move_of_round(&self) -> bool;
    /// 지금 단어를 내야 하는 자리. 연출이 아니라 상태 기준이다.
    pub fn turn_player(&self) -> PlayerId;
    /// 지금 허용되는 첫 글자(직전 이벤트의 next_chars와 같은 값·같은 순서).
    pub fn next_chars(&self) -> &[char];
    /// 이번 대결의 규칙 옵션.
    pub fn rules(&self) -> &RuleOptions;
    /// 자리별 공격 성공 횟수.
    pub fn hits(&self) -> [u8; 2];
    /// 이번 대결의 허용 필터(§5.2의 WordFilter — 종류 스위치와 금지 카테고리가 풀려 있다).
    pub fn filter(&self) -> &WordFilter;
    /// 정규화된 표기가 교사 지정 금지어인가.
    pub fn is_banned_word(&self, normalized: &str) -> bool;
    /// 정규화된 표기가 이번 대결에서 이미 쓰였는가(시작 단어 포함).
    pub fn is_used(&self, normalized: &str) -> bool;
    /// 이 글자로 시작하는 허용 단어 수(대결 시작 때 만든 표 — architecture.md §5.4). 쓴 단어를 빼지 않은 값이다.
    pub fn allowed_count_starting_with(&self, first: char) -> u32;
    /// 이 단어가 한방단어인가(판정 §6.3의 DeadEndWord와 같은 기준).
    pub fn is_dead_end(&self, normalized: &str) -> bool;
    /// 이 단어 뒤에 한방단어가 아닌 이을 단어가 1개 이상 있는가(시작 단어 조건과 같은 기준 — ADR-0025).
    pub fn has_non_dead_end_continuation(
        &self, dict: &dyn WordLookup, normalized: &str,
    ) -> Result<bool, LookupError>;
}
```

`IgnoreReason`(직렬화 타입)에 값 하나가 더해진다. core의 `apply`는 이 값을 만들지 않는다(운전기가 만든다):

```rust
pub enum IgnoreReason { NotYourTurn, NoMatchInProgress, AiControlled }
```

**`wordchain-ai`** (`#![forbid(unsafe_code)]`, 시계·파일 I/O 없음. 의존: `wordchain-core`, `wordchain-hangul`, `rand_core`, `rand_chacha`, `serde`):

```rust
#[derive(Clone, Copy, PartialEq, Eq, Debug, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum AiLevel { Easy, Normal, Hard, Expert }   // Expert: ABI 4, ADR-0063. JSON 값 "expert"

#[derive(Clone, Copy, PartialEq, Eq, Debug, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct AiSeat { pub player: PlayerId, pub level: AiLevel }

/// 고르는 방식. Kind = 상대가 이을 단어가 많은 쪽, Aggressive = 적은 쪽.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum PickPolicy { Kind, Random, Aggressive }

/// 난이도 조절값. 값은 이 크레이트의 표 하나에만 있다(JSON으로 오가지 않는다).
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct AiParams {
    pub vocab_max: GradeLevel,        // 기초사전 등급의 상한(초급 / 중급 / 고급)
    pub pick: PickPolicy,
    pub sample: u8,                   // 후보 표본 수
    pub min_opponent_moves: u32,      // 상대에게 남기는 이을 단어 하한
    pub give_up_permille: u16,        // 차례마다 포기할 확률(천분율 — 부동소수를 쓰지 않는다)
    pub think_ms_min: u32,
    pub think_ms_max: u32,            // 15_000 미만
    pub dead_end_permille: u16,       // ABI 4(ADR-0063): 첫 수가 아닌 차례에 한방단어 후보를 고를 확률. 0이면 내지 않는다
}

impl AiParams {
    /// 난이도의 조절값. 초기값은 architecture.md §12.11.3의 표(ADR-0051의 시뮬레이션으로 맞춘다).
    pub const fn for_level(level: AiLevel) -> AiParams;
}

#[derive(Clone, PartialEq, Eq, Debug)]
pub enum GiveUpCause { Chance, NoCandidate }

#[derive(Clone, PartialEq, Eq, Debug)]
pub enum AiAction { Submit(String), GiveUp(GiveUpCause) }

#[derive(Clone, PartialEq, Eq, Debug)]
pub struct AiPlan { pub think_ms: u32, pub action: AiAction }

pub struct AiPlayer { /* 비공개: 자리, 조절값, 난수기 */ }

impl AiPlayer {
    /// 대결 seed와 자리에서 별도의 난수 흐름을 만든다(core의 난수와 섞이지 않는다).
    pub fn new(seat: AiSeat, match_seed: u64) -> Self;
    /// 이 자리의 차례가 시작됐을 때 한 번 부른다.
    pub fn plan(&mut self, view: &MatchView<'_>, dict: &dyn WordLookup) -> Result<AiPlan, LookupError>;
}

/// `start_match`의 config를 읽는 형. core의 MatchConfig에 ai_players를 얹는다.
#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct DriverMatchConfig {
    #[serde(flatten)]
    pub base: MatchConfig,
    #[serde(default)]
    pub ai_players: Vec<AiSeat>,
}

/// 바깥에서 오는 명령. core의 Command와 같되 StartMatch가 DriverMatchConfig를 싣는다.
pub enum DriverCommand {
    StartMatch(DriverMatchConfig),
    SubmitWord { player: PlayerId, word: String },
    GiveUpTurn { player: PlayerId },
    Tick { elapsed_ms: u32 },
    Forfeit { player: PlayerId },
}

#[derive(Clone, Copy, Default, PartialEq, Eq, Debug)]
pub struct DriverStats {
    pub ai_moves: u32,
    pub ai_give_ups_by_chance: u32,
    pub ai_give_ups_no_candidate: u32,
    pub ai_rejected: u32,             // 0이어야 한다
    pub ai_dead_end_moves: u32,       // ABI 4(ADR-0063): AI가 낸 한방단어 수(simulate 출력용)
}

/// GameState와 자리별 AI를 든다. wordchain-ffi의 엔진 핸들과 wordchain-cli가 쓴다.
pub struct MatchDriver { /* 비공개 */ }

impl MatchDriver {
    pub fn new() -> Self;
    /// 반환형은 GameState::apply와 같다. §14.3·§14.4의 규칙을 여기서 지킨다.
    pub fn apply(&mut self, dict: &dyn WordLookup, command: DriverCommand) -> Result<Vec<Event>, EngineError>;
    /// 응답의 timer를 만들 값(GameState의 것 그대로 — architecture.md §4.3).
    pub fn game(&self) -> &GameState;
    pub fn stats(&self) -> DriverStats;
}
```

> ⚠️ 확인 필요(`ffi-bridge`·`rust-core`): `#[serde(flatten)]`을 내부 태그(`"type"`) 열거형·`deny_unknown_fields`·u64 `seed`와 함께 썼을 때 §4.1의 경계 예시 둘(`18446744073709551615`, `9007199254740993`)이 값이 바뀌지 않고 읽히는지. `flatten`은 `deny_unknown_fields`와 함께 쓸 수 없다고 알려져 있으나 이 문서를 쓰며 확인하지 않았다. **안 되면** `DriverMatchConfig`를 `flatten` 없이 필드를 그대로 적은 형으로 두거나(직렬화 전용), `ai_players`를 core의 `MatchConfig`에 `#[serde(default)]` 필드로 둔다(core는 값을 읽지 않고 운전기만 읽는다). 어느 쪽이든 JSON은 §14.2와 같다.
>
> ⚠️ 확인 필요: `GradeLevel`, `WordFilter`, `LookupError`, `EngineError`, `PlayerId`의 정확한 이름·경로는 `architecture.md` §4·§5의 것을 따른다 — 이 블록을 쓰며 그 절과 한 글자씩 맞춰 보지 않았다. 스텁을 만들 때 어긋나면 그 절이 맞다.

`wordchain-ffi`의 엔진 핸들은 `GameState` 대신 `MatchDriver`를 든다. `wc_engine_apply`가 읽는 명령은 `DriverCommand`의 JSON이다(§14.2의 것 — ABI 2의 명령 JSON은 모두 그대로 읽힌다). `wordchain-ffi`는 rlib으로도 빌드해 `wordchain-jni`가 쓴다.

### 14.6 JNI — `wordchain-jni` (`libwordchain_jni.so`)

**Kotlin 쪽 선언**(`bridge/` 패키지 안에서만 쓴다. 다른 패키지는 `WordChainEngine`만 안다):

```kotlin
internal object NativeEngine {
    external fun nativeAbiVersion(): Int
    external fun nativeEngineNew(dictDbPathUtf8: ByteArray, outError: Array<ByteArray?>): Long
    external fun nativeEngineApply(handle: Long, commandJsonUtf8: ByteArray): ByteArray?
    external fun nativeEngineFree(handle: Long)
    // ABI 4(ADR-0064): 상태 없음, 핸들 불필요. 항상 non-NULL에 가깝게 응답 JSON을 돌려준다(§15.3)
    external fun nativeProgressApply(requestJsonUtf8: ByteArray): ByteArray?
}

interface WordChainEngine : AutoCloseable {
    /** 명령 하나를 적용하고 응답을 돌려준다. 규칙상의 거절·무시는 예외가 아니다(§6). */
    fun apply(command: WordChainCommand): EngineResponse
}
```

**Rust 쪽 시그니처**(`jni` 크레이트 — ADR-0043. `<PKG>`는 코드 이름공간을 JNI 규칙으로 바꾼 것):

```rust
#[no_mangle]
pub extern "system" fn Java_<PKG>_bridge_NativeEngine_nativeAbiVersion(
    env: JNIEnv, _this: JObject,
) -> jint;

#[no_mangle]
pub extern "system" fn Java_<PKG>_bridge_NativeEngine_nativeEngineNew(
    env: JNIEnv, _this: JObject, dict_db_path_utf8: JByteArray, out_error: JObjectArray,
) -> jlong;

#[no_mangle]
pub extern "system" fn Java_<PKG>_bridge_NativeEngine_nativeEngineApply(
    env: JNIEnv, _this: JObject, handle: jlong, command_json_utf8: JByteArray,
) -> jbyteArray;

#[no_mangle]
pub extern "system" fn Java_<PKG>_bridge_NativeEngine_nativeEngineFree(
    env: JNIEnv, _this: JObject, handle: jlong,
);
```

| 함수 | 부르는 `wc_*` | 규칙 |
|---|---|---|
| `nativeAbiVersion` | `wc_abi_version` | 값을 그대로 돌려준다. 엔진 없이 부를 수 있다 |
| `nativeEngineNew` | `wc_engine_new` | 성공: 0이 아닌 핸들. 실패: `0`을 돌려주고 `outError[0]`에 오류 JSON(§6의 형태, UTF-8)을 넣는다. `outError`는 길이 1 이상의 배열 |
| `nativeEngineApply` | `wc_engine_apply` → `wc_string_free` | 응답 JSON(UTF-8)을 **새 바이트 배열로 복사해** 돌려주고, Rust 문자열은 이 함수 안에서 해제한다 |
| `nativeEngineFree` | `wc_engine_free` | `0`은 아무 일도 하지 않는다 |

규칙:

1. **문자열은 UTF-8 `ByteArray`로만 오간다.** `jstring`(수정 UTF-8)을 쓰지 않는다. Kotlin은 `toByteArray(Charsets.UTF_8)` / `String(bytes, Charsets.UTF_8)`.
2. **Rust 포인터는 엔진 핸들 하나만 나간다**(`Long`). `wc_string_free`는 JNI로 내보내지 않는다 — 문자열의 소유권이 경계를 넘지 않는다.
3. 입력 바이트 배열에 **NUL(0x00)이 있으면** `wc_*`를 부르지 않고 `invalid_command` 오류 JSON을 만든다(`nativeEngineNew`에서는 `outError`로). C 문자열로 바꿀 수 없기 때문이다. 정상 JSON에는 NUL이 없다(이스케이프 `\u0000`은 글자 6개다).
4. **모든 `Java_…` 함수의 본문은 `catch_unwind` 안에 있다.** 패닉은 `internal_error` 오류 JSON이 된다(§1.3과 같은 방침). JNI 예외를 던지지 않는다.
5. JNI 자체가 실패하면(배열 할당 실패 등) `nativeEngineApply`는 `null`, `nativeEngineNew`는 `0`(그리고 `outError[0]`이 `null`일 수 있다)을 돌려준다. Kotlin 브리지는 이것을 `internal_error`로 다룬다.
6. 핸들의 소유권: `nativeEngineNew`로 받은 핸들은 `nativeEngineFree`로 **정확히 한 번** 해제한다. 해제한 핸들·`0`·남의 값으로 `nativeEngineApply`를 부르는 것은 계약 위반이다(§1.2와 같다). Kotlin의 `WordChainEngine` 구현이 `close()` 뒤의 호출을 막는다(핸들을 0으로 바꾸고 예외).
7. 스레드: 한 핸들의 호출은 겹치지 않는다(§8). Kotlin 브리지가 한 실행 흐름(단일 스레드 디스패처 또는 뮤텍스)으로 줄 세운다. `JNIEnv`를 저장하지 않는다.
8. `wordchain-jni`는 로그를 쓰지 않는다(logcat에 단어·금지어가 남지 않게). 판정·JSON 해석·기본값을 두지 않는다.
9. ABI 확인: 앱이 켜지면 `System.loadLibrary("wordchain_jni")` → `nativeAbiVersion()`을 기대값 `4`와 견준다. 다르거나 `UnsatisfiedLinkError`이면 엔진을 만들지 않고 "앱을 다시 설치해 주세요" 안내(§7의 ABI 불일치 경로)로 간다.
10. **JNI 함수의 이름·인자·반환이 바뀌면 ABI를 +1 한다**(§7의 규칙에 JNI 함수 4개가 들어온다).

> **정해졌다(2026-12-07, ADR-0059)**: 코드 이름공간 `<PKG>` = **`app.wordchain`**(JNI 이름으로는 `app_wordchain` — 함수는 `Java_app_wordchain_bridge_NativeEngine_*`), `applicationId` = **`com.juanstudio.wordchainbattle`**. 둘은 다르고, 앱 식별자를 바꿔도 JNI 함수 이름·ABI는 그대로다. 아래는 정해지기 전의 글이다.
>
> ⚠️ 확인 필요(결정 필요 — §14.10의 1): `<PKG>`. JNI 함수 이름은 Kotlin 코드의 패키지 이름에 묶인다. **코드 이름공간은 `applicationId`와 같지 않아도 된다** — 앱 식별자가 정해지기 전에도 코드 이름공간만 정하면 진행할 수 있다. 이름에 밑줄(`_`)이 있으면 JNI 이름에서 `_1`로 바뀌어 읽기 어려우니 밑줄 없는 이름을 권한다.
>
> ⚠️ 확인 필요(`ffi-bridge`, 첫 빌드): `jni` 크레이트의 버전·라이선스와 위 형 이름(`JByteArray`, `JObjectArray`)이 그 버전의 것인지, `wc_*` 기호가 `libwordchain_jni.so`에서도 내보내지는지(내보내져도 되고 아니어도 된다 — 기호 목록 시험의 기대값만 정한다), 호스트용 `.so`를 JVM 단위 시험이 불러올 수 있는지.

### 14.7 근접(BLE) 대결 메시지 — 앱끼리의 형식

엔진 계약이 아니다. 엔진은 **호스트 기기에서만** 돌고(자리 0), 상대 기기(자리 1)는 행동을 보내고 화면 상태를 받는다(ADR-0052). 형식 버전은 ABI와 따로 센다: **`gameVersion = 1`**(라이브러리의 세션 설정으로 견준다. 다르면 합류하지 않는다 — `⚠️ 확인 필요`: 라이브러리가 이 견줌을 해 주는지, 안 되면 첫 view의 `v` 필드로 견준다).

모든 메시지는 UTF-8 JSON 한 개다. 모르는 필드는 **무시**하고(§2와 반대다 — 두 기기의 앱 버전이 다를 수 있다), 모르는 `type`·깨진 JSON·한도를 넘는 메시지는 **조용히 버린다**(기록하지 않는다 — 단어가 로그에 남지 않게).

**(1) 행동 — 상대 기기 → 호스트** (한도 512바이트)

```json
{"type":"submit_word","turn":7,"word":"차표"}
{"type":"give_up_turn","turn":7}
{"type":"forfeit"}
{"type":"rematch_ready"}
```

| 규칙 | 내용 |
|---|---|
| 자리 | 메시지에 `player`가 **없다**. 호스트가 라이브러리가 알려 준 보낸 참가자로 자리를 정한다(자리 속이기 방지). 호스트 자신의 입력은 메시지를 거치지 않고 같은 처리 함수로 간다 |
| `turn` | **차례 번호** — view의 `turn` 값을 그대로 돌려보낸다. 호스트의 지금 값과 다르면 버린다(늦게 도착한 제출·포기가 다음 차례에 먹히지 않게). `forfeit`·`rematch_ready`에는 없다 |
| 호스트의 처리 | `submit_word` → 엔진의 `submit_word{player: 1, word}`, `give_up_turn` → `give_up_turn{player: 1}`, `forfeit` → `forfeit{player: 1}`. 단어는 호스트가 고치지 않고 엔진에 준다(정규화·판정은 엔진) |
| `rematch_ready` | 대결이 끝난 뒤에만 뜻이 있다. 두 자리가 모두 준비되면 호스트가 새 seed로 `start_match`를 한다 |
| 크기 | 틀 최대 약 50바이트 + 단어. **입력창은 UTF-16 단위 40개까지만 받는다**(한 기기 대결에도 같은 상한). 최악(모든 단위가 `\u00XX` 6바이트로 이스케이프) 50 + 240 = **290바이트 ≤ 512**. 한글 한 글자는 3바이트라 보통은 약 170바이트 |

> ⚠️ 확인 필요: 사전에서 가장 긴 표제어의 길이(40 단위를 넘는 등재어가 있으면 그 단어를 낼 수 없게 된다 — 넘으면 상한을 64로 올린다: 50 + 384 = 434바이트로 여전히 한도 안). 512바이트 한도가 앱 payload만의 크기인지 라이브러리 머리말을 포함한 크기인지.

**(2) 화면 상태 `MatchSnapshot` — 호스트 → 상대 기기 (view, 한도 4KB)**

한 기기 대결에서도 `game/`이 엔진 응답을 접어 같은 형을 만든다(`ui/`는 어느 방식인지 모른다). 아래는 BLE로 보낼 때의 JSON이다.

```json
{
  "v": 1, "seq": 41, "phase": "playing", "you": 1,
  "hits": [1, 0], "hits_to_win": 3, "round": 2,
  "turn": 7, "turn_player": 1, "next_chars": ["표"],
  "timer": {"remaining_ms": 25500, "limit_ms": 30000, "warning": false},
  "log_from": 3,
  "log": [
    {"k": "round", "n": 2},
    {"k": "start", "w": "기차"},
    {"k": "word", "p": 0, "w": "차표"}
  ],
  "notice": {"id": 5, "kind": "rejected", "reason": "already_used", "word": "기차"},
  "end": null,
  "rematch": [false, false]
}
```

| 필드 | 뜻 |
|---|---|
| `v` | 형식 버전(1) |
| `seq` | 호스트가 view를 만들 때마다 1씩 늘린다. 받은 쪽은 **더 작은 `seq`를 버린다** |
| `phase` | `"waiting"`(대결 전) \| `"playing"` \| `"presenting"`(호스트가 연출 중 — 시간이 멈춰 있다) \| `"ended"` |
| `you` | 받는 기기의 자리(0 \| 1). view는 받는 사람마다 만든다 |
| `hits`, `hits_to_win`, `round` | 엔진 값 그대로. 풍선 수 = `hits_to_win − hits[상대]` |
| `turn` | 차례 번호. **세션 동안 단조 증가**(차례가 바뀔 때마다 +1, 판이 바뀌거나 다시 하기를 해도 0으로 돌아가지 않는다) |
| `turn_player`, `next_chars` | 엔진 값 그대로. 받은 기기는 계산하지 않는다 |
| `timer` | `null`이면 숨김. `remaining_ms`는 view를 만든 순간의 호스트 값 — 받은 기기는 다음 view까지 **표시용으로만** 줄여 보인다(판정 아님). `warning`은 남은 5초 이하 |
| `log_from`, `log` | 채팅 기록의 끝부분. `log_from`은 `log[0]`의 전체 기록에서의 번호(받은 쪽이 이어 붙인다). 항목: `{"k":"start","w"}`(시작 단어), `{"k":"word","p","w"}`(수락된 단어. **ABI 4**: 한방단어이면 `"d":true`가 더해진다 — 없으면 `false`. 모르는 필드는 무시하므로 `v`는 1 그대로, ADR-0063), `{"k":"hit","a","d","c"}`(타격 — `c`는 `"timeout"` \| `"gave_up"`), `{"k":"round","n"}`(판 구분) |
| `notice` | 받는 사람에게만 보일 안내 하나 또는 `null`. `kind`: `"rejected"`(거절 — `reason`은 §5.3의 11종, `word`는 **엔진의 `word_rejected.word` 그대로**: `null`이면 `null`) \| `"not_your_turn"`. `id`가 바뀌면 새 안내다 |
| `end` | `null` 또는 `{"reason": "hits_reached" \| "forfeit" \| "no_start_word" \| "disconnected", "winner": 0 \| 1 \| null}`. **`winner`는 `hits_reached`일 때만 값이 있고 그 밖에는 `null`**(승자를 표시하지 않는 종료 — ADR-0027·0052) |
| `rematch` | 자리별 "한 번 더" 준비 여부 |

| 규칙 | 내용 |
|---|---|
| 거절·차례 안내 | **낸 사람의 view에만** 싣는다. 상대의 view에는 그 거절의 흔적이 없다(`notice`는 `null` 그대로) |
| 싣지 않는 것 | 금지어 목록, 설정(금지 카테고리·종류 스위치), seed, 기기 이름, 자유 글, **고친 이름(ADR-0062), 레벨·경험치·받은 경험치(ADR-0064)**. 숨김 사유로 거절된 단어는 엔진이 `null`로 주므로 어느 메시지에도 실리지 않는다 |
| 보내는 때 | 상태가 바뀔 때마다 + 차례 중 2초마다(ADR-0052) |
| 크기 | 고정 부분(안내 포함) 약 600바이트 이하. `log`는 **최신 항목부터 거꾸로 담아 24개 또는 직렬화한 전체가 3,800바이트를 넘기 직전까지**. 가장 최신 항목 하나는 늘 들어간다(단어 상한 40 단위 → 항목 하나 최대 약 280바이트). 보내기 전에 바이트 수를 재고 넘으면 `log`를 더 줄인다 |
| 받는 쪽 | 자기 기록에 `log_from`으로 이어 붙인다. 번호가 이어지지 않으면(놓친 구간) 받은 것부터 다시 시작하고 그 앞은 "이전 기록"으로 남긴다 — 판정에 영향 없다 |

**(3) 연출용 event — 호스트 → 두 기기 (한도 1KB)**

```json
{"seq": 41, "event": {"type":"attack_hit","attacker":0,"defender":1,"hits":[1,0],"cause":"timeout"}}
```

- `event`는 엔진 이벤트 JSON이다. 보내는 종류: `match_started`, `word_accepted`, `attack_hit`, `round_reset`, `match_ended`. `seq`는 그 이벤트 뒤에 만든 view의 `seq`다.
- **보내지 않는 종류**: `word_rejected`, `command_ignored`(낸 사람의 `notice`로만 간다), `timer_warning`(view의 `timer.warning`).
- `match_ended`는 `reason`이 `hits_reached`가 아니면 **`winner`를 `null`로 바꿔 보낸다**(§14.10의 5 — ADR-0052의 "그대로 보낸다"에서 벗어나는 곳).
- event는 놓쳐도 된다. 화면의 사실은 view가 정하고 event는 연출(풍선 터짐 등)의 방아쇠일 뿐이다. 받은 `seq`보다 이미 더 큰 view를 받았으면 연출을 건너뛴다.

**(4) 이름** [ADR-0056으로 바뀜 — 이전: 목록 번호 `n0`~`n7`]: 라이브러리의 표시 이름에 **기기에 저장된 무작위 이름(ADR-0062 — "새 이름 받기" 전까지 같다)의 동물 번호와 4자리 숫자만** 싣는다 — 형식 `a<동물 번호>-<숫자 4자리>`(예: `a6-1234`, 정규식 `^a(0|[1-9][0-9]?)-[0-9]{4}$`, 동물 번호는 목록 길이 미만). **아이가 고친 이름은 싣지 않는다**(고쳤어도 만든 이름의 번호와 숫자를 보낸다). 받은 쪽은 자기 동물 목록에서 번호로 찾아 "동물 이름 + 숫자"로 그린다. 형식이 틀리거나 번호가 범위 밖이면 그 글을 그리지 않고 "친구"로 보인다(ADR-0052의 방식 그대로). 동물 목록은 순서를 바꾸지 않고 끝에만 더한다(앱 버전이 달라도 같은 번호가 같은 동물이다).

> 형식(`a…-….`)은 architect 제안이다 — `android-client`의 구현과 다르면 이 줄을 구현에 맞추되 "번호와 숫자만, 받은 글을 그대로 그리지 않는다"는 지킨다.

**(5) 끊김**: 잠깐 끊기면 호스트가 `tick`을 멈춘다(`phase`는 그대로, 시간만 멈춤). 유예(상대 10초 / 호스트 15초)나 멈춘 시간의 합 30초를 넘기면 호스트가 `forfeit{player: 1}`을 주고 `end.reason = "disconnected"`, `winner = null`. 상대 기기가 호스트를 잃으면 자기 화면에서 같은 종료를 보인다(엔진 없이). 문구: "연결이 끊겨서 대결이 끝났어요".

### 14.8 Kotlin 브리지의 JSON 규칙 (§2.1의 C# 규칙을 대신한다)

| 주제 | 규칙 |
|---|---|
| 도구 | `kotlinx-serialization-json`(ADR-0042). 리플렉션 기반 도구를 쓰지 않는다 |
| 명령·이벤트의 구분 | `"type"` 필드(클래스 구분자를 `type`으로). 이름은 snake_case 그대로 |
| 엔진 응답 읽기 | **모르는 필드·모르는 `type`·모르는 열거 값은 오류**(예외 → `internal_error`로 다루고 대결을 멈춘다). 조용히 넘기지 않는다 — ABI가 맞으면 일어나지 않는 일이다. (BLE 메시지는 반대다 — §14.7) |
| 명령 쓰기 | 모든 필드를 적는다. 기본값 생략을 끈다(`encodeDefaults = true`). `ai_players`도 늘 적는다 |
| `null` | `word_rejected.word`, `match_ended.winner`, 응답의 `timer`는 `null`이 올 수 있다 — 널 허용 형으로 읽는다 |
| `seed` | u64. Kotlin에서는 `ULong`으로만 다루고 `Double`·`Long`(음수)·문자열을 거치지 않는다. §4.1의 경계 예시 둘로 쓰기·읽기를 시험한다 |
| 오류 `code` | 문자열 그대로 둔다(열거형으로 닫지 않는다 — 모르는 `code`도 안내는 "문제가 생겼어요"로 같다) |
| 로그 | 명령·응답 JSON, 단어, 금지어를 logcat에 쓰지 않는다(디버그 빌드 포함) |

> ⚠️ 확인 필요: `kotlinx-serialization-json`이 `ULong`을 JSON 정수로(따옴표 없이) 쓰고 `18446744073709551615`를 정확히 읽는지. 안 되면 §2의 대비책(문서 수정 — 승인 전, 또는 ABI +1 — 승인 뒤)을 따른다.

### 14.9 빌드·사전·권한·시험 (§9·§10·§11에서 바뀌는 것)

| 주제 | ABI 3 |
|---|---|
| 산출물 | `libwordchain_jni.so`(arm64-v8a) → `android/app/src/main/jniLibs/arm64-v8a/`. 커밋하지 않는다(ADR-0023·0047) |
| 빌드 | `./scripts/build-native.sh android`(NDK r29, **API 수준 26**, 프로필 `ffi-release`) / `./scripts/build-native.sh host`(JVM 단위 시험용 호스트 `.so`) |
| 기호 | `.so`가 내보내는 것: JNI 함수 4개(`Java_<PKG>_bridge_NativeEngine_*`). `wc_*`가 함께 보이는지는 첫 빌드에서 정해 기대 목록에 적는다 |
| 사전 | APK의 `assets/dict/`(`dict-builder` 산출물, 커밋하지 않음) → `Context.filesDir/dict/`로 복사. 읽기는 `AssetManager`. 절차(§9.3의 7단계: 버전·체크섬 견줌, 임시 파일, 원자적 이름 바꾸기)와 여는 방식(§9.4)은 그대로 |
| 권한 검사 | `./scripts/check-apk-permissions.sh <apk>` — **허용 목록 방식**: `BLUETOOTH_SCAN`(`neverForLocation` 있어야 함)·`BLUETOOTH_ADVERTISE`·`BLUETOOTH_CONNECT`·**`com.android.vending.BILLING`**(ADR-0060 — About 화면의 후원 결제) 밖의 권한이 하나라도 있으면 실패. `BILLING`이 없는 APK도 통과다. `INTERNET` 등 네트워크 권한·위치 권한은 여전히 실패다. **디버그·배포 APK 둘 다** 통과가 출시 조건(ADR-0054·0060) |
| 최소 API | 26. BLE 대결은 API 31 이상에서만 보인다(ADR-0053) — 엔진 계약에는 영향이 없다 |

계약 시험(§11의 표에 더하거나 바꾸는 것):

| 시험 | 어디서 | 내용 |
|---|---|---|
| `ai_players` 읽기 | `wordchain-ai`, `wordchain-ffi` | 없음 / `[]` / 한 자리 / 두 자리. 같은 자리 두 번 → `invalid_config`. 모르는 `level` → `invalid_command`. `seed` 경계 예시 둘이 그대로 읽힌다 |
| ABI 2 예시의 회귀 | `wordchain-ffi` | §4·§5의 모든 예시(`ai_players` 없음)가 ABI 2 때와 **같은 응답**을 낸다 |
| `ai_controlled` | `wordchain-ai` | 세 명령 × (AI 차례 / 사람 차례), 우선순위(`no_match_in_progress` 먼저) |
| AI의 수 | `wordchain-ai` | `think_ms` 경계(`need − 1`, `need`, `need + 1`), 나머지를 버림, 한 `tick`에 한 번, AI 차례에 `timer_warning` 없음, 같은 seed → 같은 응답 열, AI가 있어도 첫 선공·시작 단어가 같음, `ai_rejected == 0` |
| JNI 왕복 | `wordchain-jni`(호스트 `.so` + JVM) 또는 기기 | 4개 함수, NUL이 든 입력 → `invalid_command`, 사전 경로 오류 → `outError`, 패닉 → `internal_error`, `0` 핸들의 해제 |
| Kotlin 쓰기·읽기 | Android JVM 단위 시험 | §4·§5·§14의 예시와 JSON 값이 같은지, 사유 11종·`reason` 3종, 모르는 값 → 오류, ABI 불일치 경로 |
| BLE 메시지 | Android JVM 단위 시험(가짜 망) | 행동 4종의 크기(상한 단어로 ≤ 512), view ≤ 4KB(긴 기록), event ≤ 1KB, 틀린 `turn`·모르는 `type`·깨진 JSON을 버림, 자리 속이기, 거절이 낸 사람에게만, 숨김 사유 단어·금지어 목록이 어느 메시지에도 없음, 종료 4종의 `winner` |

### 14.10 사용자 결정이 필요한 항목 (게이트 ②)

근거 결정(ADR-0041~0055)은 승인됐다. 아래는 계약으로 옮기며 architect가 고른 세부다.

| # | 항목 | 권장 | 다른 선택 | 까닭 |
|---|---|---|---|---|
| 1 | ~~코드 이름공간(`<PKG>`)과 `applicationId`~~ **닫힘(2026-12-07, ADR-0059)** | 코드 이름공간 `app.wordchain`, `applicationId` = `com.juanstudio.wordchainbattle` | — | JNI 함수 이름은 코드 이름공간에 묶인다(§14.6) |
| 2 | `battle_mode`에 `"balloon"`을 더할지 | **더하지 않는다** — `"tank"`를 계속 보낸다 | ABI가 어차피 오르니 지금 `"balloon"`을 더한다 | 엔진이 쓰지 않는 값이고, 더하면 core의 열거형·시험·CLI가 바뀐다. 얻는 것은 이름의 정확함뿐이다(ADR-0045가 넘긴 항목) |
| 3 | `ai_players`를 생략 가능으로 둘지 | **생략 가능**(Kotlin은 늘 적음) | 필수로 한다(§2의 규칙에 예외를 두지 않는다) | 생략 가능: CLI·기존 시험의 JSON이 그대로 읽힌다. 필수: 빠뜨림을 오류로 잡는다. `ffi-bridge`의 의견을 받는다 |
| 4 | 입력 길이 상한 | **UTF-16 단위 40** | 64 | 512바이트 한도 안에 최악의 경우도 들어가게. 가장 긴 표제어 길이를 확인한 뒤 고칠 수 있다(§14.7) |
| 5 | 상대 기기로 가는 `match_ended`와 `end`의 `winner` | **`hits_reached`가 아니면 `null`로 비운다** | 엔진 값 그대로 보낸다(화면이 `reason`만 보고 가린다) | 승자를 표시하지 않기로 한 종료(ADR-0027)에서 승자 값이 무선으로 나가지 않게. 엔진 이벤트를 "그대로" 보낸다는 ADR-0052의 문장에서 벗어난다 |
| 6 | 기록 꼬리의 크기 | **24개 또는 3,800바이트** | 더 짧게(12개) | 4KB 한도. 다시 합류한 기기가 최근 기록을 되찾는 양 |
| 7 | AI의 단어가 거절됐을 때 | **바로 포기, `word_rejected`는 싣지 않음, 통계에 셈** | `internal_error`로 대결을 멈춘다 | 아이의 대결이 버그로 멈추지 않게. 시험이 0인지 본다 |
| 8 | 연출용 event로 `match_started`도 보낼지 | **보낸다** | view만으로 시작한다 | 두 기기가 같은 시작 연출을 보게 |

`ffi-bridge` 검토 요청: §14.5의 `flatten` 확인, §14.6의 형 이름과 `<PKG>` 표기, NUL 처리의 자리(JNI 층 / Kotlin 층), `wc_*` 기호의 노출, 호스트 `.so` 시험 가능 여부, 3번(생략 가능).
`rust-core` 검토 요청: §14.5의 `MatchView`가 AI 조건 10가지(`architecture.md` §12.11.3)를 core 판정의 재구현 없이 확인하는 데 충분한지, `is_dead_end`의 비용.

> **2026-12-09 — 위 §14.10의 항목은 모두 승인된 상태로 읽는다**(사용자 승인, ABI 4 추천안과 함께). `ffi-bridge` 검토 요청 중 남은 것(`flatten`·형 이름·호스트 `.so` 시험)은 구현 단계의 확인으로 넘긴다.

---

## 15. ABI 3 → 4 — 전문가 난이도, 한방단어 표시, 경험치 계산 [승인 2026-12-09 — ADR-0063·0064. 제한시간 30초는 ADR-0061, ABI 불변]

### 15.1 바뀌는 것 한눈에

| 주제 | ABI 3 | ABI 4 | 근거 |
|---|---|---|---|
| ABI 상수 | `3` | **`4`** (`wc_abi_version()`, Kotlin `EXPECTED_ABI_VERSION`) | ADR-0063·0064 |
| `ai_players[].level` | `"easy"`·`"normal"`·`"hard"` | + **`"expert"`** (모르는 값은 `invalid_command` 그대로) | ADR-0063 |
| `word_accepted` | `player, word, next_chars, next_player` | + **`dead_end`**(bool) | ADR-0063 남은 결정 3 |
| C 함수 | 5개 | **6개**: + `wc_progress_apply` | ADR-0064 |
| JNI 함수 | 4개 | **5개**: + `nativeProgressApply` | ADR-0064 |
| core 읽기 전용 조회 | — | `MatchView::is_first_move_of_round()` | ADR-0063 |
| `timer.limit_ms` | 20000 | **30000**(코어 상수, ABI 불변 — ADR-0061) | ADR-0061 |
| 명령·이벤트 그 밖, 오류 `code`, BLE `gameVersion` | — | **그대로** | — |

### 15.2 `"expert"`와 `word_accepted.dead_end`

```json
{"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":["metal"],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":42,"ai_players":[{"player":1,"level":"expert"}]}}
```

```json
{"type":"word_accepted","player":1,"word":"알루미늄","next_chars":["늄","윰"],"next_player":0,"dead_end":true}
```

| 규칙 | 내용 |
|---|---|
| `dead_end` | 수락된 단어의 `next_chars` 어느 글자로도 시작하는 **허용 단어**가 0개이면 `true`. 사전 + 이번 대결의 필터 기준이고 이미 쓴 단어는 빼지 않는다(§5의 한방단어 정의와 같다). 판정이 아니다 — 거절 사유·턴 흐름에 영향이 없다 |
| 항상 존재 | 사람의 단어·AI의 단어 모두 `word_accepted`에 싣는다. 옛 라이브러리(ABI 3)의 응답에는 없으므로 Kotlin은 ABI가 `4`일 때만 읽는다 |
| 전문가의 규칙 | 전문가 AI가 첫 수가 아닌 차례에 `dead_end_permille` 확률로 한방단어를 낸다(조절값은 JSON에 없다 — `wordchain-ai` 표). 첫 수에는 내지 않는다(`DeadEndOnFirstMove`가 나오면 `ai_rejected`에 센다 — 0이어야 한다) |
| BLE view | 기록의 `word` 항목에 `"d":true`(한방단어일 때만). `v` 1 그대로 |

시그니처(§14.5에 이미 옮김, 스텁은 `rust-core`): `MatchView::is_first_move_of_round`, `AiLevel::Expert`, `AiParams::dead_end_permille`, `DriverStats::ai_dead_end_moves`. `AiLevel::ALL`은 넷, 순서 쉬움 < 보통 < 어려움 < 전문가.

### 15.3 `wc_progress_apply` / `nativeProgressApply` — 경험치와 레벨 (ADR-0064)

```c
/* 상태 없음 — 엔진 핸들이 필요 없다. 항상 non-NULL, 호출자가 wc_string_free. 패닉은 catch_unwind로 internal_error JSON */
char* wc_progress_apply(const char* request_json_utf8);
```

```kotlin
internal object NativeEngine {
    // … 지금 넷 그대로 …
    external fun nativeProgressApply(requestJsonUtf8: ByteArray): ByteArray?
}
```

Rust(`wordchain-progress` — 시계·난수·파일 I/O·외부 의존성 없음, `#![forbid(unsafe_code)]`). 스텁은 `rust-core`(크레이트)·`ffi-bridge`(C·JNI 함수)가 만든다:

```rust
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Opponent { AiEasy, AiNormal, AiHard, AiExpert, Nearby }
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum EndKind { HitsReached, Forfeit, NoStartWord, Disconnected }
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct MatchResult { pub opponent: Opponent, pub end: EndKind, pub won: bool, pub accepted_words: u32 }
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct Progress { pub total_xp: u32, pub level: u8, pub level_xp: u32, pub level_xp_needed: u32, pub max_level: bool }
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct Applied { pub gained: u32, pub leveled_up: bool, pub progress: Progress }
pub const MAX_LEVEL: u8 = 99;
pub const MAX_TOTAL_XP: u32 = 1_000_000;
/// 누적 경험치 → 레벨과 막대 값. 예: 120 → 레벨 3, 20 / 80.
pub fn progress_of(total_xp: u32) -> Progress;
/// 대결 결과 하나를 더한다. 예: 120 + (어려움에게 승리, 낱말 6개 = 35 + 12) → 167.
pub fn apply_result(total_xp: u32, result: MatchResult) -> Applied;
```

요청 → 응답 (계약 시험의 입력 — 글자 그대로 읽고 쓴다). `result`가 `null`이면 "지금 레벨만":

```json
{"total_xp":120,"result":{"opponent":"ai_hard","end":"hits_reached","won":true,"accepted_words":6}}
```
```json
{"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false}
```
```json
{"total_xp":167,"result":null}
```
```json
{"ok":true,"gained":0,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false}
```

| 규칙 | 내용 |
|---|---|
| `opponent` | `"ai_easy"` \| `"ai_normal"` \| `"ai_hard"` \| `"ai_expert"` \| `"nearby"`. 모르는 값 → `ok:false`, `code:"invalid_command"` |
| `end` | `"hits_reached"` \| `"forfeit"` \| `"no_start_word"` \| `"disconnected"`. `hits_reached`가 아니면 `gained`는 0 |
| `total_xp` | 0 이상 정수. `MAX_TOTAL_XP`를 넘으면 잘라서 계산(오류 아님). 음수·정수 아님 → `invalid_command` |
| `accepted_words` | 0 이상 정수. 10을 넘으면 10으로 센다 |
| 오류 형태 | §6 그대로. 패닉 → `internal_error`, NUL이 든 입력 → `invalid_command`(JNI 규칙 3 그대로) |
| 단어 | 요청·응답 어디에도 단어가 없다. 로그에 쓰지 않는다 |
| 상태 | Rust는 저장하지 않는다. Kotlin이 누적값을 넘기고 돌려받는다 |

수치(승리 점수, 낱말 점수 = 수락 단어 × 2 최대 20, 곡선 `need(n) = min(40 + 20(n−1), 400)`, 최고 레벨 99)와 시험 표는 `docs/game-rules.md` §13의 표 R이다.

### 15.4 기호 목록·시험 (§14.9에서 바뀌는 것)

- `libwordchain_ffi`가 내보내는 기호: `wc_*` **여섯 개**. `scripts/build-native.sh`의 기대 목록에 `wc_progress_apply`를 더한다(`ffi-bridge`).
- 시험(추가): `abi_version_is_4`; `"expert"`가 든 `start_match` 예시와 ABI 3 예시의 회귀; `word_accepted.dead_end` 예시(위); 위 JSON 예시 넷을 글자 그대로 읽고 쓴다; 모르는 `opponent`·음수 → `invalid_command`; NULL·잘못된 UTF-8·패닉 경로; `nativeProgressApply` 왕복(호스트 `.so`)·NUL 입력; 어떤 BLE 메시지에도 레벨·경험치·고친 이름이 없다; `limit_ms` 예시 전부 `30000`.

### 15.5 사용자 결정 (2026-12-09 — 모두 추천안으로 승인)

| # | 항목 | 결정 |
|---|---|---|
| 1 | ABI | `4` 한 번(ADR-0063·0064) |
| 2 | `word_accepted.dead_end` | 넣는다. Kotlin은 ABI `4`일 때만 읽는다 |
| 3 | 경험치 계산 위치 | Rust `wordchain-progress` + `wc_progress_apply` |
| 4 | BLE | 레벨·경험치·고친 이름을 보내지 않는다. `gameVersion` 1 |
