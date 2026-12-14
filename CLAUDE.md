# CLAUDE.md — 끝말잇기 배틀 (Word Chain Battle)

초등학생이 즐기는 **대결형 끝말잇기 게임**이다. 끝말잇기로 "공격"을 성공시키면
상대의 풍선이 하나 터지고, **공격 3회 성공 시 승리**한다. 기본은 컴퓨터(AI)와의 대결이고,
사람끼리는 가까이 있는 두 기기로 대결한다.

- 화면/연출/입력: **네이티브 Android (Kotlin, Jetpack Compose)** — 2026-12-07 Unity에서 전환(ADR-0041), `unity/`는 동결
- 게임 규칙·판정·사전 검색·AI 상대: **Rust** (네이티브 라이브러리, JNI로 Android에 노출)

> 이 프로젝트의 최우선 원칙은 **"설계가 먼저, 코드는 나중"** 이다.
> 설계 문서(`docs/`)와 인터페이스 계약이 승인되기 전에는 구현 코드를 작성하지 않는다.

---

## 1. 제품 요구사항 (변경 시 ADR 필수)

| ID | 요구사항 |
|----|----------|
| R1 | 대결 연출은 **풍선 대결 하나**: 채팅 형식의 기록 + 선수마다 풍선 3개, 공격이 성공하면 상대 풍선이 터진다. 종목 고르기 없음 (2026-12-07 변경, ADR-0044·0045) |
| R2 | 끝말잇기 공격이 성공하면 상대에게 타격 연출, **공격 3회 성공 시 승리** |
| R3 | 단어는 **국립국어원 사전 3종(표준국어대사전·우리말샘·한국어기초사전) 통합 DB**의 등재어로 한정 (2026-12-04 변경, ADR-0009·0010) |
| R4 | **한 대결(match) 안에서** 이미 사용한 단어는 재사용 불가 |
| R5 | 대결 시작 전 **금지어**(개별 단어)와 **금지 카테고리**를 설정 가능 |
| R6 | 사용자는 초등학생 → 쉬운 UI, 큰 글씨, 안전한 단어, 개인정보 수집 없음, **인터넷 없이 동작**(가까운 기기와의 대결에만 BLE 근거리 무선을 쓴다 — ADR-0054. About 화면의 후원 결제만 Play 스토어를 거치며 그 순간에만 네트워크가 필요하다 — ADR-0060) |

### 1.1 기본 규칙 해석 (확정 전까지 기본값, `docs/decisions/`에서 확정)

- **공격 성공의 정의(기본값)**: 내가 낸 올바른 단어를 상대가 **제한시간 내에 받아치지 못하면**
  내 공격이 성공한다. (단순히 "단어를 내면 공격 성공"으로 하면 선공이 항상 이기므로 채택하지 않음)
  - 턴 실패는 **시간 초과**와 **'모르겠어요' 버튼**(즉시 턴 포기)뿐이다. 단어 거절은 실패가 아니다(재입력).
  - 라운드 시작 단어를 못 이어도 똑같이 상대 공격 성공. `Forfeit`은 **대결 전체 기권**. 기권으로 끝난 대결은 화면에 승자·승리 연출을 표시하지 않는다(엔진 규칙은 그대로, ADR-0027). 연결이 끊겨 끝난 BLE 대결도 같다(ADR-0052).
- 공격 성공 후 **라운드 리셋**: 새 시작 단어(난이도 맞춤 무작위)로 다음 라운드 시작. **선공은 방금 타격을 입은 쪽**(첫 라운드는 seed 무작위).
  단, 사용 단어 목록은 대결 종료까지 유지(R4).
- 단어 조건: **2글자 이상의 명사**(일반명사 + 고유명사 중 **지명만**). 방언·북한어·옛말·우리말샘 전용 일반어는
  **기본 허용**, **설정 화면**(제목 화면의 "설정")에서 끌 수 있다. 허용 범위가 넓으므로 기본 안전 프리셋(§6) 필터가 핵심 방어선이다.
- **두음법칙**: 정방향(끝글자 `력` → `역`으로 시작)은 앱에서 **항상 ON**(설정 없음 — 앱은 늘 `dueum_forward: true`, ADR-0056).
  역방향(끝글자 `역` → `력`/`녁`으로 시작)은 설정 화면에서 켜고 끈다(기본 OFF). 다음 단어의 **첫 음절에만** 적용. 엔진 계약의 정방향 스위치는 CLI·시험용으로 남는다.
- **한방단어**(이을 단어가 없는 끝글자, 예: `~늄`): **라운드의 첫 수(제시된 시작 단어를 처음 받아치는 수)에서만 금지**(설정 없음, ADR-0057 — 2026-12-07 사용자 지시, ADR-0049 대체).
  첫 수로 내면 `DeadEndOnFirstMove`로 거절되고 그 뒤에는 쓸 수 있다. 앱은 엔진에 늘 `allow_dead_end_words: true`를 보낸다. 엔진의 금지 설정(`DeadEndWord`)은 CLI·시험용. AI는 한방단어를 내지 않는다(ADR-0050).
