# ADR-0006: 거절 사유에 `InvalidInput` 추가, 판정 순서 고정, 사유별 구체적 안내

- 상태: 승인(Accepted) — **일부 대체됨 → [ADR-0014](ADR-0014-banned-word-not-redisplayed.md)** (안내 문구 표의 `BannedWord` "낸 단어를 다시 표시": 표시하지 않음), **일부 대체됨 → [ADR-0016](ADR-0016-reject-reason-excluded-word-kind.md)** (사유 목록·판정 순서 표: `ExcludedWordKind`를 8번째에 추가해 10종. "결정하지 않는 것"의 설정으로 제외된 단어의 사유도 종결), **일부 대체됨 → [ADR-0020](ADR-0020-rejected-word-redisplay-condition.md)** (안내 문구 표의 "낸 단어를 다시 표시" 열: 사유만으로 정하지 않고, 사전에 있고 금지어·금지 카테고리에 걸리지 않는 표기만 다시 보여 준다. `TooShort`·`NotInDictionary`는 표시하지 않음), **일부 대체됨 → [ADR-0021](ADR-0021-unified-message-for-hidden-reject-reasons.md)** (안내 문구 표의 `BannedWord`·`BannedCategory` 문구: 숨김 사유 3종이 같은 문구), **일부 확장됨 → [ADR-0025](ADR-0025-no-dead-end-word-on-first-move.md)** (사유 목록·판정 순서: `DeadEndOnFirstMove`를 맨 끝 11번째에 추가해 11종. 앞의 열 사유와 순서는 그대로) — 2026-12-04
- 날짜: 2026-12-03
- 결정자: 사용자 결정 (2026-12-03, 오케스트레이터 전달. `CLAUDE.md` §1.1·§2.3·§8, `adr-writer` 스킬 §5에 반영됨)
- 관련 요구사항: R3, R4, R5, R6
- 관련 ADR: [ADR-0003](ADR-0003-dueum-rule-forward-reverse-options.md), [ADR-0004](ADR-0004-retry-on-reject-and-turn-timer.md)(재입력), [ADR-0005](ADR-0005-dead-end-words-allowed-by-default.md)(`DeadEndWord`)

## 맥락

한 단어가 여러 조건에 동시에 걸릴 수 있다(예: 첫 글자도 틀리고 이미 쓴 단어이기도 함).
재입력을 허용하므로(ADR-0004) 거절 안내는 아이가 **바로 고칠 수 있게** 도와야 하고,
같은 입력에는 항상 같은 사유가 나와야 한다(결정론, 테스트 가능성).
또 초안에는 영문·숫자·낱자(ㄱ, ㅏ)가 섞인 입력에 대한 사유가 없어 `NotInDictionary`로 뭉뚱그려질 상황이었다.
안전 측면에서는, 금지 카테고리에 걸린 단어를 화면에 다시 크게 보여 주는 것이 바람직하지 않다.

## 결정 기준

- 초등학생 사용성(바로 고칠 수 있는 사유부터, 비난하지 않는 문구)
- 안전(부적절한 단어를 다시 노출하지 않음)
- 결정론(순서 고정), 구현·테스트 비용(값싼 검사부터)

## 대안

### A. 사유 8종 유지, 한글이 아닌 입력은 `NotInDictionary`
- 장점: 계약이 작다.
- 단점: 숫자·영문을 넣은 아이에게 "사전에 없는 단어"라고 안내하게 된다. 고칠 방법을 알려 주지 못한다.

### B. `InvalidInput` 추가 + 고정 순서 + 사유별 안내 (채택)
- 장점: 사유마다 고칠 방법을 알려 줄 수 있다. 순서가 고정이라 테스트가 명확하다.
- 단점: 사유 9종에 대한 문구·테스트 유지 비용. 순서가 곧 화면 문구이므로 순서 변경이 파괴적 변경이 된다.

### C. 아이에게는 한 가지 문구만("이 단어는 쓸 수 없어요")
- 장점: 화면이 단순. 부적절 단어 구분 노출이 없다.
- 단점: 왜 안 되는지 몰라 같은 실수를 반복한다. 제한시간이 이어서 흐르는 규칙(ADR-0004)과 맞지 않는다.

