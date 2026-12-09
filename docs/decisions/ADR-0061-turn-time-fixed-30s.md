# ADR-0061: 제한시간은 30초 고정, 설정 없음 (ADR-0013 대체)

- 상태: 승인(Accepted) — 2026-12-09 사용자 결정(추천안 전부: 경고 남은 5초 유지, BLE `gameVersion` 1 유지). 방향("20초 → 30초")은 사용자 지시, 경고 시점·AI 생각 시간·BLE 형식 버전의 처리는 architect 추천안이었다
- 날짜: 2026-12-09
- 결정자: 사용자 지시(방향). 세부는 architect 추천안 — 승인 대기
- 관련 요구사항: R2, R6
- 관련 ADR: [ADR-0013](ADR-0013-turn-time-fixed-20s.md)(20초 고정 — **이 ADR이 대체한다. "설정 없음"은 승계**), [ADR-0004](ADR-0004-retry-on-reject-and-turn-timer.md)(재입력·타이머 이어짐 — 그대로), [ADR-0008](ADR-0008-attack-success-definition.md)(시간 초과 = 턴 실패 — 그대로), [ADR-0050](ADR-0050-ai-opponent-wordchain-ai-crate-and-contract.md)(AI의 생각하는 시간), [ADR-0052](ADR-0052-nearby-versus-host-authoritative-over-ble-proximity.md)(BLE — 시간은 호스트에서만), [ADR-0056](ADR-0056-smaller-ui-settings-screen-forward-dueum-fixed-random-editable-name.md)(설정 화면의 안내 줄)

## 맥락

사용자 지시(2026-12-09): 턴당 입력 시간을 20초에서 30초로 늘린다.

지금의 상태(코드와 문서에서 확인한 것):

- 제한시간은 `wordchain-core`의 상수 하나다: `TURN_TIME_MS = 20_000`(`config.rs`). 설정 필드가 없다(ADR-0013). 경고 시점은 `TIMER_WARNING_MS = 5_000`.
- 클라이언트는 20초라는 숫자를 갖지 않는다. 응답의 `timer.limit_ms`로 막대 비율을 그린다. 예외는 설정 화면의 안내 문구 `GameText.FIXED_RULE_TIME = "한 차례 20초"` 하나다.
- AI는 `MAX_THINK_MS = 14_999`(남은 5초 전에 둔다) 안에서 생각한다. 실제 조절값은 1.5~5초다.
- BLE 대결에서 시간은 호스트의 엔진에서만 흐른다. view에 `timer.remaining_ms`·`limit_ms`가 실리고 상대 기기는 표시용으로만 줄여 보인다.

## 결정 기준

- 사용자 지시와 같은가
- 초등학생 사용성: 느린 타자·저학년이 한 단어를 칠 시간이 되는가, 기다리는 쪽이 지루하지 않은가
- 계약·ABI를 흔들지 않는가, 고칠 곳이 한 곳인가
- 시험으로 고정할 수 있는가(값이 하나인가)

## 대안

### A. 30초 고정, 설정 없음 — 코어 상수만 바꾼다 (권장)
- 장점: 고칠 규칙 값이 한 곳(`TURN_TIME_MS`)이다. JSON 모양이 그대로라 계약 규칙(§7 "코어 상수 값 — 그대로")으로 ABI가 오르지 않는다. 어느 대결이든 조건이 같다(ADR-0013의 까닭 그대로).
- 단점: 상대(BLE의 친구)가 끝까지 쓰면 기다리는 시간이 최대 30초가 된다. 한방단어를 받은 아이가 '모르겠어요'를 누르지 않으면 30초를 기다린다(ADR-0063의 "남은 결정 3"이 이 문제를 다룬다).

### B. 설정으로 고르게 한다(20 / 30 / 45초)
- 장점: 학년에 맞출 수 있다.
- 단점: 사용자가 요청하지 않았다. ADR-0013이 없앤 설정을 되살린다(필드 추가, 값마다 시험, BLE에서는 호스트 값). 

### C. AI 대결만 30초, BLE는 20초
- 장점: 사람끼리 기다리는 시간이 늘지 않는다.
- 단점: 방식마다 규칙이 달라진다. 엔진이 방식을 알아야 한다(지금은 모른다).

## 결정

**권장안: A.**