- **금속 이름**(예: 마그네슘)은 선택 금지 카테고리 `metal`이며 **앱 기본값이 막기 켜짐**(설정에서 끌 수 있다, ADR-0058).
  라운드 시작 단어는 이을 단어 100개 이상 + **한방단어가 아닌 이을 단어 1개 이상**이어야 한다(그대로).
- **대전 방식**(ADR-0048): 기본은 **한 기기에서 AI와 대결**(사람 = 자리 0, AI = 자리 1, 난이도 쉬움/보통/어려움/**전문가**, 기본 쉬움 — 전문가 AI만 라운드 둘째 수부터 한방단어를 낸다, ADR-0063).
  사람끼리는 **가까운 두 기기(BLE)** 로만 한다(Android 12 이상 기기에서만 보인다 — ADR-0053). 한 기기를 번갈아 쓰는 방식(핫시트)은 없다.
- **경험치·레벨**(ADR-0064): 이긴 대결의 난이도별 점수 + 낱말 점수로 경험치가 쌓이고 레벨이 오른다. 계산은 Rust(`wordchain-progress`), 저장은 `profile`의 `xp_total` 하나. BLE로 보내지 않는다.
- **AI 난이도**(ADR-0050·0051): AI끼리 1,000번 대결하면 높은 난이도가 바로 아래 난이도를 80% 이상 이긴다(`wordchain-cli simulate`로 확인).
  AI는 기초사전 등급어 가운데 안전 기준을 통과한 일반 명사만 낸다. AI는 시간 초과로 지지 않고, 못 이으면 포기한다.
- 제한시간 **30초 고정**(설정 없음, ADR-0061 — ADR-0013 대체).
- **오답 시 재입력 허용**: 거절돼도 턴이 넘어가지 않고 다시 입력할 수 있다. 타이머는 리셋되지 않고
  **이미 쓴 시간에서 이어서** 흐른다(30초 중 8초 쓰고 거절 → 남은 22초 안에 재입력). 시간이 다 되면 그때 실패.
- **거절 사유는 아이에게 구체적으로 알려준다**(사유별 안내 문구, `docs/game-rules.md`). 단, 거절된 단어는 **사전에 있고 금지어·금지 카테고리에 걸리지 않을 때만** 화면에 다시 띄운다(사전에 없는 말은 입력창에만 남김, ADR-0020). 이번 대결에서 끈 종류(방언 등)·인명도 다시 띄우지 않는다(ADR-0024). 숨김 사유 3종은 "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요" 한 문구로 통일(ADR-0021).

---

## 2. 아키텍처 개요

```
┌──────────────────── Android (Kotlin, Jetpack Compose) ─────────────────────┐
│  ui/      스플래시 → Title(설정·About) → 방식 고르기 → [난이도·이름] 또는 [BLE 합류] → Battle → Result │
│           Title → 설정(규칙, 어른 구역 — ADR-0056)                          │
│           채팅 기록 + 풍선, 세로 기본 + 가로 허용 (ADR-0044)                 │
│  game/    MatchSnapshot(화면 상태), 문구 표, Tick 시계, 설정 → start_match   │
│  nearby/  BLE 근접 대결 — 호스트 기기만 엔진을 든다 (API 31 이상, ADR-0052) │
│  bridge/  WordChainEngine ── NativeEngine(external fun) ──┐                 │
└───────────────────────────────────────────────────────────┼─────────────────┘
                                   JNI (UTF-8 바이트 배열로 JSON, 엔진 핸들)
┌───────────────────────────────────────────────────────────┼─ Rust workspace ┐
│  wordchain-jni     (cdylib libwordchain_jni.so, JNI ↔ wc_* 번역만)           │
│        │                                                                     │
│  wordchain-ffi     (C ABI wc_*, JSON 직렬화, 얇은 어댑터만)                   │
│        │                                                                     │
│  wordchain-progress (경험치·레벨 계산, 순수 함수 — ADR-0064)
│  wordchain-ai      (AI 상대, 난이도 조절값, 대결 운전기)                      │
│        │                                                                     │
│  wordchain-core    (규칙 엔진, 상태 머신, 판정, 이벤트)                       │
│        │                                                                     │
│  wordchain-hangul  (음절 분해, 두음법칙, 정규화)                              │
│  wordchain-dict    (SQLite 사전 DB 읽기/검색, 카테고리 필터)                  │
│  tools/dict-builder (원본 XML → 스테이징 DB → 앱용 SQLite DB)                │
│  wordchain-cli     (터미널 대결, AI끼리의 시뮬레이션)                         │
└──────────────────────────────────────────────────────────────────────────────┘
```

### 2.1 핵심 설계 원칙

1. **Rust가 진실의 원천(Single Source of Truth)**: 모든 판정·점수·승패와 AI 상대의 수는 Rust에서 결정한다.
   Android 앱은 명령(Command)을 보내고 이벤트(Event)를 받아 **보여주기만** 한다. BLE 대결에서는 호스트 기기의 엔진만 판정한다.
2. **결정론적 코어**: `wordchain-core`와 `wordchain-ai`는 시계·난수 장치·파일 I/O를 직접 쓰지 않는다.
   시간은 앱이 `Tick(elapsed_ms)`로 전달하고, 난수는 seed를 주입받는다 → 테스트 재현 가능.
3. **명령/이벤트 모델**: `Command → GameState::apply() → Vec<Event>`.
   AI도 core 밖에서 사람과 같은 명령으로 둔다(AI의 단어도 같은 판정을 거친다).
4. **대결 연출은 규칙에 영향을 주지 않는다**: 연출은 풍선 대결 하나다. 계약의 `BattleMode`는 남아 있고 앱은 `tank`만 보낸다(ADR-0045).
5. **경계는 얇게**: FFI·JNI 경계에서 패닉 금지(`catch_unwind`). Rust가 할당한 문자열은 Rust가 해제하고,
   Kotlin으로 나가는 Rust 포인터는 엔진 핸들 하나뿐이다.
6. **오프라인·무계정**: 사전은 앱에 번들된 DB로 검색한다. **인터넷·IP 네트워크 호출이 없다.**
   사람끼리의 대결만 BLE 근거리 무선을 쓴다(서버·계정 없음, ADR-0052·0054).

### 2.2 디렉터리 구조 (목표)

```
/
├── CLAUDE.md
├── docs/
│   ├── architecture.md        # 전체 구조 (architect 에이전트 소유)
│   ├── game-rules.md          # 규칙 명세 + 예시 표
│   ├── ffi-contract.md        # 명령/이벤트 JSON, C·JNI 함수 시그니처, 근접 대결 메시지
│   ├── dictionary-data.md     # 데이터 출처, 라이선스, 필드 매핑
│   ├── categories.md          # 금지 카테고리 정의와 사전 분야 매핑
│   ├── design/android-mockup.html  # 화면 시안(색·모양 토큰은 맨 위 주석)
│   └── decisions/ADR-NNNN-*.md
├── core/                      # Rust workspace
│   ├── Cargo.toml
│   ├── crates/{wordchain-core,wordchain-hangul,wordchain-dict,wordchain-ai,wordchain-progress,wordchain-ffi,wordchain-jni,wordchain-cli}
│   └── tools/dict-builder
├── android/                   # Android 프로젝트 (Gradle)
│   └── app/
│       ├── libs/                              # BLE Proximity AAR·JAR + SHA256SUMS (커밋함, ADR-0055)
│       └── src/main/
│           ├── kotlin/…/{bridge,game,ui,nearby,billing}
│           ├── jniLibs/arm64-v8a/             # 빌드 산출물만, 커밋 안 함
│           └── assets/dict/                   # 사전 SQLite DB (dict-builder 산출물, 커밋 안 함)
├── unity/                     # 동결(읽기 전용 참고). 이전이 끝나면 제거 (ADR-0041)
└── scripts/                   # 네이티브 빌드, Gradle 래퍼, 권한 검사
```

### 2.3 도메인 모델 초안 (확정은 `docs/architecture.md`)

```rust
pub struct MatchConfig {
    pub battle_mode: BattleMode,          // Tank | ArmWrestling | TugOfWar | RobotBoxing
    pub players: [PlayerId; 2],           // 1:1 기본, 팀전은 후순위
    pub hits_to_win: u8,                  // 기본 3
    // 턴 제한시간은 20초 고정(ADR-0013) — 설정 필드 없이 코어 상수로 둘지 계약 단계에서 확정
    pub banned_words: Vec<String>,
    pub banned_categories: Vec<CategoryId>,
    pub rules: RuleOptions,               // 두음법칙, 방언 허용 등. 한방단어는 앱이 늘 금지로 보낸다(ADR-0049)
    pub seed: u64,
}

pub enum Command { StartMatch(MatchConfig), SubmitWord { player, word }, GiveUpTurn { player } /* '모르겠어요' */, Tick { elapsed_ms }, Forfeit { player } /* 대결 전체 기권 */ }

