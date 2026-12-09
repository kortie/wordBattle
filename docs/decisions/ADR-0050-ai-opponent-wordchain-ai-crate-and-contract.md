# ADR-0050: AI 상대는 Rust의 새 크레이트 `wordchain-ai` — 사람과 같은 명령으로 두는 "코드로 된 선수", `start_match`에 생략 가능한 `ai_players`, AI의 수는 `tick`에서 나온다 (ABI 3)

- 상태: 승인(Accepted) — 보완 → [ADR-0063](ADR-0063-ai-level-expert-plays-dead-end-words.md)(전문가 난이도, 전문가만 둘째 수부터 한방단어, ABI 4 — 2026-12-09). 2026-12-07 사용자 결정(새 크레이트 `wordchain-ai`, `ai_players`, `ai_controlled`, **ABI 3** — 추천안 그대로). §4의 조절값은 여전히 재지 않은 초기값이다(ADR-0051의 시뮬레이션으로 맞춘다). JSON과 시그니처의 확정은 ② 계약(`ffi-contract.md` §14 — 제안, 사용자 승인 대기)
- 날짜: 2026-12-07
- 결정자: 사용자 결정 (2026-12-07 승인, 오케스트레이터 전달) (**AI 상대와 난이도 3단계는 사용자 요청** — 2026-12-07 오케스트레이터 전달. 구조·계약·조절값은 architect 추천안. 시그니처와 JSON은 ② 계약 단계에서 `ffi-bridge` 검토 뒤 확정)
- 관련 요구사항: R2, R3, R4, R5, R6
- 관련 ADR: [ADR-0048](ADR-0048-match-modes-ai-default-nearby-ble-no-hot-seat.md)(대전 방식), [ADR-0049](ADR-0049-dead-end-words-always-forbidden.md)(한방단어 금지), [ADR-0051](ADR-0051-ai-difficulty-win-rate-acceptance-simulation.md)(승률 기준과 시험), [ADR-0007](ADR-0007-dependencies.md)(의존성 — 새 것 없음), [ADR-0018](ADR-0018-round-start-word-selection.md)·[ADR-0022](ADR-0022-safety-filter-allowlist-and-origin-rule.md)(앱이 먼저 띄우는 말의 기준), [ADR-0020](ADR-0020-rejected-word-redisplay-condition.md)·[ADR-0024](ADR-0024-wrong-start-char-hides-excluded-kind-words.md)(숨기는 단어), [ADR-0043](ADR-0043-kotlin-rust-boundary-jni-crate-abi-2-unchanged.md)(JNI 층 — 함수는 그대로)

## 맥락

기본 대결이 AI와의 대결이 된다(ADR-0048). 난이도는 쉬움 / 보통 / 어려움이다. 지켜야 할 것:

- 판정의 단일 진실 원천은 Rust다. **클라이언트는 단어를 고르지 않는다.**
- `wordchain-core`는 시계·난수·파일 I/O를 직접 쓰지 않는다. 시간은 `Tick`, 난수는 seed. `Command → GameState::apply() → Vec<Event>`.
- AI가 화면에 띄우는 말은 "앱이 먼저 띄우는 말"이다. 시작 단어와 같은 기준이어야 한다(`architecture.md` §5.2의 `safe_without_allowlist` 주석이 이미 "나중의 AI 단어"를 적어 두었다).

## 결정 기준

- 결정론: 같은 사전·설정·seed·명령 순서 → 같은 이벤트(AI의 단어와 시점 포함)
- AI가 규칙을 어길 길이 없는가(사람과 같은 판정을 거치는가)
- 계약 변경이 작은가, 클라이언트가 할 일이 적은가
- 시뮬레이션(ADR-0051)에 같은 코드를 쓸 수 있는가
- 안전: AI가 내는 단어의 범위

## 대안

### 어디에 두나