1. `wordchain-core`의 `TURN_TIME_MS`를 **30_000**으로 바꾼다. 설정은 여전히 없다(ADR-0013의 "설정 없음", 필드 없음, `timer.limit_ms`로 알림은 그대로 승계).
2. **경고 시점은 남은 5초 그대로**(`TIMER_WARNING_MS = 5_000`). 계약 §5.4의 근거 문장("20초의 4분의 1")은 "한 단어를 더 입력해 볼 수 있는 시간"만 남긴다. → 남은 결정 1.
3. **AI의 생각하는 시간은 바꾸지 않는다.** `MAX_THINK_MS = 14_999`와 난이도별 `think_ms`(1.5~5초)는 그대로다. 뜻만 고쳐 적는다: "남은 5초 전"이 아니라 "15초 미만의 고정 상한". 30초에서도 AI 차례에 `timer_warning`·시간 초과가 없다는 불변식은 그대로 성립한다(14,999 < 25,000).
4. **BLE**: 메시지 형식은 바뀌지 않는다. view의 `timer.limit_ms`가 30000이 될 뿐이다. `gameVersion`은 1 그대로 둔다(→ 남은 결정 2). 끊김으로 멈춘 시간의 합 상한 30초(`MAX_PAUSED_TOTAL_MS`)와 합류 확인 화면의 20초(`confirming_ms`)는 **턴 제한시간과 무관한 값**이며 바꾸지 않는다.
5. **ABI**: 이 ADR만으로는 오르지 않는다(계약 §7의 표 — 코어 상수 값). JSON 예시의 `limit_ms`·`remaining_ms` 숫자는 문서와 계약 시험에서 함께 고친다.
6. **문구**: 설정 화면 안내 "한 차례 20초" → **"한 차례 30초"**. 그 밖에 아이에게 보이는 문구에는 20초라는 숫자가 없다(거절 안내·확인 창 — `game-rules.md` §9·§9.1에서 확인).
7. AI끼리의 승률(ADR-0051)은 이 변경의 영향을 받지 않는다(AI는 시간 초과로 지지 않는다). 수용 시험은 회귀 확인으로 한 번 돌린다.

### 남은 결정 (사용자)

| # | 질문 | 선택 | 권장 |
|---|---|---|---|
| 1 | 경고(남은 시간 강조)를 언제 시작할까 | A. 남은 5초(지금 그대로) / B. 남은 10초 | **A.** 값이 그대로라 AI·화면·시험이 덜 바뀐다. 30초로 늘린 뒤 기기에서 보고 조급해 보이면 B로(상수 하나, ABI 그대로) |
| 2 | BLE에서 이전 판(20초) 앱과 새 판(30초) 앱이 만나는 것을 막을까 | A. 막지 않는다(`gameVersion` 1 유지) / B. `gameVersion`을 2로 올려 서로 합류하지 않게 한다 | **A.** 시간은 호스트의 엔진 값이 view로 가므로 두 기기의 표시는 맞는다(호스트 판의 시간으로 진행). 어긋나는 것은 상대 기기 설정 화면의 안내 문구뿐이다 |

> ⚠️ 확인 필요: 초등학생이 한 단어를 생각하고 치는 데 걸리는 시간에 대한 자료가 없다(ADR-0051 §3의 같은 항목). 30초는 사용자 판단이다.
>
> ⚠️ 확인 필요: `android/app/libs/README.md`와 `proximity-default.yaml`에 나오는 20초·15초는 BLE 라이브러리의 값(확인·유예 시간)으로 보이며 턴 제한시간이 아니다 — 구현 때 한 줄씩 확인하고 건드리지 않는다.

## 결과

### 승인 뒤 고칠 문서 (지금은 고치지 않았다)