pub enum Event {
    MatchStarted { first_player, start_word },
    WordAccepted { player, word, next_chars: Vec<char>, next_player },   // 두음법칙 시 후보 여러 개
    WordRejected { player, word: Option<String>, reason: RejectReason },  // 턴 유지·재입력 허용 (ADR-0004), word는 ADR-0020 조건일 때만
    AttackHit { attacker, defender, hits: [u8; 2] },
    RoundReset { start_word },
    TimerWarning { player, remaining_ms },
    MatchEnded { winner },
}

// 판정 순서(먼저 걸린 사유 하나만 반환): InvalidInput → TooShort → WrongStartChar → AlreadyUsed → BannedWord
//   → NotInDictionary → NotNoun → ExcludedWordKind → BannedCategory → DeadEndWord(한방단어 금지 설정일 때만)
//   → DeadEndOnFirstMove(한방단어 허용 설정 + 라운드 첫 수일 때, ADR-0025)
pub enum RejectReason { InvalidInput, TooShort, WrongStartChar, AlreadyUsed, BannedWord, NotInDictionary, NotNoun, ExcludedWordKind, BannedCategory, DeadEndWord, DeadEndOnFirstMove }
// 확정 JSON·응답 형태는 docs/ffi-contract.md (ABI 2 승인본 + §14의 ABI 3 초안 — AI 자리 ai_players, command_ignored의 ai_controlled. 초안은 사용자 승인 대기)
```

---

## 3. 개발 워크플로 — 설계 우선 (Design-First)

모든 기능은 아래 4단계를 **순서대로** 거친다. 단계를 건너뛰지 않는다.

| 단계 | 내용 | 담당 에이전트 | 산출물 | 게이트 |
|------|------|---------------|--------|--------|
| ① 설계 | 요구사항 분석, 대안 비교 | `architect` | `docs/*.md`, ADR | **사용자 승인** |
| ② 계약 | 타입·FFI·JSON 스키마 확정 | `architect` + `ffi-bridge` | `docs/ffi-contract.md`, Rust·JNI 시그니처(구현은 `todo!()`) | 사용자 승인 |
| ③ 구현 | 테스트 먼저 작성 후 구현 | `rust-core`, `dictionary-data`, `ffi-bridge`, `android-client` | 코드 + 테스트 | `cargo test`, Android 단위 시험 통과 |
| ④ 검증 | 규칙 시나리오·안전성 검토 | `qa-rules`, `kid-safety-reviewer` | 검토 리포트 | 이슈 0건 |

### 3.1 메인 에이전트(오케스트레이터)의 행동 규칙

- 사용자가 새 기능을 요청하면, **먼저 `architect` 서브에이전트에게 설계를 위임**하고 결과를 사용자에게 보여 승인을 받는다.
- 설계가 기존 ADR과 충돌하면 구현하지 말고 새 ADR을 제안한다.
- 독립적인 작업(예: Rust 코어 구현과 Unity UI 목업)은 서브에이전트에 **병렬 위임**한다.
- 각 단계가 끝날 때마다 "무엇을 했고, 다음 단계가 무엇이며, 사용자 결정이 필요한 것"을 짧게 보고한다.
- 사용자와의 대화·문서·코드 주석은 **한국어**, 식별자(코드 이름)는 영어로 쓴다.

### 3.2 서브에이전트 (`.claude/agents/`)

| 에이전트 | 역할 | 쓰기 권한 범위 |
|----------|------|----------------|
| `architect` | 구조 설계, ADR, 인터페이스 정의. **구현 코드 작성 금지** | `docs/` |
| `rust-core` | 규칙 엔진·한글 처리·상태 머신·AI 상대·경험치 계산 구현(TDD) | `core/crates/wordchain-{core,hangul,cli,ai,progress}` |
| `dictionary-data` | 사전 데이터 파이프라인, 인덱스, 카테고리 매핑 | `core/crates/wordchain-dict`, `core/tools/dict-builder`, `docs/dictionary-data.md`, `docs/categories.md` |
| `ffi-bridge` | C ABI, JNI 크레이트, 네이티브 빌드, Kotlin 브리지, 빌드·검사 스크립트 | `core/crates/wordchain-{ffi,jni}`, `android/app/src/*/kotlin/**/bridge/`, `android/app/libs/`, `scripts/` |
| `android-client` | 화면(Compose), 입력, 풍선 연출, 대결 진행, BLE 근접 대결 | `android/` (`bridge/`·`jniLibs/`·`libs/`·`assets/dict/` 제외) |
| `unity-client` | (동결) Unity 클라이언트 — 새 작업에 쓰지 않는다 | `unity/` (Bridge·Plugins 제외) |
| `qa-rules` | 규칙 엣지케이스 테스트 작성·실행, 회귀 검사, AI 승률 수용 시험 | `**/tests/`, 테스트 파일 |
| `kid-safety-reviewer` | 초등학생 적합성(단어·UI·문구·권한 안내) 검토. **읽기 전용** | 없음 (리포트만) |

### 3.3 스킬 (`.claude/skills/`)

| 스킬 | 언제 사용하나 |
|------|---------------|
| `hangul-wordchain-rules` | 끝글자 추출, 두음법칙, 음절 분해, 단어 판정 로직을 다룰 때 |
| `dictionary-pipeline` | 표준국어대사전 데이터 수집·정제·인덱스 빌드·카테고리 필터를 다룰 때 |
| `ffi-contract` | Rust↔앱 경계 함수, JSON 메시지, 네이티브 빌드를 다룰 때 (Unity·C# 기준 내용은 갱신 필요 — ADR-0043·0047) |
| `adr-writer` | 설계 결정을 기록하거나 기존 결정을 바꿀 때 |
| `battle-mode` | (보류) 종목이 풍선 대결 하나가 돼 쓰지 않는다(ADR-0045) |

---

## 4. 명령어

```bash
# Rust
cd core
cargo fmt --all && cargo clippy --all-targets -- -D warnings
cargo test --workspace
cargo run -p wordchain-cli -- --seed 42          # 터미널 대결
cargo run --release -p wordchain-cli -- simulate ...   # AI 난이도 승률 확인 (ADR-0051, 옵션은 CLI --help)
cargo run --release -p dict-builder -- status                     # 원본과 스테이징 비교만
cargo run --release -p dict-builder -- all --out ../android/app/src/main/assets/dict   # 원본 교체 후 전체 (절차: /dict-db-rebuild)

