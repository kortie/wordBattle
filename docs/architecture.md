# 아키텍처 (② 계약 단계, 확정본)

> 상태: **승인(2026-12-04, 사용자 결정 — 오케스트레이터 전달)**. 2026-12-04 architect 작성. 같은 날 `ffi-bridge` 검토(M1~M10),
> `kid-safety-reviewer` 검토, `dict-builder` 실측을 반영했다. ADR-0001~0023 반영.
> 본문의 **[제안]**·**[추천안]** 표시는 작성 때의 것이고, 승인으로 모두 확정됐다(`ffi-contract.md` §13의 16개 항목 전부 추천안 승인).
> 바꾸려면 ADR을 쓴다. `⚠️ 확인 필요`와 §11의 "확인" 항목은 승인과 무관하게 남아 있다.
> 승인 뒤의 갱신(2026-12-04): ADR-0024(§6.3·§9.4 — `WrongStartChar`의 단어 조건), ADR-0023 보충(§8.1 — r29의 범위),
> `idx_words_first` 제거 결정(§5.4, §5.6의 D17), 사전 열기의 구현 반영(§5.6의 D6·D11, §5.7).
> ADR-0025(§4.2·§5.1·§5.5·§6.1~§6.3·§6.6·§7.2 — 라운드의 첫 수로는 한방단어를 낼 수 없다. `RejectReason::DeadEndOnFirstMove`,
> 사전 조회 `words_starting_with`, 시작 단어의 "한방단어가 아닌 이을 단어 1개 이상" 조건, ABI 2. 사용자 결정 2026-12-04).
> ADR-0026(§5.4·§5.6·§5.7 — `idx_words_first` 삭제, 사전 스키마 버전 3).
> Unity 클라이언트 안전 검토 뒤의 사용자 결정(2026-12-04): ADR-0027(§9.5 — 기권으로 끝난 대결은 승자를 표시하지 않는다),
> '모르겠어요' 확인 창 문구·설정 화면의 금지어 목록·연출 중 남은 시간 표시(§9.5), INTERNET 권한과 출시 조건(§8.1, §10),
> Unity 기본 패키지 메모와 글꼴 추가 시 할 일(§3.3).
> 2026-12-07: §9.7(꾸밈 글꼴 원주체, 동물 테마, 테마 고르기 — **제안** ADR-0038·0039·0040, 사용자 승인 대기)을 더했다.
> **2026-12-07 (클라이언트 선회 — 승인)**: 클라이언트는 Unity가 아니라 **네이티브 Android(Kotlin, Compose)** 다. 그 설계가 **§12**이고
> **ADR-0041~0055는 2026-12-07에 승인됐다**(사용자 결정, 오케스트레이터 전달). 대전 방식은 AI 대결(기본)과 가까운 두 기기(BLE) 대결이고 핫시트는 없다.
> 한방단어는 항상 금지다. 최소 API는 26이고 BLE 대결은 API 31 이상 기기에서만 보인다. 분위기는 "바탕은 하얀색, 좀 더 귀엽게"(토큰은 시안에서).
> **읽는 법**: §1~§7(원칙, 크레이트, 도메인 모델, 사전, 상태 머신, 결정론)은 그대로 유효하고 이번 승인에 맞춰 고쳤다(§1, §2, §3.1, §4의 메모).
> **Unity를 말하는 §3.3의 Unity 패키지·TMP 글꼴 문단, §8.1·§8.2, §9.5~§9.7, §10의 Unity 쪽은 §12가 대신한다** — 지우지 않고 그 절 머리에 표시만 했다
> (ADR이 그 절들을 가리키므로 남겨 둔다. 대응은 §12.10의 표). §9.1~§9.4의 수치와 문구 원칙은 그대로 쓴다(§12.4).
> **2026-12-07 (기기 화면을 본 뒤의 조정 — ADR-0056, 사용자 결정)**: 글자·버튼·말풍선 크기를 낮췄다(§12.4의 표가 §9.1·§9.3의 수치를 대신한다),
> 규칙은 제목 화면의 "설정"에서 정한다, 두음법칙 정방향은 앱에서 항상 ON, 이름은 무작위로 주고 눌러서 고친다 — **§12.12**. 엔진·계약은 바뀌지 않는다.
> **2026-12-07 (사용자 지시 여섯 가지 — ADR-0057~0060)**: **한방단어는 라운드의 첫 수에서만 막는다**(앱은 늘 `allow_dead_end_words: true` — ADR-0057이 ADR-0049를 대체.
> 위 줄과 본문의 "한방단어 항상 금지"·"늘 `false`"는 이것으로 뒤집혔고 해당 줄을 고쳤다), 새 선택 카테고리 **`metal`**(금속 이름, 앱 기본값은 막기 켜짐 — ADR-0058),
> **앱 식별자 `com.juanstudio.wordchainbattle`**·About 화면·버전 규칙·아이콘·스플래시(ADR-0059), **Play Billing 후원 `coffee`**(About 화면에만, 어른 확인 뒤 — ADR-0060.
> 권한 허용 목록은 블루투스 셋 + `com.android.vending.BILLING`). 화면·의존성·권한은 **§12.13**에 모았다. 엔진·JSON 모양·ABI는 바뀌지 않는다.
> **아직 승인 전인 것**: ABI 3 계약 초안(`ffi-contract.md` §14 — 게이트 ②)과 그에 딸린 Rust 시그니처(§12.11.2의 `MatchView`·`wordchain-ai`). ADR-0037(문구)도 제안이다.
> 이 문서는 크레이트 경계, 도메인 모델, 사전 접근 trait, 게임 상태 머신, 결정론, 용량 예산, UX 기준을 정한다.
> Rust↔Unity 경계(C 함수, JSON)는 [`docs/ffi-contract.md`](ffi-contract.md), 규칙과 예시 표는 [`docs/game-rules.md`](game-rules.md)가 정한다.
>
> 표시:
> - **[확정 ADR-NNNN]** — 승인된 ADR의 결정
> - **[제안]** — 이 문서에서 architect가 정한 것. 문서 승인과 함께 확정된다
> - **[추천안]** — 사용자에게 고르도록 물을 항목의 추천(목록은 `ffi-contract.md` §13)
> - `⚠️ 확인 필요` — 확인되지 않은 사실. 결정의 근거로 쓰지 않았다
>
> 이 문서의 Rust 코드 블록은 **시그니처 명세**다. `rust-core`·`dictionary-data`·`ffi-bridge`가 이것을 보고
> `todo!()` 스텁을 만든다. 비공개 필드와 내부 구조는 구현자가 정한다.

---

## 1. 지켜야 할 원칙

| # | 원칙 | 근거 |
|---|---|---|
| P1 | Rust가 판정의 단일 진실 원천이다. 클라이언트(Android 앱)는 명령을 보내고 이벤트를 받아 보여 주기만 한다. AI 상대도 Rust 안에 있고(`wordchain-ai`), BLE 대결에서는 호스트 기기의 엔진만 판정한다 | `CLAUDE.md` §2.1, ADR-0050, ADR-0052 |
| P2 | `wordchain-core`는 시계·난수 장치·파일을 직접 쓰지 않는다. 시간은 `Tick`, 난수는 seed | `CLAUDE.md` §2.1 |
| P3 | `Command → GameState::apply() → Vec<Event>` 모델. 같은 설정·seed·명령 순서 → 같은 이벤트 | `CLAUDE.md` §2.1 |
| P4 | 대결 연출은 규칙에 영향을 주지 않는다. 연출은 "풍선 대결" 하나이고 `BattleMode`는 계약에만 남는다(클라이언트는 `tank`를 보낸다) | `CLAUDE.md` §2.1, ADR-0045 |
| P5 | FFI는 얇게. 경계에서 패닉 금지, Rust가 준 문자열은 Rust가 해제 | `CLAUDE.md` §2.1 |
| P6 | 오프라인(= 인터넷·IP 네트워크 없음)·무계정·개인정보 비수집. 엔진은 닉네임을 받지 않는다. 사람끼리의 대결에만 BLE 근거리 무선을 쓴다 | R6, `CLAUDE.md` §6, ADR-0054 |
| P7 | 기본 안전 프리셋 5종은 엔진이 항상 적용한다 | `CLAUDE.md` §6, ADR-0010 |
| P8 | 한글 연산은 `wordchain-hangul`에만 둔다 | `CLAUDE.md` §5 |
| P9 | 설계에 없는 의존성은 ADR 없이 넣지 않는다 | ADR-0007, ADR-0012 |

## 2. 전체 구조

```
┌──────────────────── Android (Kotlin, Jetpack Compose) ─────────────────────┐
│ ui/      Title → 방식 고르기 → [난이도·이름] 또는 [BLE 합류] → Battle → Result│
│          Title → 설정(규칙, 어른 구역 — 기기에 저장, ADR-0056)               │
│ game/    MatchSnapshot(화면 상태 하나), 문구 표, Tick 시계, 설정 → start_match│
│ nearby/  호스트 GameModule(엔진을 든다), 합류  ── BLE Proximity ───────────┼─► 옆 기기
│ bridge/  WordChainEngine ─ NativeEngine(external fun), 사전 복사            │   (API 31 이상에서만)
└───────────────────────────────────────┬─────────────────────────────────────┘
                     JNI (UTF-8 바이트 배열, 엔진 핸들) — docs/ffi-contract.md
┌───────────────────────────────────────┴──────────── Rust workspace ─────────┐
│ wordchain-jni   JNI ↔ wc_* 번역만 (libwordchain_jni.so)                      │
│ wordchain-ffi   핸들, JSON 직렬화, catch_unwind (ABI 3)                       │
│    ├─ wordchain-ai     AI 선수, 난이도 조절값, 대결 운전기(MatchDriver)       │
│    │     └─ wordchain-core   규칙 엔진·상태 머신 (WordLookup trait 정의)      │
│    │            └─ wordchain-hangul   정규화·음절·두음법칙                    │
│    └─ wordchain-dict   SQLite 읽기 (WordLookup 구현)                          │
│                                                                              │
│ wordchain-cli   터미널 대결, simulate (core + ai + dict)                      │
│ tools/dict-builder   원본 XML → 스테이징 DB → 앱 DB (빌드 도구, 앱에 들어가지 않음)
└──────────────────────────────────────────────────────────────────────────────┘
```

이전 그림(Unity, P/Invoke)은 ADR-0041로 대체됐다. `unity/`는 동결돼 있다(§12.9).

## 3. 크레이트 경계와 의존 방향

### 3.1 크레이트별 책임

| 크레이트 | 책임 | 하지 않는 것 | 담당 |
|---|---|---|---|
| `wordchain-hangul` | 입력 정규화(NFC + 공백 제거), 완성형 검사, 음절 분해·조합, 두음법칙(`next_chars`) | 사전·규칙 옵션·게임 상태를 모른다 | rust-core (**구현됨**) |
| `wordchain-core` | `Command`/`Event`/`MatchConfig` 타입, 단어 판정 순서, 상태 머신, 타이머, 시작 단어 선택, `WordLookup` trait **정의** | SQLite, 파일, 시계, JSON 문자열 처리, 스레드 | rust-core |
| `wordchain-dict` | 앱 DB(`words.sqlite`)를 읽기 전용으로 열고 `WordLookup`을 **구현**. DB 비트 → `WordInfo` 변환, `application_id`·스키마 버전 확인(§5.7) | 규칙 판정, 상태 | dictionary-data |
| `wordchain-ffi` | C ABI 함수, 핸들 수명, JSON ↔ `Command`/`Event`, 오류 응답, 패닉 차단 | 판정 로직, 규칙 상수 | ffi-bridge |
| `wordchain-cli` | 터미널에서 2인 대결, seed 지정, 명령 기록 재생 | 앱에 들어가지 않는다 | rust-core |
| `tools/dict-builder` | 원본 XML → 스테이징 DB → 앱 DB + `manifest.json` + 라이선스 파일(ADR-0011) | 앱에 들어가지 않는다 | dictionary-data (**구현됨** — 실측은 `docs/dictionary-data.md` §14) |

**2026-12-07에 더해진 크레이트**(ADR-0043, ADR-0050 — 승인. 자세한 표는 §12.3, §12.11.2):

| 크레이트 | 책임 | 하지 않는 것 | 담당 |
|---|---|---|---|
| `wordchain-jni` | JNI 함수 4개. 바이트 배열 ↔ C 문자열, 포인터 ↔ `Long`. `wordchain-ffi`의 `wc_*`를 부른다. 산출물 `libwordchain_jni.so` | 판정, JSON 해석, 기본값 | ffi-bridge |
| `wordchain-ai` | AI 선수(`AiPlayer`), 난이도 조절값 표(`AiParams`), 대결 운전기(`MatchDriver`: `GameState` + 자리별 AI) | 시계, 파일, 판정(AI의 단어도 core가 판정한다), `unsafe` | rust-core |

의존 방향에 더해지는 것: `wordchain-jni → wordchain-ffi → wordchain-ai → wordchain-core`, `wordchain-cli → wordchain-ai`. `wordchain-core`는 `wordchain-ai`를 모른다. 위 표의 `wordchain-ffi` 책임에서 "Unity"는 "Kotlin 브리지"로 읽는다.

### 3.2 의존 방향 [제안]

```
wordchain-hangul   ← 내부 의존 없음
wordchain-core     → wordchain-hangul
wordchain-dict     → wordchain-core (trait과 WordInfo 타입), wordchain-hangul
wordchain-ffi      → wordchain-core, wordchain-dict
wordchain-cli      → wordchain-core, wordchain-dict
dict-builder       → wordchain-hangul (+ 아래 3.5의 형식 상수 공유)
```

규칙:

1. **`wordchain-core`는 `wordchain-dict`에 의존하지 않는다.** 사전은 trait(`WordLookup`)으로만 본다.
   테스트는 메모리 안의 가짜 사전으로 한다(SQLite 없이 `cargo test -p wordchain-core`).
2. `wordchain-core`의 의존성 트리에 `rusqlite`가 없어야 하고, `wordchain-ffi`의 트리에 `quick-xml`·`sha2`·`clap`이 없어야 한다
   (`cargo tree`로 확인하는 검사 — ADR-0007의 제안).
3. 앱에 들어가는 것은 `hangul`·`core`·`dict`·`ffi` 네 크레이트뿐이다.
4. `#![forbid(unsafe_code)]`는 `wordchain-ffi`만 예외다(`CLAUDE.md` §5).

검토한 대안:

| 대안 | 평가 |
|---|---|
| **trait을 core에 두고 dict가 구현 (채택)** | core가 SQLite 없이 테스트된다. dict가 core의 타입을 쓴다 |
| trait을 별도 크레이트(`wordchain-lookup`)에 둠 | dict가 core 전체에 의존하지 않는다. 크레이트가 하나 늘고 타입이 세 곳에 걸친다. 지금 규모에서는 과하다 |
| core가 dict를 직접 호출 | 가장 단순하지만 P2(파일 I/O 없음)와 맞지 않고 core 테스트에 DB 파일이 필요해진다 |

### 3.3 외부 의존성 (ADR-0007, ADR-0012의 표를 옮김)

| 의존성 | 쓰는 곳 | 비고 |
|---|---|---|
| `thiserror` | 모든 라이브러리 크레이트 | 에러 타입 |
| `serde` | `core`(타입에 derive), `dict-builder` | JSON 모양은 core의 serde 속성이 정한다(§4.4) |
| `serde_json` | `ffi`, `cli`, `dict-builder`, `core`의 **테스트**(계약 예시 검증) | core 라이브러리 코드는 JSON 문자열을 다루지 않는다 |
| `unicode-normalization` | `hangul`만 | |
| `rand_core`, `rand_chacha` | `core`만 | OS 난수 기능 금지(§7) |
| `rusqlite`(`bundled`) | `dict`, `dict-builder` | core·hangul 금지 |
| `clap` | `cli`, `dict-builder` | |
| `quick-xml`, `sha2` | `dict-builder`만 | ADR-0012 |
| `cargo-ndk` | 빌드 환경 | |
| `com.unity.nuget.newtonsoft-json` | Unity `Scripts/Bridge` | |
| `com.unity.test-framework` (1.8.0) | Unity EditMode 테스트 | **메모(2026-12-04)**: Unity 기본 패키지. ADR-0007의 목록에는 없다. 사용자에게 "새 ADR 없이 의존성 목록에 메모만 남긴다"고 안내했고 이의가 없었다. 테스트 전용이다 |
| `com.unity.ugui` (2.6.0) | Unity `Scripts/UI`(화면, TextMeshPro) | **메모(2026-12-04)**: 위와 같다(Unity 기본 패키지, ADR 없이 메모) |

- 위 두 행은 **메모**다. ADR-0007(승인된 본문)은 고치지 않았다. 버전은 `unity/WordChainBattle/Packages/manifest.json`의 값이다.
  같은 파일의 `com.unity.modules.*`는 Unity 엔진의 내장 모듈이라 이 표에 적지 않는다.
- 이 메모는 "Unity 기본 패키지는 ADR 없이 넣어도 된다"는 일반 규칙이 아니다. 이 둘에 대한 기록이다. 다른 패키지를 더할 때는 `CLAUDE.md` §5대로 ADR을 쓴다.

> ⚠️ 확인 필요: 각 크레이트·패키지의 라이선스와 앱 크레딧 표기 의무는 도입 시점에 실제 메타데이터로 확인해 이 절에 적는다(ADR-0007). 아직 적지 않았다.

**글꼴 추가 시 할 일** [2026-12-04 — `kid-safety-reviewer` 검토에서 나옴]

글꼴 파일(Noto Sans KR)은 아직 저장소·앱에 없다. 근거 문서 없이 썼던 앱 크레딧의 글꼴 줄("글꼴: Noto Sans KR (SIL Open Font License 1.1)")은
**화면에서 뺐다**(2026-12-04, `unity-client` — `Scripts/Game/GameText.cs`의 `FontCredits`가 비어 있다). 글꼴 파일을 넣을 때 아래를 함께 한다. 추정으로 채우지 않는다.

1. 받은 **그 배포본에 들어 있는 `OFL.txt`** 를 글꼴 파일과 함께 둔다.
2. 그 `OFL.txt`의 **저작권 줄을 글자 그대로** 옮겨 루트 `THIRD_PARTY_NOTICES.md`에 글꼴 절을 더한다
   (받은 곳, 받은 날짜, 파일 이름, 라이선스 이름과 버전도 그 배포본에 적힌 대로). 루트 파일이므로 오케스트레이터가 고친다.
3. 비워 둔 앱 크레딧의 글꼴 줄(`GameText.FontCredits`)을 2번의 문구대로 되살린다(`unity-client`).
4. **OFL 전문을 앱에 싣는 방법을 정한다**(예: 크레딧 화면에서 전문 보기, 번들 파일로 넣고 크레딧에서 읽기). 정하면 이 절에 적는다.
5. 글꼴의 실제 크기를 §8.2의 예산 표에 적는다.

> ⚠️ 확인 필요: Noto Sans KR의 라이선스 이름·버전, 저작권자 표기, 전문을 함께 배포해야 하는지와 그 방식은 **배포본의 `OFL.txt`를 보고** 적는다.
> `CLAUDE.md` §5의 "Noto Sans KR(OFL)"도 그때 확인되는 사실이다. 이 문서는 그 조건을 단정하지 않는다.

**메모(2026-12-07)**: 위 문단은 2026-12-04에 쓴 것이다. 그 뒤 Noto Sans KR(Regular·Bold)과 Jua가 `OFL.txt`와 함께 `Assets/Fonts/`에 들어갔고
`THIRD_PARTY_NOTICES.md` §3·§4와 `GameText.FontCredits`(Noto)가 채워졌다(architect가 파일을 읽어 확인). 4번(OFL 전문을 앱에 싣는 방법)은 아직 열려 있다.

**원주체(꾸밈 글꼴)를 넣을 때** [제안 ADR-0038]: 위 1~5와 같은 절차를 따르되, 받은 묶음(`cts_6554_file03.zip`)에 **라이선스 문서가 없다.**
그래서 (가) 공식 라이선스 문서를 확보해 `Assets/Fonts/Wonju/`에 두는 것이 **배포용 APK의 출시 조건**이고, (나) 확보 전에는 `THIRD_PARTY_NOTICES.md`와
앱 크레딧에 글꼴 파일 이름표의 저작권·상표 줄만 글자 그대로 옮기고 라이선스 이름은 적지 않으며, (다) 확보 전에는 글꼴 파일과 거기서 만든 에셋을 커밋하지 않는다(권장).
자세한 것은 §9.7.

### 3.4 `wordchain-hangul`과 `wordchain-core`의 관계

`wordchain-hangul`은 이미 구현돼 있다(`core/crates/wordchain-hangul/src/`). core는 아래 공개 API만 쓴다.

| hangul API | core에서의 쓰임 |
|---|---|
| `normalize_word(input) -> Result<String, HangulError>` | `SubmitWord`의 입력 정규화 + 완성형 검사 |
| `normalize(input) -> String` | 금지어 목록 정규화(검사는 따로) |
| `validate_hangul_syllables(s)` | 금지어 항목이 완성형 한글인지 |
| `syllable_count(word)` | `TooShort` 판정 |
| `first_syllable(word)`, `last_syllable(word)` | 첫 글자 비교, 끝글자 추출 |
| `next_chars(last, DueumOptions) -> Vec<char>` | 허용 첫 글자 목록(이벤트의 `next_chars`) |
| `DueumOptions { forward, reverse }` | `RuleOptions`에서 만든다 |

**`RuleOptions`와 `DueumOptions`**: hangul은 `RuleOptions`를 모른다(의존 방향이 core → hangul이므로).
변환은 core 한 곳에서만 한다.

```rust
// wordchain-core
impl RuleOptions {
    /// 두음법칙 설정을 한글 크레이트의 옵션으로 바꾼다.
    pub fn dueum(&self) -> wordchain_hangul::DueumOptions {
        wordchain_hangul::DueumOptions::new(self.dueum_forward, self.dueum_reverse)
    }
}
```

두 타입의 기본값은 같다(정방향 ON / 역방향 OFF, ADR-0003). `RuleOptions`의 나머지 필드(한방단어, 종류 스위치)는 hangul과 무관하다.

**에러 대응**:

| 상황 | hangul의 결과 | core의 처리 |
|---|---|---|
| `SubmitWord`의 단어에 완성형 한글이 아닌 글자 | `normalize_word` → `Err(HangulError::NotHangulSyllable { ch, index })` | **`WordRejected(InvalidInput)`** (ADR-0006). `ch`·`index`는 이벤트에 싣지 않는다 |
| `normalize_word`가 그 밖의 에러(`HangulError`는 `#[non_exhaustive]`) | 장래에 추가될 변형 | `InvalidInput`으로 처리한다(입력을 받아들이지 않는 쪽이 안전하다) |
| 빈 입력·공백만 | `normalize_word` → `Ok("")`, `syllable_count` → `Ok(0)` | `WordRejected(TooShort)` |
| 정규화가 끝난 단어에서 `first_syllable`·`last_syllable`이 에러 | 길이 검사 뒤에는 일어나지 않아야 한다 | `EngineError::Internal`(패닉하지 않는다) |
| 금지어 항목이 완성형 한글이 아님 | `validate_hangul_syllables` → `Err` | 그 항목을 버린다(어떤 입력과도 같아질 수 없다) |

`dict-builder`도 표제어 키를 만들 때 같은 `wordchain-hangul` 정규화를 쓴다. **사전 DB의 `word` 값과
런타임의 정규화 결과가 같은 함수에서 나온다는 것**이 조회가 맞아떨어지는 전제다.

### 3.5 사전 DB 형식의 공유 [의견 — `dictionary-data` 소유]

앱 DB의 스키마와 비트 정의는 `docs/dictionary-data.md` §9.2와 `dict-builder`의 `flags` 모듈이 기준이다.
이 문서는 **trait 수준**(§5)까지만 정하고 열·비트·인덱스는 정하지 않는다.

architect의 의견(결정은 `dictionary-data`):

- 비트 상수와 스키마 버전을 `dict-builder`(쓰는 쪽)와 `wordchain-dict`(읽는 쪽)가 **한 곳의 정의**를 함께 쓰는 것이 좋다.
  앱에 들어가는 크레이트가 빌드 도구에 의존할 수는 없으므로, 정의를 `wordchain-dict`에 두고 `dict-builder`가 가져다 쓰는 방향을 권한다.
- `wordchain-dict`는 DB를 열 때 스키마 버전(`PRAGMA user_version` / `meta.schema_version`)이 자신이 아는 값인지 확인하고,
  다르면 열지 않는다(`ffi-contract.md`의 `dict_schema_mismatch`).

---

## 4. 도메인 모델 (`wordchain-core` 공개 타입)

`CLAUDE.md` §2.3의 초안에서 바뀐 점은 §4.5에 모았다.

### 4.1 설정

```rust
/// 플레이어 번호. 0 또는 1. 닉네임은 Unity만 안다(엔진은 받지 않는다).
pub struct PlayerId(u8);

pub enum BattleMode { Tank, ArmWrestling, TugOfWar, RobotBoxing }

/// 금지 카테고리 식별자(snake_case 문자열). 유효한 값은 사전(docs/categories.md)이 정한다.
pub struct CategoryId(String);

pub struct MatchConfig {
    pub battle_mode: BattleMode,              // 저장만 한다. 규칙에 영향 없음(P4)
    pub hits_to_win: u8,                      // 1..=9, 기본 3 (R2)
    pub banned_words: Vec<String>,            // 엔진이 정규화한다
    pub banned_categories: Vec<CategoryId>,   // **추가** 금지 카테고리. 기본 안전 프리셋은 엔진이 항상 더한다(P7)
    pub rules: RuleOptions,
    pub seed: u64,
}

pub struct RuleOptions {
    pub dueum_forward: bool,          // 기본 true  (ADR-0003)
    pub dueum_reverse: bool,          // 기본 false (ADR-0003)
    pub allow_dead_end_words: bool,   // 기본 true  (ADR-0005)
    pub allow_dialect: bool,          // 기본 true  (ADR-0010)
    pub allow_north_korean: bool,     // 기본 true  (ADR-0010)
    pub allow_archaic: bool,          // 기본 true  (ADR-0010)
    pub allow_opendict_only: bool,    // 기본 true  (ADR-0010)
}
```

코어 상수(설정이 아니다):

```rust
/// 턴 제한시간. 30초 고정, 설정 없음 (ADR-0061 — 20초였던 ADR-0013을 대체).
pub const TURN_TIME_MS: u32 = 30_000;
/// 남은 시간이 이 값 이하로 처음 내려갈 때 TimerWarning을 낸다. [제안]
pub const TIMER_WARNING_MS: u32 = 5_000;
/// 시작 단어가 가져야 하는 이을 단어 수의 최솟값. [확정 — 2026-12-04 사용자 승인, ADR-0018]
pub const START_WORD_MIN_CONTINUATIONS: u32 = 100;
/// 기본 안전 프리셋 5종의 카테고리 id (CLAUDE.md §6).
pub const SAFETY_PRESET: [&str; 5] = ["profanity", "sexual", "violence", "hate", "substance"];
```

- `START_WORD_MIN_CONTINUATIONS`는 **100으로 확정**됐다(이전 임시값 20). 실측(`docs/dictionary-data.md` §14.5)에서 초급+중급 후보
  6,036개 가운데 이을 단어가 100개 이상인 것이 5,624개(93%)다. 이 수는 ADR-0022 적용 전의 값이다(§5.5).
- `turn_time_ms` 설정 필드는 **없다**. Unity가 다른 값을 보낼 길을 없애 ADR-0013을 코드로 보장한다.
- `players` 필드는 **없다**. 플레이어는 항상 0과 1이고, 닉네임은 엔진으로 넘어오지 않는다(P6).
- `SAFETY_PRESET`의 id 문자열은 사전의 카테고리 이름과 같아야 한다(현재 `dict-builder`의 `flags::CATEGORIES`와 일치).
  `docs/categories.md`가 쓰이면 그 문서가 기준이다.

> **2026-12-07 메모(ADR-0045·0049·0050 — 승인)**: 위 타입의 모양은 바뀌지 않는다. 쓰임이 바뀐다.
> - `RuleOptions.allow_dead_end_words`: **앱은 늘 `true`를 보낸다**(코어의 기본값과 같다. 한방단어는 라운드의 첫 수에서만 막힌다 — ADR-0057이 ADR-0049의 "늘 `false`"를 대체. 설정 스위치는 여전히 없다). CLI·시험은 `false`도 쓸 수 있다.
> - `banned_categories`: 앱은 기본으로 `metal`(금속 이름 — 선택 카테고리, ADR-0058)을 넣어 보낸다. 엔진은 `metal`을 스스로 금지하지 않는다(P7의 안전 프리셋 5종은 그대로).
> - `BattleMode`: Android 클라이언트는 `Tank`만 보낸다(풍선 대결 하나).
> - AI 자리(`ai_players`)는 `MatchConfig`가 아니라 `wordchain-ai`의 설정에 실린다(§12.11.2 — 계약 초안 `ffi-contract.md` §14, 승인 전).
> - §4.2의 `IgnoreReason`에 `AiControlled`가 더해진다(ABI 3 — 계약 초안, 승인 전). core는 AI를 모르므로 이 값은 운전기(`wordchain-ai`)가 만든다.

### 4.2 명령과 이벤트

```rust
pub enum Command {
    StartMatch { config: MatchConfig },
    SubmitWord { player: PlayerId, word: String },
    GiveUpTurn { player: PlayerId },          // '모르겠어요' — 턴 포기 (ADR-0008)
    Tick { elapsed_ms: u32 },
    Forfeit { player: PlayerId },             // "그만하기" — 대결 전체 기권 (ADR-0008)
}

pub enum Event {
    MatchStarted  { first_player: PlayerId, start_word: String, next_chars: Vec<char>, hits_to_win: u8 },
    WordAccepted  { player: PlayerId, word: String, next_chars: Vec<char>, next_player: PlayerId },
    WordRejected  { player: PlayerId, reason: RejectReason, word: Option<String> },
    TimerWarning  { player: PlayerId, remaining_ms: u32 },
    AttackHit     { attacker: PlayerId, defender: PlayerId, hits: [u8; 2], cause: HitCause },
    RoundReset    { round: u32, first_player: PlayerId, start_word: String, next_chars: Vec<char> },
    MatchEnded    { winner: Option<PlayerId>, reason: MatchEndReason, hits: [u8; 2] },
    CommandIgnored { player: PlayerId, reason: IgnoreReason },
}

/// 판정 순서대로(먼저 걸린 것 하나만) — ADR-0006, ADR-0016, ADR-0025
pub enum RejectReason {
    InvalidInput, TooShort, WrongStartChar, AlreadyUsed, BannedWord,
    NotInDictionary, NotNoun, ExcludedWordKind, BannedCategory, DeadEndWord,
    DeadEndOnFirstMove,   // 한방단어 허용 설정에서 라운드의 첫 수로 낸 한방단어 (ADR-0025). JSON: "dead_end_on_first_move"
}

pub enum HitCause { Timeout, GaveUp }
pub enum MatchEndReason { HitsReached, Forfeit, NoStartWord }
pub enum IgnoreReason { NotYourTurn, NoMatchInProgress }
```

필드의 뜻과 JSON 모양은 `docs/ffi-contract.md` §4·§5에 있다.

### 4.3 엔진

```rust
pub struct GameState { /* 비공개 */ }

impl GameState {
    /// 대결이 없는 상태로 만든다.
    pub fn new() -> Self;

    /// 명령 하나를 적용하고 이벤트를 돌려준다.
    /// `Err`이면 상태는 호출 전과 같다(원자성).
    pub fn apply(&mut self, dict: &dyn WordLookup, command: Command) -> Result<Vec<Event>, EngineError>;

    /// 지금 흐르고 있는 턴 타이머. 대결 중이 아니면 `None`.
    pub fn turn_timer(&self) -> Option<TurnTimer>;
}

pub struct TurnTimer { pub player: PlayerId, pub remaining_ms: u32, pub limit_ms: u32 }

#[derive(thiserror::Error)]
pub enum EngineError {
    InvalidConfig(/* 어느 필드가 왜 */),   // hits_to_win 범위, 모르는 카테고리 id
    NoStartWord,                          // StartMatch에서 시작 단어 후보가 없음 (ADR-0018)
    Dictionary(LookupError),              // 사전 조회 실패
    Internal,                             // 있어서는 안 되는 상태(패닉 대신)
}
```

- 사전은 `apply`의 인자로 받는다. `GameState`가 사전을 소유하지 않으므로 제네릭이 번지지 않고,
  FFI 핸들이 `{ 사전, GameState }`를 함께 가진다.
- **원자성**: `apply`는 사전 조회를 모두 끝낸 뒤에 상태를 바꾼다. 사전 오류가 나면 상태가 그대로다.
- `turn_timer()`는 읽기 전용 조회다. Unity가 남은 시간을 표시하는 데 쓴다(§6.4, `ffi-contract.md` §3).
- **모르는 카테고리 id의 처리** [제안]: `resolve_categories(config.banned_categories)`가 `LookupError::UnknownCategory`를 내면
  core가 `EngineError::InvalidConfig`로 바꾼다. `resolve_categories(SAFETY_PRESET)`가 같은 오류를 내면 사전과 라이브러리가
  맞지 않는 것이므로 `EngineError::Dictionary`로 올리고 대결을 시작하지 않는다(안전 필터 없이 시작하지 않는다).
  FFI는 `EngineError`의 변형만 보고 `code`를 정한다(`ffi-contract.md` §6.2).
- `hits_to_win`의 1~9 검사는 core가 한다(`InvalidConfig`). `u8`에 들어가지 않는 값은 읽는 단계에서 걸린다.
- `EngineError::Internal`을 받은 FFI는 그 엔진을 더 쓰지 않는다(`ffi-contract.md` §6.3).

### 4.4 직렬화

`Command`·`Event`와 그 안의 타입에 `serde`의 `Serialize`/`Deserialize`를 core에서 derive한다.
태그 방식과 이름 규칙은 `docs/ffi-contract.md` §2가 정한다. core의 테스트가 계약 문서의 JSON 예시를 그대로 읽고 쓴다.

| 대안 | 평가 |
|---|---|
| **core 타입에 derive (채택)** | 타입이 한 벌이다. `cli`도 같은 JSON으로 명령 기록을 남길 수 있다. core가 `serde`에 의존한다(ADR-0007에서 허용) |
| ffi에 전송용 타입을 따로 둠 | core가 직렬화를 모른다. 타입이 두 벌이 되고 변환 코드가 FFI를 두껍게 만든다(P5) |

### 4.5 `CLAUDE.md` §2.3 초안에서 바뀐 점 (오케스트레이터가 반영)

| 초안 | 이 문서 | 이유 |
|---|---|---|
| `MatchConfig.players` | 없앰 | 플레이어는 0·1 고정, 닉네임은 엔진 밖(P6) |
| `turn_time_ms`(주석) | 없앰, 상수 `TURN_TIME_MS`(30_000) | ADR-0013 → ADR-0061 |
| `StartMatch(MatchConfig)` | `StartMatch { config }` | JSON에서 설정이 `config` 아래에 모인다 |
| `next_char: Vec<char>` | `next_chars` | 목록이므로 복수형. hangul의 `next_chars`와 같은 이름 |
| `MatchStarted { first_player, start_word }` | `next_chars`, `hits_to_win` 추가 | ADR-0008 계약 메모 3 |
| `WordAccepted` | `next_player` 추가 | Unity가 턴을 계산하지 않게(P1) |
| `WordRejected { player, word, reason }` | `word: Option<String>` | ADR-0006·0014·0016, ADR-0020 — 사전에 있고 금지에 걸리지 않는 표기만 싣는다 |
| `AttackHit` | `cause` 추가 | ADR-0008 계약 메모 1 |
| `RoundReset { start_word }` | `round`, `first_player`, `next_chars` 추가 | ADR-0008 계약 메모 3 |
| `MatchEnded { winner }` | `winner: Option`, `reason`, `hits` 추가 | ADR-0008 계약 메모 2, ADR-0018(후보 없음) |
| (없음) | `CommandIgnored` | 자기 턴이 아닌 명령·대결 밖 명령 |
| `RejectReason` 9종 | 10종(`ExcludedWordKind`) → 11종(`DeadEndOnFirstMove`) | ADR-0016, ADR-0025 |