### D. 사전 조회를 먼저(등재 여부 → 나머지)
- 장점: "사전에 있는 단어인가"가 가장 먼저 답해진다.
- 단점: 첫 글자가 틀린 단어에 "사전에 없어요"가 먼저 나와 엉뚱한 방향으로 고치게 된다. 조회 비용이 앞선다.

## 결정

**B.**

1. `RejectReason`에 **`InvalidInput`** 을 추가한다(정규화 후 완성형 한글 음절이 아닌 글자가 있음).
2. **판정 순서**는 아래와 같고, **먼저 걸린 사유 하나만** 반환한다.

   | 순서 | 사유 | 조건 |
   |---|---|---|
   | 1 | `InvalidInput` | 정규화(NFC + 공백 제거) 후 완성형 한글 음절이 아닌 글자가 있음(영문·숫자·낱자·기호) |
   | 2 | `TooShort` | 2음절 미만 |
   | 3 | `WrongStartChar` | 첫 글자가 직전 단어에서 허용된 첫 글자 목록에 없음 |
   | 4 | `AlreadyUsed` | 이번 대결에서 이미 사용됨(라운드 리셋 후에도 유지, R4) |
   | 5 | `BannedWord` | 대결 전 설정한 금지어 |
   | 6 | `NotInDictionary` | 표제어가 아님 |
   | 7 | `NotNoun` | 명사가 아님 |
   | 8 | `BannedCategory` | 금지 카테고리(기본 안전 프리셋 포함)에 속함 |
   | 9 | `DeadEndWord` | **한방단어 금지 설정일 때만** — 뒤로 이을 허용 단어가 없음 |

3. 아이에게 **사유별로 구체적으로 안내**한다. 문구는 비난하지 않는 표현을 쓴다
   (예: "아쉬워요! 사전에 없는 단어예요" — `CLAUDE.md` §6의 예시 문구).
4. **`BannedCategory`로 거절된 단어는 화면에 다시 표시하지 않는다.**

### 사유별 안내 문구 초안

문구는 Unity가 표시한다(Rust는 사유만 알려 준다). 아래는 초안이며, `kid-safety-reviewer` 검토와
`unity-client`의 화면 설계(글자 크기·그림 기호)에서 다듬는다. 문구 수정은 이 ADR을 대체하지 않는다
(결정은 "사유별·구체적·비난 없음·금지 카테고리 단어 미표시"까지).

| 사유 | 안내 문구 초안 | 낸 단어를 문구에 다시 표시 | 함께 보여 줄 것 |
|---|---|---|---|
| `InvalidInput` | 한글로만 써 볼까요? 숫자, 영어, 기호는 쓸 수 없어요 | 표시 안 함 | — |
| `TooShort` | 두 글자 이상인 단어를 써 주세요 | 표시 | — |
| `WrongStartChar` | 첫 글자가 달라요. 아래 글자로 시작해 볼까요? | 표시 | 허용 첫 글자 목록(`next_char`)을 큰 글씨로 |
| `AlreadyUsed` | 아까 나온 단어예요. 다른 단어를 찾아봐요 | 표시 | — |
| `BannedWord` | 이번 대결에서는 쓰지 않기로 한 단어예요. 다른 단어를 찾아봐요 | 표시(아래 질문 참고) | — |
| `NotInDictionary` | 아쉬워요! 사전에 없는 단어예요 | 표시 | — |
| `NotNoun` | 사전에는 있지만 이름을 나타내는 말(명사)이 아니에요 | 표시 | — |
| `BannedCategory` | 이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요 | **표시 안 함** | 입력창을 비움 |
| `DeadEndWord` | 이 단어 다음에는 이을 단어가 없어요. 다른 단어를 찾아봐요 | 표시 | — |

- 모든 문구 뒤에는 남은 시간이 계속 흐른다는 점이 화면에서 보여야 한다(ADR-0004).
- 조사(은/는, 으로/로)가 단어·글자에 따라 달라지는 문장은 피했다(단어를 문장 속에 끼워 넣지 않는다).

### 기록 시 보완한 세부 (사용자 결정 범위 밖 — 계약·규칙 문서에서 확정)