# 네이티브 빌드 후 Android 프로젝트로 복사 (libwordchain_jni.so → jniLibs/arm64-v8a)
./scripts/build-native.sh [android|host]

# Android (Gradle은 격리된 GRADLE_USER_HOME으로 — scripts/gradlew.sh, ~/.gradle 설정 사용 금지)
./scripts/gradlew.sh :app:testDebugUnitTest
./scripts/gradlew.sh :app:assembleDebug
./scripts/check-apk-permissions.sh <apk>          # 권한이 블루투스 세 가지 + BILLING뿐인지 (디버그·배포 둘 다, 출시 조건)
```

> 명령어가 아직 존재하지 않으면, 만들기 전에 해당 에이전트 설계에 포함시킨다.

---

## 5. 코딩 규칙

### Rust
- `edition = "2021"`, `#![forbid(unsafe_code)]` — 단, `wordchain-ffi`와 `wordchain-jni`만 예외.
- 라이브러리 크레이트에서 `unwrap()`/`expect()`/`panic!` 금지 → `thiserror` 기반 에러 타입.
- 공개 API에는 한국어 doc 주석 + 예시 단어를 포함한 doctest.
- 한글 처리는 반드시 `wordchain-hangul`을 통해서만 (직접 유니코드 연산 산재 금지).
- 입력 문자열은 **NFC 정규화 + 공백 제거** 후 판정.