| 대안 | 평가 |
|---|---|
| **A. 새 크레이트 `wordchain-ai`(core 위) — AI는 core 밖에서 이벤트를 보고 `Command`를 만든다 (권장)** | core의 규칙·상태 머신이 **한 줄도 바뀌지 않는다.** AI의 단어는 `SubmitWord`로 들어가 사람과 같은 판정을 거치므로 AI가 규칙을 어길 수 없다. 순환 의존이 없다(`ai → core`). 시뮬레이션은 같은 운전기에 AI 둘을 앉히면 된다 |
| B. `wordchain-core` 안의 모듈, 상태 머신이 AI 차례를 스스로 처리 | 크레이트가 늘지 않는다. 상태 머신에 "AI 차례"라는 갈래가 생기고 core가 커진다. 규칙 시험과 AI 시험이 섞인다 |
| C. Kotlin에서 구현 | 단일 진실 원천·결정론 원칙에 어긋난다. 시뮬레이션을 Rust로 돌릴 수 없다. **채택하지 않는다** |

### 계약 — AI의 수를 어떻게 받나

| 대안 | 평가 |
|---|---|
| **(1) `start_match`에 생략 가능한 `ai_players`. AI의 수는 `tick`의 응답에 기존 이벤트로 나온다 (권장)** | 새 C 함수·JNI 함수·명령·이벤트 종류가 없다. 클라이언트는 지금처럼 `tick`만 보내고 받은 이벤트를 그린다. "생각하는 시간"이 엔진 시간(`Tick`)으로 흐르므로 결정론이 유지된다 |
| (2) 조회 함수 `wc_ai_suggest`(C 함수 + JNI 함수 추가) → 클라이언트가 기다렸다가 `submit_word` | 클라이언트가 "언제 낼지"를 맡는다(벽시계가 끼어든다). 함수 추가라 ABI +1, JNI 층도 바뀐다. 엔진 상태를 읽는 길이 하나 더 생긴다 |
| (3) 새 명령 `ai_move` | 명령 추가라 ABI +1. 클라이언트가 AI 차례인지 판단해 불러야 한다 |

## 결정

**권장안: A + (1).**

### 1. 크레이트와 의존 방향

```
wordchain-ffi ──► wordchain-ai ──► wordchain-core ──► wordchain-hangul
wordchain-cli ──► wordchain-ai            (simulate — ADR-0051)
```

- `wordchain-ai`는 `#![forbid(unsafe_code)]`, 시계·파일 I/O 없음. 난수는 seed에서만 만든다.
- 새 외부 의존성은 없다: `rand_core` + `rand_chacha`(ADR-0007에서 승인된 것)를 이 크레이트에서도 쓴다. 그 밖의 것이 필요해지면 ADR 대상이다.
- 사전은 core의 `WordLookup` trait으로만 읽는다(`graded_words`, `words_starting_with`, `lookup`). trait에 메서드를 더해야 하면 ② 계약에서 정한다(`dictionary-data` 의견 필요).
- 구성 요소(이름·시그니처는 ② 계약에서 확정 — 아래는 역할이다):

| 요소 | 역할 |
|---|---|
| `AiLevel` | `Easy` / `Normal` / `Hard` |
| `AiParams` | 난이도별 조절값(§4의 표 한 곳). 제품은 표의 값만 쓴다 |
| `AiPlayer` | 한 자리의 AI. 이벤트를 보고 자기 차례가 오면 "얼마 뒤에 무엇을 할지"(단어 또는 포기)를 정한다 |
| 대결 운전기(가칭 `MatchDriver`) | `GameState` + 자리마다 `Option<AiPlayer>`. `apply(Command) -> Result<Vec<Event>, _>`의 모양은 `GameState`와 같다. `wordchain-ffi`의 엔진 핸들은 `GameState` 대신 이것을 든다(ffi는 얇게 유지) |

- core가 내줘야 하는 것: AI가 읽을 **읽기 전용 조회**(이번 대결의 허용 판정 `WordFilter`, 금지어 여부, 사용 단어 여부, 첫 글자별 이을 단어 수 표, 시작 단어 확인에 쓰는 "한방단어가 아닌 이을 단어가 있는가"의 끝글자별 기억). core의 판정을 다시 구현하지 않고 **같은 함수를 쓴다**(§5.3의 식이 유일한 정의라는 원칙 그대로). 공개 범위는 ② 계약에서 `rust-core`와 정한다.