---

## 5. 사전 접근 (`WordLookup`)

### 5.1 trait

```rust
/// core가 사전에 묻는 모든 것. 구현은 wordchain-dict(SQLite)와 테스트용 가짜 사전.
pub trait WordLookup {
    /// 카테고리 id들을 사전의 카테고리 집합으로 바꾼다. 모르는 id가 있으면 에러.
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError>;

    /// 정규화된 표기 하나를 찾는다. 사전 DB에 없으면 `Ok(None)`.
    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError>;

    /// `filter.allows(info)`가 참인 단어의 수를 첫 글자별로 센다(0인 글자는 생략 가능).
    /// 금지어·이미 쓴 단어는 고려하지 않는다. 대결 시작 때 한 번 부른다.
    fn count_allowed_by_first_char(&self, filter: &WordFilter) -> Result<Vec<(char, u32)>, LookupError>;

    /// 난이도 등급이 `max` 이하(더 쉬움)인 단어 전부를 **표기의 코드포인트 오름차순**으로 돌려준다.
    /// 필터를 적용하지 않는다(판정은 core가 한다). 대결 시작 때 한 번 부른다.
    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError>;

    /// 첫 글자가 `first`인 단어를 **표기의 코드포인트 오름차순**으로 늘어놓았을 때,
    /// `offset`번째(0부터)부터 최대 `limit`개를 돌려준다. 남은 것이 `limit`보다 적으면 있는 만큼, 없으면 빈 Vec.
    /// 필터를 적용하지 않는다(판정은 core가 한다). 시작 단어를 고를 때만 부른다(§5.5의 6). [확정 ADR-0025]
    fn words_starting_with(&self, first: char, offset: u32, limit: u32)
        -> Result<Vec<(String, WordInfo)>, LookupError>;
}

#[derive(thiserror::Error)]
pub enum LookupError {
    UnknownCategory(String),
    Backend(/* 메시지 */),      // DB 읽기 실패 등. core는 내용을 해석하지 않는다
}
```

- 모든 메서드는 `&self`이고 순수 조회다. 같은 DB·같은 인자면 같은 결과를 **같은 순서**로 돌려줘야 한다(§7).
- trait은 객체 안전하다(`&dyn WordLookup`).

### 5.2 `WordInfo`와 필터

core는 DB의 비트를 모른다. `wordchain-dict`가 비트를 아래 타입으로 바꿔 준다.

```rust
pub struct WordInfo {
    pub nouns: NounKinds,              // 품사·지명 여부
    pub usage: UsageKinds,             // 어휘 구분
    pub sources: Sources,              // 출처
    pub categories: CategorySet,       // 카테고리(허용 목록·원어 구분 규칙 적용 뒤 — ADR-0022)
    pub difficulty: Option<Difficulty>,
    /// 허용 목록(allowlist)과 기초사전 원어 구분 규칙(ADR-0022의 B안)으로 풀리기 **전에도**
    /// 안전 프리셋 5종에 걸리지 않았는가. 둘 중 하나로라도 풀린 표기는 거짓이다.
    /// 거짓이면 아이가 내는 것은 되지만 앱이 먼저 띄우지는 않는다(시작 단어, 나중의 AI 단어) — §5.5.
    /// 이름은 그대로 두고 뜻만 넓혔다. [확정 — `ffi-contract.md` §13의 14, ADR-0022]
    pub safe_without_allowlist: bool,
}

/// 이 표기에 어떤 **명사 뜻**이 있는가 (ADR-0010, ADR-0019)
pub struct NounKinds {
    pub common: bool,        // 일반 명사 뜻(명사가 들어간 복합 품사 포함). 의존 명사는 포함하지 않는다
    pub place: bool,         // 지명 뜻
    pub other_proper: bool,  // 지명이 아닌 고유명사 뜻(인명·책명 등)
}

/// **낼 수 있는 명사 뜻**(common·place)의 어휘 구분. 한 표기에 여러 개가 참일 수 있다
pub struct UsageKinds {
    pub general: bool,        // 표준·기초의 일반어
    pub dialect: bool,
    pub north_korean: bool,
    pub archaic: bool,
    pub opendict_only: bool,  // 우리말샘에만 있는 일반어
}

pub struct Sources { pub stdict: bool, pub opendict: bool, pub krdict: bool }

pub enum Difficulty { Beginner = 1, Intermediate = 2, Advanced = 3 }   // 기초사전 초급/중급/고급

/// 사전이 해석한 카테고리 집합. 비트 배치는 사전 DB 형식의 것이고 core는 합집합·교집합 검사만 한다
#[derive(Clone, Copy, Default)]
pub struct CategorySet(u32);
impl CategorySet {
    pub fn from_bits(bits: u32) -> Self;
    pub fn bits(self) -> u32;
    pub fn union(self, other: Self) -> Self;
    pub fn intersects(self, other: Self) -> bool;
}

/// 대결 시작 때 고정되는 허용 조건
pub struct WordFilter {
    pub allow_dialect: bool,
    pub allow_north_korean: bool,
    pub allow_archaic: bool,
    pub allow_opendict_only: bool,
    pub banned_categories: CategorySet,   // 기본 안전 프리셋 ∪ 설정에서 추가한 카테고리
}
```

오케스트레이터가 요청한 다섯 가지 필터가 어디에 쓰이는지:

| 필터 | 타입 | 쓰이는 곳 |
|---|---|---|
| 품사 | `NounKinds`(명사 뜻이 있는가) | `NotNoun`, 허용 판정 |
| 지명 여부 | `NounKinds.place` / `other_proper` | `ExcludedWordKind`, 허용 판정 |
| 어휘 구분 | `UsageKinds` × 종류 스위치 4개 | `ExcludedWordKind`, 허용 판정 |
| 카테고리 | `CategorySet` | `BannedCategory`, 허용 판정, 시작 단어 |
| 출처 비트 | `Sources` | 시작 단어 후보(기초사전에 실린 단어), 크레딧·리포트. 허용 판정에는 쓰지 않는다("우리말샘 전용"은 어휘 구분으로 표현된다) |

### 5.3 허용 판정 — 규범이 되는 식 [제안]

아래 함수들이 "허용 단어"의 유일한 정의다. core에 순수 함수로 두고, 단어 판정·한방단어·시작 단어가 모두 이것을 쓴다.

```rust
impl WordInfo {
    /// 명사 뜻이 하나라도 있는가. 거짓이면 NotNoun.
    pub fn has_noun(&self) -> bool { self.nouns.common || self.nouns.place || self.nouns.other_proper }
}

impl WordFilter {
    /// 이번 대결에서 낼 수 있는 명사 뜻이 있는가. 거짓이면(명사 뜻은 있는데) ExcludedWordKind.
    pub fn kind_allowed(&self, info: &WordInfo) -> bool {
        let playable = info.nouns.common || info.nouns.place;
        let u = &info.usage;
        let enabled = u.general
            || (self.allow_dialect && u.dialect)
            || (self.allow_north_korean && u.north_korean)
            || (self.allow_archaic && u.archaic)
            || (self.allow_opendict_only && u.opendict_only);
        playable && enabled
    }

    /// 금지 카테고리에 걸리는가. 참이면 BannedCategory.
    pub fn category_banned(&self, info: &WordInfo) -> bool {
        info.categories.intersects(self.banned_categories)
    }

    /// 허용 단어인가(금지어·이미 쓴 단어는 따로 본다).
    pub fn allows(&self, info: &WordInfo) -> bool {
        self.kind_allowed(info) && !self.category_banned(info)
    }
}
```

- `count_allowed_by_first_char(filter)`의 결과는 "DB의 모든 행 가운데 `filter.allows(info)`가 참인 행을 첫 글자로 묶어 센 것"과
  **같아야 한다.** `wordchain-dict`가 이를 SQL 조건으로 구현하든, 행을 읽으며 이 함수를 부르든 자유다.
  SQL로 구현한다면 두 표현이 어긋나지 않는지 확인하는 테스트를 `wordchain-dict`에 둔다(픽스처 DB의 모든 행에 대해
  `lookup` + `allows`로 센 값 = 집계 질의 결과, 종류 스위치 조합 여러 개).
- **알려진 근사**: 정보가 뜻 단위가 아니라 표기 단위다(`docs/dictionary-data.md` §5의 주의). 예를 들어 한 표기에
  "방언인 지명 뜻"과 "일반어인 일반 명사 뜻"이 함께 있으면, 어느 뜻이 어느 구분인지는 구분되지 않는다.
  결과는 "허용"으로 같으므로 판정에는 영향이 없다. `UsageKinds`를 **낼 수 있는 명사 뜻만으로** 계산하는 것이 전제다
  (인명 뜻의 "일반어"가 섞이면 방언을 꺼도 방언 단어가 허용된다). 현재 `dict-builder`는 이렇게 계산하고 있다.

### 5.4 대결 시작 때 만드는 "첫 글자 → 허용 단어 수" 표

한방단어 판정(ADR-0005)과 시작 단어의 "이을 단어 수"(ADR-0018)에 쓴다.

만드는 절차(`StartMatch` 안에서):

1. `banned = resolve_categories(SAFETY_PRESET) ∪ resolve_categories(config.banned_categories)`로 `WordFilter`를 만든다.
2. `counts = count_allowed_by_first_char(&filter)`를 정렬된 맵(`BTreeMap<char, u32>`)에 넣는다.
3. 금지어를 정규화하고 중복을 없앤 뒤, 각 금지어를 `lookup`해서 `filter.allows(info)`가 참이면 그 첫 글자의 수를 1 줄인다
   (금지어는 허용 단어가 아니다 — ADR-0005).
4. 표는 대결이 끝날 때까지 바뀌지 않는다. **이미 쓴 단어는 빼지 않는다**(ADR-0005).

쓰는 법:

```
이을 단어 수(w) = Σ counts[c]   (c ∈ next_chars(last_syllable(w), rules.dueum()))
한방단어(w)     = 이을 단어 수(w) == 0
```

- `next_chars`의 글자들은 서로 다르므로 합에 중복이 없다.
- 단어 자신이 자기 끝글자로 시작하면(끝글자와 첫 글자가 같은 단어) 자신도 수에 들어간다. "이미 쓴 단어는 빼지 않는다"와 같은 이유로 그대로 둔다.

비용과 대책 [추천안 — `ffi-bridge` 검토 M2]:

- 지금 아는 것(개발 PC 실측, `docs/dictionary-data.md` §9.2·§14.4): 앱 DB는 551,092행(낼 수 있는 명사 420,276행).
  인덱스 `idx_words_first`는 `(first_char, usage_flags, categories, pos_flags)`로, 승인안에 `pos_flags`가 더해졌다.
  다만 생성 열이 든 인덱스라 덮개 인덱스로 쓰이지 않아 행을 기본키 쪽에서 다시 읽는다. 자주 쓰는 첫 글자 하나를 세는 데 9~12ms다.
  첫 글자가 2천 종이 넘으므로 대결 시작 때 전부 세면 `StartMatch`가 메인 스레드를 눈에 띄게 멈출 수 있다.
- **추천안 (가): 첫 글자 요약 표를 빌드 때 만든다.** `dict-builder`가
  `(first_char, pos_flags, usage_flags, categories) → 행 수` 요약 표를 앱 DB에 넣는다.
  `count_allowed_by_first_char`는 그 표의 행마다 `WordInfo` 조각을 만들어 `filter.allows`로 거르고 첫 글자별로 더한다.
  **trait과 §5.3의 식은 바뀌지 않는다.** 표의 이름·열·스키마 버전은 `dictionary-data`가 정한다(§5.6의 D9).
  **승인됨**(2026-12-04, `ffi-contract.md` §13의 8). 인덱스에 `pos_flags`를 더한 것도 승인됐다(ADR-0022).
- 대안 (나): 비동기 호출(`StartMatchAsync`). 사전을 고치지 않지만 C# 인터페이스에 비동기 메서드가 생긴다.
  스레드 계약(`ffi-contract.md` §8.1)이 이를 허용하므로 **나중에 더해도 ABI는 바뀌지 않는다.**
- 목표 [제안]: 실기기에서 `StartMatch` 100ms 이하면 동기 호출을 유지한다(`ffi-contract.md` §8.2).
- **구현 결과**(2026-12-04, 개발 PC): 요약 표는 36,707행·약 0.5 MiB다(`docs/dictionary-data.md` §14.2).
  `StartMatch` 준비는 268ms에서 **약 12ms**가 됐다(`ffi-contract.md` §8.2). 요약 표는 사전을 열 때 한 번 읽어 둔다.
- **인덱스 `idx_words_first`는 뺐다** [확정 ADR-0026 — 측정에서 느려진 항목이 없었다. 앱 DB 27.5MB → 14.3MB, 스키마 버전 3].
  이 절 위쪽의 인덱스 설명과 "9~12ms"는 v2 때의 기록이다. 아래는 결정 때의 문장이다.
- (기록) 인덱스 `idx_words_first`는 측정해서 나빠지지 않으면 뺀다 [사용자 결정 2026-12-04 — §5.6의 D17].
  개수는 요약 표로 세므로 이 인덱스가 하던 일의 대부분이 없어졌고, 인덱스는 앱 DB의 절반쯤(약 13.2MB — `docs/dictionary-data.md` §13의 D10·§14.2)이다.
  빼면 앱 DB와 APK가 그만큼 줄고(ADR-0015·0017의 용량 목표에 여유), 사전 스키마 버전(`user_version`, 지금 2)이 오를 수 있다.
  ABI 버전과는 무관하다. trait과 §5.3의 식은 바뀌지 않는다.

> ⚠️ 확인 필요: Android 실기기에서 `StartMatch`가 걸리는 시간은 아직 재지 않았다. `idx_words_first`를 뺀 뒤의 개발 PC 측정값은
> `docs/dictionary-data.md` §14.4와 ADR-0026에 있다(`StartMatch` 전체 약 17.6~20ms).

### 5.5 시작 단어 후보 [확정 ADR-0018, 절차는 제안]

`StartMatch` 안에서 §5.4의 표를 만든 다음:

1. `graded = graded_words(Difficulty::Intermediate)` — 초급·중급 등급이 있는 단어, 표기 순.
2. 다음을 모두 만족하는 것만 남긴다.
   - `info.sources.krdict && info.nouns.common && info.usage.general` (기초사전에 실린 일반어 일반 명사)
   - `filter.allows(info)` (안전 프리셋과 추가 금지 카테고리 — `filter.banned_categories`에 안전 프리셋이 항상 들어 있다)
   - `info.safe_without_allowlist` — 허용 목록으로 구제된 단어와 **기초사전 원어 구분 규칙(B안)으로 풀린 단어**는 후보에서 뺀다
     [확정 — `ffi-contract.md` §13의 14, ADR-0022. `kid-safety-reviewer` 검토 #6].
     아이가 치는 말과 앱이 먼저 화면에 띄우는 말은 기준이 다르다. 나중에 AI 상대의 단어 풀에도 같은 조건을 쓴다.
     가벼운 놀림말 10개(입력만 허용 — ADR-0022)도 허용 목록에 오르므로 이 조건으로 빠진다
   - 금지어가 아니다
3. 이을 단어 수로 두 단계의 목록을 만든다(둘 다 표기 순 유지).
   - `pool`: 이을 단어 수 ≥ `START_WORD_MIN_CONTINUATIONS`
   - `fallback`: 이을 단어 수 ≥ 1 (한방단어만 제외)
4. 라운드마다(첫 라운드 포함): `pool`에서 사용 단어 목록에 있는 것을 뺀 목록이 비어 있지 않으면 거기서,
   비어 있으면 `fallback`에서 같은 방식으로 고른다. 둘 다 비면 "시작 단어 없음"이다.
   - 대결 시작 때: `EngineError::NoStartWord`, 상태 불변.
   - 라운드 리셋 때: `MatchEnded { winner: None, reason: NoStartWord }`.
5. 고르는 방법은 §7.2의 난수 규칙을 따른다.
6. **시작 단어에는 한방단어가 아닌 이을 단어가 1개 이상 있어야 한다** [확정 ADR-0025 — 사용자 결정 2026-12-04].
   선공은 첫 수로 한방단어를 낼 수 없으므로(§6.3), 이 조건이 없으면 낼 수 있는 첫 수가 없는 라운드가 생길 수 있다.
   3번의 두 목록(`pool`: 이을 단어 수 ≥ 100, `fallback`: ≥ 1)은 **그대로**이고, 이 조건은 어느 목록에서 뽑든 **똑같이** 붙는다.

   ```
   첫 수가 있다(s) = ∃ v : first_syllable(v) ∈ next_chars(last_syllable(s), rules.dueum())
                          ∧ filter.allows(info(v)) ∧ v ∉ 금지어 ∧ 이을 단어 수(v) ≥ 1
   ```

   - 이미 쓴 단어는 빼지 않는다(§5.4와 같은 기준). 이 값은 `s`의 **끝글자와 대결 설정에만** 달려 있다. 그래서 끝글자별로 한 번만 확인하고
     대결이 끝날 때까지 기억한다(`BTreeMap<char, bool>`).
   - **확인하는 때: 뽑은 뒤**(대결 시작 때 모든 후보를 미리 확인하지 않는다). 4번에서 `s`를 뽑으면:
     1. `s`의 끝글자에 기억된 값이 있으면 그것을 쓴다.
     2. 없으면 `next_chars`의 글자를 **목록 순서대로**(끝글자 → 정방향 → 역방향) 하나씩, `words_starting_with(c, offset, limit)`를
        `offset = 0`부터 `limit`씩 늘려 가며 부른다. 돌려받은 행을 순서대로 보다가 위 식의 `v`를 **처음 찾으면 멈추고 참**이다.
        빈 Vec을 받으면 다음 글자로 간다. 모든 글자가 끝나면 거짓이다. `limit`은 코어 상수다(권장 64 — 값은 `rust-core`가 정한다).
     3. 참이면 `s`가 시작 단어다.
     4. 거짓이면 **같은 끝글자의 후보를 `pool`과 `fallback` 모두의 뽑기 대상에서 거른 뒤**(이번 대결 동안) 4번을 다시 한다(§7.2).
        목록에서 실제로 지우든 뽑을 때 거르든 결과는 같다 — 정해진 것은 "뽑기 대상의 순서와 개수"다.
   - `v`의 끝글자는 `wordchain-hangul`로 구하고, `이을 단어 수(v)`는 §5.4의 표로 구한다. 이 확인에서 사전 조회는 `words_starting_with`뿐이다.
   - **원자성**: 이 조회는 `StartMatch`와 턴 실패(라운드 리셋) 처리 안에서 일어난다. 조회를 모두 끝낸 뒤에 대결 상태를 바꾼다(§4.3).
     조회가 실패하면 `apply`는 `Err`이고 대결 상태는 그대로다(난수기의 위치 포함). 끝글자별 기억은 설정에서 계산되는 값이라 남아도 결과가 같다.
   - 비용: 글자 하나의 목록 **전체**를 읽어도 약 1.3ms다(개발 PC, v3 DB — `docs/dictionary-data.md` §14.4). 대부분 첫 쪽에서 멈춘다.

   | 대안 | 평가 |
   |---|---|
   | **뽑은 뒤 확인 (채택)** | 사전 스키마가 그대로다. 라운드마다 글자 1~3개만 읽는다. 다시 뽑을 때 난수를 한 번 더 쓴다 |
   | 대결 시작 때 모든 후보의 끝글자를 확인 | 다시 뽑기가 없다. 끝글자 수백 개를 읽어 `StartMatch`가 느려진다(실기기 값을 모른다) |
   | 요약 표에 `last_char`를 더함 | 조회가 필요 없다. 요약 표가 커지고 사전 스키마 버전이 오른다 |

   > ⚠️ 확인 필요: 이 조건으로 빠지는 후보 수, 실제 사전의 한방단어 수는 재지 않았다(`dictionary-data`). 실기기의 조회 시간도 재지 않았다.

후보 목록은 수천 개의 짧은 문자열이다. 대결이 끝나면 버린다.

실측(`docs/dictionary-data.md` §14.5, 두음법칙 기본값, 어휘 구분 네 종류 모두 허용 기준): 조건을 만족하는 초급+중급 후보는
**6,036개**이고, 이을 단어가 100개 이상인 것은 **5,624개**, 10개 이상은 5,943개다. 이 수는 허용 목록이 비어 있고 B안이 없던 때의 값이다.
ADR-0022로 풀리는 단어는 `safe_without_allowlist`가 거짓이라 **후보 수는 늘지 않는다**(이을 단어 수는 늘 수 있다).
종류 스위치를 끄면 이을 단어 수가 줄어든다(그 경우의 수는 재지 않았다).

> ⚠️ 확인 필요: ADR-0022(허용 목록 316 + 놀림말 10, B안, `D-MIL-01`의 `all` 모드)를 적용한 뒤의 후보 수와 이을 단어 수 분포는 다시 재야 한다(`dictionary-data`).

### 5.6 `wordchain-dict`와 `dict-builder`에 대한 요구 사항 [의견 — `dictionary-data`에 전달]

| # | 요구 | 이유 |
|---|---|---|
| D1 | `word` 키는 `wordchain_hangul::normalize_word`의 결과와 같은 형태 | 런타임 조회가 맞아야 한다 |
| D2 | 품사 비트 → `NounKinds`: 일반 명사·복합 품사 명사 → `common`, 지명 → `place`, 그 밖의 고유명사 → `other_proper`. 의존 명사 뜻과 비명사 뜻은 어느 것도 켜지 않는다 | ADR-0019, ADR-0016 |
| D3 | `UsageKinds`는 낼 수 있는 명사 뜻만으로 계산 | §5.3의 전제 |
| D4 | 카테고리 id ↔ 비트 대응을 `wordchain-dict`가 가진다. 안전 프리셋 5종의 id는 `SAFETY_PRESET`과 같다 | P7 |
| D5 | `graded_words`와 `count_allowed_by_first_char`의 결과 순서가 실행마다 같다 | §7 |
| D6 | DB는 읽기 전용으로 연다. 앱은 DB에 쓰지 않는다. 구현: `immutable=1` URI + 읽기 전용 + `NO_MUTEX` + `query_only`. **열려 있는 동안 파일을 바꾸거나 지우지 않는 것이 호출자의 의무다**(`ffi-contract.md` §9.4) | 복사본 보존, 결정론. 잠금·변경 감지를 하지 않아 조회가 빨라진다 |
| D7 | 스키마 버전이 다르면 열기를 거부한다 | §3.5 |
| D8 | 캐시 크기·mmap 설정값은 Android 실기기에서 정한다 | `docs/dictionary-data.md` §6.5 |
| D9 | `dict-builder`가 첫 글자 요약 표 `(first_char, pos_flags, usage_flags, categories) → 행 수`를 앱 DB에 넣고, `count_allowed_by_first_char`가 그 표만 읽는다. 결과는 §5.3의 식으로 전체 행을 센 것과 같아야 한다(테스트) | §5.4 추천안 (가) |
| D10 | 앱 DB를 WAL 형식으로 만들지 않는다(롤백 저널). 테스트로 고정한다 | 읽기 전용으로 열 때 보조 파일이 없어야 한다(`ffi-contract.md` §9.4) |
| D11 | 열 때 `application_id`("WCDB"), `user_version`(지금 3 — ADR-0026), 필요한 표 3개(`words`, `first_char_summary`, `meta`), `meta.flags`의 안전 프리셋 5종을 확인하고, 오류를 §5.7의 두 가지로 구분한다 | `dict_open_failed` / `dict_schema_mismatch`. 안전 필터를 걸 수 없는 사전으로는 엔진을 만들지 않는다 |
| D12 | 가장 긴 표제어의 음절 수를 빌드 리포트에 낸다 | Unity 입력창의 글자 수 상한(`ffi-contract.md` §1.5) |
| D13 | 허용 목록과 원어 구분 규칙(B안) 적용 **전**의 안전 비트가 0이었는지를 행마다 남기고 `WordInfo.safe_without_allowlist`로 돌려준다 | §5.5 — 시작 단어·AI 단어 풀 (ADR-0022) |
| D14 | `docs/dictionary-data.md` §9.2의 "런타임 기본 설정(방언·북한어·옛말·우리말샘 전용 OFF)" 문구 확인 | 화면 기본값은 네 종류 모두 허용이다(`CLAUDE.md` §1.1, ADR-0010) |
| D15 | 기초사전 원어 구분 규칙(B안)을 `dict-builder`에 넣는다. 원어 정보가 없거나 같으면 합집합 유지. 해제한 비트는 검토 표에 남기고, 풀린 표기 목록을 빌드 리포트에 낸다 | ADR-0022 — `kid-safety-reviewer`가 목록을 검토하고 문제 단어는 denylist로 막는다 |
| D16 | 허용 목록에 (a) 316개와 놀림말 10개, 금지 목록에 놓친 비속어를 올린다. `D-MIL-01`을 `all` 모드로 바꾼다 | ADR-0022 |
| D17 | 인덱스 `idx_words_first`를 뺀 앱 DB를 만들어 재고, **나빠지지 않으면 뺀다.** 재는 것: 단어 조회, 사전 열기, `StartMatch` 준비, `graded_words`, 앱 DB 크기. 결과와 판단을 `docs/dictionary-data.md`에 적는다. 뺄 때 스키마 버전을 올릴지는 `dictionary-data`가 정하고, 올리면 `SUPPORTED_SCHEMA_VERSION`과 `ffi-contract.md` §9.4의 숫자를 함께 고친다 | 사용자 결정 2026-12-04(`docs/dictionary-data.md` §13의 D10에 해당). 개수는 요약 표(D9)로 세므로 쓸 곳이 줄었고, 인덱스가 앱 DB의 절반쯤이다 |

D17의 "나빠지지 않는다" [제안 — 사용자 결정에는 숫자가 없었다]: 위 네 가지 시간이 개발 PC에서 인덱스가 있을 때의 값보다
눈에 띄게 느려지지 않고(`ffi-contract.md` §8.2의 실측이 기준), `StartMatch`가 목표 100ms 안에 있는 것. 판단이 애매하면 숫자를 사용자에게 보인다.

D 항목의 상태(2026-12-04 사용자 결정 반영):

| 항목 | 상태 |
|---|---|
| D9 (첫 글자 요약 표) | **결정 끝** — 추천안 (가) 승인(`ffi-contract.md` §13의 8). 구현과 실기기 시간 측정이 남았다 |
| D13 (`safe_without_allowlist`) | **결정 끝** — 승인(§13의 14), 뜻을 B안 해제까지 넓힘(ADR-0022). 구현이 남았다 |
| 인덱스 `idx_words_first`의 `pos_flags` 추가(§5.4) | 구현된 대로 승인됐었다(ADR-0022). **그 뒤 결정(2026-12-04): 측정해서 나빠지지 않으면 인덱스 자체를 뺀다** — D17. **인덱스를 뺐다(ADR-0026)** — 이 행의 승인 내용은 대체됐다 |
| D17 (`idx_words_first` 제거) | **닫힘** — 측정에서 느려진 항목이 없어 뺐다. 스키마 버전 3, `wordchain-dict`는 3만 연다(ADR-0026, `docs/dictionary-data.md` §14.4) |
| 참조어 상속을 순수 변이형 연쇄로 축소 | **결정 끝** — 구현된 대로 승인(ADR-0022). 표본 검토는 ④ 검증에서 한다 |
| 선택 카테고리 3종의 기본값(D4 관련) | **결정 끝** — 기본 허용, 군사는 `all` 모드(ADR-0022) |
| D15, D16 | 새 요구(ADR-0022). 구현이 남았다 |
| D1~D8, D10~D12, D14 | 요구 그대로. 사용자 결정이 필요한 것은 없다(구현·확인 항목) |

### 5.7 사전 열기 (`wordchain-dict`) [제안 — `ffi-bridge` 검토 M9]

```rust
// wordchain-dict
pub struct SqliteDictionary { /* 비공개 */ }

impl SqliteDictionary {
    /// 앱 DB 파일을 읽기 전용으로 연다. 파일에 쓰지 않고 보조 파일도 만들지 않는다.
    /// 파일이 바뀌지 않는다고 믿고 연다(immutable). 열려 있는 동안 파일을 바꾸거나 지우면 안 된다.
    pub fn open(db_path: &std::path::Path) -> Result<Self, DictOpenError>;
}

impl wordchain_core::WordLookup for SqliteDictionary { /* §5.1 */ }

#[derive(thiserror::Error)]
#[non_exhaustive]
pub enum DictOpenError {
    /// 열 수 없다: 파일 없음, 권한, SQLite 파일이 아님, application_id가 다름, 필요한 표·메타가 없음
    /// (meta.flags에 안전 프리셋 5종 가운데 빠진 것이 있는 경우 포함).
    Open(/* 메시지 */),
    /// 이 라이브러리가 모르는 스키마 버전(PRAGMA user_version).
    SchemaMismatch { found: i64, supported: i64 },
}
```

- 확인 순서: SQLite DB인가 → `application_id`가 `0x57434442`인가 → `user_version`이 아는 값인가(지금 3 — ADR-0026) → 필요한 표 3개가 있는가
  → `meta.flags`에 안전 프리셋 5종이 있는가(구현 반영, 2026-12-04 — `ffi-contract.md` §9.4).
- 여는 방식은 `immutable=1` URI + 읽기 전용 + `NO_MUTEX` + `query_only`다. 열려 있는 동안 파일을 바꾸지 않는 것은 호출자(C# 브리지)의 의무다.
- FFI의 대응: `Open` → `dict_open_failed`, `SchemaMismatch` → `dict_schema_mismatch`(`ffi-contract.md` §6.2).
- `SqliteDictionary`는 `Send`여야 한다(엔진 핸들을 다른 스레드에서 해제할 수 있어야 한다 — `ffi-contract.md` §8.1).
  `WordLookup` trait 자체는 `Send`를 요구하지 않는다. FFI 핸들이 `Box<dyn WordLookup + Send>`로 갖는다.
- 타입 이름과 오류의 내부 필드는 `dictionary-data`가 구현하며 조정할 수 있다. **두 가지 실패를 구분한다는 것**이 계약이다.

---

## 6. 게임 상태 머신

### 6.1 상태

```
        StartMatch                       턴 실패 + 목표 도달 / Forfeit / 시작 단어 없음
 Idle ─────────────▶ InTurn ──────────────────────────────────────────────▶ Ended
                      │  ▲                                                    │
                      └──┘ SubmitWord(수락·거절), Tick, 턴 실패 + 라운드 리셋   │
   ▲                                                                          │
   └──────────────── (StartMatch는 어느 상태에서든 새 대결을 시작한다) ◀──────┘
```

| 상태 | 가진 것 |
|---|---|
| `Idle` | 없음(엔진을 만든 직후) |
| `InTurn` | 설정, `WordFilter`, 첫 글자 표, 시작 단어 후보, 난수기, 사용 단어 목록, `hits: [u8; 2]`, `round`, **현재 플레이어**, **턴 누적 시간**, 경고를 냈는지, 현재 허용 첫 글자 목록, **첫 수인가**(이번 라운드에서 수락된 단어가 아직 없는가 — ADR-0025) |
| `Ended` | 승자(없을 수 있음), 종료 원인, 최종 `hits` |

"타격 연출 중" 같은 상태는 **없다.** 턴 실패가 일어나면 엔진은 한 번의 `apply` 안에서 `AttackHit`과 `RoundReset`을 내고
곧바로 다음 라운드의 첫 턴(누적 시간 0)에 들어간다. 연출 시간은 Unity가 `Tick`을 보내지 않는 것으로 만든다(§6.4).

| 대안 | 평가 |
|---|---|
| **연출 상태 없음, Unity가 `Tick`을 멈춤 (채택)** | 엔진이 연출 길이를 모른다(P4). 상태가 3개로 끝난다 |
| `Pause`/`Resume` 명령 | 엔진이 "멈춤"을 알지만 명령이 2개 늘고, 멈춘 채 명령이 오는 경우를 모두 정의해야 한다 |
| 엔진이 연출 시간을 세는 상태 | 종목마다 다른 연출 길이를 엔진이 알아야 한다(P4 위반) |

### 6.2 전이표

| 상태 | 명령 | 조건 | 이벤트(순서대로) | 다음 상태 |
|---|---|---|---|---|
| 모두 | `StartMatch` | 설정이 유효하고 시작 단어가 있음 | `MatchStarted` | `InTurn`(1라운드, 선공, 누적 0) — 이전 대결은 버린다 |
| 모두 | `StartMatch` | 설정 오류 / 시작 단어 없음 / 사전 오류 | (`Err`) | 그대로 |
| `InTurn` | `SubmitWord(p)` | `p` ≠ 현재 플레이어 | `CommandIgnored(p, NotYourTurn)` | 그대로 |
| `InTurn` | `SubmitWord(p)` | 판정에서 거절(§6.3) | `WordRejected` | 그대로(턴·누적 시간·사용 단어 불변) |
| `InTurn` | `SubmitWord(p)` | 수락 | `WordAccepted` | `InTurn`(상대의 턴, 누적 0, 경고 초기화) |
| `InTurn` | `Tick(dt)` | 누적 + dt < 30_000, 남은 시간이 처음으로 5_000 이하 | `TimerWarning` | 그대로(누적 증가) |
| `InTurn` | `Tick(dt)` | 누적 + dt < 30_000, 그 밖 | (없음) | 그대로(누적 증가) |
| `InTurn` | `Tick(dt)` | 누적 + dt ≥ 30_000 | **턴 실패**(`cause: Timeout`) — §6.5 | §6.5 |
| `InTurn` | `GiveUpTurn(p)` | `p` = 현재 플레이어 | **턴 실패**(`cause: GaveUp`) — §6.5 | §6.5 |
| `InTurn` | `GiveUpTurn(p)` | `p` ≠ 현재 플레이어 | `CommandIgnored(p, NotYourTurn)` | 그대로 |
| `InTurn` | `Forfeit(p)` | (어느 쪽 턴이든) | `MatchEnded(winner: 상대, Forfeit)` | `Ended` |
| `Idle`·`Ended` | `SubmitWord`·`GiveUpTurn`·`Forfeit` | — | `CommandIgnored(p, NoMatchInProgress)` | 그대로 |
| `Idle`·`Ended` | `Tick` | — | (없음) | 그대로 |

- 형식이 잘못된 명령(플레이어 번호가 0·1이 아님 등)은 core에 오기 전에 FFI에서 오류가 된다(`ffi-contract.md` §6).
- `StartMatch`를 대결 중에 받으면 이전 대결에 대한 `MatchEnded`는 내지 않는다. Unity가 "다시 하기"에 쓴다.
- **"첫 수인가"** [확정 ADR-0025]: `StartMatch`의 성공과 라운드 리셋(§6.5의 4)에서 **참**이 되고, 단어 수락에서 **거짓**이 된다.
  그 밖의 어떤 전이(거절, `Tick`, `CommandIgnored`)도 이 값을 바꾸지 않는다. 그래서 선공이 거절당하고 다시 내는 단어도 첫 수다.

### 6.3 단어 판정 절차 (`SubmitWord`, 현재 플레이어의 것)

먼저 걸린 사유 하나만 낸다(ADR-0006, ADR-0016). 사전 조회는 한 번의 `apply`에서 많아야 한 번이다
(6번에서, 또는 3번에서 거절될 때 단어를 실을지 정하려고 — 아래 "단어를 싣는 조건").

| 순서 | 사유 | 검사 | 쓰는 것 |
|---|---|---|---|
| 1 | `InvalidInput` | `normalize_word(input)`이 에러 | hangul |
| 2 | `TooShort` | `syllable_count(w) < 2` | hangul |
| 3 | `WrongStartChar` | `first_syllable(w)` ∉ 현재 허용 첫 글자 목록 | 상태 |
| 4 | `AlreadyUsed` | `w` ∈ 사용 단어 목록 | 상태 |
| 5 | `BannedWord` | `w` ∈ 정규화된 금지어 집합 | 상태 |
| 6 | `NotInDictionary` | `lookup(w)`가 `None` | 사전 |
| 7 | `NotNoun` | `!info.has_noun()` | §5.3 |
| 8 | `ExcludedWordKind` | `!filter.kind_allowed(&info)` | §5.3 |
| 9 | `BannedCategory` | `filter.category_banned(&info)` | §5.3 |
| 10 | `DeadEndWord` | `!rules.allow_dead_end_words` 이고 이을 단어 수(w) = 0 | §5.4 |
| 11 | `DeadEndOnFirstMove` [확정 ADR-0025] | `rules.allow_dead_end_words` 이고 **첫 수**이고 이을 단어 수(w) = 0 | §5.4, 상태 |

- 10번과 11번은 같은 값(이을 단어 수(w) = 0)을 보고 설정에 따라 갈린다. 동시에 걸리지 않는다. 금지 설정이면 첫 수에서도 10번이다.
- 11번은 사전을 더 조회하지 않는다(대결 시작 때 만든 표만 쓴다).

수락되면:

1. `w`를 사용 단어 목록에 넣는다.
2. 허용 첫 글자 목록을 `next_chars(last_syllable(w), rules.dueum())`로 바꾼다.
3. 턴을 상대에게 넘기고 누적 시간을 0으로, 경고 표시를 초기화한다. **"첫 수인가"를 거짓으로 한다**(ADR-0025).
4. `WordAccepted { player, word: w, next_chars, next_player }`.

**단어를 싣는 조건** [확정 ADR-0020 — `kid-safety-reviewer` 검토 #1·#2. `WrongStartChar` 행은 ADR-0024로 보완 — 2차 검토 #7].
판정 순서는 그대로 두고, `WordRejected.word`에는 "사전에 있고, 금지어가 아니고, 금지 카테고리에 걸리지 않고,
이번 대결에서 쓰지 않는 종류가 아닌 표기"만 싣는다.

| 사유 | `word` |
|---|---|
| `InvalidInput`, `TooShort` | 항상 `None`(사전에 있는 표기가 될 수 없다) |
| `WrongStartChar` | 다음이 모두 참이면 `Some(w)`, 아니면 `None`: ① `w`가 금지어가 아니다 ② `lookup(w)`가 `Some(info)` ③ `!filter.category_banned(&info)` ④ **`!(info.has_noun() && !filter.kind_allowed(&info))`** [ADR-0024] |
| `AlreadyUsed` | `Some(w)`(사용 단어 목록의 단어는 수락됐거나 시작 단어였으므로 조건을 만족한다. 조회하지 않는다) |
| `BannedWord`, `NotInDictionary`, `ExcludedWordKind`, `BannedCategory` | 항상 `None` |
| `NotNoun` | `!filter.category_banned(&info)`이면 `Some(w)`, 아니면 `None` |
| `DeadEndWord`, `DeadEndOnFirstMove` | `Some(w)`(9번을 통과했다) |

- `WrongStartChar`의 ④는 판정 순서 8번(`ExcludedWordKind`)에 걸리는 조건과 같은 식이다(§5.3). 걸리는 것은 이번 대결에서 끈 종류
  (방언·북한어·옛말·우리말샘 전용)의 명사와 지명이 아닌 고유명사(인명 등)다. **명사 뜻이 없는 보통 말(`has_noun()`이 거짓)은
  ④에 걸리지 않고 지금처럼 싣는다**(첫 글자가 맞았다면 `NotNoun`으로 거절되어 실렸을 말이다).
  ①~④를 합치면 "첫 글자가 맞았다면 단어가 숨겨졌을 표기는 첫 글자가 틀려도 숨긴다"가 된다.
  ADR-0024 전에는 ④가 없어서, 끈 종류의 단어나 인명 전용 표기를 첫 글자만 틀리게 내면 큰 글씨로 다시 떴다. 조회 횟수는 그대로다.
- `WrongStartChar`의 조회가 실패하면(`LookupError`) `apply`는 `Err`이고 상태는 그대로다.
- 이전 초안은 사유만으로 정했다(ADR-0006, ADR-0014, ADR-0016). 그러면 금지 카테고리 단어가 첫 글자만 틀리거나 명사가 아닐 때,
  그리고 사전에 없는 나쁜 말이 큰 글씨로 다시 떴다.

### 6.4 타이머 [확정 ADR-0004, ADR-0061(30초 — ADR-0013 대체), 세부는 제안]

- 턴마다 누적 시간이 있다. `Tick { elapsed_ms }`로만 늘어난다(넘침 없이 더한다).
- 누적 시간이 0이 되는 때: 대결 시작, 단어 수락, 라운드 리셋. **거절로는 바뀌지 않는다.**
- 누적 ≥ `TURN_TIME_MS`가 되는 `Tick`에서 시간 초과다. 넘친 시간은 버린다(다음 턴은 0에서 시작).
- 한 번의 `Tick`은 턴 실패를 **한 번만** 일으킨다(아주 큰 `elapsed_ms`가 와도 다음 턴까지 넘어가지 않는다).
- `TimerWarning`: 남은 시간(`TURN_TIME_MS` − 누적)이 `TIMER_WARNING_MS` 이하로 **처음** 내려간 `Tick`에서 턴마다 한 번.
  같은 `Tick`에서 시간 초과가 되면 내지 않는다.
- 명령이 도착한 순서가 기준이다. 시간 초과 전에 처리된 `SubmitWord`는 유효하다.
- **남은 시간의 표시**: `GameState::turn_timer()`가 `{ player, remaining_ms, limit_ms }`를 준다. FFI는 모든 응답에 이것을 실어 보낸다.
  Unity는 30초라는 숫자도, "어느 이벤트에서 타이머가 0으로 돌아가는가"도 따로 갖지 않는다(P1, ADR-0013).

시간이 흐르지 않는 때(Unity의 책임 — `ffi-contract.md` §4.4):

- 타격·라운드 리셋·대결 시작 연출 중, 앱이 뒤로 가 있는 동안에는 Unity가 `Tick`을 보내지 않는다.
- 시계의 종류, 앱이 돌아온 뒤 첫 프레임을 버리는 것, 일시 정지를 `OnApplicationPause`로만 판단하는 것,
  한 번에 보내는 경과 시간의 상한(추천 250ms)은 Unity 쪽 규칙이다. **엔진에는 상한이 없다**(받은 값을 그대로 더한다).
- 엔진은 대결 상태를 저장하지 않는다. 대결 중 앱이 종료되면 그 대결은 사라진다 [추천안].
- 거절 안내가 떠 있는 동안, '모르겠어요'를 한 번 더 묻는 동안에는 `Tick`을 **계속 보낸다**(ADR-0004, ADR-0008).

### 6.5 턴 실패, 라운드 리셋, 승리, 기권 [확정 ADR-0008]

턴 실패(시간 초과 또는 `GiveUpTurn`)가 일어나면 한 번의 `apply` 안에서:

1. `defender` = 현재 플레이어, `attacker` = 상대. `hits[attacker] += 1`.
2. `AttackHit { attacker, defender, hits, cause }`.
3. `hits[attacker] ≥ hits_to_win`이면 → `MatchEnded { winner: attacker, reason: HitsReached, hits }`, 상태 `Ended`. 끝.
4. 아니면 새 시작 단어를 고른다(§5.5).
   - 고를 수 있으면: `round += 1`, 시작 단어를 사용 단어 목록에 넣고, 허용 첫 글자 목록을 시작 단어의 끝글자에서 계산하고,
     **현재 플레이어 = `defender`**(방금 타격을 입은 쪽), 누적 시간 0, **"첫 수인가" = 참**(ADR-0025).
     `RoundReset { round, first_player: defender, start_word, next_chars }`.
   - 고를 수 없으면: `MatchEnded { winner: None, reason: NoStartWord, hits }`, 상태 `Ended`.

그 밖:

- **첫 라운드의 선공**은 seed 난수로 정한다(§7.2).
- **사용 단어 목록**은 대결이 끝날 때까지 유지된다(R4). 수락된 단어와 모든 라운드의 시작 단어가 들어간다. 새 `StartMatch`에서 비워진다.
- **기권**(`Forfeit`): `AttackHit` 없이 `MatchEnded { winner: 상대, reason: Forfeit, hits }`. `hits`는 바뀌지 않는다.
- `hits_to_win`이 1이면 첫 턴 실패에서 대결이 끝난다(특별한 처리 없음).

### 6.6 불변식 (테스트로 지킨다)

1. `WordRejected`와 `CommandIgnored`는 상태를 바꾸지 않는다.
2. 한 번의 `apply`가 내는 `AttackHit`은 최대 1개다.
3. `AttackHit` 뒤에는 반드시 `RoundReset` 또는 `MatchEnded`가 같은 응답 안에 온다.
4. `MatchEnded` 뒤에는 `StartMatch` 말고 어떤 명령도 상태를 바꾸지 않는다.
5. `hits`의 합은 `AttackHit`의 수와 같고, 어느 쪽도 `hits_to_win`을 넘지 않는다.
6. 사용 단어 목록에 같은 표기가 두 번 들어가지 않는다.
7. 시작 단어는 항상 §5.5의 조건을 만족한다(안전 프리셋 포함).
8. `apply`가 `Err`을 돌려주면 상태가 호출 전과 같다.
9. 각 라운드에서 처음 수락되는 단어는 한방단어가 아니다(이을 단어 수 ≥ 1). 그리고 시작 단어에는 한방단어가 아닌 이을 단어가
   1개 이상 있다(§5.5의 6) [확정 ADR-0025].

### 6.7 첫 수 규칙이 닿는 곳 (ADR-0025) — 찾아보기

| 무엇 | 어디 |
|---|---|
| 사유 `DeadEndOnFirstMove` | §4.2(enum), §6.3의 11번, `ffi-contract.md` §5.3 |
| 상태 "첫 수인가" | §6.1, §6.2, §6.3(수락), §6.5 |
| 시작 단어 조건과 확인 절차 | §5.5의 6 |
| 사전 조회 `words_starting_with` | §5.1 |
| 다시 뽑을 때의 난수 | §7.2 |
| ABI 2 | `ffi-contract.md` §7 |

`DeadEndOnFirstMove`의 안내 문구도 확정됐다(2026-12-04, `kid-safety-reviewer` 4차 검토 — `game-rules.md` §9). 제안으로 남은 것은 없다.

---

## 7. 결정론

### 7.1 금지하는 것 (`wordchain-core`)

- 시계(`std::time`), OS 난수, 환경 변수, 파일·네트워크, 스레드.
- 순서가 실행마다 달라질 수 있는 순회. 이벤트나 선택 결과에 영향을 주는 컬렉션은 정렬된 것(`BTreeMap`, `BTreeSet`, 정렬된 `Vec`)을 쓴다.
  포함 여부만 묻는 집합은 어떤 것이든 좋다.
- 부동소수 연산(시간은 정수 밀리초).

### 7.2 난수 [제안]

- 난수기: `rand_chacha`의 ChaCha8, `MatchConfig.seed`(u64)로 만든다. 대결마다 새로 만든다.
- **n 미만의 수를 뽑는 방법**(외부 크레이트의 분포 함수에 기대지 않고 계약으로 고정한다):
  `below(n) = (next_u64() × n) >> 64` (128비트 곱의 상위 64비트). `n ≥ 1`.
- **뽑는 순서**(대결 하나에서):
  1. `StartMatch`: `below(2)` → 첫 라운드의 선공.
  2. `StartMatch`: `below(후보 수)` → 첫 시작 단어(§5.5의 4번 목록에서의 위치).
  3. 라운드 리셋마다: `below(후보 수)` → 시작 단어.
  - **다시 뽑기** [확정 ADR-0025]: 2·3에서 뽑은 단어에 한방단어가 아닌 이을 단어가 없으면(§5.5의 6), 같은 끝글자의 후보를
    두 목록의 뽑기 대상에서 거른 뒤(목록에서 지우는 것과 결과가 같다) `below(남은 후보 수)`로 다시 뽑는다. `pool`의 뽑기 대상이 비면 `fallback`에서 같은 방식으로 뽑는다.
    뽑을 때마다 난수를 한 번 쓴다. 끝글자에 기억된 값이 거짓인 후보는 이미 뽑기 대상에서 걸러져 있으므로 뽑히지 않는다.
    "남은 후보 수"와 위치는 걸러진 뒤의 뽑기 대상(표기 순)을 기준으로 센다.
  - 그 밖의 어떤 명령도 난수를 쓰지 않는다. 후보가 없어 고르지 못할 때는 뽑지 않는다.
  - `apply`가 `Err`로 끝나면(사전 조회 실패) 난수기의 위치도 호출 전으로 돌아가 있어야 한다(§4.3의 원자성).
- 같은 사전 DB·같은 설정·같은 seed·같은 명령 순서 → 같은 이벤트 순서(P3). 사전 DB나 `START_WORD_MIN_CONTINUATIONS`가
  바뀌면 같은 seed의 시작 단어가 달라진다(재생 테스트의 기대값은 픽스처 DB에 묶는다).

> ⚠️ 확인 필요: seed(u64)에서 난수기를 만드는 함수의 이름과 동작(`rand_core`의 `SeedableRng::seed_from_u64`로 알고 있다)을
> 작업 공간의 버전(`rand_core` 0.10, `rand_chacha` 0.10)에서 확인해야 한다. 의존성 버전을 올릴 때 출력이 바뀌지 않는지
> "seed 42 → 기대 선공·시작 단어 순서" 고정 테스트로 지킨다.

### 7.3 seed는 누가 만드나

Unity가 만든다(엔진은 시계를 읽지 않는다). 재현이 필요한 테스트·`wordchain-cli`는 값을 직접 준다.
seed를 어떻게 만드는지는 규칙이 아니다(Unity의 난수·시각 어느 것이든).

---

## 8. 플랫폼과 용량 예산

> **2026-12-07**: 이 절(§8)의 Unity 쪽 내용은 ADR-0041·0047·0053으로 대체됐다. **지금의 값은 §12.2(플랫폼), §12.6(용량)** 이다 — 최소 API 26(BLE 대결은 31 이상에서만), arm64-v8a, APK 100MB, NDK r29는 Rust 빌드에만. 아래는 기록으로 남긴다.

### 8.1 플랫폼 [확정 ADR-0001, ADR-0015]

| 항목 | 값 |
|---|---|
| 대상 | Android 전용 |
| ABI | arm64-v8a만(`aarch64-linux-android`). 32비트 미지원 |
| Unity | IL2CPP, 대상 아키텍처 ARM64만 |
| Unity 에디터 | **6000.6.11f1 고정** [확정 ADR-0023] |
| NDK | 네이티브 라이브러리는 **r29**(`~/Android/Sdk/ndk/29.0.14206865`)로 빌드한다. Unity 내장 r27c는 쓰지 않는다 [확정 ADR-0023]. **r29의 범위는 Rust 네이티브 빌드(`build-native.sh`)뿐이다**(ADR-0023 보충, 2026-12-04). Unity의 APK 빌드가 쓰는 NDK는 정하지 않았다. `⚠️ 확인 필요`: Unity의 APK 빌드가 r29로 만든 `.so`를 받아들이는지 — 첫 APK 빌드 때 확인한다 |
| 최소 API 레벨 | Unity 기본값(ADR-0015) — `⚠️ 확인 필요`: Unity 6000.6.11f1의 기본 최소 API 숫자는 프로젝트를 만든 뒤 적는다(`unity-client`) |
| 빌드 산출물 | `.so`·`.meta`·사전 DB는 git에 커밋하지 않는다. `./scripts/build-native.sh`와 `/dict-db-rebuild`로 다시 만든다 [확정 ADR-0023] |
| 개발용 | 에디터 Play 모드용 호스트 빌드(`Plugins/Editor/linux-x86_64/`), 앱 빌드에 들어가지 않음. 우선 Linux 개발 PC만 지원 |
| 네이티브 라이브러리 | `cdylib`만 싣는다(`staticlib` 없음). 릴리스는 `panic = "unwind"` — `ffi-contract.md` §10 |
| 네트워크 | 런타임 호출 없음. 사전은 번들 → 첫 실행 때 기기 안에서 복사(`ffi-contract.md` §9) |
| 네트워크 권한 | 배포용 APK에는 `android.permission.INTERNET` 등 네트워크 권한이 없어야 한다. 빌드 때 `Scripts/Bridge/Editor/OfflineManifestPostprocessor.cs`가 지우고, `scripts/check-apk-permissions.sh <apk>`가 검사한다. **배포용 APK(Development Build 끔)는 이 검사 스크립트 통과가 출시 조건이다**(2026-12-04 사용자 결정 — `ffi-contract.md` §9.2·§10) |

### 8.2 용량 [확정 ADR-0015, ADR-0017]

- **목표: APK 파일 크기 100MB 이하.**
- 설치 후 사용 공간(앱 + 복사된 사전 DB)은 목표 없이 **측정해 기록**한다.

APK 예산 [제안] — 아직 잰 값이 아니라 **나눠 준 상한**이다. 실제 값이 나오면 고친다.

| 항목 | 예산 | 지금 아는 것 |
|---|---|---|
| 사전 DB(`words.sqlite`) + `manifest.json` + 라이선스 파일 | 30MB | **실측 24.7 MiB**(비명사 행 포함, 2026-12-04 — `docs/dictionary-data.md` §14.2). 첫 글자 요약 표(§5.4)를 넣은 크기는 `⚠️ 확인 필요`. APK 안에서 압축되는지 `⚠️ 확인 필요` — 예산은 **압축되지 않는 경우**로 잡았다 |
| 네이티브 라이브러리(`libwordchain_ffi.so`, SQLite 포함) | 5MB | `⚠️ 확인 필요`: 빌드해 본 적 없음 |
| Unity 런타임 + IL2CPP 코드 | 25MB | `⚠️ 확인 필요`: 빈 프로젝트 빌드로 재야 한다 |
| 한글 글꼴(Noto Sans KR) | 10MB | `⚠️ 확인 필요`: 굵기 수와 글리프 범위에 따라 달라진다(§9.2의 글리프 요구 참고). 꾸밈 글꼴(원주체 — 제안 ADR-0038)은 쓰는 글자만 담은 정적 아틀라스 한 장(2048² 이하)으로 이 예산 안에 넣는다. 원본 TTF는 706,020 B(오케스트레이터 확인). 정적 에셋이면 원본이 APK에 들어가지 않는지는 `⚠️ 확인 필요`(빌드로 확인) |
| 대결 종목 연출(종목당 5MB × 4) | 20MB | 탱크부터. 종목을 늘릴 때마다 확인 |
| 공통 UI·소리 | 5MB | |
| 여유 | 5MB | |
| **합계** | **100MB** | |

측정 기록(ADR-0017) — 아직 없음:

| 측정일 | 빌드 | APK 크기 | 사전 DB 크기 | 설치 후 "앱 크기" | 설치 후 "사용자 데이터" | 기기 / Android 버전 |
|---|---|---|---|---|---|---|
| — | — | — | — | — | — | — |

- 설치 후에는 사전 DB가 한 번 더 공간을 쓴다(APK 안 + `persistentDataPath`의 복사본).
- 빌드 스크립트가 APK와 사전 DB 크기를 출력하고 100MB를 넘으면 알리는 것을 제안한다(ffi-bridge / unity-client).

---

## 9. UX 기준 [제안]

대상은 초등학생이고(R6), 두 아이가 태블릿 한 대를 함께 본다(핫시트, MVP). 아래 수치는 **임시 기준으로 승인**됐다
(2026-12-04, `ffi-contract.md` §13의 2). 실제 태블릿에서 아이들이 써 보기 전의 값이므로, 써 본 뒤 고친다.

단위 `dp`는 Android의 밀도 독립 픽셀(160dpi에서 1픽셀)이다. Unity에서 dp를 어떻게 구현할지
(Canvas Scaler 설정)는 `unity-client`가 정하되, 화면 밀도가 달라도 **물리적 크기가 유지**되어야 한다.

### 9.1 글자 크기

> **2026-12-07 — 아래 표의 수치는 ADR-0056으로 대체됐다(기록으로 남긴다).** 지금의 크기는 §12.4의 표다(하한 14dp). 글꼴 줄 아래의 "한 줄 길이", "대비 4.5:1"은 그대로다.

| 용도 | 최소 크기 | 근거 |
|---|---|---|
| 현재 이어야 할 단어, 허용 첫 글자 | 48dp | 대결의 핵심 정보. 두 아이가 태블릿 양쪽에서 동시에 읽는다 |
| 남은 시간 숫자 | 40dp | 곁눈으로도 읽혀야 한다 |
| 입력 중인 글자(입력창) | 32dp | 받침 있는 글자의 획이 뭉개지지 않아야 오타를 스스로 찾는다 |
| 거절 안내 문구, 버튼 글자 | 24dp | 시간이 흐르는 중에 읽는 글이다(ADR-0004) |
| 차례 글("○○ 차례예요") | 24dp | 누구 차례인지는 어느 배치에서도 보인다(§9.6). 기기 점검 뒤 올림(2026-12-04, `kid-safety-reviewer` 검토) |
| 설명·설정 화면의 본문 | 20dp | 아래 "하한"보다 한 단계 크게 |
| **하한**(아이에게 보이는 모든 글자) | 18dp | Android의 일반 본문 크기(어른 기준 14~16sp로 알려져 있다)보다 크게 잡았다 |
| 예외: 크레딧·라이선스 화면(어른이 읽는 글) | 14dp | 출처 표기 의무(ADR-0002)를 지키되 화면을 차지하지 않게 |

- 글꼴: TextMeshPro + Noto Sans KR(`CLAUDE.md` §5). 굵기는 보통과 굵게 두 가지 이내(용량 §8.2).
  제목·버튼 등 고정 문구의 꾸밈 글꼴은 §9.6(ADR-0032)과 §9.7(제안 ADR-0038 — 원주체)을 따른다. 이 표의 최소 크기는 글꼴과 무관하게 같다.
- 한 줄 길이: 안내 문구는 두 줄을 넘기지 않는다. 문장 하나에 뜻 하나.
- 대비: 글자와 배경의 명도 대비 4.5:1 이상(웹 접근성 지침의 일반 글자 기준으로 알려진 값). 연출 배경 위의 글자에는 바탕판을 깐다.

> ⚠️ 확인 필요: 위 dp 값은 초등학생 대상 읽기 연구나 교육부 지침에서 가져온 것이 **아니다.** 참고로 든
> Android 본문 크기와 대비 4.5:1도 공식 문서를 다시 확인하지 않았다. 교실 태블릿의 화면 크기도 조사하지 않았다(ADR-0015).

### 9.2 글리프

- 사전의 단어와 아이의 입력은 완성형 한글 11,172자 가운데 어느 것이든 될 수 있다. **11,172자 전부가 표시되어야 한다**
  (드문 글자가 네모로 보이면 안 된다). 글꼴 아틀라스를 미리 굽는지 동적으로 만드는지는 `unity-client`가 정하고, 용량 예산(§8.2) 안에서 한다.
- 입력 중에는 낱자(ㄱ, ㅏ)도 보여야 한다(조합 중인 글자).

### 9.3 터치 영역

> **2026-12-07 — "대결 중 주요 버튼 64 × 64dp" 줄은 ADR-0056으로 없어졌다**(주 버튼 높이 52dp, 보조 버튼 44dp — §12.4). 나머지 줄(모든 누를 것 48 × 48dp 이상, 사이 8dp, '모르겠어요'와 "그만하기"는 다른 구역)은 그대로다.

| 대상 | 최소 크기 | 근거 |
|---|---|---|
| 모든 누를 수 있는 것 | 48 × 48dp | Android 접근성 안내의 최소 터치 영역으로 알려진 값 |
| 대결 중 주요 버튼(내기, '모르겠어요') | 64 × 64dp 이상 | 시간에 쫓기며 누른다. 아이의 누르기 정확도를 어른보다 낮게 본다 |
| 누를 수 있는 것 사이의 간격 | 8dp 이상 | 옆 버튼을 잘못 누르지 않게 |
| '모르겠어요'와 "그만하기" | 서로 다른 구역에(화면 반대편 또는 메뉴 안) | 턴 포기와 대결 기권을 헷갈리지 않게(ADR-0008) |

- "그만하기"(기권)와 '모르겠어요'의 잘못 누름 방지(한 번 더 묻기)는 화면 설계에서 정한다. 묻는 동안에도 시간은 흐른다(§6.4).
  '모르겠어요' 확인 창의 문구는 확정됐다(§9.5).
- 화면 가장자리의 시스템 동작 영역과 겹치지 않게 한다.

> ⚠️ 확인 필요: 48dp는 Android 공식 접근성 문서에서 다시 확인하지 않았다. 64dp는 architect의 제안값이다.

### 9.4 거절 문구 원칙 [확정 ADR-0006, ADR-0014, ADR-0016 + 제안]

문구 자체는 `docs/game-rules.md` §9의 표가 기준이다. 원칙:

1. **사유마다 다른 문구**, 무엇을 고치면 되는지 알려 준다. [확정 ADR-0006]
2. **비난하지 않는다.** "틀렸습니다", "잘못", "안 돼" 같은 말을 쓰지 않는다. [확정 ADR-0006, `CLAUDE.md` §6]
3. **단어를 따로(큰 글씨로) 다시 보여 주는 것은 엔진이 `word`를 실어 준 때뿐이다.** `word: null`이면 다시 띄우지 않고,
   Unity가 가진 입력 문자열로 대신 띄우지도 않는다. 엔진은 사전에 있고 금지어·금지 카테고리에 걸리지 않고
   이번 대결에서 쓰지 않는 종류(끈 종류, 인명 등)가 아닌 표기만 싣는다(§6.3).
   [확정 ADR-0020, ADR-0024. 이전: 사유로만 정함, ADR-0006·0014·0016]
   - `WrongStartChar`에서 `word`가 `null`이어도 문구와 허용 첫 글자 목록은 그대로 보여 주고, 입력창의 글자도 남긴다.
   - **입력창을 비우는 사유**: `BannedWord`, `ExcludedWordKind`, `BannedCategory`. 그 문자열을 화면·기록 어디에도 남기지 않는다.
   - 그 밖의 사유에서는 아이가 친 글자를 **입력창에만** 남긴다(오타를 고칠 수 있게 — `NotInDictionary` 등).
   - 위 세 사유의 문구는 하나로 같다 [확정 ADR-0021]. 아이가 문구로 "진짜 나쁜 말"을 가려낼 수 없게 한다.
     원칙 1의 "사유마다 다른 문구"는 이 세 사유를 뺀 나머지에 적용된다.
4. **단어나 글자를 문장 속에 끼워 넣지 않는다**(조사가 어긋난다). 단어는 문구와 따로, 큰 글씨로 보여 준다. [확정 ADR-0006]
5. 사유는 엔진의 `reason` 값으로만 정한다. Unity가 입력을 보고 사유를 추측하지 않는다(P1).
6. 안내가 떠 있어도 남은 시간 표시는 가리지 않고 계속 줄어든다. 안내는 입력을 막지 않는다. [확정 ADR-0004]
7. 색만으로 구분하지 않는다(그림 기호 + 글). [제안]
8. 안내는 **다음 입력을 시작할 때까지** 떠 있다(시간이 지났다고 사라지지 않는다). 턴이 넘어가면 사라진다.
   [추천안 — `kid-safety-reviewer` 검토 #13. 이전 초안: 3초 뒤 사라짐] 실기기에서 아이들과 확인한다.
9. 낮춤말을 쓰지 않고 "~해요"체로 쓴다. [제안]
10. `CommandIgnored(not_your_turn)`에는 거절 문구가 아니라 "지금은 친구 차례예요" 같은 차례 안내를 쓴다. 낸 단어는 보여 주지 않는다. [제안]

> **2026-12-07**: 아래 §9.5~§9.7은 **Unity 화면의 기록**이다. 지금의 화면 설계는 §12.4(채팅 기록과 풍선), §12.5(거절 안내와 안전), §12.7(글꼴)이다.
> §9.5에서 그대로 살아 있는 것: 금지어 목록은 설정 화면에서만(기기에 저장하지 않음 — ADR-0056의 "남은 결정 1"이 닫힐 때까지), 기권 종료는 승자 표시 없음(ADR-0027), 연출 중 남은 시간 숨김(ADR-0044 §5).
> 바뀐 것: '모르겠어요' 확인 창의 "친구" → "상대", "그만하기" 창은 누가 그만두는지 묻지 않는다(ADR-0048), 닉네임 "토끼 → 수달" 제안은 없어졌다(ADR-0039 반려).
> **플레이어 이름(목록에서 고르기)은 ADR-0056으로 바뀌었다** — 무작위 이름(동물 + 숫자 4자리)을 주고 눌러서 고친다(§12.12.3).

### 9.5 그 밖 [제안]

- 타격 원인에 따라 안내를 달리한다: 시간 초과("시간이 다 됐어요")와 턴 포기("다음에 다시 도전해요")(ADR-0008). 문구는 화면 설계에서.
- **'모르겠어요' 확인 창** [사용자 결정 2026-12-04]: "이번 차례를 넘길까요? 넘기면 친구가 공격에 성공해요".
  누르면 무슨 일이 생기는지 알고 고르게 한다. 문구의 기준은 `docs/game-rules.md` §9.1.
- 대결 결과에서 진 쪽을 깎아내리는 표현을 쓰지 않는다(`CLAUDE.md` §6).
- **"그만하기"로 끝난 대결은 승자를 표시하지 않는다** [확정 ADR-0027 — 사용자 결정 2026-12-04].
  `match_ended`의 `reason`이 `forfeit`이면 결과 화면에 "그만하기로 대결이 끝났어요"를 보이고, "승리!"·승자 강조·스테이지의 승리 연출을 하지 않는다
  (`IBattleStage`에는 `no_start_word` 때와 같이 승자 없는 종료로 넘긴다). 엔진의 `winner` 값은 그대로 오지만 화면에 쓰지 않는다.
  - 까닭: 한 기기를 함께 쓰므로 "그만하기" 창에서 상대 이름을 눌러 바로 이길 수 있었다. 엔진 규칙(ADR-0008)·계약·ABI는 바뀌지 않는다.
  - 양쪽 점수(`hits`)는 **같은 크기·같은 강조로 보여 준다**(추천). "이김"·"짐"·순위 표시는 붙이지 않는다.
  - "승리" 표시는 `reason: hits_reached`일 때만 나온다(R2). 판단은 엔진의 `reason`으로만 한다(P1).
- **연출 중의 남은 시간 표시** [제안 ADR-0034 — 구현 반영됨, 사용자 승인 대기]: 연출 중(대결 시작·타격·라운드 리셋·종료 — 입력이 막힌 구간)에는
  **남은 시간 칸을 숨긴다.** 연출이 끝나 입력이 열리면 엔진이 준 새 `timer` 값으로 다시 보인다. 대결이 끝나면 숨긴 채다.
  (연출 중에는 `Tick`을 보내지 않으므로 엔진의 시간도 흐르지 않는다 — §6.4. 이것은 그대로다.)
  - 이전 기준(추천안 확정 2026-12-04): "연출 중에는 직전 값에서 멈춘 채로 보인다". 기기 점검에서 시간 초과 직후 "1초"가 남아 보여 헷갈렸다.
    ADR-0034가 반려되면 이 기준으로 되돌린다.
  - 입력 중에는 바뀌지 않는다: 안내·확인 창이 떠 있어도 남은 시간은 보이고 줄어든다(§9.4의 6). 확인 창이 뜨면 남은 시간 칸을 맨 위 오른쪽으로 옮긴다.
- **설정 화면의 금지어 목록 보기** [사용자 결정 2026-12-04 — "지금대로"]: 금지어를 넣는 어른용 설정 쪽에서는 넣은 목록을 볼 수 있다
  (지금 구현: 기본으로 접혀 있고 펼치면 보인다. 기기에 저장하지 않고 앱이 켜져 있는 동안만 유지한다). **교사가 옆에 있는 교실 사용을 전제**한다.
  대결 화면과 결과 화면 어디에도 금지어가 보이지 않는다는 원칙(§9.4의 3, ADR-0014·0020)은 그대로다.
  ADR-0014가 정하지 않고 남긴 "금지어 목록을 어떻게 표시하는지"는 이것으로 닫혔다. 전제가 바뀌면(아이 혼자 쓰는 환경 등) 다시 본다.
- 두 아이가 마주 앉는 배치(화면을 위아래로 나눠 뒤집기)를 지원할지는 화면 설계의 결정이다. 엔진은 관여하지 않는다.
- **플레이어 이름** [추천안 — `kid-safety-reviewer` 검토 #9]: 글자를 직접 쳐 넣는 닉네임은 두지 않는다.
  기본은 "1번 선수"·"2번 선수"이고, 바꾸고 싶으면 앱이 준비한 목록에서 고른다. 실명이나 나쁜 말을 넣을 길이 없어진다(R6).
  - **목록**(2026-12-04, 오케스트레이터 전달 — `kid-safety-reviewer` 추천안 채택): 고래, 병아리, 거북이, 딸기, 토끼, 포도, 펭귄, 다람쥐.
    ("돌고래"를 "펭귄"으로 바꿨다 — 2026-12-04 오케스트레이터 전달. `GameText.PlayerNameOptions`와 그 시험도 반영됨.)
    **색 꾸밈말을 뺐다**(이전: "파란 고래", "빨간 딸기" 등). 까닭: 이름 속의 색과 선수 자리의 색(1번·2번 테두리 색)이 다르면
    "파란 고래"가 다른 색 테두리로 보여 누구 차례인지 헷갈린다. 선수는 자리 색 + 글로 구분한다(색만으로 알리지 않는다 — §9.4의 7).
    architect가 읽은 시점의 `GameText.PlayerNameOptions`에는 색 꾸밈말이 남아 있었다 — `unity-client`가 맞춘다.
  - **제안(ADR-0039 §6 — 추천안 채택, 사용자 승인 대기, 2026-12-07)**: 6번 "토끼"를 **"수달"**로 바꾼다(번호 그대로 — "돌고래" → "펭귄" 때와 같다).
    바뀐 뒤의 목록: 고래, 병아리, 거북이, 딸기, 수달, 포도, 펭귄, 다람쥐. 규칙: **테마 동물은 닉네임 목록에 넣지 않는다**(§9.7의 장식 규칙 11).
    코드(`GameText.PlayerNameOptions`)에는 아직 "토끼"가 있다 — `unity-client`가 §9.7의 작업 단위 2d에서 고친다.
  이름은 기기 안에만 있고 엔진으로 넘어가지 않는다(P6). 자유 입력을 두기로 하면 금지 카테고리와 같은 필터가 필요하고 새 설계가 된다.
- **기본 안전 프리셋을 끄는 화면은 MVP에 없다** [추천안 — 같은 검토 #14]. 계약(ABI 1, 2 모두)에 끄는 방법이 없으므로 보호자 잠금 화면도 두지 않는다.
  **승인됨**(2026-12-04, `ffi-contract.md` §13의 1). `CLAUDE.md` §6의 "설정 잠금 뒤 해제" 문구와 다르므로 오케스트레이터가 맞춘다.

### 9.6 화면 개편 [기록 — ADR-0028~0032는 2026-12-07에 ADR-0044·0046으로 대체됨. ADR-0033~0036은 반려. 지금의 설계는 §12.4]

> 사용자 요청(2026-12-04: 세로 기본, 3D 무대, 사실적인 에셋, 귀여운 UI)에 대한 결정이다. **이 절이 화면 개편의 기준**이며,
> §9.1~§9.5와 다른 곳(기준 화면 960×600dp, "마주 앉는 배치는 화면 설계의 결정")은 이 절이 이긴다. 최소 크기·문구 원칙은 그대로다.
> 수치(줄 높이, 96dp, 키보드 높이, 성능 목표)는 제안값이며 실기기에서 잰 뒤 고친다. 자세한 내용과 대안 비교는 각 ADR에 있다.
> 구현이 끝나면 이 절의 내용을 §2·§3.3·§8.2·§9.1~§9.5에 옮긴다.
>
> **1단계 기기 점검 뒤의 보완(2026-12-04)**: 아래 "1단계 보완" 소절이 ADR-0028의 대결 화면 배치 일부를 바꾼다
> (ADR-0033·0034·0035·0036 — **제안 상태**, 구현 반영 여부는 그 소절의 머리에). 아래 표·목록에서 바뀐 곳에는 그 ADR 번호를 달았다.
> ADR-0028 본문은 고치지 않았다.

**한눈에**

| 주제 | 결정 | ADR |
|---|---|---|
| 방향·기준 화면 | **세로 기본 + 가로 허용**(거꾸로 세로는 없음). 배치 2벌: 세로 설계 최소 **360×640dp**, 가로 설계 최소 640×360dp(실기기 확인은 약 751×475dp). 배치는 화면 크기에서 계산한다 | ADR-0028 |
| 대결 화면(세로) | 위에서부터 ① 위 줄(그만하기, 선수 배지) 또는 점수 한 줄 ② 무대(남는 높이) ③ 단어 카드 ④ 허용 첫 글자·남은 시간 ⑤ 안내 ⑥ 입력 줄 → 키보드. 무대가 96dp보다 작아지면 입력 중에는 접고 **연출 때 펼친다**. 자리가 모자라면 정한 순서로 접는다("1단계 보완") | ADR-0028, 제안 ADR-0033 |
| 대결 화면(가로) | 키보드 없음: 위 줄 / 무대 / 단어 줄 / 안내 / 입력 줄. 키보드 있음(또는 들어가지 않음): **가로 좁은 배치** — 오른쪽 열 [차례 글 / 남은 시간], 왼쪽 [단어 \| 첫 글자], 입력 줄은 키보드 바로 위, 위 줄·무대는 숨김(높이가 넉넉하면 보임). 그것도 들어가지 않으면: 가로 키보드 배치가 들어가지 않는 기기(배치 계산으로 판단 — 640×360dp급)는 대결 화면만 세로 고정, 그 밖에는 회전 안내 카드. 연출 때는 무대를 보인다 | ADR-0028, 제안 ADR-0033·0035 |
| 세로 좁은 폭의 입력 줄 | 내용 폭 약 420dp 미만: 입력 줄은 [입력창]["내기"], '모르겠어요'는 ④ 줄의 남은 시간 옆(폭 360dp에서는 남은 시간 아래로 쌓음). 남은 시간 칸은 문구 없이 숫자·막대, 경고는 색 + 굵고 큰 숫자 + 막대 테두리. 입력 글자 4자 이상 보임(극단 경우만 약 88dp) | 제안 ADR-0036 |
| `WrongStartChar` 문구 | "첫 글자가 달라요. 이 글자로 시작해 볼까요?"로 바꾸는 제안(칩의 위치와 무관하게 참). 승인 전에는 `game-rules.md` §9의 "아래 글자로"가 기준 | 제안 ADR-0037 |
| 겹침 | 대결 화면의 칸은 **겹치지 않는다(예외 없음)**. 입력 중 늘 보이는 것: 입력 줄, 차례 글, 남은 시간, 허용 첫 글자, 떠 있는 안내 | 제안 ADR-0033 |
| 연출 중 | 남은 시간·④·단어 칸을 숨기고 무대를 펼친다. 안내 카드는 보인다 | 제안 ADR-0034 |
| 회전 | 회전은 배치만 바꾼다. 대결 상태, 입력 중인 글자, 타이머, 떠 있던 안내·확인 창이 유지된다. 엔진에 명령이 가지 않는다. 키보드는 1.2초 동안 되살리기를 시도하고 안 되면 키보드 없는 배치 | ADR-0028 §6, 제안 ADR-0033 §7 |
| 마주 앉는 배치(§9.5의 열린 항목) | **범위 밖**(기기 키보드를 뒤집을 수 없다) | ADR-0028 |
| 3D 무대 | URP(새 Unity 패키지), 색 공간 Linear. UI 캔버스는 지금처럼 Overlay, 3D 카메라의 화면 영역을 무대 칸에 맞춘다. `IBattleStage`는 그대로 | ADR-0029 |
| 성능 | 60fps 목표, 하한 30fps. 실시간 조명 1개, 그림자 1개(낮은 등급에서는 끔), 후처리 없음 | ADR-0029 |
| 에셋 | 1차 탱크 무대는 기본 도형과 코드로 만든 메시로 조립(외부 모델 없음). 외부 무료 에셋은 팩마다 라이선스 확인 → 사용자 승인 | ADR-0030 |
| 표현 수준 | 장난감 디오라마: 사실적인 것은 재질·조명, 대상은 장난감. 실제 군용 묘사·위장 무늬·손상 표현 금지. `CLAUDE.md` §6 문구를 바꾼다 | ADR-0031 |
| UI 모양 | "말랑한 스티커": 둥근 모서리, 3dp 테두리, 6dp 턱, 누르면 들어감. 색·형태 토큰 표는 ADR. 그 위에 동물 테마(바탕색·무늬·귀 장식·마스코트)를 얹는 제안이 있다 — §9.7 | ADR-0032, 제안 ADR-0039·0040 |
| 글꼴 | 단어·입력·안내는 Noto Sans KR 유지(11,172자 — §9.2). 제목·버튼에만 둥근 글꼴 1종(후보 Jua, 라이선스 확인 뒤), Noto를 대체 글꼴로 건다. 그 글꼴을 원주체로 바꾸는 제안이 있다 — §9.7 | ADR-0032, 제안 ADR-0038 |
| 아이콘 | 기호 글자 대신 그림 아이콘. 아이콘만 있는 버튼 없음(항상 글과 함께) | ADR-0032 |

**바뀌지 않는 것**: §9.1의 최소 글자 크기, §9.3의 터치 영역·간격, §9.4의 거절 문구 원칙, 대비 4.5:1, 엔진·계약·ABI 2.
판정은 Rust, 화면은 표시만(P1). 프레임 속도는 규칙에 영향을 주지 않는다(시간은 `Tick`).

**Unity 쪽 구조**

```
Battle 장면
├── UI 캔버스 (Screen Space - Overlay, DpCanvasScaler)
│     ├── ① 위 줄  ③ 단어 카드  ④ 글자·시간  ⑤ 안내  ⑥ 입력 줄
│     └── ② 무대 칸 (StageViewport — 빈 칸, 화면 좌표만 알려 준다)
└── StageRoot (3D)
      ├── StageCamera (화면 영역 = 무대 칸)
      ├── 조명 1개
      └── <종목>Stage : IBattleStage
```

- 배치 계산은 순수 함수로 둔다: (화면 dp, 안전 영역, 키보드 높이) → 각 줄의 사각형과 무대 접힘 여부. 방향은 "폭 ≥ 높이면 가로"로 판단한다.
  회전·창 크기 변경 때는 화면 요소를 새로 만들지 않고 위치만 옮긴다(입력창의 글자·초점이 남는다). `BattleSession`은 회전을 모른다.
- 연출 상태도 순수 함수로 둔다: (hits, hitsToWin, 종료 종류) → 얼룩 수·풍선·기울기. 3D 물체는 그 값을 그리기만 한다.
- 구현된 배치 함수(`BattleLayout.Compute`)의 입력은 위에 더해 **연출 중인가, 확인 창이 떠 있는가, 화면이 잰 글자 크기**
  (안내 높이, 단어·차례 글의 줄 수, 문구 폭 — 폭에 따라 달라지므로 "폭 → 값" 함수로 받는다)다. 출력은 각 칸의 사각형과 보임 여부, 배치 종류
  (`Portrait` / `Landscape` / `LandscapeKeyboard` / `RotatePrompt`)다. 키보드 높이는 `KeyboardHeightFilter`(순수)가 걸러서 준다.

**1단계 보완 — 기기 점검 뒤 바뀐 대결 화면 규칙** [제안 ADR-0033~0037]

> 상태: 다섯 ADR 모두 `제안`이다. 1~6·8·9, 회전 안내 카드, 7의 세로 고정 판단·시작 대기·대기 배치, 10의 좁은 폭 배치(나란히/쌓기)는 구현에 반영돼 있다(architect가 코드를 읽어 확인).
> **architect가 구현을 확인하지 않은 것**: 7의 "대기 배치 2초 뒤 회전 안내", 10의 "'모르겠어요' 자리를 안내 유무로 옮기지 않는다"·경고 표시(굵게·크게 + 테두리)·극단 경우,
> 4의 카드 안 순서, 닉네임 "펭귄"(§9.5). 11(ADR-0037)은 승인 전이라 코드는 "아래 글자로" 그대로다.
> ADR-0035·0036은 오케스트레이터가 "사용자 상시 지시(추천안으로 진행)에 따른 채택"으로 전달했다 — 승인 기록은 오케스트레이터가 한다.

기기에서 잰 값(갤럭시 폴드 바깥 화면, 2026-12-04, 오케스트레이터 전달):

| 항목 | 잰 값 | ADR-0028 §4의 가정 |
|---|---|---|
| 바깥 화면 세로 | 475 × 751dp | 475 × 751dp |
| 세로 키보드 높이(키보드의 도구 줄·내비게이션 줄 포함) | **약 382dp** | 약 290dp |
| 키보드 위에 남는 높이 | 약 369dp | 약 460dp |
| 바깥 화면 가로 | 약 751 × 475dp | 약 751 × 475dp |
| 가로 키보드 높이 | **약 226dp** | (가정값 없음) |
| 가로에서 키보드 위에 남는 높이 | **약 249dp** — 가로 좁은 배치에 필요한 약 229dp 이상 | — |

세로는 키보드 위가 가정보다 약 90dp 낮다. ADR-0028 §4의 "입력 중 무대 보임(작게)"은 이 화면에서 맞지 않고(①③④⑤⑥ 합 약 344dp), 아래 규칙이 필요해졌다.
`TouchScreenKeyboard.area`가 0을 줄 때 쓰는 비율은 세로·가로 모두 화면 높이의 0.5다(세로는 이 기기에서 1972px 가운데 약 1004px로 잰 값에 맞췄다).

1. **겹침 예외는 없다** [ADR-0033 §1]. 어느 두 칸도 겹치지 않는다. ADR-0028 §5의 "안내가 단어 줄을 덮는다"는 없앴다.
2. **입력 중 늘 보이는 것** [ADR-0033 §2]: 입력 줄, 차례 글, 남은 시간, 허용 첫 글자(④ 줄 또는 안내 카드 안의 칩), 떠 있는 안내.
3. **접는 순서(세로)** [ADR-0033 §3] — 처음으로 들어가는 배치를 쓴다:

   | 순서 | 접는 것 |
   |---|---|
   | 1 | 빈 안내 자리(안내가 없을 때의 ⑤). 점수 한 줄까지 들어갈 때만 비워 둔다 |
   | 2 | 안내 카드의 다시 띄운 단어 줄(문구·첫 글자 칩은 남는다. §9.4의 3은 "실어 준 때만 띄운다"이지 "반드시 띄운다"가 아니다) |
   | 3 | (안내가 첫 글자 칩을 보일 때만) ④ 줄을 접고 남은 시간을 단어 카드 옆으로 |
   | 4 | 단어 카드의 단어 — 차례 글만 남긴다 |
   | 5 | 안내 판의 높이를 남는 만큼으로 줄인다(마지막 수단, 글자는 줄이지 않는다) |

4. **허용 첫 글자 칩은 항상 보인다** [ADR-0033 §4]. `WrongStartChar` 안내 때는 안내 카드 안, 문구 바로 아래에 둔다 — 문구 "아래 글자로 시작해 볼까요?"가
   사실이 되게. 안내 카드 안의 순서는 **문구 → 허용 첫 글자 칩 → 낸 단어(다시 띄운 단어 줄)** 다.
   그 밖에는 ④ 줄(가로는 단어 줄의 오른쪽 칸). 값은 엔진의 `next_chars` 그대로다.
   - **예외 하나**: 가로 좁은 배치에서 안내 판의 높이를 줄여야 할 때는 칩이 잘리지 않게 카드 밖 첫 글자 칸(오른쪽 위)으로 뺀다. 이때 "아래 글자로"가 틀린다 → 11.
5. **점수 한 줄** [ADR-0033 §5]: 입력 중 ① 위 줄(56dp)이 들어가지 않으면 [이름 | n / 3] 두 개를 한 줄(18dp 글자, 30dp)로 보인다.
   "그만하기"는 숨고, 키보드를 내리면 위 줄과 함께 보인다. 점수 한 줄도 안 들어가면 숨긴다.
   - **교사 안내에 넣을 한 줄**: "키보드를 내리면 그만하기가 보여요". 교사용 안내 문서는 아직 없다 — 만들 때 이 줄을 넣는다(어디에 실을지는 그때 정한다).
6. **가로 좁은 배치** [ADR-0033 §6]: 오른쪽 열 [차례 글 / 남은 시간]은 늘 같은 자리. 안내가 뜨면 단어 자리에 안내(첫 글자 칸은 남김),
   `WrongStartChar` 안내면 왼쪽 전체가 안내. 입력 줄 72dp, 모자라면 64dp.
7. **가로 좁은 배치도 들어가지 않을 때** [ADR-0035]:
   - **가로 키보드 배치가 들어가지 않는 기기는 대결 화면만 세로로 고정한다.** 기준은 따로 정한 숫자(이전 제안: 짧은 변 약 400dp 미만)가 아니라 **배치 계산**이다:
     "가로로 들고 키보드를 띄웠을 때 가장 가벼운 입력 중 화면(안내 없음, 차례 글 한 줄, 입력 줄 72dp)의 가로 좁은 배치가 들어가는가"(구현 상수로는 키보드 위 약 229dp).
     가로 키보드 높이는 그 기기에서 잰 값, 없으면 짧은 변 × 0.5. 판단은 순수 함수(`BattleOrientation`)이고 화면 크기가 바뀔 때마다(폴드) 다시 한다.
     폴드 바깥 화면(가로 키보드 약 226dp, 위 약 249dp)은 **고정이 걸리지 않는다.** 640×360dp급(키보드 180dp로 어림, 위 180dp)은 고정된다. Title·Setup·Result는 돌아간다.
   - **시작 대기**: 고정이 필요한데 가로로 든 채 대결에 들어오면, 화면이 세로가 될 때까지 **최대 2초** 기다린 뒤 `StartMatch`를 보낸다. 그동안 `Tick`이 없어 30초를 쓰지 않는다.
   - **그 밖에 들어가지 않는 경우**(판단 뒤 키보드가 더 높아진 때, 안내·두 줄 차례 글로 모자란 때 등)에는 **회전 안내 카드**
     [차례 글 / "화면을 세로로 돌려 주세요" / "키보드 닫기" 버튼]를 띄우고 **남은 시간은 옆에 보인다.**
     버튼은 키보드만 내린다. 엔진에 명령이 가지 않고 **시간은 계속 흐른다**(규칙 불변 — P1, ADR-0004).
   - **세로 고정이 듣지 않는 환경(창 나눔 등)의 안전망**: 고정했는데도 가로로 그려지는 동안에는 대기 배치(차례 글·남은 시간만, 입력 줄은 보이지 않고 제출이 막힘)를 쓰되
     **최대 2초**만 쓰고, 그 뒤에도 가로면 회전 안내 카드로 넘긴다. 대결 중이면 그 사이에도 시간은 흐른다.
8. **연출 중** [ADR-0034]: 남은 시간·④·단어 칸을 숨기고 무대를 펼친다. 안내 카드(타격 원인 안내 등)는 보인다.
   자리가 모자라면 입력 줄 자리까지 쓴다(입력은 막혀 있고 입력창 객체는 그대로다). 가로는 [무대 | 안내]로 나란히 둘 수 있다.
9. **키보드를 연 채 돌렸을 때** [ADR-0033 §7]: 1.2초 동안 "열림"으로 보고 입력창을 다시 활성화해 본다(0.3초 간격). 안 되면 키보드 없는 배치.
   입력 중인 글자는 남는다. 일부러 닫은 때(확인 창, "키보드 닫기")는 되살리지 않는다.
10. **세로 좁은 폭(내용 폭 약 420dp 미만)의 입력 줄** [ADR-0036]: ⑥ 입력 줄은 **[입력창]["내기"]** 만 두고, '모르겠어요'는 한 줄 위 —
    ④ 줄의 남은 시간 옆 — 으로 올린다. 기준은 **입력창에 입력 글자 4자 이상이 보이는 것(글자 칸 약 176dp 이상)** 이다(이전: 폭 360dp에서 48~88dp).
    자리를 내기 위해 좁은 폭에서는 남은 시간 칸의 문구("남은 시간", "시간이 얼마 안 남았어요")를 빼고 **색·숫자·막대**로 보인다.
    '모르겠어요'는 남은 시간 칸과 함께 다니고(접는 순서 3에서도) 입력 중에는 늘 보인다. 넓은 세로와 가로는 그대로다(입력 줄에 버튼 둘).
    - **자리의 규칙**: '모르겠어요'의 자리는 **폭과 키보드 높이로만** 정한다. 한 차례 안에서 안내가 떴는지에 따라 옮기지 않는다.
    - **폭 360dp의 ④ 줄**: 한 줄에 들어가지 않아 [첫 글자 칩(3개면 두 줄) | 남은 시간 위 · '모르겠어요' 아래]로 쌓는다(구현 반영).
    - **극단 경우**(폭 360dp + 키보드 약 300dp 이상): '모르겠어요'를 입력 줄에 두고 입력창 글자 칸 **약 88dp를 이 경우에만 허용**한다(친 글자의 끝이 보이게).
      이때 모자라는 약 6dp는 칸 사이 여백으로 흡수하고, 판의 안쪽 여백만 잘리는 것을 허용한다(글자·칩·버튼은 잘리지 않고 칸은 겹치지 않는다).
    - **좁은 폭의 경고**(`TimerWarning` 뒤): 색만이 아니라 **숫자를 굵게·크게 + 막대에 테두리**(§9.4의 7).
11. **`WrongStartChar` 문구** [ADR-0037 — 제안, 승인 전]: "첫 글자가 달라요. **이 글자로** 시작해 볼까요?"로 바꾼다. 칩이 카드 안 아래에 있든 옆 칸에 있든 참이고,
    첫 글자 칸의 제목 "이 글자로 시작해요"와 같은 말이다. 승인되면 `game-rules.md` §9, `GameText`, `BattleSessionRejectTests`, `wordchain-cli`의 `render.rs`를 함께 고친다.
    승인 전의 기준 문구는 `game-rules.md` §9("아래 글자로")다.

그 밖에 고친 것(ADR 없이 — 이 문서의 기준 안에서 정한 화면 설계):

| 항목 | 내용 | 근거 |
|---|---|---|
| 차례 글 | 24dp(§9.1에 줄을 더함) | 누구 차례인지는 색만으로 알리지 않는다(ADR-0028 §4) |
| 빈 점수 칸 | 속이 빈 **고리**, 성공은 채운 원 — 색이 아니라 모양으로 다르다. 옆에 숫자("1 / 3")도 보인다 | §9.4의 7(색만으로 구분하지 않는다) |
| 스크롤 칸 | 넘치면 **글자 없는 스크롤 단서**(오른쪽 막대 + 아래쪽이 흐려지는 띠)로 아래에 더 있음을 알린다 | ADR-0028 §3("넘치면 스크롤") |
| 최근 단어 기록(무대 위 "이번 판 단어" 한 줄) | 넘치면 **오래된 단어부터** 자른다. 가장 최근 단어는 늘 보인다. 무대가 넉넉할 때만 보인다 | 화면 설계. 수락된 단어만이므로 §9.4의 3에 걸리지 않는다 |

새 문구(화면 설계의 것, `GameText`. **`kid-safety-reviewer` 검토 중** — 결과에 따라 바뀔 수 있다):

| 곳 | 문구 | 메모 |
|---|---|---|
| 입력창 안내 | 단어를 써요 | 좁은 세로 입력창에서 잘리지 않게 줄였다 |
| 회전 안내 카드 | 화면을 세로로 돌려 주세요 | ADR-0035 §2 |
| 회전 안내 카드의 버튼 | 키보드 닫기 | ADR-0035 §2 |
| (화면 문구 아님) 교사 안내 | 키보드를 내리면 그만하기가 보여요 | 위 5. 실을 곳 미정 |

**단계 계획** — 각 단계는 ③ 구현 → ④ 검증을 따로 거친다. 앞 단계가 끝나야 다음으로 간다.

| 단계 | 내용 | 담당 | 끝나는 조건 |
|---|---|---|---|
| 0. 사전 확인 | 실기기에서 키보드 높이·읽는 방법(ADR-0028 §5), URP 시험 빌드의 APK 증가·프레임 속도·권한 검사(ADR-0029 §5), 글꼴·아이콘·에셋 후보의 라이선스 확인 | `unity-client`(측정), 오케스트레이터·사용자(라이선스 문서 확인) | 측정값을 ADR·§8.2에 적음. ⚠️ 항목이 닫힘 |
| 1. 세로 배치 + 회전 | 세로 허용, 세로 기준 화면 360×640dp, 모든 화면에 세로 배치를 더한다(지금의 2D 탱크 무대를 무대 칸에 그대로 둔다). 가로는 지금의 키보드 배치를 기준으로 정리한다. 회전 유지 요구(ADR-0028 §6). 실기기 문제(글자 사라짐, 선수 카드)를 먼저 푼다 | `unity-client` → `qa-rules`·`kid-safety-reviewer` | EditMode 통과 + 아래 스크린샷 목록 |
| 2. 귀여운 UI | 색·형태 토큰, 누름 움직임, 아이콘(코드 도형부터), 배경. 둥근 글꼴은 라이선스 확인이 끝났을 때만. **아직 구현 전이다(2026-12-07 architect가 코드로 확인). 제안 ADR-0038~0040이 승인되면 이 단계를 §9.7의 작업 단위 2a~2f로 나눠 한다** | `unity-client` → `kid-safety-reviewer` | 대비·글자 검사 통과 + 스크린샷 검토 |
| 3. 3D 탱크 무대 | URP, 장난감 탱크(코드 조립), 물풍선·얼룩·풍선 연출. 구현 전에 모양 설명을 `kid-safety-reviewer`가 먼저 본다 | `unity-client` → `kid-safety-reviewer` | 프레임 속도·APK 크기 측정 + 연출 검토 |
| 4. 다른 종목 | 팔씨름·줄다리기(캐릭터를 코드 조립으로 낼 수 있는지 판단, 안 되면 ADR-0030 §2 절차) | `unity-client`, architect(필요 시) | 종목마다 `battle-mode` 체크리스트 |

**EditMode 테스트(추가)**

| 대상 | 확인 |
|---|---|
| 배치 계산 | 세로 360×640, 475×751, 600×960, 800×1280dp와 가로 640×360, 751×475, 960×600, 1280×800dp에서 키보드 있음/없음 각각: **어느 두 칸도 겹치지 않음(예외 없음 — 제안 ADR-0033. 이전: 가로 키보드 배치에서 안내가 단어 줄을 덮는 것은 허용)**, 입력 줄이 키보드 바로 위, 최소 크기 지킴, 96dp 규칙, 안전 영역 밖에 누를 것이 없음. 안내 없음/짧음/김/`WrongStartChar`, 단어·차례 글 1~2줄을 섞는다 |
| 접는 순서(제안 ADR-0033) | 높이를 줄여 가면 "1단계 보완"의 순서대로만 접힌다. 어느 단계에서도 입력 줄·차례 글·남은 시간·첫 글자(④ 또는 안내 카드 안)가 보인다. 위 줄이 안 들어가면 점수 한 줄, "그만하기" 칸은 빔 |
| 연출 배치(제안 ADR-0034) | 연출 중에는 남은 시간·④·단어 칸이 비고 안내 칸은 남는다. 연출이 끝나면 남은 시간 칸이 다시 있다 |
| 방향 고정·회전 안내(제안 ADR-0035) | 방향 기준(순수 함수, 배치 계산): 751×475 + 가로 키보드 226 → 고정 없음, 640×360 + 키보드 180 → 세로 고정, **짧은 변 400dp라도 키보드 위가 넉넉하면 고정 없음**, 잰 값이 없으면 짧은 변 × 0.5, 짧은 변이 바뀌면 잰 값을 버림. "고정 판단이 참 ⇔ 가장 가벼운 요청에서 `RotatePrompt`". 시작 대기: 고정 + 가로면 2초 전에는 시작하지 않고(그동안 명령 없음) 2초부터 시작. 대기 배치는 2초 뒤 `RotatePrompt`. 가로 좁은 배치가 안 들어가는 요청 → `RotatePrompt`, 카드와 남은 시간 칸이 겹치지 않는다. "키보드 닫기"·안내 표시·방향 고정으로 보낸 명령 목록이 바뀌지 않고 `Tick`이 계속 간다 |
| 좁은 폭 입력 줄(제안 ADR-0036) | 세로 내용 폭 420dp 미만에서 입력창 글자 칸 ≥ 176dp(극단 경우 — 360dp + 키보드 약 300dp 이상 — 만 ≥ 88dp), '모르겠어요'·"내기" ≥ 64dp, 간격 ≥ 8dp, 겹침 없음. **같은 폭·키보드 높이에서 안내 유무를 바꿔도 '모르겠어요'가 같은 쪽에 있다.** 폭 360dp: 오른쪽 열이 [남은 시간 위 / '모르겠어요' 아래], 칩 3개면 두 줄. 접는 순서의 모든 단계에서 '모르겠어요'가 보인다(연출 중에는 없음). 남은 시간 칸에 문구가 없고 숫자·막대가 있다. 경고 상태에서 숫자 굵기·크기와 막대 테두리가 달라진다. 420dp 경계 양쪽 |
| 거절 문구(제안 ADR-0037 — 승인 뒤) | `WrongStartChar` 문구가 "첫 글자가 달라요. 이 글자로 시작해 볼까요?". 거절 문구에 방향을 가리키는 말("아래", "위", "옆" 등)이 없다 |
| 안내 카드 안 순서(제안 ADR-0033 §4) | 문구 → 허용 첫 글자 칩 → 낸 단어 |
| `KeyboardHeightFilter`(제안 ADR-0033 §7) | 회전 직후 "안 보임" → 1.2초 동안 열림 유지 + 재활성화 요청, 그 뒤 0. 옛 방향 값 걸러냄. 일부러 닫으면 되살리지 않음 |
| 최근 단어 기록, 스크롤 단서 | 넘치면 오래된 단어부터 빠지고 가장 최근 단어가 남는다. 내용이 칸보다 길 때만 단서가 보인다 |
| 회전 | 세로 → 가로 → 세로로 화면 크기를 바꿔도 `BattleSession`의 상태와 보낸 명령 목록이 같고, 입력 문자열·안내·확인 창 상태가 같다. 같은 크기로 돌아오면 같은 배치 |
| `DpCanvasScaler` | 방향별 기준 화면의 배율 |
| 색 대비 | `UiColors`의 (글자색, 바탕색) 짝이 4.5:1 이상 |
| 글꼴 | 둥근 글꼴로 쓰는 문구의 글자가 모두 그 글꼴에 있는지, Noto가 대체 글꼴로 걸려 있는지 |
| 버튼 | 턱·테두리를 더해도 터치 영역이 64/48dp 이상 |
| 연출 상태 | 타격 0~N, `hits_to_win` 3·5, 승자 있음/없음(ADR-0027), 같은 값 두 번 → 같은 상태 |
| 코드 메시 | 정점·삼각형 수가 상한 이하, 무대 합계가 ADR-0029의 상한 이하 |
| 지금 있는 것 | `UiSizes` 최소값, `GameTextTests`, `BattleSession*` — 그대로 통과 |

**실기기 스크린샷 확인 목록** (지금 가진 폴드의 바깥 화면·안쪽 화면, 가능하면 태블릿 1대 — **세로와 가로 각각**)

1. Title: 제목·"시작"이 안전 영역 안에 있고 잘리지 않는다.
2. Setup 1·2·3쪽: 모든 글자가 보인다(작은 칸에서 글자가 사라지지 않는다). [이전][다음]이 항상 보인다.
3. Setup 3쪽에서 금지어 입력 중: 키보드가 떠도 입력창이 보인다.
4. Battle, 키보드가 뜬 상태: 입력 줄(키보드 바로 위), 차례 글, 남은 시간, 허용 첫 글자가 **항상** 보이고 칸끼리 겹치지 않는다.
   자리가 되면 세로는 ①③④⑤⑥ 모두, 모자라면 접는 순서대로(위 줄 대신 점수 한 줄 포함). 이어야 할 단어는 보일 때 48dp 이상. (제안 ADR-0033)
5. Battle, 거절 안내가 뜬 상태: 문구가 잘리지 않고 입력창·남은 시간을 가리지 않는다. 숨김 사유에서 입력창이 비어 있다(§9.4의 3).
   `WrongStartChar`에서는 첫 글자 칩이 안내 카드 안, 문구 아래에 있다.
6. Battle, 긴 단어(7자 이상): 두 줄로 나뉘고 48dp를 지킨다.
7. Battle, 타격 연출: 무대가 펼쳐지고 연출이 끝나면 접힌다. 선수 배지의 점수가 맞다. **연출 중에는 남은 시간 숫자가 보이지 않는다**
   (시간 초과 직후 "1초"가 남아 보이지 않는다 — 제안 ADR-0034). 타격 원인 안내는 보인다.
8. '모르겠어요' 확인 창, "그만하기" 창: 키보드 위 영역에 다 들어오고 두 버튼이 떨어져 있다.
9. Result: 승리(`hits_reached`)와 승자 없는 종료(`forfeit`)의 화면.
10. 3D 무대(단계 3): 장난감으로 보이는지, ADR-0031의 금지 항목이 없는지, 프레임 속도.
11. Battle, 가로 키보드 배치가 들어가지 않는 기기(360×640dp급): 가로로 든 채 대결에 들어가면 세로로 서고 30초가 온전히 남아 있다. 대결을 나가면 다시 돌아간다.
    대결 화면에 회전 안내 카드가 나오지 않는다. 폴드 바깥 화면은 고정되지 않고 가로 좁은 배치가 보인다. 가로 좁은 배치가 안 들어갈 때는 회전 안내 카드(차례 글, 문구, "키보드 닫기")와
    그 옆의 남은 시간이 보이고 시간이 줄어든다. 창을 나눠 쓸 때 대기 배치가 2초 넘게 남지 않는다(제안 ADR-0035). **360×640dp급 실기기에서는 아직 확인하지 않았다.**
13. Battle, 세로 폭 360dp급: 입력창에 4자 단어가 다 보인다(키보드가 약 300dp 이상이면 글자 끝이 보인다). '모르겠어요'가 남은 시간 아래에 있고 "내기"와 헷갈리지 않으며,
    안내가 뜨고 사라져도 자리가 바뀌지 않는다. 남은 시간 칸에 문구가 없어도 남은 시간으로 알아보고, 시간이 얼마 안 남았을 때 숫자가 굵고 커지며 막대에 테두리가 생긴다(제안 ADR-0036).
12. 빈 점수 칸이 고리, 성공이 채운 원으로 보인다. Setup의 넘치는 칸에 스크롤 단서가 보인다. 최근 단어 기록의 맨 끝이 가장 최근 단어다.

**실기기 확인 목록 — 회전** (ADR-0028 §6. 세로 → 가로, 가로 → 세로 양쪽으로)

1. 글자를 치던 중에 돌린다 → 친 글자가 남는다. 키보드는 1.2초 안에 다시 뜨거나, 안 뜨면 키보드 없는 배치가 되고 입력창을 누르면 뜬다
   (어느 쪽이든 입력 줄이 키보드에 가리지 않는다 — 제안 ADR-0033 §7. 이전: "키보드가 떠 있다").
2. 남은 시간이 흐르는 중에 돌린다 → 숫자가 이어서 줄어든다(다시 30초가 되지 않는다).
3. 거절 안내가 떠 있을 때 돌린다 → 안내가 남는다. 숨김 사유로 비운 입력창은 비어 있는 채다.
4. '모르겠어요' 확인 창이 떠 있을 때 돌린다 → 창이 남고 아무것도 눌린 것으로 처리되지 않는다.
5. 타격 연출 중에 돌린다 → 연출이 한 번만 보이고 점수가 맞다.
6. Setup 3쪽에서 금지어를 넣은 뒤 돌린다 → 넣은 값이 남는다.
7. 폴드를 접었다 편다(바깥 ↔ 안쪽 화면) → 위와 같다.
8. 기기의 회전 잠금을 켠다 → 돌려도 바뀌지 않는다.

> ⚠️ 확인 필요(이 절의 수치): 키보드 높이, 96dp 기준, 성능 목표, 색 대비 손계산은 모두 제안값·가정값이다. 단계 0에서 재고 고친다.
> 가로 640×360dp에서 키보드 배치가 들어가는지, 회전 뒤 조합 중이던 글자가 남는지도 실기기에서 확인한다(ADR-0028).
>
> ⚠️ 확인 필요(1단계 보완): 세로 키보드 약 382dp는 **기기 한 대·키보드 앱 하나**에서 잰 값이다. 가로 키보드 약 226dp도 같은 기기 한 대의 값이다.
> 360×640dp급 기기와 태블릿에서는 접는 순서·회전 안내를 확인하지 않았다(EditMode 계산뿐). 새 문구 셋은 `kid-safety-reviewer` 검토가 끝나지 않았다.

### 9.7 꾸밈 글꼴(원주체)과 동물 테마 [기록 — ADR-0038·0039·0040은 반려(2026-12-07). 원주체는 §12.7(ADR-0046), 동물 테마는 MVP에 없다]

> 사용자 요청(2026-12-07): 최상위에 둔 글꼴 파일(`cts_6554_file03.zip`)을 쓰고, 버튼·배경·구성을 귀여운 동물 느낌(토끼, 강아지, 코끼리 등)으로 만들고,
> 설정에서 동물을 고를 수 있게 한다. 세 ADR 모두 **제안**이며 이 절은 승인 전의 설계다. 승인되면 §9.6의 단계 2가 이 절의 작업 단위로 바뀐다.
> §9.1~§9.5의 최소 크기·문구 원칙, §9.6의 배치 규칙, 엔진·계약·ABI 2는 **바뀌지 않는다.** 수치는 제안값이다.
>
> **2026-12-07 `kid-safety-reviewer`의 구현 전 검토를 반영했다**(세 ADR의 "검토 반영" 절). 반영한 선택은 모두 **추천안 채택, 사용자 승인 대기**이며 세 ADR의 상태는 제안 그대로다.
> 바뀐 것: 강아지 눈가 얼룩 삭제·세 얼굴의 웃는 입·코끼리 코, 닉네임 "토끼" → "수달", 결과 화면 마스코트의 자리, 토끼 바탕을 민트로, 꾸밈 글꼴의 글자 범위·대비·대결 화면 버튼, 이름 규칙, 단계 3의 동물 조건.

**한눈에**

| 주제 | 제안 | ADR |
|---|---|---|
| 꾸밈 글꼴 | ADR-0032의 "둥근 글꼴" 자리에 **원주체 Regular** — 확실히 맡는 것은 **32dp 이상의 제목·쪽 제목·결과 문구**(·의성어). Title·Setup·Result의 버튼 글자는 원주체로 시작하되 검토에서 가늘면 Noto Bold로. **대결 화면의 버튼("내기", '모르겠어요' 등)은 스크린샷 검토 통과 전까지 Noto Bold.** Jua는 그 자리에서 뺀다(파일은 원주체 라이선스 확인 때까지 예비) | ADR-0038 §1·§3 |
| 꾸밈 글꼴을 쓰는 글 | **코드에 적힌 고정 문구만**(`GameText`의 꾸밈 글꼴 문구 목록과 글자 그대로 같은 글). 단어·입력·안내·닉네임·숫자를 끼운 글·이어 붙인 글은 Noto. **인쇄 가능한 ASCII와 외곽선 있는 한글 밖의 글자(말줄임표, 가운뎃점, 줄표, 화살표, 이모지 등)가 하나라도 든 문구는 문구 전체가 Noto** | ADR-0038 §1 |
| 꾸밈 글꼴의 대비 | 색 버튼 위 흰 글자 **4.5:1 이상. 큰 글자 3:1 예외 없음**(굵기가 하나) | ADR-0038 §1의 6 |
| 글꼴 에셋 | 외곽선 있는 글자만 담은 **정적(Static)** 에셋 + Noto를 대체 글꼴로. 가짜 굵게 없음. 파일이 없으면 Noto Bold로 그린다 | ADR-0038 §2 |
| 라이선스 | 묶음에 라이선스 문서가 없다. **공식 문서 확보가 출시 조건.** 확보 전에는 확인된 사실만 표기하고 글꼴 파일을 커밋하지 않는다(권장) | ADR-0038 §4 |
| 테마가 바꾸는 것 | 화면 바탕색, 배경 무늬, 장식 색 둘, 귀 모양, 마스코트 얼굴. **버튼 색·선수 색·글자색·크기·배치·문구는 모든 테마에서 같다** | ADR-0039 §1 |
| 테마 | 강아지(기본, 크림 바탕·발바닥 무늬·처진 귀), 토끼(**연한 민트 바탕**·당근·긴 귀 — 분홍은 귀 안쪽·볼에만), 코끼리(연보라 회색·물방울·큰 귀, 상아 없음). 4번째 후보 고양이는 3종 검토 뒤 | ADR-0039 §2 |
| 얼굴 | 세 얼굴 모두 점 눈 + **작은 웃는 입**. 강아지는 눈가 얼룩 없음(얼룩은 한쪽 귀의 색으로). 코끼리 코는 끝이 위로 말려 올라가고 입은 따로. **눈 둘레에 색 면 없음** | ADR-0039 §2·§6 |
| 이름 | 테마 이름에 다른 말을 붙여 문구를 만들지 않는다. **테마 동물은 닉네임 목록에 넣지 않는다**(닉네임 6번 "토끼" → "수달") | ADR-0039 §6 |
| 장식 수준 | Title·Setup·Result: 바탕색 + 무늬 + 주 버튼 하나의 귀 + 마스코트. **Battle: 바탕색만**(무늬·귀·마스코트 없음, 확인 창·안내에도 없음) | ADR-0039 §4 |
| 그리는 방법 | 모두 코드(`ProceduralSprites` 도형 + `Image` 겹치기). 그림 파일·새 패키지 없음 | ADR-0039 §7 |
| 고르기 | 설정 1쪽 맨 아래 "화면 꾸미기" 묶음, 잠금 없음(**교실에서 써 본 뒤 Title로 옮길 수 있다**). 앱 전체에 하나. 누르면 바로 바뀜. 고른 것은 "골랐어요" 글자로도 표시(이름과 다른 글자 칸) | ADR-0040 §1 |
| 저장 | `PlayerPrefs`에 목록 번호 하나(`wordchain.ui.themeIndex`), 고른 즉시. 번호의 뜻은 고정(0 강아지, 1 토끼, 2 코끼리), 범위 밖이면 기본값 | ADR-0040 §3 |
| 엔진과의 관계 | 테마는 명령에 실리지 않는다. `MatchConfig`·`BattleMode`·`IBattleStage`와 무관. 대결 중에는 바꿀 수 없다 | ADR-0040 §2 |
| 무대(3D) | 이번 범위 밖. 테마에 따라 바뀌지 않는다. 무대에 동물을 올릴지는 단계 3의 모양 검토에서(ADR-0031의 "동물이 맞는 장면 금지" 그대로). **올린다면 두 선수 쪽에 같은 동물이거나 테마와 무관한 동물** — 동물이 한 선수에게 붙지 않게 | ADR-0039 §9 |

**글꼴 파일에 대해 확인된 사실**(오케스트레이터가 파일을 열어 확인해 전달, 2026-12-07 — architect는 직접 열지 않았다):
`원주체TTF Regular.ttf`(706,020 B)와 `원주체 Regular.otf`, 굵기 하나. 이름표의 저작권 줄 `© 2026 Wonju City Government. All Rights Reserved.`,
상표 줄 `Wonju TTF is a trademark of Wonju City Government.`, 제작 Tlab Inc.(이름표에 제작사의 웹 주소가 적혀 있다). 이름표에 라이선스 항목이 없고 묶음에 라이선스 파일이 없다.
cmap은 완성형 11,172자를 모두 가리키지만 **외곽선이 있는 한글은 2,350자뿐이고 나머지는 빈 글리프**다. 그 2,350자는 **KS X 1001 완성형 한글과 정확히 같다.**
외곽선 있는 글리프는 모두 **3,449개**이고 인쇄 가능한 ASCII 94자가 들어 있다. 목록은 `Assets/Fonts/Wonju/wonju-outlined-chars.txt`에 있다. (글리프 범위의 "확인 필요"는 이것으로 닫혔다.)

- 제작사의 웹 주소는 앱 크레딧(`FontCredits`)에 **싣지 않는다**(제작사 이름만). 라이선스 문서가 요구하면 그때 누를 수 없는 일반 글자로 넣는다(`CLAUDE.md` §6의 "외부 링크 없음").

> ⚠️ 확인 필요: 원주체의 라이선스 — **여전히 미확인**(라이선스 파일도 이름표의 라이선스 항목도 없다. 2차 출처는 SIL OFL 1.1이라 소개한다고 전달받았으나 공식 원문 미확인 — 근거로 쓰지 않았다. **공식 원문 확보가 출시 조건**),
> SDF 아틀라스로 바꿔 앱에 넣는 것이 허용되는지, Regular 한 굵기가 24~28dp 버튼 글자로 충분히 읽히는지, 정적 에셋이면 원본 TTF가 APK에 들어가지 않는지.

**빈 글리프가 정하는 규칙** (§9.2를 지키기 위한 것)

1. 원주체를 Dynamic 에셋으로 만들지 않는다. 글꼴이 "없는 글자도 있다"고 답하므로 대체 글꼴로 넘어가지 않고 **빈칸**으로 그려진다.
2. 정적 에셋에 넣는 글자 = 꾸밈 글꼴 문구 목록의 글자 ∩ (인쇄 가능한 ASCII 94자 + 외곽선 있는 한글 2,350자). 기준 목록은 `Assets/Fonts/Wonju/wonju-outlined-chars.txt`(글꼴 파일에서 뽑은 것, 손으로 고치지 않는다). 글꼴에 외곽선이 있어도 한글·ASCII가 아닌 글리프는 쓰지 않는다.
3. 꾸밈 글꼴 문구에 그 범위 밖의 글자가 **하나라도** 있으면 **EditMode 시험이 실패한다** — 그 문구는 목록에서 빼 **문구 전체를 Noto로** 그린다(또는 문구를 바꾼다). 예: 말줄임표, 가운뎃점, 줄표, 화살표, 이모지. 한 문구 안에서 글자 하나만 대체 글꼴로 섞여 보이는 것에 기대지 않는다.
4. 단어·입력창·거절 안내·닉네임에는 어떤 경우에도 쓰지 않는다.
5. 색 버튼 위의 흰 꾸밈 글꼴 글자는 대비 4.5:1 이상이다. 큰 글자 3:1 예외를 쓰지 않는다(굵기가 하나다).
6. 대결 화면의 버튼 글자("내기", '모르겠어요' 등)는 스크린샷 검토를 통과할 때까지 Noto Sans KR Bold다. 원주체는 32dp 이상의 제목·결과 문구에 쓴다.

**토큰 구조의 변경** (`unity-client`)

```
UiColors   기능 색(Text, Panel, Primary, Secondary, Good, Warning, Accent, …, Player[2]) — 모든 테마에서 같다. ADR-0032 §1의 값으로 맞춘다
           Background만 "현재 테마의 값"을 돌려준다
UiTheme    Id(번호), 이름 문구, Background, 무늬 종류, DecorFur, DecorInner, 귀 종류, 얼굴 구성   ← 기능 색·크기는 넣지 않는다
UiThemes   All(번호 순서 고정: 0 강아지, 1 토끼, 2 코끼리), Default, Current(앱 상태가 정한다)
UiSizes    그대로(Min* 불변). 장식의 크기 상수는 따로 둔다
KoreanFont 본문 글꼴(Noto) + 꾸밈 글꼴(원주체, 없으면 Noto)
GameText   꾸밈 글꼴 문구 목록, 새 문구("화면 꾸미기", 테마 이름)
```

**장식 규칙** (ADR-0039 §3·§5·§6 — 검사로 지킨다)

1. 바탕 위에 직접 놓이는 모든 글자색과 각 테마 바탕의 대비 4.5:1 이상. 무늬는 바탕보다 **밝게**(흰색 반투명) — 무늬 위에서도 대비가 낮아지지 않는다. 무늬와 바탕의 대비는 **약 1.15:1 이하**(눈에 띄지 않게).
   바탕의 휘도: 크림 약 0.912, 코끼리 약 0.908(잰 값 — 오케스트레이터 전달), 토끼 민트 `#EAFBF1` 약 0.93(architect 손계산, 재지 않음). "모두 약 0.91"이라는 이전 표현은 느슨했다 — **검사 T1이 기준**이다.
2. 장식 색은 파스텔(HSV 채도 0.45 이하, 명도 0.75 이상). 선수 색(파랑·주황)은 선수를 가리키는 것에만 쓰고 장식에 쓰지 않는다. 장식 색 위에 글자를 놓지 않는다.
   수치를 통과해도 장식·마스코트가 **어느 선수의 색으로 읽히면** 채도를 더 낮춘다(캐러멜 ↔ 2번 주황, 회청 ↔ 1번 파랑 — 스크린샷 검토).
3. 장식은 **자기 칸 안에만** 그린다. 귀는 버튼 칸 안쪽에 두고 몸통을 들인다 — 터치 영역·이웃 칸·간격이 바뀌지 않는다.
4. **장식을 켜고 꺼도 다른 칸의 사각형이 같다.** 장식 칸은 남는 자리에서만 내준다.
5. 자리가 모자라면 장식이 **가장 먼저** 사라진다(귀: 버튼 칸 72dp 미만, 마스코트: 96×96dp 미만, 키보드가 뜬 Setup).
6. 장식은 누름을 받지 않는다. 글자 칸과 겹치지 않는다.
7. 얼굴은 하나(점 눈, **작은 웃는 입 — 세 동물 모두**). 판정(거절·시간 초과·타격)에 반응하지 않는다. **눈 둘레에 색 면을 두지 않는다**(멍으로 읽힌다 — 강아지의 눈가 얼룩을 뺐다. 얼룩은 귀·이마에 `DecorInner` 파스텔로만). 코끼리 코는 끝이 위로 말려 올라가고 입은 따로 그린다(처진 입으로 읽히지 않게).
8. 결과 화면의 마스코트는 **어느 종류의 종료에서도 같은 얼굴·같은 자리(가운데)·같은 움직임**이다. 마스코트 칸은 **승자 이름·점수·선수 배지 칸과 맞닿지 않고**(간격 8dp 이상, 사이에 "둘 다 멋졌어요!" 같은 중립 문구 한 줄 가능 — 문구 검토 전), **선수 색 테두리·강조 안에 들어가지 않는다.**
9. 움직임은 Title·Result의 귀 까딱임뿐(4초에 한 번 이하). Setup·Battle에서는 움직이지 않는다.
10. 동물은 선수와 묶이지 않는다. 화면의 이름은 "강아지"("개"라고 쓰지 않는다). **테마 이름에 다른 말을 붙여 문구를 만들지 않는다**("코끼리 선수", "토끼 골랐어요" 없음 — 이름은 혼자 한 글자 칸에).
11. **테마 동물은 닉네임 목록에 넣지 않는다.** 닉네임 6번 "토끼"를 "수달"로 바꾼다(번호 그대로 — §9.5). 고양이를 테마로 더할 때는 닉네임 목록에 "고양이"가 없어야 하고, 닉네임을 더할 때도 테마 동물·테마 후보를 피한다(검사 T9).
12. 귀 달린 주 버튼: 폭 360dp에서 가장 긴 주 버튼 글이 귀를 그린 채 같은 글자 크기로 한 줄에 들어간다(아니면 귀를 뺀다). 테마 고르기 버튼: 얼굴 칸과 글자 칸이 겹치지 않고 글자는 24dp 그대로다.

**작업 단위** (`unity-client`, 순서대로 — 같은 파일(`Ui.cs`)을 고치므로 나란히 하지 않는다. 각 단위는 시험을 먼저 쓴다)

| 단위 | 내용 | 시험(ADR의 번호) | 끝나는 조건 |
|---|---|---|---|
| 2a. 토큰 구조 | `UiColors`를 ADR-0032 §1 값으로 맞추고 `UiTheme`·`UiThemes`를 만든다. `Background`를 현재 테마에서 읽는다. 테마 저장 도우미 | 대비 검사(ADR-0032), T1, T2, P1, P2 | 화면 모양은 아직 그대로(강아지 = 크림) |
| 2b. 스티커 형태 | 테두리 3dp·턱 6dp·누름 움직임(ADR-0032 §2 — 이미 승인된 것) | 버튼 터치 영역 검사(ADR-0032) | 테마와 무관하게 통과 |
| 2c. 꾸밈 글꼴 | 외곽선 글자 목록, 정적 에셋 만들기(`WordChainBatchBuild`), `KoreanFont` 두 글꼴, 글꼴 역할 인자, 꾸밈 글꼴 문구 목록, `FontCredits`(제작사 주소 싣지 않음). 대결 화면 버튼은 Noto Bold | F1~F9 | 글꼴 파일이 없어도 전부 통과(F3만 건너뜀) |
| 2d. 도형·장식 | `ProceduralSprites` 새 도형, 무늬 타일, 마스코트 만들기, 귀 배치 함수. **닉네임 6번 "토끼" → "수달"**(`GameText.PlayerNameOptions`와 그 시험·주석, `unity/WordChainBattle/README.md`의 목록) | T3, T6, T9, T10 | 도형이 화면에 아직 안 붙어도 됨 |
| 2e. 화면에 붙이기 | Title·Setup·Result의 배치 함수에 장식 칸, 주 버튼의 귀, 바탕 무늬. Battle은 바탕색만. 결과 화면 마스코트 칸의 간격 규칙 | T4, T5, T7, T8 + 지금 있는 배치 시험 전부 | 장식을 뺀 배치와 나머지 칸이 같음 |
| 2f. 고르기 | 설정 1쪽 "화면 꾸미기" 묶음, 즉시 적용, 저장 | P3~P7 | 앱을 껐다 켜도 남음(실기기) |

- 2a·2b는 ADR-0038~0040의 승인과 무관하게 할 수 있다(ADR-0032의 범위). 2c는 ADR-0038, 2d~2f는 ADR-0039·0040의 승인 뒤에 한다.
- 2d에 들어가기 **전에** `kid-safety-reviewer`가 ADR-0039 §2(얼굴 설명)·§6을 먼저 본다(ADR-0031과 같은 순서) — **2026-12-07에 했고 결과를 반영했다.** 고친 얼굴 설명(눈가 얼룩 삭제, 웃는 입, 코끼리 코)대로 그린다.
- 닉네임 교체(2d)는 ADR-0039의 승인 뒤에 한다. architect는 `GameText.cs`를 고치지 않았다.
- 아이콘(ADR-0032 §4)은 이 단위들에 넣지 않았다. 따로 한다.

**`kid-safety-reviewer`에게 요청할 검토 항목** (1~10의 구현 전 검토는 2026-12-07에 끝났다 — 결과는 세 ADR의 "검토 반영" 절. 8은 "토끼" → "수달"로, 9는 "설정 1쪽 유지, 교실 확인 뒤 Title로 옮길 수 있음"으로 반영. 아래는 구현 뒤 스크린샷으로 다시 본다. 11~15는 그 검토에서 더한 항목)

| # | 볼 것 |
|---|---|
| 1 | 세 동물과 그 이름이 놀림·비하로 읽히지 않는가("코끼리"와 몸집, "강아지"와 욕설의 연상). 테마가 선수와 묶이지 않는 것으로 충분한가 |
| 2 | 얼굴: 무섭거나 슬프거나 놀리는 표정이 없는가. 이빨·발톱·상아가 없는가 |
| 3 | 결과 화면: 마스코트가 진 쪽을 가리키거나 승자 없는 종료(ADR-0027)에서 승리처럼 보이지 않는가 |
| 4 | 색: 기본 테마(강아지)와 토끼의 분홍이 성별 고정관념으로 읽히지 않는가. 테마를 바꿔도 누구 차례인지가 같은 정도로 분명한가 |
| 5 | 가독성: 원주체 버튼 글자(한 굵기)가 색 버튼 위에서 읽히는가, 받침 있는 글자가 뭉개지지 않는가. 무늬·장식이 글자 뒤에서 거슬리지 않는가 |
| 6 | 움직임: 귀 까딱임이 과하지 않은가(깜박임 기준 — ADR-0031) |
| 7 | 새 문구 "화면 꾸미기", 테마 이름 셋 |
| 8 | 닉네임 목록의 "토끼"와 테마 "토끼"가 함께 있어 헷갈리지 않는가. 닉네임에 "강아지"·"코끼리"를 더하지 않는 것이 맞는가 |
| 9 | 설정 1쪽에서 두 아이가 테마를 두고 다투는 문제 — 고르는 곳을 Title로 옮기거나 교사 잠금이 필요한가 |
| 10 | 대결 화면에 장식을 넣지 않는 것이 아이에게 "테마가 사라졌다"로 보이지 않는가(바탕색만으로 이어지는가) |
| 11 | **40dp 크기**(쪽 제목 옆, 테마 고르기 버튼 안)에서 세 얼굴 가운데 **슬프거나 시무룩하게 읽히는 것이 없는가.** 코끼리 코가 처진 입으로 보이지 않는가. 눈 둘레에 색 면(멍처럼 보이는 것)이 없는가 |
| 12 | 마스코트·장식이 **어느 선수의 색으로 읽히지 않는가**(강아지의 캐러멜 ↔ 2번 선수 주황, 코끼리의 회청 ↔ 1번 선수 파랑). 읽히면 채도를 낮춘다 |
| 13 | 결과 화면: 마스코트가 승자 이름·점수·선수 배지와 붙어 보이지 않는가, 선수 색 테두리·강조 안에 있지 않은가. 모든 종류의 종료에서 자리·움직임이 같은가. 중립 문구("둘 다 멋졌어요!" — 넣는다면)의 문구 검토 |
| 14 | 원주체: 대결 화면 버튼("내기", '모르겠어요')을 원주체로 바꿔도 되는가(통과 전에는 Noto Bold). 색 버튼 위 흰 글자가 4.5:1로 충분히 읽히는가 |
| 15 | 토끼 테마의 민트 바탕이 성별 색으로 읽히지 않는가, 강아지의 크림과 한눈에 구별되는가. 화면 어디에도 테마 이름에 다른 말이 붙은 문구가 없는가 |

**실기기 스크린샷 확인 목록(추가)** — 테마 3종 × 세로·가로

1. Title: 마스코트와 귀 달린 "시작하기"가 안전 영역 안에 있고 제목·버튼 글자를 가리지 않는다. 화면이 작으면 마스코트가 사라지고 나머지는 그대로다.
2. Setup 1쪽: "화면 꾸미기" 버튼 셋이 보이고(스크롤 포함) 고른 것에 "골랐어요"가 있다. 누르면 그 자리에서 바뀌고 이름·종목이 그대로다.
3. Setup 3쪽에서 금지어 입력 중: 장식이 사라지고 입력창이 보인다. 넣어 둔 금지어는 테마를 바꾼 뒤에도 남아 있다.
4. Battle: 바탕색만 테마를 따르고 귀·마스코트·무늬가 없다. §9.6의 목록 4~8이 테마와 무관하게 그대로 성립한다.
5. Result: 승리, 기권(승자 없음), 시작 단어 없음에서 마스코트가 같은 얼굴·같은 자리·같은 움직임이다. 승자 이름·점수·선수 배지와 떨어져 있고 선수 색 테두리·강조 안에 있지 않다.
6. 꾸밈 글꼴: 모든 버튼·제목에 빈칸이 없다. 단어·입력·안내·닉네임은 Noto로 보인다. 한 문구 안에 두 글꼴이 섞여 보이는 곳이 없다. 대결 화면의 버튼은 Noto Bold다.
7. 테마를 고르고 앱을 껐다 켠다 → 남아 있다. 회전해도 남아 있다.
8. 얼굴: 가장 작은 크기(40dp)에서 세 얼굴 모두 웃는 얼굴로 읽힌다(슬퍼 보이는 것이 없다). 눈 둘레에 색 면이 없다.
9. 마스코트·장식이 1번(파랑)·2번(주황) 선수의 색으로 읽히지 않는다. 읽히면 채도를 낮춘다.
10. 폭 360dp: 귀 달린 주 버튼의 가장 긴 글이 한 줄이고 귀 없는 버튼과 글자 크기가 같다. 테마 고르기 버튼의 얼굴과 글자가 겹치지 않고 글자가 24dp다.
11. 닉네임 목록에 "토끼"가 없고 그 자리에 "수달"이 있다(2d 뒤).
12. 크레딧: 제작사 주소가 없고 눌러도 아무 일도 없다.

**오케스트레이터가 할 일(`docs/` 밖 — 승인 뒤)**

- `CLAUDE.md` §5의 글꼴 줄(Jua → 원주체, 라이선스 이름은 문서 확보 뒤)과 §8 목록.
- `THIRD_PARTY_NOTICES.md`: 원주체 절(확인된 사실만, "라이선스 문서 미확보 — 출시 전 확인"), §4 Jua에 "앱에 넣지 않음(예비)".
- `.gitignore`: 원주체 글꼴 파일과 그 에셋(확보 전). 최상위 zip은 지금의 `/*.zip`으로 이미 걸러진다.
- 원주체의 공식 라이선스 문서 확보(사용자와 함께).

---

## 10. 테스트 전략 (요약)

| 대상 | 방법 | 담당 |
|---|---|---|
| core 규칙 | 메모리 가짜 사전 + `docs/game-rules.md` 예시 표 A~I를 그대로 옮긴 테스트 | rust-core, qa-rules |
| core 불변식(§6.6) | 명령 순서를 여러 가지로 준 뒤 확인 | qa-rules |
| 결정론 | 같은 seed 두 번 → 같은 이벤트. 고정 seed의 기대값 | qa-rules |
| JSON 계약 | `docs/ffi-contract.md`의 예시를 Rust와 C# 양쪽에서 읽고 쓴다 | rust-core, ffi-bridge |
| 사전 구현 | 픽스처 DB로 `WordLookup` 다섯 메서드, §5.3의 일치 검사. `words_starting_with`: 표기 순, `offset`·`limit` 경계(끝을 넘는 `offset` → 빈 Vec), 쪽을 이어 붙이면 전체와 같은지, 다른 첫 글자가 섞이지 않는지(`가`·`힣`·받침 있는 글자) | dictionary-data |
| 사전 열기 | 없는 파일, SQLite가 아닌 파일, `application_id`·`user_version`이 다른 DB, 표나 안전 프리셋이 빠진 DB → §5.7의 오류. WAL이 아님 | dictionary-data |
| FFI 안전 | null·잘못된 UTF-8·잘못된 JSON·1 MiB 초과·패닉 → 오류 응답. 패닉 뒤 `engine_poisoned` | ffi-bridge |
| 단어 비표시 | 금지 카테고리 단어·금지어·사전에 없는 말이 어떤 사유로 거절돼도 `word`가 `None`인지(§6.3). 끈 종류의 명사·인명 전용 표기가 `WrongStartChar`로 거절될 때 `None`인지, 명사가 아닌 보통 말은 `Some`인지(ADR-0024, `game-rules.md` 표 H-라) | rust-core, qa-rules |
| 첫 수 규칙 | `game-rules.md` 표 J. "첫 수인가"가 수락에서만 풀리고 `StartMatch`·라운드 리셋에서 다시 걸리는지, 불변식 §6.6의 9(ADR-0025) | rust-core, qa-rules |
| 의존성 경계 | `cargo tree` 검사(§3.2) | rust-core |
| 화면 | 단어를 보여 주지 않는 사유에서 화면에 단어가 남지 않는지, 최소 크기 | unity-client, kid-safety-reviewer |
| 기권의 결과 화면 | `match_ended`(`reason: forfeit`)에서 승자 표시·"승리!"·승리 연출이 없고 "그만하기로 대결이 끝났어요"와 양쪽 점수가 보이는지. `hits_reached`에서는 지금처럼 승자가 보이는지(ADR-0027) | unity-client, qa-rules |
| 네트워크 권한(출시 조건) | 배포용 APK(Development Build 끔)를 `scripts/check-apk-permissions.sh <apk>`로 검사해 통과하는지. manifest 고치기의 단위 테스트(EditMode) | ffi-bridge |

**테스트용 가짜 사전** [제안]: `wordchain-core`가 메모리 가짜 사전을 `test-support` 기능(cargo feature) 뒤에서 공개한다.
`wordchain-ffi`·`wordchain-cli`의 테스트가 개발 의존성으로 그 기능을 켠다. 앱 빌드에는 들어가지 않고 새 외부 의존성도 없다.
FFI 테스트는 여기에 "패닉하는 사전"을 더해 `internal_error`·`engine_poisoned`를 확인한다(`ffi-contract.md` §11).

| 대안 | 평가 |
|---|---|
| **core의 `test-support` 기능 (채택)** | 가짜 사전이 한 벌이다. SQLite 없이 FFI 테스트가 돈다 |
| `wordchain-dict`의 픽스처 DB를 쓴다 | 실제 경로(SQLite)까지 확인된다. 패닉하는 사전을 만들 수 없고 FFI 테스트가 픽스처 빌드에 묶인다. 왕복 스모크 테스트 하나에는 함께 써도 좋다 |

## 11. 미결정·확인 필요 (이 문서 기준)

2026-12-04 사용자 결정으로 닫힌 항목(기록):

| # | 항목 | 결과 |
|---|---|---|
| 1 | `START_WORD_MIN_CONTINUATIONS`의 값 | **100** (`ffi-contract.md` §13의 11) |
| 2 | UX 수치(§9.1, §9.3) | 제안값을 **임시 기준으로 승인**. 태블릿에서 써 본 뒤 고친다(§13의 2) |
| 7 | 기본 안전 프리셋 해제 기능 | **ABI 1에는 넣지 않는다**(§13의 1) |
| 8 | Unity 에디터 버전 | **6000.6.11f1 고정**(ADR-0023). 최소 API 숫자는 아래 확인 항목으로 남는다 |
| 10 | 단어 재표시 범위, 숨김 사유 문구 통일, 시작 단어의 `safe_without_allowlist`, 플레이어 이름, 안내 유지 시간 | 모두 추천안 승인(ADR-0020, ADR-0021, §13의 14~16). `safe_without_allowlist`는 B안 해제까지 포함(ADR-0022) |
| — | 사전 과차단 처리(A안/B안), 선택 카테고리 기본값, `dict-builder`의 두 변경 | ADR-0022 |
| — | NDK 버전, 산출물 커밋 여부 | ADR-0023. r29의 범위는 `build-native.sh`뿐(같은 ADR의 보충) |
| — | `WrongStartChar`에서 끈 종류·인명 전용 표기의 재표시 | 싣지 않는다(ADR-0024, §6.3). ABI는 1 유지 |
| — | 인덱스 `idx_words_first` | 뺐다. 스키마 버전 3(ADR-0026, §5.6의 D17) |
| — | 라운드 첫 수의 한방단어, 사유, 시작 단어 조건, ABI | 금지(고정 규칙) / `DeadEndOnFirstMove` / 전체 100개 이상 + 한방단어가 아닌 것 1개 이상 / **ABI 2** (ADR-0025) |
| — | `docs/game-rules.md` 문서 전체 | 승인 |
| — | 기권으로 끝난 대결의 결과 표시 | 승자 표시 없음, "그만하기로 대결이 끝났어요", 점수는 표시(ADR-0027, §9.5). 엔진·계약 불변 |
| — | '모르겠어요' 확인 창 문구, 설정 화면의 금지어 목록, 연출 중 남은 시간 표시 | 결과 안내를 더함 / 지금대로(교실 사용 전제) / 직전 값에서 멈춤(§9.5) — 마지막 것은 기기 점검 뒤 "숨김"으로 바꾸는 제안이 있다(ADR-0034, 아래 21) |
| — | 닉네임 목록의 색 꾸밈말 | 뺐다: 고래, 병아리, 거북이, 딸기, 토끼, 포도, 펭귄, 다람쥐(§9.5 — 오케스트레이터 전달, `kid-safety-reviewer` 추천안. "돌고래"는 "펭귄"으로 바꿨다) |
| — | INTERNET 권한 | 빌드 때 지우고 검사. 배포용 APK는 검사 스크립트 통과가 출시 조건(§8.1) |
| — | `com.unity.test-framework`, `com.unity.ugui` | ADR 없이 의존성 표에 메모(§3.3) |

남은 항목:

| # | 항목 | 종류 | 누가 |
|---|---|---|---|
| 3 | 용량 예산 배분(§8.2)과 실제 측정값 | 확인 | ffi-bridge, unity-client |
| 4 | Android 실기기의 `StartMatch` 시간(§5.4 — 개발 PC는 인덱스를 뺀 v3에서 전체 약 17.6~20ms — ADR-0026) | 확인 | dictionary-data, ffi-bridge |
| 5 | 난수기 생성 함수(§7.2) | 확인 | rust-core |
| 6 | 형식 상수를 어느 크레이트에 둘지(§3.5) | 결정 | dictionary-data |
| 8 | Unity 6000.6.11f1의 기본 최소 API 숫자, Unity의 APK 빌드가 r29로 만든 `.so`를 받아들이는지(§8.1 — 첫 APK 빌드 때) | 확인 | unity-client, ffi-bridge |
| 9 | 의존성 라이선스 표기(§3.3) | 확인 | 각 담당 |
| 10 | `DeadEndOnFirstMove`의 안내 문구(`game-rules.md` §9) | **닫힘** — 2026-12-04 확정(kid-safety-reviewer 4차 검토). 문구의 "친구"는 AI 상대 모드를 설계할 때 다시 본다 | — |
| 11 | ADR-0025 측정: 한방단어 수, 새 조건으로 빠지는 시작 단어 후보 수, 실기기의 `words_starting_with` 시간 | 확인 | dictionary-data |
| 12 | `words_starting_with`의 쪽 크기(`limit`) 상수 값 | 결정 | rust-core |
| 11 | ADR-0022 적용 뒤의 시작 단어 후보 수(§5.5), B안 해제 목록의 검토 | 확인 | dictionary-data, kid-safety-reviewer |
| 12 | 점검에서 놓친 말 가운데 안전 검토가 "사용자 결정"으로 남긴 3개의 처리(ADR-0022가 정하지 않음) | 결정 | 사용자 |
| 13 | UX 수치의 실제 태블릿 확인(§9) | 확인 | unity-client, kid-safety-reviewer |
| 14 | 글꼴 추가 시 할 일(§3.3): 배포본 `OFL.txt`의 저작권 줄을 `THIRD_PARTY_NOTICES.md`에, OFL 전문을 앱에 싣는 방법 | 확인·결정(글꼴 파일을 넣을 때) | unity-client, 오케스트레이터 |
| 15 | Unity가 `UnityWebRequest` 참조만으로 INTERNET 권한을 넣는지의 실기 확인, 배포용 APK의 첫 검사 결과(§8.1) | 확인 | ffi-bridge |
| 16 | "그만하기" 창이 "누가 그만두는지"를 계속 물을지 | **닫힘(2026-12-07 사용자 결정): 묻지 않는다**(ADR-0048) | — |
| 17 | 화면 개편(§9.6): 세로 기본 + 가로 허용, 장난감 디오라마, URP + 코드 조립, 둥근 글꼴 | **닫힘** — 2026-12-04 사용자 결정(ADR-0028~0032 승인) | — |
| 19 | 가로 640×360dp에서 키보드 배치가 들어가지 않을 때의 처리(ADR-0028이 정하지 않음) | **제안 ADR-0035** — 가로 키보드 배치가 들어가지 않는 기기(배치 계산으로 판단)는 대결 화면 세로 고정, 그 밖에는 회전 안내 카드. 시작 대기·대기 배치는 최대 2초. 오케스트레이터 전달로 채택, 승인 기록 대기 | 오케스트레이터 |
| 20 | 대결 화면의 겹침 없음·접는 순서·점수 한 줄·키보드 연 채 회전(§9.6 "1단계 보완") | **제안 ADR-0033** — 구현 반영됨, 사용자 승인 대기 | 사용자 |
| 21 | 연출 중 남은 시간 칸 숨김(§9.5 — 이전 사용자 결정 "멈춘 값 표시"를 바꾼다) | **제안 ADR-0034** — 구현 반영됨, 사용자 승인 대기 | 사용자 |
| 22 | 세로 좁은 폭의 입력 줄('모르겠어요'를 남은 시간 옆으로, 남은 시간 문구 뺌) | **제안 ADR-0036** — 오케스트레이터 전달로 채택, 승인 기록 대기. 구현 미확인 | 오케스트레이터, unity-client |
| 23 | ADR-0035의 기준 400dp와 배치 계산의 차이, 가로 키보드의 잰 높이 | **닫힘** — 기준을 배치 계산으로 바꿨다(ADR-0035 본문 수정). 가로 키보드 약 226dp(폴드 바깥, 기기 한 대). 남은 확인: 대기 배치가 2초 뒤 회전 안내로 넘어가는지, 창 나눔에서 방향 고정이 듣는지, 640×360dp급 실기기 | unity-client |
| 24 | ADR-0036: 폭 360dp의 ④ 줄 | **계산은 닫힘** — 한 줄에 안 들어가 쌓는다(칩 3개면 두 줄). 남은 확인: 360dp급 실기기의 키보드 높이(극단 경우가 얼마나 잦은지), 6dp를 흡수할 때 누를 수 있는 것 사이 8dp가 지켜지는지, '모르겠어요' 자리가 안내 유무로 바뀌지 않는지, 경고 표시 구현, 문구 없는 남은 시간 칸을 아이가 알아보는지 | unity-client, kid-safety-reviewer |
| 28 | `WrongStartChar` 문구를 "이 글자로 시작해 볼까요?"로 바꿀지, CLI도 바꿀지 | **제안 ADR-0037** — 사용자 승인 대기. 문구는 `kid-safety-reviewer` 검토 전 | 사용자, kid-safety-reviewer |
| 29 | 닉네임 "펭귄"(§9.5)을 `GameText.PlayerNameOptions`·`DeviceCheck2Tests`·`unity/WordChainBattle/README.md`에 반영 | 구현 | unity-client |
| 25 | 새 문구("단어를 써요", "화면을 세로로 돌려 주세요", "키보드 닫기")의 안전 검토 | 확인(검토 중) | kid-safety-reviewer |
| 26 | 교사 안내("키보드를 내리면 그만하기가 보여요")를 실을 곳 — 교사용 안내 문서가 없다 | 결정(문서를 만들 때) | 오케스트레이터 |
| 27 | 360×640dp급 실기기·태블릿에서의 접는 순서·세로 고정 확인. 세로 키보드 382dp는 기기 한 대의 값 | 확인 | unity-client |
| 18 | 화면 개편의 사전 확인(§9.6의 단계 0): 키보드 높이, URP의 APK 증가·프레임 속도, 글꼴·아이콘·에셋 후보의 라이선스 | 확인 | unity-client, 오케스트레이터 |
| 30 | 꾸밈 글꼴을 원주체로(§9.7): 역할·정적 에셋·고정 문구 한정, 글꼴 파일을 라이선스 확인 전에 커밋할지, Jua를 지금 지울지. 검토 반영(2026-12-07): 흰 글자 4.5:1(3:1 예외 없음), ASCII·외곽선 한글 밖의 글자가 든 문구는 전체 Noto, 대결 화면 버튼은 검토 통과 전까지 Noto Bold, 제작사 주소는 싣지 않음 | **제안 ADR-0038** — 검토 반영분은 추천안 채택, 사용자 승인 대기 | 사용자 |
| 31 | 원주체의 공식 라이선스 문서 확보(**출시 조건**) — 여전히 미확인(라이선스 파일·이름표 항목 없음, 2차 출처만 OFL 1.1). SDF로 바꿔 앱에 넣는 것의 허용 여부 | 확인 | 오케스트레이터, 사용자 |
| 32 | 동물 테마(§9.7): 테마가 바꾸는 범위(기능 색 고정), 3종과 기본 테마(강아지), 대결 화면은 바탕색만, 4번째 테마(고양이). 검토 반영(2026-12-07): 강아지 눈가 얼룩 삭제·눈 둘레 색 면 금지, 세 얼굴의 웃는 입·코끼리 코, 토끼 바탕 민트, 결과 화면 마스코트 칸의 간격, 선수 색으로 읽히면 채도 낮춤, 이름 규칙, 단계 3의 동물 조건 | **제안 ADR-0039** — 검토 반영분은 추천안 채택, 사용자 승인 대기 | 사용자 |
| 33 | 테마 고르기(§9.7): 설정 1쪽 맨 아래 유지·잠금 없음(교실 확인 뒤 Title로 옮길 수 있음), 앱 전체에 하나, 기기 안 저장 | **제안 ADR-0040** — 검토 반영분은 추천안 채택, 사용자 승인 대기 | 사용자 |
| 34 | 원주체 Regular의 버튼 글자 가독성(대결 화면 버튼을 원주체로 바꿔도 되는지 포함), 정적 에셋일 때 원본 TTF가 APK에 들어가지 않는지, 줄 높이. (숫자·문장 부호의 외곽선은 **닫힘** — 인쇄 가능한 ASCII 94자에 외곽선이 있다. 외곽선 한글 2,350자 = KS X 1001, 외곽선 글리프 3,449개 — 오케스트레이터 확인) | 확인 | unity-client, kid-safety-reviewer |
| 35 | 테마 바탕 3색의 대비(크림 약 0.912·코끼리 약 0.908은 잰 값, 토끼 민트 약 0.93은 손계산 — T1이 기준), 무늬와 바탕의 대비 약 1.15:1 이하, 장식 도형이 그리기 묶음을 끊는 정도 | 확인(EditMode 검사, 실기기) | unity-client |
| 36 | §9.7의 `kid-safety-reviewer` 검토 항목 — 구현 전 검토(1~10)는 **끝남**(2026-12-07, 반영됨). 남은 것: 구현 뒤 스크린샷(1~15), 새 문구 "화면 꾸미기"·테마 이름, 중립 문구("둘 다 멋졌어요!" — 넣는다면) | 확인 | kid-safety-reviewer |
| 37 | 닉네임 6번 "토끼" → "수달"(§9.5, ADR-0039 §6 — 테마 동물은 닉네임 목록에 넣지 않는다). `GameText.PlayerNameOptions`·그 시험·`unity/WordChainBattle/README.md`에 반영 | 추천안 채택, 사용자 승인 대기 → 구현(§9.7의 2d) | 사용자, unity-client |
| 38 | 결과 화면에 중립 문구 한 줄을 넣을지(ADR-0039 §5의 7 — 2e에서 자리를 보고), 교실 확인 뒤 테마 고르기를 Title로 옮길지(ADR-0040 §1) | 결정(구현·교실 확인 뒤) | 사용자, kid-safety-reviewer |
| 39 | **클라이언트 선회(§12)**: 세부 승인 — `unity/` 동결 뒤 제거·최소 API 26(ADR-0041), Compose(ADR-0042), `wordchain-jni`·ABI 2 유지(ADR-0043), 채팅 + 풍선의 구조(ADR-0044), **R1 변경**(ADR-0045), 글꼴(ADR-0046), 폴더·빌드·에이전트(ADR-0047) | **닫힘 — ADR-0041~0055 승인(2026-12-07)**. ABI는 3(ADR-0050), 최소 API 26 유지·BLE는 31 이상(ADR-0053). 남은 것: 앱 식별자, BLE Proximity 라이선스, 원주체 라이선스, 아이 승률 목표, ABI 3 계약 초안의 승인(§12.10) | 사용자 |
| 40 | 앱 식별자(`applicationId` = Kotlin 패키지 = JNI 기호 이름의 뿌리) | **닫힘(2026-12-07 사용자 지시, ADR-0059)**: `applicationId = com.juanstudio.wordchainbattle`. Kotlin 패키지·JNI 기호의 뿌리는 `app.wordchain` 그대로(둘은 같지 않아도 된다) | — |
| 42 | ADR-0057~0060의 확인 항목: `DeadEndOnFirstMove` 문구의 "친구" → "상대", AI가 둘째 수부터 한방단어를 낼지, 새 설정(한방 허용 + 금속 막기)에서의 수용 시험 재측정, `metal`의 과차단 측정, **Google Play 가족 정책·결제 요건(출시 조건)**, Play Billing 라이브러리의 병합 권한·라이선스, 후원금을 받는 앱에서의 번들물 라이선스 조건 | 결정·확인 — §12.13.6 | 사용자, rust-core, dictionary-data, android-client, ffi-bridge, kid-safety-reviewer |
| 41 | 가로 허용 / 세로 고정, 채팅 기록의 범위, "그만하기" 창이 누가 그만두는지 묻지 않기(위 16과 같은 항목), 동물 테마를 새 클라이언트에 둘지(ADR-0039·0040 보류) | 결정 — 권장은 §12.4, ADR-0041 §4 | 사용자 |
| 42 | §12의 확인 항목(§12.2·§12.3·§12.6·§12.7에 `⚠️`로 표시): 도구·의존성 버전과 라이선스, `jni` 크레이트, 기호 목록, 한글 조합 입력, 새 APK 크기, 원주체의 빈칸 동작, 360×640dp 배치 | 확인(이전 단위 0~1) | ffi-bridge, android-client |
| 43 | 위 3·8·13·14·15·18·19~27·29·30·32~38 가운데 Unity 화면에만 해당하는 항목 | **대상 없음으로 닫혔다**(2026-12-07, ADR-0041 승인 — ADR-0033~0036·0038~0040은 반려). 28(ADR-0037 문구)만 제안으로 남는다 | architect |

## 12. 클라이언트 — 네이티브 Android (Kotlin) [확정 ADR-0041~0055 — 사용자 결정 2026-12-07]

> 상태: **승인(2026-12-07, 사용자 결정 — 오케스트레이터 전달)**. 선회는 사용자 결정이다("게임 디자인이 너무 좋지 않아
> 유니티 대신 android 내에서 자체 layout을 이용해 구현하는 것으로 선회한다."). 세부는 모두 추천안으로 승인됐고, 다음 둘만 사용자가 따로 골랐다:
> **최소 API는 8.0(26) 유지, BLE 대결만 숨김**(ADR-0053 — architect 권장안 "31로 올림"이 아닌 대안), **분위기는 "배경은 하얀색으로, 좀 더 귀엽게"**(ADR-0044).
> 소절 제목의 "[제안 ADR-…]"은 작성 때의 표시였고 이번 승인으로 확정됐다. **확정되지 않은 것은 ABI 3 계약 초안(`ffi-contract.md` §14)과 그 Rust 시그니처, 그리고 `⚠️ 확인 필요` 항목이다.**
> 이 절은 **구조**를 정한다. 색·모양·정확한 수치는 따로 만드는 시안과 기기 확인에서 정한다.
> 결정의 근거와 대안 비교는 각 ADR에 있다. 이 절은 그 결과를 한곳에 모은 것이다.
>
> 대전 방식(AI 대결 기본, BLE 근접 대결), AI 난이도, BLE 권한·의존성은 **§12.11**(ADR-0048~0055)에 있다.
> 한방단어(첫 수에서만 금지), 금속 이름 카테고리, 앱 식별자·About·버전·아이콘·스플래시, 후원 결제는 **§12.13**(ADR-0057~0060)에 있고 **§12.13이 §12.1~§12.12보다 우선한다.**
> §12.1~§12.9와 겹치는 곳은 **§12.11이 우선한다** — 무엇이 어떻게 바뀌는지는 §12.11.6의 표에 있고, §12.2·§12.4·§12.8·§12.9의 해당 줄은 그 표대로 고쳤다.

### 12.1 바뀌는 것과 바뀌지 않는 것

```
┌──────────────────── Android (Kotlin, Jetpack Compose) ────────────────────┐
│  ui/      Title → Setup(이름·규칙·금지 설정) → Battle(채팅 + 풍선) → Result │
│  game/    이벤트 → 화면 상태, 문구 표, Tick 시계, 설정 → start_match       │
│  bridge/  WordChainEngine(인터페이스) ─ NativeEngine(external fun) ─ JNI ─┐│
│           사전 설치(assets/dict → filesDir/dict), JSON 직렬화, 가짜 엔진   ││
└───────────────────────────────────────────────────────────────────────────┼┘
                                   UTF-8 바이트 배열(JSON), 엔진 핸들(Long)  │
┌───────────────────────────────────────────────────────── Rust workspace ──┼┐
│  wordchain-jni   (cdylib libwordchain_jni.so — JNI 함수 4개, 새로 만듦)  ◄─┘│
│        │  rlib으로 물고 wc_* 를 부른다                                      │
│  wordchain-ffi   (wc_* 5개, JSON 계약, ABI 2 — 그대로)                      │
│  wordchain-core / wordchain-hangul / wordchain-dict / wordchain-cli         │
│  tools/dict-builder                                    (모두 그대로)        │
└─────────────────────────────────────────────────────────────────────────────┘
```

| 바뀌지 않는 것 | 근거 |
|---|---|
| 판정·점수·승패·시작 단어·다음 첫 글자·남은 시간은 Rust가 정한다(P1). 클라이언트는 보여 주기만 한다 | §1 |
| `wordchain-core`의 결정론(시계·난수·파일 I/O 없음), `Command → apply() → Vec<Event>` | §6, §7 |
| 명령·이벤트 JSON, 응답 형태, 오류 code, **ABI 2** | `ffi-contract.md` §3~§7 |
| 사전 DB(스키마 3), `dict-builder`, 안전 필터, 기본 금지 프리셋 항상 ON | §5, `docs/categories.md` |
| 규칙·거절 사유 11종·판정 순서·안내 문구 | `game-rules.md` |
| 오프라인·무계정·개인정보 비수집, 네트워크 권한 없는 APK가 출시 조건 | R6 |
| arm64-v8a만, APK 100MB 이하, NDK r29, 산출물 비커밋 | ADR-0015, 0017, 0023 |
| 기권·`no_start_word` 종료는 승자 표시 없음 | ADR-0027 |

| 바뀌는 것 | 무엇으로 | ADR |
|---|---|---|
| 클라이언트: Unity(C#) | Android 네이티브(Kotlin) | 0041 |
| 화면 도구: uGUI + URP 3D 무대 | Jetpack Compose(그림은 코드로) | 0042 |
| 경계: P/Invoke(`wc_*` 직접) | JNI 층 `wordchain-jni`가 `wc_*`를 감쌈 | 0043 |
| 대결 화면: 무대 + 칸 | 채팅 기록 + 풍선 | 0044 |
| R1: 대결 종목 3~4가지 | 풍선 대결 하나(MVP) | 0045 |
| 글꼴: TMP 에셋 | `res/font`(Noto Sans KR 번들, 원주체는 고정 문구에만) | 0046 |
| 폴더·빌드·에이전트 | `android/`, `scripts/gradlew.sh`, `android-client` | 0047 |

### 12.2 플랫폼과 의존성 [제안 ADR-0041, ADR-0042, ADR-0047]

| 항목 | 값 | 메모 |
|---|---|---|
| 언어·화면 | Kotlin, Jetpack Compose | 대안 XML View와의 비교는 ADR-0042. 단어 입력창은 한글 조합 입력에 문제가 나오면 `EditText`(`AndroidView`)로 물러선다 |
| Activity | 하나. 화면 전환은 상태로(내비게이션 라이브러리 없이 시작) | |
| 상태 보관 | 화면 밖 보관자(ViewModel 수준) — 회전은 다시 그리기일 뿐 | 프로세스가 죽으면 대결을 버린다(계약 §13의 7 그대로) |
| 최소 API | **26(Android 8.0)** — 사용자 결정 2026-12-07(ADR-0053). **BLE 대결은 API 31 이상 기기에서만 보인다**(31 미만에서는 "가까운 친구와 대결" 버튼이 없고 AI 대결만 된다) | BLE 라이브러리의 AAR은 minSdk 31이다 — manifest의 `tools:overrideLibrary`(proximity 패키지만)로 받고, 31 미만에서는 `nearby/` 밖에서 라이브러리 클래스를 건드리지 않는다(§12.11.5). `⚠️ 확인 필요`: 교실 태블릿 기종 조사 없음 |
| 대상·컴파일 API | 뼈대를 만드는 시점의 최신 안정판 | `⚠️ 확인 필요`: 숫자는 그때 공식 문서로 확인해 이 표에 적는다 |
| ABI | arm64-v8a만 | ADR-0015 그대로 |
| 앱 식별자 | **`applicationId = com.juanstudio.wordchainbattle`**(사용자 지시 2026-12-07, ADR-0059). 코드 이름공간(Gradle `namespace`, Kotlin 패키지)은 **`app.wordchain`** | JNI 기호 이름은 코드 이름공간에서 나온다(`Java_app_wordchain_bridge_NativeEngine_*`) — 앱 식별자와 무관하다 |
| 앱 버전 | `versionName` **`1.0.0`**(화면 표시 "1.0"), `versionCode` = MAJOR×10000 + MINOR×100 + PATCH = **10000** | ADR-0059. `build.gradle.kts` 한 곳에서 계산. 엔진 ABI·사전 스키마 버전과 무관 |
| 빌드 도구 | Gradle Wrapper + Android Gradle Plugin, Kotlin | `⚠️ 확인 필요`: 버전 조합·JDK 버전 — 뼈대를 만들 때 적는다 |
| 저장소 | `google()`, `mavenCentral()`뿐 | |

의존성 묶음(ADR-0042 — 목록 밖의 것은 ADR 대상):

| 구분 | 의존성 | 쓰는 곳 |
|---|---|---|
| 화면 | Compose(UI, Foundation, Material 3, 도구 미리보기), Activity Compose, Lifecycle(ViewModel) | `ui/`, `game/` |
| 비동기 | `kotlinx-coroutines` | `Tick`, 사전 복사 |
| JSON | `kotlinx-serialization-json` | `bridge/` |
| 시험 | JUnit, 코루틴 시험 도구, (기기 시험) AndroidX Test·Compose 시험 | `test/`, `androidTest/` |
| Rust | `jni` 크레이트(ADR-0043) | `wordchain-jni` |
| BLE | BLE Proximity 0.1.1과 딸린 것(ADR-0055·0067 — §12.11.5) | `nearby/` |
| 후원 결제 | `com.android.billingclient:billing-ktx`(ADR-0060 — 버전은 `gradle/libs.versions.toml`이 기준, 지금 `9.1.0`) | `billing/` 안에서만 |

> ⚠️ 확인 필요: 위 의존성의 버전·라이선스·고지 의무는 도입 시점의 실제 메타데이터로 확인해 이 표와 `THIRD_PARTY_NOTICES.md`에 적는다. 알려진 내용만으로 적지 않는다.
>
> ⚠️ 확인 필요: 이 라이브러리들이 병합 manifest에 네트워크 권한을 넣지 않는지 — 첫 APK에서 `check-apk-permissions.sh`로.
>
> ⚠️ 확인 필요: Compose의 한글 조합 입력(삼성 키보드·Gboard에서 받침·겹받침·빠른 입력·조합 중 "내기"). 이전 단위 3에서 확인하고 하나라도 깨지면 입력창만 `EditText`로 바꾼다.

쓰지 않는 것: 네트워크 라이브러리, 분석·광고·충돌 보고 SDK, 이미지 불러오기 라이브러리, 웹뷰, 데이터베이스 라이브러리(사전은 Rust가 연다), DI 프레임워크, `core-splashscreen`(ADR-0059). 결제 라이브러리는 Play Billing 하나만(ADR-0060).

### 12.3 Rust 경계 [제안 ADR-0043]

**층**: `ui`·`game` → `WordChainEngine`(인터페이스) → `NativeEngine`(`external fun`, `bridge/` 안에서만) → `wordchain-jni` → `wordchain-ffi`의 `wc_*` → `wordchain-core`.

- `wordchain-jni`는 **번역만** 한다: 바이트 배열 ↔ C 문자열, 포인터 ↔ `Long`. 판정·JSON 해석·기본값을 두지 않는다. `unsafe`를 쓰는 크레이트는 `wordchain-ffi`와 이것 둘뿐이다.
- 시그니처(확정은 ② 계약 단계 — `ffi-contract.md`에 JNI 절로 넣는다):

```kotlin
internal object NativeEngine {
    external fun nativeAbiVersion(): Int
    external fun nativeEngineNew(dictDbPathUtf8: ByteArray, outError: Array<ByteArray?>): Long   // 0이면 실패, outError[0]에 오류 JSON
    external fun nativeEngineApply(handle: Long, commandJsonUtf8: ByteArray): ByteArray?          // 응답 JSON(UTF-8)
    external fun nativeEngineFree(handle: Long)
}

interface WordChainEngine : AutoCloseable {
    fun apply(command: WordChainCommand): EngineResponse
}
```

| 주제 | 규칙 |
|---|---|
| 문자열 | 경계를 넘는 글은 **UTF-8 바이트 배열**이다. JNI의 문자열 함수(변형 UTF-8)를 쓰지 않는다 — 한글·보충 평면 글자가 계약의 UTF-8과 어긋나지 않게 |
| 소유권 | Rust가 만든 C 문자열은 JNI 층이 Java 배열로 복사한 뒤 **그 자리에서 `wc_string_free`** 한다. Kotlin으로 나가는 Rust 포인터는 엔진 핸들 하나뿐이고 `nativeEngineFree`로 한 번만 돌려준다(`close()`가 두 번 불려도 한 번) |
| 패닉 | `wc_*`의 `catch_unwind`는 그대로. JNI 함수도 한 번 더 감싼다. 패닉이 JVM으로 넘어가지 않고 `internal` 오류 JSON으로 돌아간다. 빌드 프로파일 `ffi-release`(panic = unwind) 그대로 |
| ABI | `nativeAbiVersion()`이 `wc_abi_version()`을 그대로 돌려준다. Kotlin 쪽 기대값 상수와 다르면 엔진을 만들지 않고 안내한다. **기대값은 3**(ADR-0050 — AI 상대. 이 ADR-0043만으로는 2 그대로였다). JNI 함수의 모양을 바꾸면 계약 §7의 규칙대로 올린다 |
| 스레드 | 한 엔진에 대한 호출은 겹치지 않는다(계약 §8.1). Kotlin 쪽에서 한 실행 흐름으로 줄 세운다 |
| 기호 | `.so`가 내보내는 것은 JNI 함수 4개(+ `wc_*`가 함께 나오는지는 첫 빌드에서 확인해 목록을 고정). 그 밖의 기호가 나오면 빌드 실패 — `build-native.sh`의 검사 그대로 |

**사전 불러오기**(계약 §9.3의 7단계 절차를 그대로 옮긴다 — 바뀌는 것은 읽는 방법뿐):

| 단계 | Unity | Android |
|---|---|---|
| 번들 위치 | `StreamingAssets/dict/` | `assets/dict/`(`words.sqlite`, `manifest.json`, 라이선스 파일) |
| 읽기 | `UnityWebRequest`(jar 주소) | `AssetManager.open()` — 네트워크 API가 아니다 |
| 복사할 곳 | `persistentDataPath/dict/` | `Context.filesDir/dict/` |
| 확인 | SHA-256, 임시 파일에 쓰고 이름 바꾸기 | 같음(`MessageDigest`) |
| 열기 | 복사본 경로를 `wc_engine_new`에 | 복사본 경로(UTF-8 바이트)를 `nativeEngineNew`에. `immutable=1`·읽기 전용 그대로 |

- 복사와 엔진 생성은 화면 스레드 밖에서 한다(Title의 "사전 준비" 표시). 엔진이 열려 있는 동안 사전 파일을 바꾸거나 지우지 않는다(계약 §9.4).

**`Tick`**(Unity의 `TickClock` 규칙을 옮긴다):

- 시계는 **주입한 단조 시계**다(시험에서는 가짜 시계). 벽시계를 쓰지 않는다.
- 주기 100ms 이하로 `tick { elapsed_ms }`를 보낸다. 한 번에 보내는 값의 상한은 250ms(계약 §13의 6) — 넘는 시간은 버린다.
- **보내지 않는 때**: 연출 구간(§12.4), 앱이 뒤로 가 있는 동안, 응답의 `timer`가 `null`일 때. 돌아온 뒤 첫 간격은 버린다(쉬는 동안의 시간이 한꺼번에 들어가지 않게).
- **보내는 때**: 거절 안내가 떠 있는 동안, '모르겠어요'·"그만하기" 확인 창이 떠 있는 동안(시간은 계속 흐른다 — 그대로).
- 시간 초과는 엔진 이벤트로만 안다. 클라이언트는 30초라는 숫자를 갖지 않는다(ADR-0061 — 예외는 설정 화면 안내 문구 "한 차례 30초" 하나).

> ⚠️ 확인 필요: `jni` 크레이트의 라이선스·버전·딸린 크레이트(도입 시 §3.3에 적는다). 호스트용 `.so`를 JVM 단위 시험이 불러올 수 있는지. r29에서 `libwordchain_jni.so`의 16KB 정렬과 크기. 실기기의 `nativeEngineNew`·`start_match` 시간(100ms를 넘으면 `start_match`만 백그라운드로 — 계약은 그대로).

### 12.4 표현 모델 — 채팅 기록과 풍선 [제안 ADR-0044, ADR-0045]

**R1(변경 — ADR-0045, 사용자 승인 2026-12-07)**: 대결 연출은 "풍선 대결" 하나다. 설정 화면에 종목 고르기가 없다. 계약의 `battle_mode`는 그대로 두고 클라이언트는 `"tank"`를 보낸다(엔진은 이 값을 규칙에 쓰지 않는다 — P4).

**분위기(ADR-0044 §4의 10 — 사용자 결정 2026-12-07)**: **바탕은 하얀색, 좀 더 귀엽게.** 정확한 색·모양·수치 토큰은 시안(목업)에서 나오고, 시안이 정해지면 이 절에 표로 옮긴다(지금은 값이 없다). 어떤 시안이든 지킬 것: 글자 대비 4.5:1 이상(하얀 바탕 위 포함), 자리 색 둘은 밝기도 다르게, 색만으로 알리지 않는다, §12.5의 풍선 규칙(얼굴 없음 등)은 "더 귀엽게"로도 풀리지 않는다, 아래 글자·터치 크기.

**이벤트 → 화면**(전체 표는 ADR-0044 §1):

| 엔진 값 | 화면 |
|---|---|
| `match_started` | 선수마다 풍선 `hits_to_win`개. 기록에 시작 단어(가운데). 칩 = `next_chars` |
| `word_accepted` | 기록에 `player` 쪽 말풍선 — 글은 **이벤트의 `word`**. 입력창·안내 비움 |
| `word_rejected` | **기록은 바뀌지 않는다.** 안내 칸에 사유 문구(§12.5) |
| `attack_hit` | `defender`의 풍선 하나가 터진다. 기록에 시스템 줄 |
| `round_reset` | 기록에 판 구분 줄 + 새 시작 단어. 기록은 지우지 않는다(R4 — 쓴 단어를 올려 볼 수 있다) |
| `match_ended` | `reason`으로만 나눈다: `hits_reached`는 승자 표시, `forfeit`·`no_start_word`는 **승자 표시 없음** |
| 응답의 `timer` | 남은 시간 숫자·막대, 지금 차례. `null`이면 숨김 |

- **남은 풍선 = `hits_to_win` − `hits[상대]`** (표시용 산수. 클라이언트가 따로 세지 않는다).
- 큰 풍선은 **배경층**(연출 — 가려져도 된다), 풍선 수는 **머리 줄에도 작게**(정보 — 항상 보인다).

**칸**(세로 기준, 위 → 아래): 머리 줄(이름·작은 풍선·판 번호·"그만하기") / 배경층의 큰 풍선 위에 채팅 기록 / 안내 칸 / 힌트 줄(허용 첫 글자 칩·남은 시간·'모르겠어요') / 입력 줄(차례 글·입력창·"내기") / 화면 키보드.

| 규칙 | 내용 |
|---|---|
| 겹침 | 정보를 담은 칸은 서로 겹치지 않는다. 겹쳐도 되는 것은 배경의 큰 풍선뿐이고 그 위의 말풍선은 불투명하다 |
| 말풍선의 쪽 | 0번 왼쪽, 1번 오른쪽, 시작 단어·시스템 줄 가운데. 쪽 + 자리 색 + 이름 글로 구분(색만으로 구분하지 않는다) |
| 최신 말풍선 | "지금 이어야 할 단어"다 — 항상 보이게. 크기는 다른 말풍선과 같다(20dp — ADR-0056. 이전: 크게). 무엇으로 시작하는지는 시작 글자 칩(28dp)이 알린다 |
| 끝글자 | 클라이언트가 끝글자를 골라 강조하지 않는다. 시작 글자는 칩(`next_chars`)으로만 알린다(P8) |
| 입력 | **"나"의 것 하나**(핫시트 없음 — ADR-0048). 내 차례에만 엔진으로 보낸다. `player`는 내 자리(AI 대결은 0, BLE 대결은 호스트가 보낸 참가자로 정한다). 상대(AI·옆 기기) 차례에는 입력창이 잠기고 "상대가 생각하고 있어요" 같은 차례 글을 보인다 |
| 연출 구간 | 대결 시작·타격·판 바뀜·종료. 입력 막음, `Tick` 없음, 남은 시간 숨김. 한 구간 2초 이하(제안값) |
| 방향 | 세로 기본 + 가로 허용, 회전해도 상태 유지. 키보드 연 가로에서 필수 칸이 안 들어가는 기기는 대결 화면만 세로 고정(기준은 배치 계산) |
| 자리가 모자랄 때 남기는 순서 | ① 입력 줄 ② 허용 첫 글자 칩 ③ 남은 시간 ④ 최신 말풍선 ⑤ 안내 칸 ⑥ '모르겠어요' ⑦ 머리 줄 ⑧ 지난 말풍선 ⑨ 배경의 큰 풍선 |

**글자·버튼·말풍선 크기** [확정 ADR-0056 — 사용자 결정 2026-12-07. §9.1·§9.3의 수치와 이 자리의 이전 표(48 / 40 / 32 / 24 / 20dp, 대결 버튼 64dp)를 대신한다]:

| 요소 | 값(dp) | 글꼴 |
|---|---|---|
| 앱 제목 | 36 | 원주체(없으면 Noto Bold) |
| 화면 머리말 | 22 | Noto Sans KR Bold |
| 본문·안내 | 16 — **하한 14**(아이에게 보이는 모든 글자) | Noto Sans KR |
| 버튼 글자 | 18 | Noto Sans KR Bold |
| 주 버튼 | 높이 52 | — |
| 보조 버튼 | 높이 44(보이는 크기) | — |
| 터치 영역 | 모든 누를 것 **48 × 48 이상**(보이는 크기가 44여도), 사이 8 이상 | — |
| 말풍선의 단어 | 20 | Noto Sans KR |
| 말풍선 안쪽 여백 / 말풍선 사이 | 가로 10 × 세로 6 / 8 | — |
| 시작 글자 강조(허용 첫 글자 칩) | 28 | Noto Sans KR Bold |
| 남은 시간 숫자 | 22 | Noto Sans KR |
| 입력창(4자 이상 보임) | 글자 20, 높이 52 | Noto Sans KR |
| 거절 안내 | 15 | Noto Sans KR |
| 방 번호·확인 숫자(`CODE`, ADR-0065) | 28(방 번호 6자리, 확인 숫자 2자리 같은 단계 — 제안) | Noto Sans KR Bold |
| 숫자 키패드의 키(ADR-0065) | 키 글자 20, 키 **48 × 48 이상**, 사이 8 이상(제안) | Noto Sans KR Bold |

- 표에 없는 글(머리 줄의 이름·풍선 수·판 번호, 차례 글, 시스템 줄, 크레딧)은 "본문·안내"를 따른다.
- 글자 크기는 dp로 고정한다(기기의 글자 크기 설정을 따르지 않는다 — ADR-0046 §4 그대로). 대비 4.5:1, 색만으로 알리지 않기, '모르겠어요'와 "그만하기"를 다른 구역에 두기는 그대로다.

> ⚠️ 확인 필요: 이 값들은 읽기 연구나 지침에서 온 것이 아니다(이전 값도 그랬다 — §9.1). 근거는 사용자가 기기 한 대에서 본 판단이다. 하한 14dp·거절 안내 15dp가 저학년과 태블릿에서 읽히는지는 `kid-safety-reviewer`의 스크린샷 검토와 실제 사용에서 확인한다(ADR-0056 "남은 결정"의 3).

사용자 결정(2026-12-07, 모두 추천안): 가로 허용 / 채팅 기록은 대결 전체 / "그만하기" 창은 누가 그만두는지 묻지 않는다("대결을 그만할까요?" — `forfeit`의 `player`는 내 자리).

> ⚠️ 확인 필요: 세로 360×640dp급에서 키보드를 연 채 ①~⑤가 들어가는지. 키보드 높이는 기기 한 대의 값뿐이다(세로 약 382dp, 가로 약 226dp). 대결 전체 기록의 목록 성능.

### 12.5 거절 안내와 안전 — 채팅 화면에서 지킬 것 [제안 ADR-0044 §3·§4]

채팅 형식은 "친 글자가 화면에 남는다"는 위험이 새로 생긴다. 그래서 아래를 구조로 막는다.

1. **말풍선에 들어가는 글은 엔진이 준 단어뿐이다**(`start_word`, `word_accepted.word`). 아이가 친 글자를 말풍선에 옮기지 않는다. 그래서 금지어·금지 카테고리 단어·사전에 없는 말은 기록에 나타날 수 없다.
2. **거절은 기록에 남지 않는다** — 말풍선도, 시스템 줄도, 횟수도.
3. 안내 칸의 문구·단어 표시·입력창 처리는 `game-rules.md` §9의 표 그대로다. `word`가 `null`이면 단어 자리를 만들지 않고 **입력창의 글자로 대신 채우지 않는다**(ADR-0020·0024).
4. 숨김 사유 3종(`BannedWord`, `ExcludedWordKind`, `BannedCategory`)은 문구가 하나이고(ADR-0021) 입력창을 비운다. 그 문자열은 화면·기록·Android 로그·저장소 어디에도 남기지 않는다.
5. 사유는 엔진의 `reason`으로만 정한다.
6. 교사가 넣은 금지어 목록은 설정 화면에서만 보인다. 대결·결과 화면에 없다. 기기에 저장하지 않는다.
7. 결과 화면에 채팅 기록을 다시 보이지 않는다.

풍선 연출(§6의 연출 기준을 풍선으로 옮긴 것 — 전체 10항은 ADR-0044 §4):

- 풍선은 **물건**이다(얼굴·팔다리 없음, 매달린 캐릭터 없음).
- 터질 때 색종이·별 조각이 흩어질 뿐이다. 불·연기·파편·바늘·무기·쏘는 그림이 없다. 화면 전체 번쩍임·흔들림·되풀이 깜빡임이 없다.
- 풍선을 잃은 쪽을 놀리는 글·그림이 없다. 시스템 줄 문구는 기존 것("공격 성공!", "시간이 다 됐어요" / "다음에 다시 도전해요").
- 두 선수의 풍선은 모양·크기가 같다. 풍선 수는 색이 아니라 개수로 읽힌다.
- 기기에서 움직임을 줄였으면 움직임 없이 수만 바꾼다.
- 분위기 "매트한 모던 + 귀여움": 광택·사실적 재질 없는 단색 면과 둥근 모서리. 글자 대비 4.5:1 이상, 경고·성공을 색만으로 알리지 않는다.

### 12.6 용량 [확정 ADR-0015·0017 — 배분만 제안]

목표(APK 100MB 이하)와 재는 기준은 그대로다. Unity 런타임과 종목 연출이 빠져 배분이 달라진다. 아래는 **나눠 준 상한**이고 잰 값이 아니다.

| 항목 | 예산 | 지금 아는 것 |
|---|---|---|
| 사전 DB + `manifest.json` + 라이선스 파일(`assets/dict/`) | 30MB | 실측 24.7 MiB(§8.2). `⚠️ 확인 필요`: `assets/`의 `.sqlite`가 APK 안에서 압축되는지 — 압축되지 않는 경우로 잡았다 |
| 네이티브 라이브러리(`libwordchain_jni.so`, SQLite 포함) | 5MB | `⚠️ 확인 필요`: Android용으로 재 본 적 없음 |
| 글꼴(Noto Sans KR 두 굵기 + 원주체) | 10MB | 원주체 TTF 706,020 B(오케스트레이터 확인). `⚠️ 확인 필요`: Noto 파일의 실제 크기 |
| 앱 코드(Kotlin·Compose·AndroidX, 줄인 뒤) | 10MB | `⚠️ 확인 필요`: 빈 뼈대 빌드로 잰다 |
| 리소스(그림은 코드로 그린다), 소리(넣는다면) | 5MB | |
| 여유 | 40MB | Unity 런타임(25MB)과 종목 연출(20MB) 몫이 없어졌다. 예산을 쓰겠다는 뜻이 아니다 |
| **합계** | **100MB** | |

- 설치 후에는 사전 DB가 한 번 더 공간을 쓴다(APK 안 + `filesDir`의 복사본) — 그대로. 측정 기록 표(§8.2)에 Android 빌드의 값을 이어 적는다.
- 빌드 스크립트가 APK와 사전 DB의 크기를 출력하고 100MB를 넘으면 알린다(ADR-0047).

### 12.7 글꼴 [제안 ADR-0046]

| 역할 | 글꼴 | 쓰는 곳 |
|---|---|---|
| 본문 | **Noto Sans KR**(Regular·Bold, 앱에 번들 — 완성형 11,172자) | 단어(말풍선·칩), 입력창, 거절 안내, 이름(만든 이름·고친 이름), 숫자, 이어 붙인 글, **모든 화면의 버튼과 화면 머리말(Bold)** |
| 꾸밈 | **원주체**(Regular 한 굵기) | 코드에 적힌 **고정 문구**만, 32dp 이상 — 새 크기표(§12.4)에서는 **앱 제목(36dp)뿐**이다. 결과 화면의 큰 문구는 제목 크기로 그릴 때만 |

- **ADR-0056(2026-12-07)**: 버튼 글자가 18dp, 화면 머리말이 22dp가 되어 원주체의 "32dp 이상" 조건 밖이다. ADR-0046 §1의 "Title·Setup·Result의 버튼은 원주체로 시작할 수 있다"는 대체됐다. 아래 규칙은 그대로다.

- 원주체 파일에는 **한글 2,350자(KS X 1001) + 인쇄 가능한 ASCII 94자만 외곽선이 있다.** 나머지 한글은 글리프 자리만 있고 비어 있어, 대체 글꼴로 넘어가지 않고 빈칸이 될 수 있다. 그래서:
  1. 원주체는 **아이가 친 글·사전 단어·닉네임을 그리는 데 쓰지 않는다**(역할로 막는다).
  2. 꾸밈 글꼴을 고르는 함수 하나가 **실행 중에도** 문자열의 모든 글자가 범위 안인지 확인하고, 하나라도 밖이면 **문구 전체를 Noto로** 그린다(한 문구 안에서 글꼴이 섞이지 않게).
  3. 범위 상수는 `wonju-outlined-chars.txt`와 같아야 한다(시험 F3). 고정 문구 목록 전체가 범위 안인지도 시험으로 고정한다(F1).
- 원주체 파일은 따로 둔 리소스 폴더(`app/src/wonju/res/font/`)에 **있을 때만** 빌드에 들어간다. 없으면 모든 글이 Noto로 그려지고 빌드·시험은 통과한다.
- **원주체의 공식 라이선스 문서 확보가 출시 조건이다. 그 전에는 글꼴 파일을 커밋하지 않고, 라이선스 이름을 문서·앱 어디에도 추정으로 적지 않는다**(ADR-0038의 규칙 그대로).
- 글꼴을 고쳐 쓰지 않는다(빈 글리프를 지운 변형본을 만들지 않는다 — 허용 여부를 모른다).
- Noto Sans KR의 표기는 넣은 배포본의 `OFL.txt`에서 옮긴다(§3.3 "글꼴 추가 시 할 일" 그대로). Jua는 새 클라이언트에 넣지 않는다.

> ⚠️ 확인 필요: 원주체의 라이선스(미확인). Android에서 외곽선 없는 글자가 실제로 빈칸으로 그려지는지, `res/font`가 OTF를 받는지, 이름으로 찾는 글꼴 리소스가 배포 빌드에서 빠지지 않는지 — 이전 단위 1의 글꼴 확인 화면에서.

### 12.8 안전 기준의 승계 — 무엇이 그대로 가는가

`CLAUDE.md` §6과 승인된 ADR의 안전 규칙은 플랫폼과 무관하다. 새 클라이언트에서 지키는 방법:

| 규칙 | 근거 | Android에서 |
|---|---|---|
| 기본 금지 프리셋 5종 항상 ON, 끌 수 없음 | §6, 계약 §4.1 | 엔진이 적용한다. 클라이언트는 `banned_categories`에 5종을 적지 않는다(그대로). 설정 화면에 "늘 막힌 종류"로 보이기만 한다 |
| 거절 단어 재표시 조건, 숨김 문구 통일 | ADR-0020·0021·0024 | §12.5의 1~5 |
| 비난하지 않는 문구 | §6, `game-rules.md` §9 | 문구 표를 글자 그대로 옮기고 시험으로 고정(C9) |
| 금지어 목록은 설정 화면에서만, 저장 안 함 | ADR-0014 | §12.5의 6. Android 로그에도 쓰지 않는다. 설정 화면의 "어른과 함께 정해요" 구역에 있다(§12.12.2) |
| 기권 종료는 승자 없음 | ADR-0027 | §12.4 |
| 이름: 무작위(동물 + 숫자 4자리) + 눌러서 고치기 **[ADR-0056 — 이전: 목록에서 고르기, 자유 입력 없음. ADR-0062: 바꿀 때까지 기기에 저장]** | §6(문장 개정), ADR-0056·0062 | §12.12.3. 고친 이름은 최대 8자·한글·영문·숫자, **이 기기에만 저장하고(`profile`) BLE로 보내지 않는다**(동물 번호 + 숫자만 간다). 엔진·logcat에도 가지 않는다 |
| 광고·외부 링크 없음. **결제는 About 화면의 후원(`coffee`) 하나뿐** [ADR-0060 — 이전: 결제 없음] | §6(문장 개정), ADR-0059·0060 | About의 메일·주소는 눌리지 않는 글자. 주소·메일을 여는 인텐트·웹뷰를 쓰지 않는다. 후원은 어른 확인 뒤에만 열리고 아무 기능도 열지 않으며 다른 화면에서 권하지 않는다(§12.13.4) |
| 인터넷 없음. 권한은 블루투스 세 가지 + `com.android.vending.BILLING` [ADR-0060 — 이전: 블루투스 세 가지뿐] | §6, R6, ADR-0054·0060 | 네트워크·위치 권한은 선언하지 않고 병합분에는 제거 표시. `BLUETOOTH_SCAN`(`neverForLocation`)·`ADVERTISE`·`CONNECT`·`BILLING`만 허용. 앱 코드는 네트워크를 부르지 않는다(결제의 통신은 Play 스토어 앱이 한다). **디버그·배포 APK 둘 다** 허용 목록 방식의 `check-apk-permissions.sh` 통과. 권한은 "가까운 친구와 대결"에 들어갈 때만 묻는다(API 31 미만에서는 그 버튼이 없어 묻지 않는다) |
| 개인정보 비수집 | R6 | 저장하는 것은 복사한 사전과 **설정 화면의 스위치 값**(역방향, 종류 4개, 선택 카테고리 3개 — ADR-0056)과 **이름(`profile` — 만든 이름·고친 이름, ADR-0062)·누적 경험치 숫자 하나(`xp_total`, ADR-0064)**. 이 값들은 기기 밖으로 나가지 않는다(BLE로 가는 것은 동물 번호·숫자뿐). 금지어 목록은 저장하지 않는다(2026-12-04 결정 — 바꾸려면 사용자 확인). 백업·분석·충돌 보고 없음 |
| 연출의 표현 수준 | ADR-0031의 정신 | §12.5의 풍선 규칙 |
| 글자·터치 크기 | ADR-0056 | §12.4의 표(하한 14dp, 터치 48dp 이상) |

**Unity 시험 가운데 옮기는 것**(화면과 무관한 것 — Kotlin JVM 단위 시험으로):

| Unity 시험 | 옮김 | 지키는 것 |
|---|---|---|
| Bridge: `ContractExamples`, `EventParsing`, `CommandSerialization`, `RejectReasonMapping`, `ErrorResponse`, `AbiVersion` | 옮김(`ffi-bridge`) | 계약 문서의 JSON 예시와 글자 단위로 맞는지, 사유 11종 대응, ABI 불일치 처리 |
| Bridge: `FakeWordChainEngine`, `DictionaryInstaller` | 옮김(`ffi-bridge`) | 가짜 엔진, 복사 7단계 |
| Bridge: `NativeBridge` | 옮김(호스트 `.so`로 왕복 — 되는지 `⚠️ 확인 필요`. 안 되면 기기 시험으로) | 실제 엔진 왕복 |
| Bridge: `BundledAssetUrl` | **바꿈** → "코드에 네트워크 API가 없다"는 검사 | 오프라인 |
| Game: `MatchSetup`, `EngineStartup`, `TickClock` | 옮김(`android-client`) | 설정 → `start_match` JSON, 시작 순서·실패 안내, `Tick` 규칙 |
| Game: `BattleSessionReject`·`Command`·`Event` | 옮김 + 채팅 기록(C1~C10) | 거절 처리, `player` 값, 이벤트 → 화면 상태 |
| Game: `GameText`, `KidSafety3`, `DeviceCheck2`(문구·이름 부분) | 옮김 | 문구 표, 금지 표현, 숨김 사유, 닉네임 목록 |
| Game: `DisplayFont` | 옮김(F1~F5로) | 원주체 범위 |
| Game: `ScreenLayout`, `DeviceCheckLayout`, `Rotation`(배치 계산), `UiTheme`, `StickerButton`, `AnimalTheme` | **버림** — 대상이 없다. 회전은 C10, 배치는 Compose 기기 시험·스크린샷 검토로 대신 | — |

### 12.9 이전 계획 [제안 ADR-0047 §5]

`unity/`는 **동결**한다(읽기 전용 참고 — 새 기능·수정 없음). 제거 조건(ADR-0041 §2): 단위 1~6 완료, 아래 "옮길 것" 표의 모든 행이 닫힘, 새 APK가 권한 검사 통과, 사용자 확인.

> AI 대결·`simulate`·BLE 대결의 단위(A1~A3, B1~B4)와 단위 0·2·3의 바뀐 내용은 **§12.11.7**에 있다(승인 — 그 표가 우선한다).
> 아래 표의 단위 2는 "한방단어 스위치 없음, 늘 **`true`**"(ADR-0057 — 표 안의 "늘 `false`"는 ADR-0049 때의 글이다)로, 단위 3의 `player`는 "내 자리"로, 단위 6의 "Credits"는 "About"(ADR-0059)으로 읽는다. 스플래시·아이콘·후원의 단위는 §12.13.5에 있다. 단위 0(② 계약)의 초안은 `ffi-contract.md` §14다.

| 단위 | 내용 | 주 담당 | 끝났다는 기준 | `qa-rules`가 보는 것 | `kid-safety-reviewer`가 보는 것 |
|---|---|---|---|---|---|
| 0 | ② 계약: `ffi-contract.md`에 JNI 절·Kotlin 규칙, 앱 식별자 확정 | `architect` + `ffi-bridge` | 사용자 승인 | — | — |
| 1 | 뼈대 + 브리지 스모크: `wordchain-jni`, `android/` 뼈대, Kotlin 브리지(JSON·가짜 엔진·사전 복사), 스크립트, 글꼴 확인 화면 | `ffi-bridge`, `android-client` | 기기에서 사전 복사 → 엔진 생성 → `start_match` → `submit_word` 왕복. 권한 검사 통과 | 계약 예시 시험, ABI 불일치, 복사 실패 경로, 패닉이 오류 JSON으로 오는지, 기호 목록 | 권한 검사 결과, 로그에 단어가 남지 않는지 |
| 2 | Title + Setup(이름, 규칙, 금지 설정) | `android-client` | `start_match` JSON이 Unity 때와 같다 | `MatchSetup` 시험(기본값: 정방향 ON·역방향 OFF·**`allow_dead_end_words`는 늘 `false`**, 프리셋 5종을 적지 않음, `battle_mode` = `tank`, 방식별 `ai_players`) | 설정 문구, 금지어 목록이 접혀 있고 저장되지 않는지, 이름 목록 |
| 3 | Battle — 채팅 기록, 힌트, 입력, 거절 안내, 남은 시간, `Tick` | `android-client` | C1~C3·C5·C7~C10, 한글 입력 확인 | 거절 11종 × (기록 불변, 단어 표시, 입력창 처리), `Tick` 규칙, `player` 값, `game-rules.md` 예시 표의 화면 쪽 | 거절 안내 화면(숨김 사유에서 단어가 어디에도 없는지), 문구, 글자 크기 |
| 4 | 풍선(배경층, 머리 줄, 터짐, 판 바뀜) | `android-client` | C4·C5 | 풍선 수 식(`hits_to_win` ≠ 3 포함), 연출 중 `Tick` 없음 | 풍선 규칙 10항, 번쩍임·놀림 없음, 움직임 줄이기 |
| 5 | Result(승리 / 기권 / 시작 단어 없음), "한 번 더!" | `android-client` | C6 | 종료 사유 3종의 표시, 같은 설정으로 다시 시작 | 기권·`no_start_word`에 승자·축하가 없는지, 진 쪽 표현 |
| 6 | Credits, 글꼴 표기, 출시 조건 점검 | `android-client`, 오케스트레이터 | 검토 이슈 0건 | F1~F6, 전체 회귀 | 크레딧(링크 없음, 추정 표기 없음), 원주체 라이선스 확보 여부, 권한·용량 |
| 7 | `unity/` 제거 | 오케스트레이터 | 사용자 확인 | 제거 뒤 `cargo test`·Android 시험 통과 | — |

**옮길 것**(Unity C# → Kotlin. "논리"만 옮긴다 — 화면 코드는 새로 쓴다):

| Unity 원본 | 처리 | Android의 자리 |
|---|---|---|
| `Bridge/IWordChainEngine`, `WordChainBridge` | 옮김 | `bridge/` `WordChainEngine`, `NativeEngine` |
| `Bridge/WordChainJson`, `WordChainCommand`·`Event`·`Errors` | 옮김(`kotlinx-serialization-json`으로) | `bridge/` |
| `Bridge/FakeWordChainEngine` | 옮김 | `bridge/`(시험·미리보기용) |
| `Bridge/DictionaryInstaller`, `DictionaryBundle` | 옮김(읽기만 `AssetManager`로) | `bridge/` |
| `Game/BattleSession`, `BattleViewState` | 옮김 + **채팅 기록·풍선 수**를 더함 | `game/` |
| `Game/GameText` | 옮김(문구 글자 그대로. 닉네임은 승인된 목록) | `game/` |
| `Game/MatchSetup` | 옮김(종목 고르기 삭제, `battle_mode` 고정) | `game/` |
| `Game/TickClock`, `EngineStartup` | 옮김 | `game/` |
| `Game/DisplayFontCharset` | 옮김(범위 확인 함수로) | `ui/` 또는 `game/` |
| `Game/RecentWordsTrail` | **버림** — 채팅 기록이 대신한다 | — |
| `Game/BattleScreenLayout`, `Battle/Visual/*`(배치 계산, `UiTheme`, `ProceduralSprites`, `MascotView`, `StickerButton`, `KoreanFont`), `IBattleStage`와 무대 | **버림** | — |
| `Bridge/Editor/OfflineManifestPostprocessor`, `AndroidManifestPermissionStripper`, `WordChainPluginImporter` | **버림** — manifest 제거 표시와 `jniLibs`가 대신한다 | — |
| `UI/Screens/*` | **버림**(화면 흐름과 문구만 참고) | `ui/` |

### 12.10 승인 뒤 이 문서에서 고친 곳과 남은 곳 (2026-12-07)

§12는 승인됐다. **고친 곳**: 머리말, §1(P1·P4·P6), §2의 그림, §3.1(새 크레이트 표), §4(메모), §8·§9.5~§9.7(머리에 "기록" 표시), §11(16·39·43), §12.2·§12.4·§12.8·§12.9·§12.11.
**남은 곳**(아래 표에서 아직 하지 않은 것 — 내용이 틀린 것이 아니라 Unity 때의 글이 "기록"으로 남아 있다. 구현이 §12를 기준으로 삼는 데 지장이 없고, `unity/`를 제거할 때(단위 7) 함께 정리한다): §3.3의 Unity 패키지 메모·TMP 글꼴 문단, §8.2 용량 표, §9.1~§9.4의 요소 이름, §9.5~§9.7 본문, §10의 Unity 시험.

아래는 작성 때의 계획 표다.

| 절 | 고칠 내용 |
|---|---|
| 머리말, §1 | "Unity" → "클라이언트(Android)". P4를 "대결 연출은 풍선 하나, `BattleMode`는 계약에만 남는다"로 |
| §2 | 그림을 §12.1의 것으로 |
| §3.1~§3.3 | `wordchain-jni` 추가, `jni`와 Android 의존성 표, Unity 패키지 메모·TMP 글꼴 문단 삭제 |
| §4.1 | `BattleMode` 주석: "Android 클라이언트는 `Tank`만 보낸다" |
| §8.1 | 빌드 환경: Unity 버전 삭제, Gradle·`jniLibs`·권한 처리(§12.2, ADR-0047) |
| §8.2 | 용량 표를 §12.6으로 |
| §9.1~§9.4 | 수치는 그대로, 요소 이름을 §12.4의 대응 표로 |
| §9.5~§9.7 | 삭제하고 §12.4·§12.5·§12.7로 대신(기록은 ADR에 남는다) |
| §10 | Unity 시험 → Android 단위 시험(§12.8) |
| §11 | Unity 화면에만 해당하는 항목을 "대상 없음"으로 닫는다 |
| §12.2, §12.4, §12.9 | §12.11의 "§12.1~§12.9에서 바뀌는 곳" 표대로(ADR-0048~0055가 승인되면) |

### 12.11 대전 방식 — AI 대결과 가까운 기기(BLE) 대결 [확정 ADR-0048~0055 — 사용자 결정 2026-12-07]

> 상태: **승인(2026-12-07)**. 사용자가 확인한 것: "승률 80%"는 AI끼리의 승률(ADR-0051의 A), 핫시트 없앰, 한방단어 항상 금지, R6 문장 보완, **최소 API는 26 유지·BLE만 숨김**. 나머지 세부는 추천안.
> 계약에 닿는 것(JSON, 시그니처, 메시지 형식)은 **`ffi-contract.md` §14의 초안이 게이트 ②를 지나야 확정**된다.
> 요구는 사용자의 것이다(2026-12-07, 오케스트레이터 전달: "기본적인 대결은 AI와 하는것으로 하고
> AI의 난이도는 쉬움/보통/어려움, 그리고 한방단어는 사용하지 못하도록, 각 난이도별 서로의 승률은 80% 이상으로, 사람과의 대결은 근접한 기기와의
> 대결로 ble_proximity … 를 이용해서"). 근거와 대안 비교는 각 ADR에 있다.
> 이 절은 §12.1~§12.9 위에 얹힌다. 겹치는 곳은 이 절이 우선한다(아래 "바뀌는 곳" 표).

#### 12.11.1 한눈에

```
┌──────────────────────── Android (Kotlin, Compose) ─────────────────────────┐
│ ui/      Title → 방식 고르기 → [난이도] 또는 [BLE 합류] → Battle → Result   │
│ game/    MatchSnapshot(화면 상태 하나), 문구 표, Tick 시계, 설정 → start_match│
│ nearby/  호스트 GameModule(엔진을 든다), 합류 화면 상태  ── BLE Proximity ──┼─► 옆 기기
│ bridge/  WordChainEngine ─ NativeEngine ─ JNI                               │
└───────────────────────────────────────┬─────────────────────────────────────┘
┌───────────────────────────────────────┴──────────── Rust workspace ─────────┐
│ wordchain-jni → wordchain-ffi(ABI 4) → wordchain-ai(새로) → wordchain-core   │
│                         └──► wordchain-progress(새로, 경험치·레벨 — ADR-0064)│
│ wordchain-cli(simulate) → wordchain-ai                                      │
└─────────────────────────────────────────────────────────────────────────────┘
```

| 결정 | 내용 | ADR |
|---|---|---|
| 대전 방식 | **기본: 한 기기에서 AI와**(사람 = 자리 0, AI = 자리 1). 사람끼리는 **가까운 두 기기(BLE)** 만. 핫시트 없음 | 0048 |
| 한방단어 | **라운드의 첫 수에서만 금지.** 스위치 없음, 클라이언트가 늘 `allow_dead_end_words: true`. 엔진·JSON 모양 그대로 (이전: 항상 금지·늘 `false` — ADR-0049, 대체됨) | **0057** |
| AI | 새 크레이트 `wordchain-ai`. `start_match`의 생략 가능한 `ai_players`, AI의 수는 `tick` 응답에 기존 이벤트로. **ABI 3** → ADR-0063·0064로 **ABI 4** | 0050 |
| 전문가 난이도 | `"expert"` — 전문가 AI만 라운드의 둘째 수부터 한방단어를 낸다(`dead_end_permille`). 사람의 규칙·엔진 판정은 그대로. `word_accepted.dead_end` 표시 필드. 난이도 카드 넷 | **0063** |
| 경험치·레벨 | 새 크레이트 `wordchain-progress`(순수 함수, 외부 의존성 없음) + C 함수 `wc_progress_apply`. Kotlin은 `xp_total` 하나만 저장, BLE로 보내지 않는다 (§12.14) | **0064** |
| 제한시간·이름 | 30초 고정(코어 상수, ABI 불변) / 이름은 바꿀 때까지 기기에 저장(고친 이름은 BLE로 안 보냄) | **0061·0062** |
| 난이도 간격 | AI끼리 1,000대결에서 높은 난이도가 825승 이상(95% 하한 80%) — `wordchain-cli simulate` | 0051 |
| BLE 대결 | 엔진은 호스트 기기에서만. 상대는 행동을 보내고 화면 상태를 받는다. 관전·자유 글·기기 이름 없음 | 0052 |
| 최소 API | **26 유지.** API 31 미만 기기에서는 BLE 대결을 숨긴다(AI 대결만) | 0053 |
| 권한·원칙 | "오프라인" = 인터넷 없음. 권한은 블루투스 세 가지뿐(허용 목록 검사), 위치 권한 금지 | 0054 |
| 의존성 | BLE Proximity 0.1.1(ADR-0067) + wire-runtime + bcprov. 파일은 체크섬과 함께 커밋. QR 없음 | 0055 |

#### 12.11.2 크레이트 경계 (§3에 더해지는 것)

| 크레이트 | 책임 | 의존 | 담당 |
|---|---|---|---|
| **`wordchain-ai`**(새로) | AI 선수(`AiPlayer`), 난이도 조절값 표(`AiParams`), 대결 운전기(가칭 `MatchDriver`: `GameState` + 자리별 AI) | `wordchain-core`, `wordchain-hangul`, `rand_core`·`rand_chacha`(승인된 것 — 새 의존성 없음) | `rust-core` |
| `wordchain-core` | 그대로. AI가 읽을 **읽기 전용 조회**를 공개한다(허용 판정, 금지어·사용 단어 여부, 첫 글자별 이을 단어 수, "한방단어가 아닌 이을 단어가 있는가"의 기억) | 그대로 | `rust-core` |
| `wordchain-ffi` | 엔진 핸들이 `GameState` 대신 운전기를 든다. ABI 상수 4. 상태 없는 `wc_progress_apply`(ADR-0064) | + `wordchain-ai`, `wordchain-progress` | `ffi-bridge` |
| **`wordchain-progress`**(새로, ADR-0064) | 경험치 표·레벨 곡선의 순수 함수 둘(`progress_of`, `apply_result`). std만, 시계·난수·파일 I/O 없음, `#![forbid(unsafe_code)]` | 없음 | `rust-core` |
| `wordchain-cli` | 하위 명령 `simulate` | + `wordchain-ai` | `rust-core` |

- `wordchain-ai`도 `#![forbid(unsafe_code)]`, 시계·파일 I/O 없음이다. **AI는 core 밖에서 이벤트를 보고 `Command`(`SubmitWord`·`GiveUpTurn`)를 만든다** — AI의 단어는 사람의 단어와 같은 판정을 거친다. core의 상태 머신·판정 순서는 바뀌지 않는다.
- AI의 난수기는 대결 seed와 자리 번호에서 만든 별도 흐름이다. core의 난수(첫 선공, 시작 단어)에 영향을 주지 않는다(§7).
- `CLAUDE.md` §3.2 문안(제안): `rust-core`의 쓰기 범위를 `core/crates/wordchain-{core,hangul,cli,ai}`로. §2의 그림과 §2.2의 크레이트 목록에 `wordchain-ai`를 더한다. §4에 `cargo run --release -p wordchain-cli -- simulate --dict <DB> --pair normal:easy --matches 1000` 한 줄.

#### 12.11.3 AI — 계약과 시간 (ADR-0050. 확정은 ② 계약 단계)

| 주제 | 제안 |
|---|---|
| 요청 | `start_match.config.ai_players: [{ "player": 1, "level": "easy" \| "normal" \| "hard" \| "expert" }]` — 생략 가능(`"expert"`는 ABI 4, ADR-0063). 없으면 지금과 같다 |
| AI의 수 | 클라이언트는 지금처럼 `tick`만 보낸다. AI 차례의 누적 시간이 `think_ms`에 닿는 `tick`의 응답에 `word_accepted`(또는 `attack_hit(cause: gave_up)` → …)가 실린다. 그 `tick`의 남은 시간은 버린다 |
| AI 자리로 온 바깥 명령 | `command_ignored(reason: "ai_controlled")` — 새 값 |
| 조절값 | JSON으로 넘기지 않는다. `wordchain-ai`의 표에만 있다 |
| 함수 | 엔진 쪽 C 함수 5개·JNI 함수 4개 그대로. ADR-0064로 C 함수 6개·JNI 함수 5개(`wc_progress_apply`·`nativeProgressApply`, §12.14) |
| ABI | `2` → `3`(ADR-0050) → **`4`**(ADR-0063·0064 — `"expert"`, `word_accepted.dead_end`, `wc_progress_apply`를 한 번에) |
| 30초 | AI는 시간 초과로 지지 않는다(`think_ms` < 15,000 — 값은 그대로, ADR-0061). 못 이으면 포기한다 |
| 연출·뒤로 감 | 클라이언트가 `tick`을 보내지 않으면 AI도 생각하지 않는다(§12.3의 규칙 그대로) |

**난이도 조절값 — 표 하나**(초기 제안값. 재지 않았다 — ADR-0051의 시뮬레이션으로 맞춘다):

| 조절값 | 쉬움 | 보통 | 어려움 | **전문가**(ADR-0063) |
|---|---|---|---|---|
| 어휘 등급(기초사전) | 초급 | 초급 + 중급 | 초급 + 중급 + 고급 | 초급 + 중급 + 고급 |
| 고르는 방식 | 친절(상대가 이을 단어가 많은 쪽) | 무작위 | 공격(상대가 이을 단어가 적은 쪽) | 공격 |
| 후보 표본 수 | 8 | 1 | 16 | 32 |
| 상대에게 남기는 이을 단어 하한 | 100 | 10 | 1 | 1 (한방단어를 고른 차례에는 적용 안 함) |
| 차례마다 포기할 확률 | 0.45 | 0.18 | 0.06 | 0.02 |
| 생각하는 시간(ms) | 2,500~5,000 | 2,000~4,000 | 1,500~3,000 | 1,500~3,000 |
| **`dead_end_permille`**(새) | 0 | 0 | 0 | **400** — 첫 수가 아닌 차례에 한방단어 후보가 있을 때 고를 확률 |

**AI가 낼 수 있는 단어**(모든 난이도): 기초사전 등급어 · 일반 명사 뜻 · 표준·기초의 일반어 · `filter.allows` · `safe_without_allowlist` · 금지어 아님 · 쓰이지 않음 · 첫 글자가 `next_chars` · 한방단어 아님 · 한방단어가 아닌 이을 단어를 1개 이상 남김(**전문가만 예외**: 라운드의 첫 수가 아닌 차례에 `dead_end_permille` 확률로 한방단어를 고를 수 있다 — 나머지 안전 조건은 그대로, 첫 수에는 고르지 않는다. core의 `MatchView::is_first_move_of_round`로 판정과 같은 정의를 쓴다. ADR-0063). 시작 단어 후보(§5.5의 2번)와 같은 안전 기준에 등급 범위만 다르다. 인명·끈 종류·허용 목록으로 풀린 단어는 어떤 설정에서도 AI가 내지 않는다.

**수용 시험**(ADR-0051): 보통 대 쉬움, 어려움 대 보통, 어려움 대 쉬움 — 짝마다 1,000대결, seed `1..=1000`(맞추는 목록)과 `100_001..=101_000`(확인하는 목록), 자리 교대, 앱 기본 설정, 실제 사전. 통과: 두 목록 각각에서 높은 난이도 825승 이상, 무효 대결 0. **ADR-0063으로 필수 짝에 전문가 대 어려움이 더해진다**(전문가 대 보통·쉬움은 참고 값, 전문가의 단어가 `DeadEndOnFirstMove`로 거절된 횟수 0, 출력에 "한방단어로 낸 수").
**"앱 기본 설정"은 ADR-0057·0058로 바뀌었다**: `allow_dead_end_words: true`, `banned_categories: ["metal"]`. 이 설정으로 다시 잰다(`rust-core`). AI가 낼 수 있는 단어의 조건(위 — "한방단어 아님" 포함)은 그대로다 — AI가 둘째 수부터 한방단어를 낼지는 ADR-0063으로 닫혔다: **전문가만 낸다**, 쉬움·보통·어려움은 내지 않는다.

> ⚠️ 확인 필요: 위 조절값으로 기준을 넘는지 돌려 보지 않았다. 등급어에 AI 조건을 건 뒤의 단어 수·첫 글자 분포, `graded_words(Advanced)`를 읽는 시간, 시뮬레이션에 걸리는 시간도 재지 않았다.
>
> "80% 이상"을 AI끼리의 승률로 읽는 것은 **사용자가 확인했다**(2026-12-07 — ADR-0051). 쉬움이 아이에게 실제로 쉬운지는 아이들과 해 봐야 안다 — 아이가 쉬움을 이기는 비율의 목표는 "절반 넘게"를 **잠정 목표**로 쓰고 사용자 확인을 기다린다.

#### 12.11.4 BLE 대결 (ADR-0052)

| 주제 | 규칙 |
|---|---|
| 판정 | 엔진은 **호스트 기기에서만** 돈다(라이브러리의 `GameModule` 안에서 `WordChainEngine`으로). 상대 기기는 엔진을 돌리지 않는다 |
| 자리 | 호스트 = 0, 들어온 기기 = 1. 행동에 `player`가 없다 — 호스트가 보낸 참가자로 정한다 |
| seed·설정 | 호스트가 만든다. seed는 보내지 않는다. 설정은 호스트의 것. **금지어 목록은 보내지 않는다** |
| 행동 | `submit_word { word }`, `give_up_turn`, `forfeit`, `rematch_ready` (JSON, 512B 안) |
| 화면 상태 | **`MatchSnapshot`** 하나. 한 기기 대결에서는 엔진 이벤트를 접어 만들고, BLE 대결에서는 호스트가 만들어 view로 보낸다(4KB 안 — 기록은 끝부분만). `ui/`는 어느 방식인지 모른다 |
| 연출 | 엔진 이벤트 JSON을 event로 그대로 보낸다(놓쳐도 화면은 view로 맞는다) |
| 거절 | **낸 사람의 view에만** 싣는다. `word`의 조건은 엔진 값 그대로(ADR-0020·0024) |
| 시간 | 호스트의 엔진에서만 흐른다. view는 상태가 바뀔 때 + 차례 중 2초마다. 상대 기기의 남은 시간은 **표시용 보간**(판정 아님). 판정은 호스트 도착 순서, 지연 보정 없음. 행동에 차례 번호를 싣고, 차례가 지난 제출·포기는 버린다 |
| 끊김 | 잠깐 끊기면 호스트가 `tick`을 멈춘다. 유예(상대 10초 / 호스트 15초 — 라이브러리 값)를 넘기면 `forfeit` → **승자 표시 없음**(ADR-0027). 끊김으로 멈춘 시간의 합 상한 30초(제안) |
| 관전자 | 없다(`minPlayers = maxPlayers = 2`, `allowSpectators = false`) |
| 합류 | 부딪히기 + 확인 코드(2자리) + 양쪽 수락, **또는 방 번호(6자리) + 확인 숫자 + 방장 승인**(ADR-0065, §12.11.7). QR·후보 목록 고르기 없음 |
| 이름 | 무작위로 만든 이름의 **동물 번호 + 4자리 숫자**를 고정 형식으로 보낸다(ADR-0056 — 이전: 목록의 번호). **아이가 고친 이름은 보내지 않는다.** 받은 글을 그대로 그리지 않고 자기 목록에서 찾는다. 형식이 틀리면 "친구" |
| social | 보내지 않고, 받아도 그리지 않는다 |
| 라이브러리 문구 | 그대로 그리지 않는다. 화면 종류·사유 값으로 앱의 문구 표에서 고른다 |
| 남기는 것 | 없다. 상대에 대한 것을 저장하지 않는다 |

`proximity-default.yaml`에서 고칠 값(제안 — 나머지는 기본값 그대로):

| 키 | 기본 | 이 앱 | 까닭 |
|---|---|---|---|
| `session.max_players` | 8 | 2 | 1:1 |
| `session.max_spectators` | 4 | 0 | 관전자 없음 |
| `social.max_msg_per_min` | 20 | 0 | 자유 글 없음 — `⚠️ 확인 필요`: 0을 받아들이는지 |
| `transport.link_timeout_ms` | 6000 | 10000 | 대결 중 잦은 끊김 — 잠깐 약해진 신호로 링크를 끊지 않는다. 라이브러리 0.1.1부터 연결 우선순위 HIGH도 요청한다(ADR-0067) |

> ⚠️ 확인 필요: 위 값들을 라이브러리가 받아들이는지, 관전·후보 고르기의 길이 실제로 닫히는지, 번호 합류가 방장 승인 없이 들어오지 않는지, 교실 여러 방에서의 번호 회전, 라이브러리가 기기에 저장하는 것이 있는지, 호스트 타이머를 100ms 주기로 써도 되는지, 태블릿끼리 부딪히기가 아이에게 쉬운지 — ADR-0052.

#### 12.11.5 플랫폼·권한·의존성 (ADR-0053~0055)

| 항목 | 값 |
|---|---|
| 최소 API | **26**(§12.2 그대로). `build-native.sh`의 API 수준도 26. `compileSdk` 36 이상 |
| BLE가 되는 기기 | **API 31 이상.** 판단은 한 곳(`NearbyAvailability` — `Build.VERSION.SDK_INT >= 31`)에서만 한다. 31 미만에서는 방식 고르기에 "가까운 친구와 대결" 버튼이 **없다**(잠긴 버튼·안내 글도 없다). 권한 안내·요청도 일어나지 않는다 |
| minSdk 31 AAR을 받는 방법 | 앱 manifest의 `<uses-sdk tools:overrideLibrary="…">`에 **proximity AAR의 패키지만** 적는다(다른 라이브러리에는 쓰지 않는다). 옛 블루투스 권한(`BLUETOOTH`·`BLUETOOTH_ADMIN`)·위치 권한을 31 미만용으로 더하지 않는다 |
| 31 미만에서 라이브러리 코드 | 라이브러리의 타입은 **`nearby/` 패키지 안에서만** 쓴다. `game/`·`ui/`는 `game/`의 인터페이스(`NearbyMatchGateway`)만 안다. 앱 시작 경로(Application, Activity 생성, 의존성 묶기)에서 `nearby/`의 클래스를 만들거나 참조하지 않는다. `nearby/`의 진입점에는 API 31 요구 표시를 단다 |
| 시험(출시 조건) | `nearby/` 밖에서 라이브러리 패키지를 import하지 않는다는 정적 검사 / SDK 30으로 돌리는 단위 시험(버튼 없음, 게이트웨이를 만들지 않음) / **API 26~30 기기나 에뮬레이터에서 디버그·배포 빌드가 켜지고 AI 대결이 끝까지 된다** |
| 권한 | `BLUETOOTH_SCAN`(`neverForLocation`), `BLUETOOTH_ADVERTISE`, `BLUETOOTH_CONNECT`, 그리고 **`com.android.vending.BILLING`**(ADR-0060 — 후원 결제. 실행 중에 묻지 않는 권한) — 이 넷뿐. 네트워크·위치 권한은 없다 |
| 권한 검사 | `check-apk-permissions.sh`를 **허용 목록 방식**으로: 위 넷 밖의 권한이 있으면 실패, `neverForLocation`이 없으면 실패. 디버그·배포 둘 다 |
| 권한을 묻는 때 | "가까운 친구와 대결"에 들어갈 때만. 앱의 안내 화면(어른과 함께) → 시스템 창. 거절해도 AI 대결은 된다 |
| 더하는 의존성 | `proximity-core`·`proximity-platform`(AAR), `proximity-crypto`(JAR) 0.1.1(ADR-0067 — 처음엔 0.1.0), `proximity-testing`(시험에만), `wire-runtime` 5.5.1, `bcprov-jdk18on` 1.85. 코루틴은 1.10.2 이상 |
| 넣지 않는 것 | QR(ZXing), 카메라 권한 |
| 파일 | `android/app/libs/`에 체크섬(`SHA256SUMS`)과 함께 **커밋한다**. 빌드 전에 체크섬 검사 |

> ⚠️ 확인 필요: 교실 기기의 Android 버전(31 미만의 비율), BLE 광고 지원 여부. 라이브러리와 딸린 의존성의 라이선스·크기·끌려오는 의존성. 세 권한이 시스템 창 하나로 묻는지. 자세한 목록은 ADR-0053~0055.
>
> ⚠️ 확인 필요(ADR-0053): proximity AAR의 패키지 이름(`overrideLibrary`에 적을 값), AAR의 manifest에 앱이 켜질 때 스스로 도는 구성요소(초기화 제공자 등)가 있는지 — 있으면 31 미만에서 꺼야 한다, 클래스가 실제로 쓰일 때만 불린다는 것이 R8(코드 줄이기) 뒤에도 지켜지는지, 31 미만 기기의 앱 설정 화면에 블루투스 세 권한이 어떻게 보이는지. 확인 전에는 "된다"고 적지 않는다 — 위 표의 마지막 줄(실기 확인)이 출시 조건인 까닭이다.

용량(§12.6에 더해지는 줄 — 잰 값 없음): BLE 라이브러리와 `bcprov`의 몫은 "여유 40MB"에서 나온다. 첫 빌드에서 재어 표에 적는다.

#### 12.11.6 §12.1~§12.9에서 바뀌는 곳 (ADR-0048~0055 — 승인 2026-12-07. 이 표가 §12.1~§12.9보다 우선한다)

| 곳 | §12.1~§12.9의 글 | 바뀜 |
|---|---|---|
| §12.1 그림·표 | `Setup(이름·규칙·금지 설정)`, "ABI 2 그대로" | 방식 고르기 → 난이도 / BLE 합류. `nearby/` 패키지. **ABI 3**, `wordchain-ai` (§2의 그림이 지금의 것이다) |
| §12.2 최소 API | 26 | **26 그대로.** BLE 대결만 API 31 이상에서 보인다(고쳤다) |
| §12.2 의존성 표 | — | §12.11.5의 의존성 |
| §12.3 ABI 행 | "값은 2 그대로" | 기대값 3 |
| §12.4 "입력" 행 | "하나(한 기기 번갈아 쓰기). `player`에는 항상 직전 응답의 `timer.player`" | 입력은 **"나"의 것 하나**. 내 차례에만 보낸다. `player`는 내 자리(AI 대결 0, BLE는 호스트가 정함) |
| §12.4 사용자 결정 항목 | "'그만하기' 창은 누가 그만두는지 묻지 않는다(권장)" | 닫힘 — 방식이 정해 준다(ADR-0048) |
| §12.8 "네트워크 권한 없음" 행 | 권한 없음 | 블루투스 세 가지만(ADR-0054) |
| §12.9 단위 2 | 기본값 "한방 허용" | 한방단어 스위치 없음, ~~늘 `false`~~ **늘 `true`**(ADR-0057). 방식·난이도 고르기 |

#### 12.11.7 이전 계획에 더해지는 단위 (§12.9의 표에 끼워 넣는다)

순서: AI 대결(기본 방식)을 먼저 끝내고 BLE 대결을 얹는다. 단위 1~6의 번호는 그대로 두고 아래를 더한다.

| 단위 | 내용 | 주 담당 | 끝났다는 기준 | `qa-rules`가 보는 것 | `kid-safety-reviewer`가 보는 것 |
|---|---|---|---|---|---|
| 0(넓힘) | ② 계약: `ai_players`·`ai_controlled`·ABI 3, core의 읽기 전용 조회, "근접 대결 메시지" 절(행동·`MatchSnapshot`·event) | `architect` + `ffi-bridge` + `rust-core` | 사용자 승인 | — | — |
| A1 | `wordchain-ai`: AI 선수, 조절값 표, 운전기(픽스처 사전으로 TDD) | `rust-core` | 결정론·안전 조건·시간 시험 통과 | AI 단어의 조건 10가지, 같은 seed → 같은 이벤트, AI가 있어도 시작 단어 순서가 같음, `think_ms` 경계 | AI가 낼 수 있는 단어의 범위(표본 목록 검토) |
| A2 | `wordchain-cli simulate` + 조절값 맞추기 + 수용 시험 | `rust-core`, `qa-rules` | 세 짝 × 두 목록 825승 이상, 무효 0 | 수용 시험, 자리 교대, 같은 인자 → 같은 출력 | 쉬움이 "자주 못 잇는가"(평균 받아친 수), 어려움이 한방을 쓰지 않는지 |
| A3 | `wordchain-ffi`가 운전기를 든다(ABI 3), Kotlin 브리지의 `ai_players` | `ffi-bridge` | `ai_players` 없는 응답이 이전 예시와 같다. 기기에서 AI가 둔다 | 계약 예시, `ai_controlled`, ABI 불일치 | — |
| 2(바뀜) | Title + 방식 고르기 + 난이도 + 어른용 설정(한방단어 스위치 없음) | `android-client` | `start_match` JSON 시험 | `allow_dead_end_words`가 늘 **`true`**(ADR-0057 — 이전: 늘 `false`), `banned_categories`의 기본에 `metal`(ADR-0058), 방식별 `ai_players` | 방식·난이도 화면 문구, AI의 이름 |
| 3(바뀜) | Battle — 내 차례 / 상대 차례, AI가 생각하는 동안의 표시, `MatchSnapshot` | `android-client` | 상대 차례에 입력이 엔진으로 가지 않는다 | 상대 차례의 입력, `forfeit`의 자리 | AI가 포기했을 때의 문구, "친구" → "상대" 문구 |
| B1 | BLE 의존성 넣기(`libs/`, 체크섬), 권한 검사 스크립트를 허용 목록 방식으로, **최소 API 26 + `tools:overrideLibrary` + `NearbyAvailability` 문**(ADR-0053) | `ffi-bridge`, `android-client` | 빈 화면 앱이 빌드되고 권한 검사 통과. **API 26~30 에뮬레이터에서 앱이 켜지고 BLE 버튼이 없다** | 스크립트 시험(허용 셋 / 금지 / 모르는 권한 / `neverForLocation`), 의존성 트리 | 병합된 권한 목록 |
| B2 | `nearby/`: 호스트 `GameModule`, 행동·view·event, 끊김 처리(가짜 망으로 TDD) | `android-client` | 라이브러리 계약 시험 키트 통과, ADR-0052의 시험 | 자리 속이기, 거절이 낸 사람에게만, view 4KB, 끊김 → 승자 없음 | 금지어 목록·숨김 사유 단어가 어느 메시지에도 없는지 |
| B3 | 합류 화면(방 만들기, 부딪히기, 확인 코드), 권한 안내, 끊김 화면 | `android-client` | 가짜 망으로 합류 → 대결 → 결과 | 이상한 닉네임 글·social을 받아도 화면이 안전한지 | 권한 안내·확인 코드·끊김 문구, 기기 이름이 보이지 않는지, 아무것도 저장하지 않는지 |
| B4 | 기기 2대 확인 | 오케스트레이터 + 사용자 | 두 기기에서 대결 한 번 끝까지, 끊김 한 번 | 지연·남은 시간 표시의 차이 기록 | 아이가 권한 창·확인 코드를 이해하는지(가능하면 써 보기) |

#### 12.11.7 방 번호로 들어가기 [확정 ADR-0065 — 사용자 결정 2026-12-09, 추천안 전부. 화면 문구는 `kid-safety-reviewer` 검토 전 제안]

부딪히기가 기본이고, 막힐 때를 위한 **보조 길**이다. 판정·엔진·ABI·대결 메시지·`gameVersion`은 바뀌지 않는다. 권한은 블루투스 셋 + BILLING 그대로, 카메라·QR 없음.

| 항목 | 규칙 |
|---|---|
| 번호 | 라이브러리의 세션 코드 **숫자 6자리**를 그대로 쓴다(`382 517`처럼 세 자리씩 띄어 보임, 앞 0 유지). 앱은 만들지 않고 읽어서 보이기만 한다 |
| 보이는 곳 | 방장 기기의 "친구를 기다려요" 화면 **한 곳뿐**. 광고(무선 신호)에 싣지 않고, 저장·기록(logcat 포함)하지 않으며, 친구 기기·대결 메시지에도 없다 |
| 친구 쪽 입력 | **앱이 그린 숫자 키패드**(시스템 글자판 없음, 붙여넣기 없음). 6자리가 차야 "들어가기"가 눌린다. 번호 화면에 있는 동안 부딪힘은 무시한다 |
| 확인 | 친구 화면과 방장 화면에 **확인 숫자(2자리)** 를 띄우고 방장이 같은 것을 보고 "들어와요"(1초 뒤 눌림, 20초 안에). 한 번에 요청 하나 |
| 방 닫기 | 친구 없이 **5분**이면 앱이 방을 닫고 "다시 방 만들기"를 보인다. 번호는 방이 닫히거나 친구가 들어오면 쓸모가 없다 |
| 실패 쉬기 | 친구 쪽 **연속 3번 실패 → 30초 쉬기**(앱이 켜진 동안만, 저장 안 함) |
| 실패 문구 | 1단계는 **한 문구**("번호로 방을 찾지 못했어요…"). 사유별 문구는 라이브러리가 사유 값을 줄 때 |
| 라이브러리 | 0.1.0을 고치지 않는다. 개선(G1~G3)은 **교실 여러 방 실측 뒤**에 사용자가 정한다 |

> ⚠️ 확인 필요: 0.1.0 AAR에 `joinWithCode`가 실제로 있는지(`javap`), 가짜 망이 코드 합류를 흉내 내는지 — 구현 첫 단계(ADR-0065 구현 단계 1).

### 12.12 기기 화면을 본 뒤의 조정 — 크기, 설정 화면, 정방향 고정, 이름 [확정 ADR-0056 — 사용자 결정 2026-12-07]

> 사용자가 기기에서 화면을 보고 정했다(원문은 ADR-0056). 네 방향은 사용자 지시이고 수치·이름의 안전 규칙은 추천안이다.
> **엔진·JSON 계약·ABI는 바뀌지 않는다** — 바뀌는 것은 `android/`의 화면과 클라이언트가 보내는 값뿐이다.
> §12.1~§12.11과 겹치는 곳은 이 절이 우선한다(§12.12.4의 표). 단위 2·3·B2·B3의 구현과 검토는 이 절을 기준으로 한다.

#### 12.12.1 화면 흐름

```
스플래시(약 2초, 새로 켤 때만) → Title
Title ─┬─ 방식 고르기 ─┬─ AI와 대결 → 난이도·이름·시작 ───────────────────┐
       │               └─ 가까운 친구와 대결(API 31 이상) → BLE 합류 ────┤→ Battle → Result
       ├─ "설정" 버튼 → 설정 화면(규칙 / "어른과 함께 정해요") → Title
       └─ "About" 버튼 → About(제작자·문의 메일·라이선스·버전·후원[어른 확인]) → Title
```

- 스플래시와 About은 ADR-0059, 후원은 ADR-0060 — 규칙은 §12.13. "About"은 이전의 "자료 출처"(Credits)를 대신한다.

- 설정 화면은 제목 화면에서만 들어간다. 대결 중에는 들어갈 수 없고, 값은 `start_match`를 만들 때 한 번 읽는다("한 번 더!"는 같은 설정).
- AI 대결 전 화면에는 **난이도·이름·시작**만 있다(규칙 스위치 없음).
- 크기는 §12.4의 표다.

#### 12.12.2 설정 화면

| 구역 | 항목 | 기본값 | 엔진으로 가는 값 | 기기에 저장 |
|---|---|---|---|---|
| 규칙 | 두음법칙 역방향 | OFF | `rules.dueum_reverse` | 한다 |
| 규칙 | 사전 종류 4개(방언, 북한어, 옛말, 우리말샘에만 있는 말) | 모두 허용 | `rules.allow_dialect`·`allow_north_korean`·`allow_archaic`·`allow_opendict_only` | 한다 |
| 안내(스위치 아님) | **첫 단어로는 한방단어를 낼 수 없다**(문구 제안: "첫 단어로는 끝이 막히는 말(한방단어)을 쓸 수 없어요" — 검토 대상) / 제한시간 30초 | — | 늘 `allow_dead_end_words: true`(ADR-0057 — 이전: 늘 `false`, ADR-0049) / 코어 상수(ADR-0061) | — |
| "어른과 함께 정해요" | 금지어 목록(추가·삭제) | 없음 | `banned_words` | **하지 않는다**(2026-12-04 결정 — 사용자 확인 전의 기준) |
| "어른과 함께 정해요" | 선택 금지 카테고리 3종(전문어, 종교, 군사) | 허용 | `banned_categories`(`specialized`·`religion`·`military`) | 한다 |
| "어른과 함께 정해요" | 선택 금지 카테고리 **금속 이름**(ADR-0058 — 위 3종과 같은 "더 막을 종류" 묶음에 둔다) | **막기 켜짐**(저장값이 없으면 켜짐). 끌 수 있다 | `banned_categories`의 `metal` | 한다 |
| "어른과 함께 정해요" | 기본 안전 프리셋 5종 | 잠긴 채 ON(표시만) | 보내지 않는다(엔진이 항상 적용) | — |
| "어른과 함께 정해요" | **처음으로 되돌리기**(ADR-0062·0064): 레벨을 1로(누적 경험치 0), 이름을 새로. 확인 창 한 번("레벨과 이름이 처음으로 돌아가요. 되돌릴까요?" — 검토 대상) | — | 보내지 않는다 | `profile`을 지운다 |

- **두음법칙 정방향은 설정에 없다.** 앱은 늘 `rules.dueum_forward: true`를 보낸다(AI 대결, BLE 호스트). 엔진의 필드와 판정은 그대로다(CLI·엔진 시험용) — 한방단어(ADR-0057 — 늘 `true`)와 같은 방식. "항상"을 지키는 곳은 설정을 `start_match`로 옮기는 한 곳(`game/`의 `MatchSetup`)이고 시험으로 고정한다(ADR-0056의 S1).
- 저장은 `SharedPreferences`(앱 전용)다. 값이 없거나 읽을 수 없으면 기본값. 모든 대결(AI, BLE 호스트)에 적용한다. BLE로 들어간 쪽의 설정은 쓰이지 않는다(설정은 호스트의 것이고 상대에게 보내지 않는다 — §12.11.4 그대로).
- 어른 구역에는 잠금이 없다(보호자 잠금은 MVP에 없다 — 그대로). 어떤 조작으로도 기본 안전 프리셋은 꺼지지 않는다.
- `no_start_word`의 안내는 대결을 시작하려던 화면에 보이고, 고치는 곳은 설정 화면이다.

#### 12.12.3 이름

| 주제 | 규칙 |
|---|---|
| 만들기 | **저장된 이름이 없을 때**(첫 실행, 데이터 삭제 뒤, "새 이름 받기" 뒤) 한 번 만들어 바로 저장한다 [ADR-0062 — 이전: 앱이 켜질 때마다]. **동물 이름 + 숫자 4자리**(예: `펭귄1234`). 동물 목록은 `game/`의 코드 상수(순서를 바꾸지 않고 끝에만 더한다, 이름은 4자 이하 — 합쳐 8자 안). 화면 쪽 난수이며 엔진의 seed와 무관하다(P2·P3에 닿지 않는다) |
| 고치기 | 이름을 누르면 고칠 수 있다. 최대 8자, 한글·영문·숫자만. 비우면 만든 이름으로 돌아간다 |
| 보관 | **바꿀 때까지 기기에 저장한다**(ADR-0062 — 이전: 저장하지 않음). 앱 전용 `SharedPreferences`의 따로 둔 파일 `profile`(규칙 저장소와 분리 — `RulesStore`는 아는 키 밖의 값을 지운다). 키: `name_animal`·`name_number`·`name_custom`(없을 수 있다). 읽을 때 범위·규칙을 벗어난 값은 버린다(번호가 틀리면 새로 만든다, 고친 이름만 틀리면 그것만 버린다). `allowBackup="false"` 그대로 |
| 지우기 | 이름 고치는 창의 **"새 이름 받기"**(확인 창 없음), 설정 "어른과 함께 정해요"의 "처음으로 되돌리기"(레벨과 함께, ADR-0064), 기기 설정의 데이터 삭제, 앱 삭제 |
| 안내 | 이름 고치는 창에 "진짜 이름 말고 별명을 지어요. 이 이름은 이 기기에만 저장돼요"(제안 — `kid-safety-reviewer` 검토) |
| BLE | 표시 이름으로 **만든 이름의 동물 번호 + 숫자**만 보낸다(형식은 `ffi-contract.md` §14.7 (4) — 그대로). **고친 이름은 어떤 BLE 메시지에도 실리지 않는다.** 그 번호는 "새 이름 받기" 전까지 같다(고정 식별자가 아니라는 ADR-0056의 문장은 참이 아니게 됐다) |
| 엔진·로그 | 엔진에 보내지 않는다(P6). logcat에 쓰지 않는다 |
| 글꼴 | Noto Sans KR |

- 바뀌는 안전 문장: `CLAUDE.md` §6 "자유 입력 없이 목록에서 고르는 닉네임", §9.5의 "글자를 직접 쳐 넣는 닉네임은 두지 않는다". 지켜지는 것: 자유 글이 **다른 기기로 가지 않고, 기기에 남지 않고, 엔진으로 가지 않는다.**
- 남는 위험(ADR-0062): 아이가 이름 칸에 실명·나쁜 말을 적으면 **그 기기에 남고**, 교실 공용 기기에서는 다음 아이에게도 보인다(8자, 평문, 앱 전용 저장소, 다른 기기·제작자·엔진·로그로 가지 않음). 거르는 장치는 없다. 대응: 안내 문구, "새 이름 받기", "처음으로 되돌리기". 검토에서 받아들일 수 없다고 나오면 교사용 스위치 "이름 고치기 끄기"(무작위 이름만)로 물러선다. **`kid-safety-reviewer` 검토 대상**이다.
- BLE 광고 단계에 표시 이름이 실리는지는 확인되지 않았다. 실린다면 고정 번호가 주변 기기에도 보이므로 대결마다 새 번호를 보내는 쪽으로 물러선다(ADR-0062 §3, `android-client`가 확인).

#### 12.12.4 앞 절에서 바뀌는 곳 (이 표가 우선한다)

| 곳 | 앞의 글 | 바뀜 |
|---|---|---|
| §9.1·§9.3, ADR-0044의 크기 표 | 48 / 40 / 32 / 24dp, 하한 18dp, 대결 버튼 64dp | §12.4의 새 표(고쳤다) |
| §12.4 "최신 말풍선" | 크게 | 같은 크기(20dp), 항상 보이게(고쳤다) |
| §12.7 | 원주체: 32dp 이상의 고정 문구(제목, 결과 문구 등), 버튼에도 쓸 수 있다 | 제목(36dp)에만. 버튼·머리말은 Noto Bold(고쳤다) |
| §12.8 이름·저장 줄 | 목록에서 고르기, 닉네임 번호 저장 | 무작위 + 고치기, 이름은 저장하지 않음, 설정 스위치 값 저장(고쳤다) |
| §12.9 단위 2, §12.11.7 단위 2 | "Title + Setup(이름, 규칙, 금지 설정)", `MatchSetup` 기본값 시험 "정방향 ON·역방향 OFF", "금지어 목록이 접혀 있고 저장되지 않는지, 이름 목록" | Title(+ "설정") / 난이도·이름 / **설정 화면**. 시험은 ADR-0056의 S1~S4·N1~N4. 검토: 이름 고치기, 새 크기 |
| §12.11.1 그림, §12.11.4 "닉네임" | 번호만 | 동물 번호 + 숫자(고쳤다) |
| §2·§12.11.1의 흐름 | Title → 방식 고르기 → … | 그대로 + `Title → 설정`(§2의 그림을 고쳤다) |

### 12.13 사용자 지시 여섯 가지 — 한방단어, 금속 이름, 앱 정체성·About·버전·아이콘·스플래시, 후원 결제 [확정 ADR-0057~0060 — 사용자 지시 2026-12-07]

> 방향은 사용자 지시이고 세부는 오케스트레이터 추천안이다(각 ADR의 상태 줄에 나눠 적었다). 근거와 대안 비교는 ADR에 있다.
> **엔진·JSON 모양·ABI는 바뀌지 않는다.** 바뀌는 것: 클라이언트가 보내는 값, 사전 DB의 카테고리 비트, `android/`의 화면·의존성·manifest, 권한 검사 스크립트.
> §12.1~§12.12와 겹치는 곳은 이 절이 우선한다(§12.13.5의 표).

#### 12.13.1 한눈에

| 결정 | 내용 | ADR |
|---|---|---|
| 한방단어 | 라운드의 **첫 수에서만** 금지(`DeadEndOnFirstMove`). 앱은 늘 `allow_dead_end_words: true`. 스위치 없음. 앱에서는 `DeadEndWord`가 나오지 않는다 | 0057 |
| 금속 이름 | 선택 카테고리 `metal`(비트 11 = 2048). 앱 기본값 **막기 켜짐**, 설정에서 끌 수 있다. `banned_categories`로 간다. 사전 DB 재빌드 | 0058 |
| 앱 식별자 | `applicationId = com.juanstudio.wordchainbattle`. 코드 이름공간 `app.wordchain` 그대로 | 0059 |
| 버전 | `versionName` 1.0.0(표시 "1.0"), `versionCode` = MAJOR×10000 + MINOR×100 + PATCH = 10000 | 0059 |
| About | "자료 출처"를 대신한다. 제작자 JuanStudio, 문의 메일(누를 수 없는 글자), 라이선스, 버전, 후원 | 0059 |
| 아이콘·스플래시 | 적응형 벡터 아이콘(풍선 + 말풍선). 시스템 스플래시 + Compose 스플래시 약 2초(아이콘 + "JuanStudio"). 새 라이브러리 없음 | 0059 |
| 후원 | Play Billing 상품 `coffee`(소모성, 아무것도 열지 않음). About에만, 어른 확인 뒤에만. 권한 `com.android.vending.BILLING` | 0060 |

#### 12.13.2 한방단어와 금속 이름이 설정·엔진에 닿는 곳

- `MatchSetup`(`game/`)이 "늘 `true`"를 지키는 한 곳이다(시험으로 고정 — 값만 ADR-0049 때와 반대).
- `metal`은 설정 화면의 스위치 값(기본 켜짐)에서 `banned_categories`로 간다. 안전 프리셋 5종은 여전히 적지 않는다(엔진이 항상 적용).
- 금속 막기가 켜진 대결에서 금속 이름은 허용 단어가 아니다 → §5.4의 이을 단어 수·한방단어 판정, §5.5의 시작 단어 후보, AI의 단어(§12.11.3)에서 **기존 필터(`WordFilter::allows`)로** 빠진다. 코어에 금속을 위한 코드가 생기지 않는다.
- 거절은 9번 `BannedCategory`이고 단어를 다시 띄우지 않는다(§12.5의 숨김 사유 규칙 그대로).
- **앱과 사전 DB는 함께 나간다**: `metal`을 모르는 DB에 `"metal"`을 보내면 `invalid_config`다(§4.3의 "모르는 카테고리 id" 규칙). 사전 복사 절차의 버전·체크섬 견줌(§12.3)이 옛 복사본을 새 DB로 바꾼다.
- BLE 대결: 설정은 호스트의 것이다(그대로). 금속 막기도 호스트의 값이 쓰인다.

#### 12.13.3 스플래시, 아이콘, About (ADR-0059)

| 주제 | 규칙 |
|---|---|
| 스플래시의 자리 | `ui/`의 화면 상태 하나(Activity는 하나 그대로). 앱이 새로 켜질 때만. 회전·되돌아옴에는 다시 뜨지 않는다 |
| 스플래시와 준비 | 사전 복사·엔진 생성은 스플래시와 **동시에** 시작한다. 스플래시는 준비를 기다리지도 늦추지도 않는다(2초 뒤 Title, 준비가 덜 됐으면 Title의 "사전 준비" 표시) |
| 스플래시 동안 없는 것 | `Tick`, 엔진 명령, 권한 요청, Play Billing 연결, 소리, 번쩍임 |
| 시간 | 주입한 단조 시계(§12.3의 것)로 잰다 — 시험은 가짜 시계 |
| 시스템 스플래시 | API 31 이상은 테마 속성(바탕색·아이콘), 26~30은 창 바탕색. `core-splashscreen`을 쓰지 않는다 |
| 아이콘 | 적응형, 벡터(리소스 XML). 풍선은 물건(얼굴 없음), 글자·터지는 모습 없음. 색은 시안 토큰 |
| About의 메일 | 일반 글자. 누름·링크·`mailto:`·복사 없음. 글꼴 Noto |
| About의 라이선스 | `THIRD_PARTY_NOTICES.md`와 넣은 배포본의 문서에서 옮긴다. 추정 표기 없음. 14dp 이상, 화면 안 스크롤 |
| 버전 글자 | 빌드가 넣은 `versionName`에서 만든다(코드에 따로 적지 않는다) |

#### 12.13.4 후원 결제 (ADR-0060)

```
About ─ "커피 한 잔 (어른용)" ─ 어른 확인(두 자리 × 두 자리) ─ 통과 ─► billing/ ─ Play 구매 창 ─ 소모 처리 ─ 고마움 한 줄
                                        └ 틀림 → 닫음(탓하지 않음)        └ 취소·실패·쓸 수 없음 → 조용한 안내
```

| 주제 | 규칙 |
|---|---|
| 패키지 경계 | Play Billing의 타입은 **`billing/` 안에서만**. `ui/`·`game/`은 인터페이스(가칭 `SupportGateway`)만 안다. 시험은 가짜 구현 |
| 연결하는 때 | 어른 확인을 통과한 뒤에만. 앱 시작·다른 화면에서는 `billing/`의 클래스를 만들지 않는다 |
| 금액 | Play가 준 글자 그대로. 코드에 금액 없음. 어른 확인 전에는 보이지 않는다 |
| 주는 것·남기는 것 | 없다. 후원 여부·구매 토큰을 저장하지 않고 logcat에 쓰지 않는다 |
| 다른 화면 | 후원 버튼·권유·알림 없음. 대결의 보상처럼 보이는 연출 없음 |
| 네트워크 | 앱은 `INTERNET` 권한이 없고 네트워크 API를 부르지 않는다. 통신은 Play 스토어 앱이 한다. 대결·AI·BLE는 네트워크 없이 그대로 된다 |
| 권한 검사 | 허용 목록 넷(§12.11.5). `BILLING`이 없는 APK도 통과다 |

> ⚠️ 확인 필요 — **출시 조건**: Google Play 가족 정책과 아동 대상 앱의 인앱 결제 요건(확인 전에는 "맞다"고 적지 않는다). Play Billing 라이브러리의 라이선스·minSdk·끌려오는 의존성·병합 manifest의 권한(네트워크·광고 ID 권한이 딸려 오면 허용 목록에 더하지 않고 멈춘다). 실제 결제 시험은 Play Console의 상품 등록과 내부 테스트 트랙 뒤에만 된다. 후원금을 받는 앱에서의 번들물(사전·글꼴·BLE Proximity) 라이선스 조건. 자세한 목록은 ADR-0060 §6.

용량(§12.6에 더해지는 줄 — 잰 값 없음): Play Billing과 딸린 의존성의 몫은 "여유"에서 나온다. 첫 빌드에서 재어 적는다.

#### 12.13.5 앞 절에서 바뀌는 곳과 더해지는 단위 (이 표가 우선한다)

| 곳 | 앞의 글 | 바뀜 |
|---|---|---|
| 머리말, §4.1의 메모, §12.11.1, §12.11.6, §12.11.7 단위 2, §12.12.2 | 한방단어 항상 금지, 늘 `false` | 첫 수에서만 금지, 늘 `true`(고쳤다) |
| §12.11.3 수용 시험, §12.11.7 단위 A2 | 앱 기본 설정 | 한방 허용 + 금속 막기로 **다시 잰다**. A2의 "어려움이 한방을 쓰지 않는지"는 그대로 본다(AI 조건 불변) |
| §12.2 | 앱 식별자 "사용자가 정한다", 의존성 표 | 확정, 버전 행, Play Billing(고쳤다) |
| §12.8 | "광고·결제·외부 링크 없음", "권한은 블루투스 세 가지뿐" | 후원 하나, 권한 넷(고쳤다) |
| §12.9 단위 6 | Credits | About(+ 버전, 제작자, 메일) |
| §12.11.5 | 권한 셋 | 넷(고쳤다) |
| §12.12.1 | 흐름 | 스플래시, About(고쳤다) |
| §12.12.2 | 선택 카테고리 3종, 한방 안내 줄 | 4종(`metal` 기본 켜짐), "첫 단어로는…"(고쳤다) |

| 단위 | 내용 | 주 담당 | 끝났다는 기준 | `qa-rules`가 보는 것 | `kid-safety-reviewer`가 보는 것 |
|---|---|---|---|---|---|
| R1 | 한방단어 값 뒤집기: `MatchSetup` 상수, 문구 표(`DeadEndOnFirstMove`), 설정 안내 줄, CLI·`simulate` 기본값, 수용 시험 재측정 | `android-client`, `rust-core` | 세 짝 × 두 목록 825승 이상(새 설정) | `game-rules.md` 표 O, `allow_dead_end_words`가 늘 `true` | 안내 줄·거절 문구("친구"/"상대") |
| D1 | `metal` 비트: 규칙, 재빌드, `categories.md` | `dictionary-data` | 빌드 리포트에 수·표본, 과차단 측정 | 금속 이름 거절·시작 단어·AI 풀 | 과차단된 생활어 목록 |
| S1 | 설정 화면의 금속 스위치(기본 켜짐, 저장) | `android-client` | `start_match` JSON 시험 | 기본·끔의 `banned_categories` | 스위치 문구 |
| I1 | 식별자·버전·아이콘·스플래시·About | `android-client` | ADR-0059의 시험, 권한 검사 재통과 | 버전 식·표시, 스플래시 시간 | 아이콘, 스플래시, About(링크 없음·추정 표기 없음) |
| P1 | `billing/`, 어른 확인, 허용 목록 넷 | `android-client`, `ffi-bridge` | ADR-0060의 시험(가짜 게이트웨이), 디버그·배포 APK 권한 검사 통과 | 문 앞에서 게이트웨이가 불리지 않음, 정적 검사 | 문구, 다른 화면에 권유 없음, 문의 턱 |
| P2 | 정책 확인, Play Console 상품 등록, 내부 테스트 트랙에서 실제 결제 | 사용자, 오케스트레이터 | ADR-0060 §6의 ⚠️가 닫힘 | — | 정책 확인 결과 |

#### 12.13.6 남은 결정·확인

1. `DeadEndOnFirstMove` 문구의 "친구" → "상대"(추천. 확인 전의 기준은 지금 문구) — ADR-0057.
2. ~~AI가 둘째 수부터 한방단어를 낼 수 있는가~~ — **닫힘(2026-12-09)**: 전문가만 낸다(ADR-0063).
3. 새 설정에서의 수용 시험 결과 — `rust-core`.
4. `metal`의 판정 규칙·과차단 측정·스키마 버전 — `dictionary-data`.
5. Google Play 가족 정책·결제 요건, Play Billing의 병합 권한·라이선스 — **출시 조건**, ADR-0060 §6.
6. 후원금을 받는 앱에서의 사전·글꼴·BLE Proximity 라이선스 조건 — ADR-0060 §6.
7. 어른 확인의 방식(추천: 곱셈)과 About 버튼 글자가 영어인 것 — `kid-safety-reviewer`.
8. 개인정보처리방침(Play 스토어 등록용, 한국어 + 영어): [`docs/privacy-policy.md`](privacy-policy.md). 게시 전 확인 목록과 "설계와 코드가 다른 곳"은 그 문서의 맨 아래 내부용 절에 있다. 저장 항목·권한·결제 흐름·BLE 메시지를 바꾸면 그 문서도 함께 고친다. 공개 위치는 저장소를 올린 뒤 GitHub Pages(2026-12-08 사용자 결정).
9. 2026-12-09 승인(ADR-0061~0064) 뒤 남은 것: 조절값·경험치 수치 측정(초기값), 이름·레벨·전문가 문구의 `kid-safety-reviewer` 검토, Play 가족 정책의 레벨·보상 요건, 데이터 보안 양식 답(`privacy-policy.md` 내부 목록).

### 12.14 경험치와 레벨, 전문가 난이도, 30초, 저장되는 이름 [확정 ADR-0061~0064 — 사용자 결정 2026-12-09]

#### 12.14.1 한눈에

| 결정 | 내용 | ADR |
|---|---|---|
| 제한시간 | 30초 고정(코어 상수 `TURN_TIME_MS`). 경고 남은 5초, AI 생각 시간(<15초)·BLE 형식(`gameVersion` 1) 그대로. ABI 불변 | 0061 |
| 이름 | 바꿀 때까지 기기에 저장(`profile`: `name_animal`·`name_number`·`name_custom`). "새 이름 받기". 고친 이름은 BLE로 보내지 않는다 (§12.12.3) | 0062 |
| 전문가 | `"expert"`. 전문가 AI만 둘째 수부터 한방단어. `word_accepted.dead_end`. 난이도 카드 넷(세로 2×2, 가로 한 줄), 잠금 없음 | 0063 |
| ABI | `3` → `4` 한 번: `"expert"`, `word_accepted.dead_end`, `wc_progress_apply`/`nativeProgressApply` | 0063·0064 |
| 경험치·레벨 | Rust `wordchain-progress`. Kotlin은 `xp_total` 하나 저장·표시 | 0064 |

#### 12.14.2 경험치와 레벨 (ADR-0064)

- **계산은 Rust**: 수치 표와 곡선은 `wordchain-progress` 한 곳(`docs/game-rules.md` §13, 표 R). `wordchain-ffi → wordchain-progress`, 외부 의존성 없음. 엔진(`GameState`·`MatchDriver`)은 경험치를 모른다.
- **Kotlin**: `bridge/`가 `nativeProgressApply`를 감싼 인터페이스(가칭 `WordChainProgress`)를 둔다. `game/`의 `ProgressKeeper`가 종료된 `MatchSnapshot`에서 요청(종료 사유·승패·내 수락 단어 수·상대)을 만들어 **대결마다 한 번** 부르고 응답의 `total_xp`를 결과 화면을 보이기 전에 `profile`의 `xp_total`에 저장한다. `ui/`는 응답 값만 그린다. 레벨·필요량을 스스로 계산하지 않는다. 네이티브 오류면 레벨 표시를 숨기고 대결은 그대로 한다.
- **BLE**: 레벨·경험치를 어떤 메시지에도 싣지 않는다(`gameVersion` 1). 두 기기가 저마다 자기 것을 계산한다. 결과 화면에는 내 것만 보인다.
- **화면**: 제목에 작은 칩("레벨 N" + 얇은 막대, 표시만, 본문 16dp·하한 14dp). 난이도 카드에는 점수를 적지 않는다. **대결 화면에는 아무것도 보이지 않는다**(R1). 결과 화면(`hits_reached`만)에 "경험치 +N", 막대 한 번 차오름(1초 이하), 레벨이 오르면 "레벨 N이 됐어요!" + 색종이 한 번. 이긴 쪽·진 쪽 연출 동일. 그만하기·끊김·시작 단어 없음 종료에는 경험치 구역 없음.
- **안전(`CLAUDE.md` §6에 더함)**: 번쩍임·흔들림·큰 소리 없음, 색종이 2초 이하. 두지 않는 것: 날마다 받는 보상, 연속 접속·승리 보너스, 기한 행사, 알림, 순위표, 다른 사람의 레벨 보기, 레벨로 열리는 기능·난이도·꾸미기, 경험치 잃기, 결제로 얻기, "조금만 더 하면 레벨업!" 문구. 후원은 경험치·레벨에 아무것도 주지 않는다(ADR-0060). 레벨이 올라도 달라지는 것은 숫자뿐이다.
- **저장**: `xp_total` 정수 하나만(기록·낸 단어·승수·날짜 없음). 기기의 값, 백업 꺼짐, 손으로 고친 값은 Rust가 자른다. 되돌리기: 설정의 "처음으로 되돌리기", 데이터 삭제, 앱 삭제.
- **크기 표(§12.4)**: 칩·결과 구역 글자는 본문 16dp(하한 14dp), 누를 수 없는 표시라 누르는 영역 규칙 해당 없음.

#### 12.14.3 전문가 난이도 (ADR-0063)

- 규칙은 한 줄도 바뀌지 않는다. 사람의 규칙(첫 수 한방단어 금지, ADR-0057)은 모든 난이도에서 같고, 전문가 AI는 첫 수가 아닌 차례에 `dead_end_permille`(400) 확률로 한방단어를 낸다. 안전 조건(§12.11.3)은 그대로다.
- core에 읽기 전용 `MatchView::is_first_move_of_round()`를 더한다(판정과 같은 정의). `word_accepted.dead_end`는 이미 계산한 값의 표시이며 화면은 상대가 낸 한방단어에 "이 글자로 시작하는 낱말이 없어요. '모르겠어요'를 눌러요"를 보인다(문구는 `kid-safety-reviewer` 검토). BLE view에도 같은 표시 필드를 싣는다.
- 난이도 카드 넷의 글자 하한 14dp·누르는 영역 48dp를 지키는 배치(세로 2×2, 가로 한 줄). 전문가 얼굴은 기존 얼굴에 꾸밈 하나(화난 얼굴·무기·불 없음). 전문가 카드 한 줄 설명(제안): "끝이 막히는 말(한방단어)도 써요".