### Android / Kotlin
- 레벨·경험치를 Kotlin에서 계산하지 않는다(저장은 `profile`의 `xp_total`·이름 키뿐, ADR-0062·0064). 판정 로직을 Kotlin에 중복 구현하지 않는다. 화면 표시용 값(다음 시작 글자, 남은 풍선 수의 바탕이 되는 점수)도 엔진 이벤트 값을 쓴다.
- 네이티브 호출은 `bridge/`의 `NativeEngine` 한 곳에서만. 다른 패키지는 `WordChainEngine` 인터페이스에 의존한다.
- BLE 라이브러리의 타입은 `nearby/` 패키지 안에서만 쓴다. API 31 미만 기기에서는 "가까운 친구와 대결"을 보이지 않고 `nearby/`를 건드리지 않는다(ADR-0053).
- Play Billing 타입은 `billing/` 패키지 안에서만 쓴다. About 밖의 화면은 후원을 참조하지 않는다. 구매 토큰을 logcat에 쓰지 않는다(ADR-0060).
- 앱 버전은 `build.gradle.kts`의 세 숫자에서만 만든다(`versionCode = MAJOR*10000 + MINOR*100 + PATCH`, ADR-0059).
- 글꼴: 단어·입력창·거절 안내·닉네임은 앱에 넣은 Noto Sans KR(완성형 11,172자). **코드에 적힌 고정 문구**에만 원주체(32dp 이상 — 지금 크기표에서는 앱 제목(36dp)뿐, 버튼·머리말은 Noto Sans KR Bold. 글자 범위 밖이면 문구 전체를 Noto로 — ADR-0046·0056). 글자·버튼 크기는 `docs/architecture.md` §12.4 표를 따른다(하한 14dp, 누르는 영역 48dp 이상). 글자 크기는 dp로 고정한다.
- 화면은 채팅 기록 + 풍선이다(ADR-0044, 시안 `docs/design/android-mockup.html`). 말풍선에는 엔진이 수락한 단어만 넣는다. 기권·`no_start_word`·연결 끊김 종료는 승자 없는 종료로 보인다(ADR-0027·0052).
- 단어·금지어·명령 JSON을 logcat에 쓰지 않는다.
- 글꼴 라이선스 표기는 추정하지 않고 넣은 배포본의 라이선스 문서에서 옮긴다. 원주체는 공식 라이선스 문서 확보가 출시 조건이다.