### 2. 계약 (② 단계에서 `ffi-contract.md`에 확정 — 아래는 제안)

```json
{"type":"start_match","config":{ "...": "지금 필드 그대로", "ai_players":[{"player":1,"level":"easy"}] }}
```

| 항목 | 제안 |
|---|---|
| `config.ai_players` | **생략 가능.** 없거나 빈 배열이면 지금과 똑같이 동작한다(두 자리 모두 사람). 항목: `player`(0 \| 1), `level`(`"easy"` \| `"normal"` \| `"hard"`). 같은 자리가 두 번 나오면 `invalid_config`. 두 자리 모두 AI도 허용한다(`simulate`와 시험용) |
| AI의 수 | `tick`의 응답 `events`에 **기존 이벤트**로 나온다: `word_accepted`(`player` = AI 자리) 또는 `attack_hit`(`cause: "gave_up"`) → `round_reset` / `match_ended`. 새 이벤트 종류는 없다 |
| AI 자리로 온 바깥 명령 | `submit_word`·`give_up_turn`·`forfeit`의 `player`가 AI 자리이면 상태를 바꾸지 않고 `command_ignored`(`reason: "ai_controlled"` — **새 값**) |
| 조절값 | JSON으로 넘기지 않는다. 클라이언트는 난이도 이름만 보낸다 |
| C 함수·JNI 함수 | 그대로(5개 / 4개) |

**ABI는 `2` → `3`으로 올리는 것을 권한다.** 근거:

- `command_ignored.reason`에 값이 하나 는다(§7의 "기존 enum에 값 추가" — +1).
- `ai_players`는 규칙표로는 "생략 가능한 필드 추가(그대로)"지만, **옛 라이브러리가 새 클라이언트를 만나면 필드를 모른 채 무시하고 AI가 한 번도 두지 않는 대결**이 된다. 버전 검사가 잡으려는 바로 그 어긋남이다.
- Kotlin 클라이언트는 아직 만들어지지 않았다. 지금 올리는 비용이 가장 작다.

대안(버전 `2` 유지): 새 `reason` 값을 두지 않고 `not_your_turn`을 다시 쓰면 규칙표의 글자로는 올리지 않아도 된다. 권하지 않는다(위 둘째 근거).

### 3. 시간 — "생각하는 시간"과 20초

- AI 차례가 시작되면(`match_started` / `word_accepted` / `round_reset`으로 차례가 AI 자리에 왔을 때) `AiPlayer`가 **그 자리에서** 정한다: 생각하는 시간 `think_ms`와 할 일(단어 하나 또는 포기). 난수는 AI 전용 난수기에서 뽑는다.
- 운전기는 `tick { elapsed_ms }`를 받으면 AI 차례의 누적 시간에 더한다. 누적이 `think_ms`에 닿는 `tick`에서:
  1. `Tick(think_ms까지 남은 만큼)`을 `GameState`에 적용하고,
  2. AI의 `SubmitWord` 또는 `GiveUpTurn`을 적용한다.
  3. **그 `tick`의 남은 시간은 버린다**(다음 차례로 넘기지 않는다 — 시간 초과 때 넘친 시간을 버리는 것과 같은 방침. 클라이언트의 `tick` 상한이 250ms라 버려지는 시간은 그보다 작다).