| 파일 | 곳 | 바꿀 내용 |
|---|---|---|
| `docs/game-rules.md` | §2 설정 표의 제한시간 줄, §6의 1번과 "제한시간은 항상 20_000ms", §8.1 "20초에 도달" | 30초 / 30_000ms, 근거 `ADR-0061` |
| `docs/game-rules.md` | 표 D 전체(제목 포함) | 아래 "예시"의 표로 바꾼다 |
| `docs/game-rules.md` | 표 E2, F2, F5("남은 15초" → 25초), F7, F11, F13, F18, G4, J15, K6, O7의 `Tick(20_000)`·"20초" | `Tick(30_000)`·"30초". L4의 "0초 / 20초" → "0초 / 30초". L8("한 번에 30초")은 뜻이 유지되도록 `Tick(45_000)`으로 |
| `docs/game-rules.md` | §12.2 "생각하는 시간은 늘 15초 미만" | 그대로(값 불변). "20초" 언급만 정리 |
| `docs/ffi-contract.md` | §3의 `timer.limit_ms` 설명("항상 `20000`"), §4.1 "20초는 코어 상수" | `30000`, ADR-0061 |
| `docs/ffi-contract.md` | §3·§5.9·§14.4의 응답 예시 JSON(`limit_ms: 20000`, `remaining_ms: 20000 / 12000 / 9000 / 15500`) | `limit_ms: 30000`과 그에 맞는 남은 시간. 이 예시는 계약 시험의 입력이므로 시험과 함께 고친다 |
| `docs/ffi-contract.md` | §5.4의 경고 시점 근거("20초의 4분의 1"), §14.4 표의 "20초" 줄, §14.7 (2)의 view 예시 `limit_ms` | 근거 문장 정리, "30초 — `think_ms` < 15,000 그대로", `30000` |
| `docs/ffi-contract.md` | §7 변경 기록 | "코어 상수 `TURN_TIME_MS` 20_000 → 30_000 — 버전 그대로(ADR-0061)" 한 줄 |
| `docs/architecture.md` | §4.1의 상수 블록, §6.2 전이표(`20_000`), §6.4, §12.3 "20초라는 숫자를 갖지 않는다", §12.11.3 표의 "20초" 줄, §12.12.2 안내 줄 "제한시간 20초" | 30_000 / 30초, 근거 ADR-0061 |
| `docs/decisions/README.md` | ADR-0013 줄, ADR-0004 줄 | ADR-0013 → `대체됨(Superseded by ADR-0061)`. ADR-0004 상태 줄에 "제목의 20초는 ADR-0061로 30초" 메모(본문 그대로) |
| `docs/privacy-policy.md` | — | 영향 없음 |
| `CLAUDE.md`(오케스트레이터) | §1.1 "제한시간 **20초 고정**", "20초 중 8초 쓰고 거절 → 남은 12초", §2.3 주석, §8 목록 | 30초 / "30초 중 8초 쓰고 거절 → 남은 22초", ADR-0061 |
| `.claude/agents/qa-rules.md`, `.claude/skills/adr-writer/SKILL.md`(오케스트레이터) | 20초 언급 | 30초 |

### 영향받는 코드 (구현 단계에서 — 이 ADR은 코드를 고치지 않는다)

| 영역 | 곳 | 내용 |
|---|---|---|
| Rust `wordchain-core` | `config.rs`(`TURN_TIME_MS`, 주석 2곳), `engine.rs`의 doctest(8초 뒤 남은 12_000, `Tick(20_000)`) | 상수와 문서 예시 |
| Rust `wordchain-ai` | `params.rs`의 `MAX_THINK_MS` 주석, `driver.rs`의 doctest(`Tick(15_000)`) | 값은 그대로, 주석의 뜻 정리 |
| Rust `wordchain-cli` | `session.rs`(시간 초과를 가정한 입력 `[25_000, 100]`), `render.rs` | 시간 초과 시나리오의 숫자 |
| Kotlin | `GameText.FIXED_RULE_TIME`("한 차례 30초")와 주석, `SettingsScreen.kt`·`WordChainEngine.kt`·`FakeWordChainEngine.kt`의 주석 | 문구 한 줄. 판정 숫자는 Kotlin에 없다 |

### 고쳐야 하는 시험