### 공통
- **커밋·푸시는 사용자가 명시적으로 요청할 때만** 한다. 에이전트가 작업 끝에 자동으로 커밋하지 않는다.
- 커밋 메시지: `[영역] 요약` 예) `[core] 두음법칙 ㄹ→ㄴ 규칙 추가`
- 설계에 없는 의존성(crate, Gradle 라이브러리) 추가 시 ADR 작성.

---

## 6. 초등학생 대상 안전 기준 (모든 에이전트 공통)

- 기본 금지 카테고리 프리셋 **항상 ON**: 비속어·욕설, 성적 표현, 폭력·범죄, 혐오·차별, 약물·음주·흡연.
  교사/보호자는 카테고리를 **추가**할 수 있고, 기본 프리셋은 **끌 수 없다**(MVP에는 해제 수단 없음, 2026-12-04 사용자 결정).
- 대결 연출은 **풍선**이다(ADR-0044): 터질 때는 색종이·"뿅"만 흩어진다. 피·부상·손상 표현, 폭발·불, 무기 묘사, 진 쪽을 놀리는 표현 없음. 번쩍임 없음.
- 오답 메시지는 비난하지 않는 표현: "아쉬워요! 사전에 없는 단어예요 📖" (❌ "틀렸습니다")
- 개인정보(실명, 사진, 위치)를 묻거나 수집하지 않는다. 가까이 있는 기기를 찾는 데 위치 권한을 쓰지 않는다. 플레이어 이름은 앱이 무작위로 만든다(동물 이름 + 4자리 숫자). 눌러서 고칠 수 있고(최대 8자, 한글·영문·숫자) 이름은 **이 기기에만 저장하며 바꾸거나 '새 이름 받기'를 할 때까지 유지한다. 고친 이름은 BLE로 보내지 않는다**(ADR-0062) — BLE 대결에서는 동물 번호와 숫자만 오간다(ADR-0056). 기기 이름·자유 글·관전자 없음(ADR-0052).
- 경험치·레벨은 이 기기의 숫자일 뿐 BLE로 보내지 않는다. 날마다 받는 보상·연속 보너스·순위표·알림·레벨로 열리는 기능·경험치 잃기·결제로 얻기를 두지 않는다. 레벨업 연출은 결과 화면에서 한 번, 색종이만(ADR-0064).
- 광고·외부 링크 없음. **결제는 About 화면의 후원(`coffee`) 하나뿐**이고 어른 확인 뒤에만 열리며 아무 기능도 열지 않는다(ADR-0060). About의 문의 메일은 누를 수 없는 글자다(ADR-0059). APK의 권한은 **블루투스 세 가지(`BLUETOOTH_SCAN`·`BLUETOOTH_ADVERTISE`·`BLUETOOTH_CONNECT`)와 `com.android.vending.BILLING`뿐**이어야 한다. `INTERNET` 등 네트워크 권한과 위치 권한이 없어야 한다(디버그·배포 APK 둘 다 `scripts/check-apk-permissions.sh` 통과가 출시 조건, ADR-0054·0060).
- BLE 합류는 부딪히기가 기본이고, 막히면 방 번호(숫자 6자리, 방장 화면에만 보이며 광고·저장·기록 없음)와 확인 숫자, 방장 승인으로 들어온다(ADR-0065).
- 블루투스 권한은 "가까운 친구와 대결"에 들어갈 때만, 앱의 안내 화면(어른과 함께) 뒤에 묻는다. 거절해도 AI 대결은 된다.
- 교사가 넣은 금지어 목록은 설정 화면('어른과 함께 정해요' 구역)에서만 보이고 기기에 저장하지 않는다(대결·결과 화면 비표시, 교실 사용 전제 — 2026-12-04 사용자 결정). BLE 대결에서 상대 기기로 보내지 않는다.

---

## 7. 사전 데이터 주의사항

- 출처(ADR-0009): 국립국어원 **표준국어대사전·우리말샘·한국어기초사전** XML. GitHub `spellcheck-ko/korean-dict-nikl` 미러에서 받아
  `core/data/raw/`에 둔다(CC BY-SA 2.0 KR). 저작권 고지는 루트 `THIRD_PARTY_NOTICES.md`.
  **라이선스와 출처 표시 의무를 `docs/dictionary-data.md`에 기록**하고, 앱 크레딧 화면에 표기한다.
  라이선스 조건은 구현 전에 공식 사이트에서 재확인한다(추정으로 작성 금지).
- API 키는 빌드 도구(`dict-builder`)에서만 사용하며 저장소에 커밋하지 않는다(`.env`, `.gitignore`).
- 원본 데이터(`core/data/raw/`)는 커밋하지 않고, 빌드된 DB만 배포에 포함한다(`android/app/src/main/assets/dict/` — 커밋하지 않는다).