- `think_ms`는 항상 15,000ms 미만이다(AI 차례에는 `timer_warning`이 나오지 않고, AI가 시간 초과로 지는 일이 없다). AI가 "못 잇는" 것은 **포기(`GiveUpTurn`)** 로 표현한다 — 20초를 기다리게 하지 않는다.
- AI가 고른 단어가 판정에서 거절되면(있어서는 안 되는 일) 운전기는 곧바로 포기로 처리한다. 시험은 이 경로가 실제 사전에서 한 번도 타지 않는다는 것을 확인한다.
- 클라이언트의 `Tick` 규칙(`architecture.md` §12.3)은 그대로다: 연출 중·앱이 뒤로 가 있는 동안에는 보내지 않는다 → 그동안 AI도 생각하지 않는다. AI 차례에도 응답의 `timer`는 평소대로 실린다(화면이 숫자를 보일지는 화면 설계).
- 결정론: AI의 난수기는 대결 seed와 자리 번호에서 만든 **별도 흐름**이다. core의 난수기(첫 선공, 시작 단어)를 건드리지 않으므로 **같은 seed의 시작 단어 순서는 AI가 있든 없든 같다.**

### 4. 세기를 정하는 조절값 — 표 하나 (초기 제안값. ADR-0051의 시뮬레이션으로 맞춘다)

| 조절값 | 쉬움 | 보통 | 어려움 | 뜻 |
|---|---|---|---|---|
| 어휘 등급(`vocab_max`) | 초급 | 초급 + 중급 | 초급 + 중급 + 고급 | 한국어기초사전 등급(`WordInfo.difficulty`). AI는 등급이 있는 단어만 낸다 |
| 고르는 방식(`pick`) | 친절: 상대가 이을 단어가 **많은** 쪽 | 무작위 | 공격: 상대가 이을 단어가 **적은** 쪽 | 후보 표본 가운데에서 고르는 기준 |
| 후보 표본 수(`sample`) | 8 | 1 | 16 | 조건에 맞는 후보에서 무작위로 뽑아 비교하는 수 |
| 상대의 이을 단어 하한(`min_opponent_moves`) | 100 | 10 | 1 | 이 수보다 적게 남기는 단어는 내지 않는다(이미 쓴 단어를 뺀 수) |
| 차례마다 포기할 확률(`give_up`) | 0.45 | 0.18 | 0.06 | 낼 단어가 있어도 "모르겠어요"를 할 확률 |
| 생각하는 시간(`think_ms`) | 2,500~5,000 | 2,000~4,000 | 1,500~3,000 | 범위 안에서 고르게 뽑는다. **세기에는 영향이 없다**(느낌을 정하는 값) |

- 이 값들은 `wordchain-ai`의 **표 한 곳**에만 있다. 판단 코드에 숫자를 흩어 두지 않는다. `simulate`는 조정을 위해 값을 바꿔 돌릴 수 있고(ADR-0051), 제품은 표의 값만 쓴다.
- 값은 **재지 않은 초기 제안**이다. 포기 확률만으로 한 단순 계산(자연 실패·고르는 방식 제외)에서는 한 판을 이길 확률이 약 0.75, 3선승 대결을 이길 확률이 약 0.89~0.90으로 나온다 — 계산일 뿐이고 시뮬레이션 결과가 아니다.
- "상대의 이을 단어 수"는 core의 첫 글자별 표(대결 시작 시점 기준)에서 AI가 아는 사용 단어를 뺀 값이다.
- AI의 "실수"는 포기뿐이다. **AI는 거절될 단어를 일부러 내지 않는다**(거절 안내는 사람의 입력에 대한 것이다).

### 5. AI가 낼 수 있는 단어 — 모든 난이도 공통

AI의 후보는 아래를 **모두** 만족하는 표기다.