| 영역 | 파일 | 무엇 |
|---|---|---|
| core | `tests/tables_def.rs`(표 D·E), `tests/tables_fg.rs`(표 F·G), `tests/tables_j.rs`, `tests/engine_misc.rs`, `tests/contract.rs`, `tests/start_word.rs` | 시간 초과 경계: 29_999ms 유지 / 30_000ms 시간 초과, 경고는 25_000ms 경과 시점, 재입력 뒤에도 총 30초 |
| ai | `src/tests.rs`(`limit_ms:20000` JSON, `tick(20_000)`), "14,999ms에 닿는 tick" 시험은 그대로 통과해야 한다 | `TURN_TIME_MS`를 쓰는 식은 그대로, 숫자를 직접 적은 곳만 |
| ffi | `tests/contract.rs`, `tests/boundary.rs` | 계약 문서 예시와 글자 단위 비교 |
| cli | `real_dict_tests.rs`(`Tick(20_000)`), `session.rs` | 시간 초과 시나리오 |
| Kotlin(JVM) | `TestSupport.LIMIT_MS`, `FakeWordChainEngineTest`, `WordChainJsonContractTest`, `BattleSessionTest`, `SnapshotFolderTest`, `NativeEngineHostTest`, `NearbyClientCoreTest`, `NearbyHostCoreTest`(`20_000 - 350`), `NearbyTestSupport`, `NearbyWireTest` | `limit_ms` 값. **`NearbyFlowTest`·`NearbyScreenFlowTest`의 `remainingMs = 20_000`은 합류 확인 화면의 시간이라 바꾸지 않는다** |
| qa-rules | 표 D(새 값), 표 M(회귀 — 승수가 바뀌지 않아야 한다) | — |

- `kid-safety-reviewer`가 볼 것: 30초에서 남은 시간 막대·경고의 느낌(조급하게 만들지 않는가), 설정 화면 문구.
- 되돌리기 비용: 낮다(상수 하나 + 문서·시험의 숫자).

## 예시 — `game-rules.md` 표 D를 대신할 표

제한시간 30초 고정, 앞 단어 `기차`, P0의 턴이 방금 시작됨(누적 0). 경고 시점은 남은 시간 5초.
D1~D5는 이어지는 한 시나리오, D6a·D6b·D6c는 D5 뒤의 서로 다른 갈래, D7~D9는 새로 시작한 턴의 별도 시나리오다.

| # | 상황 | 입력(명령) | 기대 이벤트 | 누적 / 남은 시간 |
|---|---|---|---|---|
| D1 | 8초 경과 | `Tick(8_000)` | (없음) | 8초 / 22초 |
| D2 | 사전에 없는 말 | `SubmitWord(P0, "차꾸꾸")` | `WordRejected(NotInDictionary)` — P0 턴 유지 | 8초 / 22초 (리셋 없음) |
| D3 | 3초 경과 | `Tick(3_000)` | (없음) | 11초 / 19초 |
| D4 | 첫 글자가 다른 단어 | `SubmitWord(P0, "사과")` | `WordRejected(WrongStartChar)` — P0 턴 유지 | 11초 / 19초 |
| D5 | 14초 경과 | `Tick(14_000)` | `TimerWarning(P0, remaining_ms: 5_000)` | 25초 / 5초 |
| D6a | 올바른 단어 | `SubmitWord(P0, "차표")` | `WordAccepted(P0, 차표, next_chars: [표])` — P1의 턴 | P1: 0초 / 30초 |
| D6b | 4.999초 경과 뒤 1밀리초 경과 | `Tick(4_999)` → `Tick(1)` | 첫 `Tick`: (없음, 누적 29.999초). 둘째 `Tick`: 시간 초과 → `AttackHit(attacker: P1, defender: P0, hits: [0, 1])` (원인: 시간 초과) → `RoundReset(start_word)` — 선공 P0 | 새 라운드: 0초 / 30초 |
| D6c | 한 번에 45초 경과 | `Tick(45_000)` | 시간 초과 한 번 → `AttackHit(…, hits: [0, 1])` → `RoundReset(start_word)` — 넘친 시간은 버림 | 새 라운드: 0초 / 30초 |
| D7 | 29초 경과 | `Tick(29_000)` | `TimerWarning(P0, remaining_ms: 1_000)` — 경고 시점 아래로 처음 내려감 | 29초 / 1초 |
| D8 | 남은 1초에 거절 3번 | `SubmitWord(P0, "차꾸꾸")` × 3 | `WordRejected(NotInDictionary)` × 3 — 시간을 벌지 못함, `TimerWarning` 다시 없음 | 29초 / 1초 |
| D9 | 1초 경과 | `Tick(1_000)` | 누적 정확히 30초 → 시간 초과 → `AttackHit(attacker: P1, defender: P0, hits: [0, 1])` (원인: 시간 초과) → `RoundReset(start_word)` | 새 라운드: 0초 / 30초 |

- 거절이 반복돼도 한 턴의 총 시간은 30초를 넘지 않는다.
- 제한시간은 어떤 설정으로도 바뀌지 않는다(AI 난이도·대전 방식 포함).