---

## 8. 미결정 사항 (architect가 ADR로 정리해야 할 목록)

- [x] 공격 성공 정의 → 시간 초과·'모르겠어요'만 턴 실패, Forfeit=대결 기권, 리셋 후 선공=타격 입은 쪽 (2026-12-04 사용자 결정, ADR-0008)
- [x] 오답 처리 → 재입력 허용, 제한시간 20초, 타이머는 이어서 흐름 (2026-12-03 사용자 결정, ADR-0004)
- [ ] 1:1 외 팀전(2:2, 반 대항) 지원 여부
- [x] 기기 구성 → 기본은 한 기기에서 AI와 대결, 사람끼리는 가까운 두 기기(BLE). 핫시트 없음 (2026-12-07 사용자 결정, ADR-0048·0052)
- [x] 컴퓨터(AI) 상대 → 쉬움/보통/어려움, 새 크레이트 `wordchain-ai`, ABI 3. "승률 80%"는 AI끼리 1,000대결에서 높은 난이도가 80% 이상 (2026-12-07 사용자 결정, ADR-0050·0051)
- [x] 대상 플랫폼 → **Android 전용** (2026-12-03 사용자 결정, ADR-0001)
- [x] 사전 형식 → **SQLite**, 빌드 시 내려받아 앱에 번들 (2026-12-03 사용자 결정, ADR-0002)
- [x] 앱 용량 100MB 이하, arm64-v8a만, 최소 API는 Unity 기본값 (2026-12-04 사용자 결정, ADR-0015)
- [x] 사전 3종 통합 DB, 2단계 변환(XML→스테이징 DB→앱 DB), quick-xml·sha2 추가 (2026-12-04 사용자 결정, ADR-0009~0012)
- [x] 제한시간 20초 고정, 교사 지정 금지어 화면 비표시 (2026-12-04 사용자 결정, ADR-0013·0014)
- [x] 설정으로 끈 종류(방언 등)·인명 단어는 새 거절 사유로 "이번 대결에서는 쓰지 않는 종류의 단어예요" 안내 (2026-12-04 사용자 결정, ADR-0016)
- [x] 100MB 목표는 APK 크기 기준, 설치 후 사용 공간은 따로 측정·기록 (2026-12-04 사용자 결정, ADR-0017)
- [x] 라운드 시작 단어는 한국어기초사전 초급·중급 일반어 중 이을 단어가 충분한 것 (2026-12-04 사용자 결정, ADR-0018)
- [x] 의존 명사 제외, 명사 겸 다른 품사(관·명 등)는 명사로 인정 (2026-12-04 사용자 결정, ADR-0019)
- [x] FFI 계약·아키텍처 승인(16개 항목 추천안), 거절 단어 재표시 조건·숨김 문구 통일 (2026-12-04 사용자 결정, ADR-0020·0021)
- [x] 안전 필터: 사람 검토 allowlist + 기초사전 원어 다른 동형어 자동 해제 병행, 시작 단어는 원래 안전한 단어만 (2026-12-04 사용자 결정, ADR-0022)
- [x] 첫 글자 틀린 거절에서도 끈 종류·인명 단어는 비표시 (2026-12-04 사용자 결정, ADR-0024)
- [x] 라운드 첫 수 한방단어 금지(고정 규칙, 새 사유 `DeadEndOnFirstMove`, 시작 단어에 한방 아닌 이을 단어 1개 이상, ABI 2) (2026-12-04 사용자 결정, ADR-0025)
- [x] 첫 글자 인덱스 `idx_words_first` 제거, 사전 스키마 3 (2026-12-04 사용자 결정, ADR-0026)
- [x] 기권 종료는 승자 표시 없이, '모르겠어요' 확인 창에 결과 안내, 설정 화면 금지어 목록은 지금대로 (2026-12-04 사용자 결정, ADR-0027)
- [x] '그만하기' 창 → 누가 그만두는지 묻지 않는다 (2026-12-07 사용자 결정, ADR-0048)
- [x] 화면 개편: 세로 기본 + 가로 허용(회전해도 대결 상태 유지), URP 3D 무대(코드로 조립한 장난감 디오라마), 귀여운 UI 토큰 + 제목·버튼 Jua 글꼴 (2026-12-04 사용자 결정, ADR-0028~0032)
- [x] 빌드 환경: NDK r29(~/Android/Sdk), Unity 6000.6.11f1, .so·사전 DB 커밋 안 함 (2026-12-04 사용자 결정, ADR-0023)
- [x] 두음법칙 → ~~정방향·역방향 개별 설정~~ 정방향은 앱에서 항상 ON, 역방향만 설정. 첫 음절에만 적용 (ADR-0003, 2026-12-07 ADR-0056으로 일부 대체)
- [x] 의존성 → 추천안 채택 (`adr-writer` 스킬 §5 목록, ADR-0007)
- [x] 한방단어 → ~~기본 허용~~ ~~항상 금지~~ **라운드 첫 수에서만 금지**, 설정 없음 (2026-12-07 사용자 지시, ADR-0057 — ADR-0049를 대체)
- [x] 거절 사유 → `InvalidInput` 추가, 위 순서로 판정, 사유별 구체적 안내 (2026-12-03 사용자 결정, ADR-0006)