1. 한국어기초사전에 실리고 등급이 `vocab_max` 이하다(`sources.krdict`, `difficulty`).
2. 일반 명사 뜻이 있고(`nouns.common`) 표준·기초의 일반어다(`usage.general`). → 인명 등 지명 아닌 고유명사로만 실린 표기, 방언·북한어·옛말·우리말샘 전용으로만 실린 표기는 **종류 스위치와 무관하게** 후보가 아니다(ADR-0020·0024가 숨기는 종류를 AI가 화면에 띄우지 않는다).
3. 이번 대결의 허용 단어다(`filter.allows` — 안전 프리셋 5종 + 추가 금지 카테고리).
4. `safe_without_allowlist`가 참이다(허용 목록·원어 구분 규칙으로 풀린 단어는 아이가 내는 것만 되고 앱이 먼저 띄우지 않는다 — ADR-0022, 시작 단어와 같은 기준).
5. 금지어가 아니고, 이번 대결에서 쓰이지 않았다(R4, R5).
6. 2음절 이상이고 첫 글자가 지금의 허용 첫 글자(`next_chars`) 가운데 하나다.
7. 한방단어가 아니다(ADR-0049). 그리고 **한방단어가 아닌 이을 단어가 1개 이상 남는다**(ADR-0049의 "한 번 더 건너간 한방단어"를 AI는 내지 않는다 — 어려움도).
8. `min_opponent_moves` 이상을 상대에게 남긴다.

후보가 하나도 없으면 AI는 포기한다(자연 실패 — 어휘가 좁은 쉬움에서 가장 자주 난다).

> ⚠️ 확인 필요: 등급별 낼 수 있는 명사 수는 초급 1,241 / 중급 5,275 / 고급 19,933(`docs/dictionary-data.md` — 안전 필터 적용 전). 위 조건을 다 건 뒤의 수, 첫 글자별 분포(쉬움이 자연 실패하는 비율)는 재지 않았다.
>
> ⚠️ 확인 필요: `graded_words(Advanced)`(약 2만 6천 행)를 대결 시작 때 읽는 시간. 중급 이하(6,516행)는 개발 PC에서 약 6ms였다. 실기기 값은 없다. AI가 없는 대결에서는 읽지 않는다.

### 6. 화면이 지킬 것 (Android)

- AI 차례에는 입력을 엔진으로 보내지 않는다. AI의 단어도 **이벤트의 `word`** 로만 말풍선에 들어간다(ADR-0044 §3 그대로).
- AI는 사람이 아니라는 것이 이름·그림으로 드러난다. AI가 포기했을 때의 문구는 놀리지 않는 말로(문구는 화면 설계, `kid-safety-reviewer` 검토).

## 결과

- 영향받는 문서: `docs/architecture.md` §12.11(반영함. 승인되면 §3.1·§3.2·§4·§7에 옮긴다), `docs/ffi-contract.md` §4.1·§5.8·§7(② 계약 단계 — 승인 뒤), `docs/game-rules.md` §12(표 L — 반영함), `CLAUDE.md` §2 그림·§2.2·§3.2(`rust-core`의 쓰기 범위에 `wordchain-ai` 추가 — 문안은 `architecture.md` §12.11).
- 영향받는 코드/크레이트: 새 `core/crates/wordchain-ai`(`rust-core`), `wordchain-core`(읽기 전용 조회 공개), `wordchain-ffi`(운전기를 든다, ABI 상수 3), `wordchain-cli`(ADR-0051), Kotlin `bridge/`(`ai_players`, 기대 ABI 3, `ai_controlled`).
- 추가/수정할 테스트:
  - 결정론: 같은 seed·명령 순서 → AI의 단어·시점까지 같은 이벤트. AI가 있어도 시작 단어 순서가 같다.
  - AI의 단어가 §5의 조건을 모두 만족한다(픽스처 사전에 인명·방언 전용·허용 목록 구제 단어·금지어·한방단어를 넣고 한 번도 나오지 않는지). 실제 사전으로 여러 seed를 돌려 AI의 `SubmitWord`가 거절된 횟수 0.
  - 시간: `think_ms` 직전 `tick`에는 이벤트 없음, 닿는 `tick`에 `word_accepted`. 남은 시간 버림. `tick`을 보내지 않으면 AI가 두지 않는다.
  - AI 자리로 온 바깥 명령 → `command_ignored(ai_controlled)`, 상태 불변.
  - `ai_players`가 없을 때의 응답이 ABI 2 때의 계약 예시와 글자 단위로 같다.
- 되돌리기 비용: 중간. 크레이트는 따로라 떼어 내기 쉽다. ABI 번호는 되돌리지 않는다.