- 빈 입력(정규화 후 0글자)은 한글이 아닌 글자가 없으므로 `TooShort`로 본다. Unity는 빈 입력으로는 제출 버튼을 누를 수 없게 한다.
- `BannedCategory`일 때 Rust가 `WordRejected` 이벤트에 단어를 **아예 싣지 않는 것**을 권장한다
  (Unity가 실수로 표시하거나 이벤트 로그에 남는 것을 막는다) — `docs/ffi-contract.md`에서 확정.
- `AlreadyUsed` 비교는 정규화된 표기 기준이다. 사용 단어 목록에는 수락된 단어와 각 라운드의 시작 단어가 들어간다(시작 단어 포함은 제안).

### 이 ADR이 결정하지 않는 것

- 방언·북한어·옛말이 설정으로 제외돼 있을 때 그 단어의 거절 사유(`NotInDictionary`로 볼지, 별도 사유를 둘지).
  `docs/dictionary-data.md` §3.3에 따르면 표준국어대사전에서 옛말·방언·북한어가 삭제됐다는 공지가 있어
  이 옵션 자체가 의미 없을 수 있다 — 실제 데이터 확인 후 사용자가 결정한다
- 고유명사를 명사로 인정할지, 동형어(같은 표기에 여러 품사·뜻)의 품사·카테고리 판정 규칙 — `dictionary-data`의 병합 규칙과 함께 정한다
- `BannedWord`(개별 금지어)도 화면에 다시 표시하지 않을지

## 결과

- 영향받는 문서
  - `docs/game-rules.md` §4(판정 순서), §9(안내 문구), 예시 표 B
  - `docs/ffi-contract.md`: `RejectReason` 문자열 값 9종, `WordRejected`의 `word` 필드 처리
  - `docs/architecture.md`: UX 절(거절 안내 영역의 글자 크기, 허용 첫 글자 표시)
  - `docs/dictionary-data.md`(dictionary-data): **`NotNoun`을 구분하려면 명사가 아닌 표제어도 DB에서 조회돼야 한다**
    (명사만 넣으면 `NotInDictionary`와 구분 불가). DB 크기에 영향 — dictionary-data의 검토 의견 필요.
- 영향받는 코드/크레이트
  - `wordchain-core`: 판정 함수(순서 고정), `RejectReason`
  - `wordchain-hangul`: 정규화, 완성형 한글 음절 검사, 음절 수
  - Unity UI: 사유 → 문구 표, 금지 카테고리일 때 입력창 비우기(unity-client)
- 추가/수정할 테스트
  - 사유별 단일 조건 테스트 9종
  - 순서 충돌 테스트(`docs/game-rules.md` 예시 표 B 전부): 두 사유에 동시에 걸리면 앞 순서가 반환되는지
  - `DeadEndWord`는 금지 설정일 때만 나오는지
  - Unity: `BannedCategory` 이벤트를 받았을 때 화면 어디에도 그 단어가 남지 않는지
- 되돌리기 비용: 중간. 순서·사유 변경은 화면 문구와 qa-rules 테스트 전체에 영향을 주며 FFI 계약의 파괴적 변경이 될 수 있다.

## 예시

앞 단어 `기차`(허용 첫 글자 `[차]`), 이미 쓴 단어 `{기차, 사과}`, 금지어 `{차표, 사탕}`.

| 상황 | 입력 | 기대 이벤트 |
|---|---|---|
| 숫자 혼입 | `차표1` | `WordRejected(InvalidInput)` |
| 한 글자 숫자(짧기도 함) | `1` | `WordRejected(InvalidInput)` (`TooShort`보다 앞) |
| 한 글자, 첫 글자도 다름 | `사` | `WordRejected(TooShort)` (`WrongStartChar`보다 앞) |
| 첫 글자 다름 + 이미 쓴 단어 | `사과` | `WordRejected(WrongStartChar)` (`AlreadyUsed`보다 앞) |
| 첫 글자 다름 + 금지어 | `사탕` | `WordRejected(WrongStartChar)` (`BannedWord`보다 앞) |
| 금지어(사전에 있음) | `차표` | `WordRejected(BannedWord)` |
| 사전에 없는 말 | `차꾸꾸` | `WordRejected(NotInDictionary)` |
| 사전에 있으나 명사 아님 | `차갑다` | `WordRejected(NotNoun)` |
| `차`로 시작하는 금지 카테고리 명사 | (문서에 적지 않음) | `WordRejected(BannedCategory)` — 단어를 화면에 다시 표시하지 않음 |