## 8.1 2026-12-07 결정 (Android 전환)

- [x] 클라이언트를 Unity에서 네이티브 Android(Kotlin, Compose)로. `unity/`는 동결 뒤 제거. JNI 크레이트 `wordchain-jni` (ADR-0041~0043·0047)
- [x] R1 변경: 풍선 대결 하나(채팅 기록 + 풍선). 바탕은 하얀색, 좀 더 귀엽게 — 토큰은 시안에서 (ADR-0044·0045)
- [x] 글꼴: 원주체는 고정 문구에만, 단어·입력은 번들 Noto Sans KR (ADR-0046)
- [x] 최소 API 26(Android 8.0) 유지, API 31 미만 기기에서는 BLE 대결을 숨김 (ADR-0053)
- [x] R6 보완: 오프라인 = 인터넷 없음, 권한은 블루투스 세 가지뿐(허용 목록 검사) (ADR-0054)
- [x] BLE Proximity 0.1.0과 딸린 의존성, 파일은 `android/app/libs/`에 체크섬과 함께 커밋, QR 없음 (ADR-0055)
- [x] BLE 연결 유지: 죽은 링크 판정 10초, 라이브러리 0.1.1에서 연결 우선순위 HIGH (2026-12-14 사용자 지시, ADR-0067)
- [x] 동물 테마는 MVP에 두지 않음 (ADR-0039·0040 반려). 화면 개편(ADR-0028~0032)은 ADR-0044·0046으로 대체, ADR-0023의 Unity 부분은 ADR-0041·0047로 대체
- [x] ABI 3 계약 초안 승인, ABI 4로 확장(`docs/ffi-contract.md` §14·§15, 2026-12-09)
- [x] 제한시간 30초(ADR-0061), 이름 기기 저장(ADR-0062), 전문가 난이도(ADR-0063), 경험치·레벨(ADR-0064) — 2026-12-09 사용자 결정(추천안 전부)
- [x] 방 번호로 들어가기 보조 합류, 친구 없이 5분이면 방 닫기, 연속 3번 실패 시 30초 쉬기 (2026-12-09 사용자 결정, ADR-0065)
- [ ] 저장 이름·레벨·전문가 문구의 `kid-safety-reviewer` 검토
- [ ] Google Play 가족 정책의 레벨·보상 요건
- [x] 기기 화면을 본 뒤의 조정: 글자·버튼·말풍선 축소, 규칙은 설정 화면에서(스위치 값만 기기에 저장), 정방향 항상 ON, 이름은 무작위 + 눌러서 고치기 (ADR-0056)
- [ ] 이름 자유 입력·새 글자 크기의 kid-safety-reviewer 검토
- [x] 앱 식별자 `com.juanstudio.wordchainbattle`, 코드 이름공간 `app.wordchain` 유지, 제작자 JuanStudio (ADR-0059)
- [x] 금속 이름 카테고리 `metal`, 앱 기본 막기 (ADR-0058)
- [x] About·버전 1.0.0/10000·아이콘·스플래시 2초 (ADR-0059)
- [x] Play Billing 후원 `coffee`, 어른 확인 뒤 (ADR-0060)
- [ ] Google Play 가족 정책·아동 앱 결제 요건 확인 (출시 조건)
- [ ] 후원 받는 앱에서 번들물(사전·글꼴·BLE 라이브러리)의 영리 이용 조건 재확인
- [ ] BLE Proximity의 라이선스 조건 (저장소·APK를 밖에 내놓기 전)
- [ ] 원주체 공식 라이선스 문서 (출시 조건)
- [ ] 쉬움을 상대로 아이가 이기는 비율의 목표 (잠정: 절반 넘게)
- [ ] `WrongStartChar` 문구 변경 (ADR-0037, 제안)

## 9. MVP 범위

1. `wordchain-cli`로 대결 전체 규칙이 터미널에서 동작 (끝남)
2. `wordchain-ai`: AI 상대 네 난이도(전문가 포함), `wordchain-cli simulate`로 난이도 간 승률 80% 이상 확인
3. Android 앱(네이티브, arm64-v8a, 최소 API 26): 한 기기에서 AI와 1:1 풍선 대결
4. 설정 화면(규칙: 역방향·사전 종류 / 어른 구역: 금지어·선택 금지 카테고리·잠긴 기본 프리셋), 난이도 고르기
5. 가까운 두 기기(BLE) 1:1 대결 — Android 12 이상 기기
6. 이후: 팀전 검토
