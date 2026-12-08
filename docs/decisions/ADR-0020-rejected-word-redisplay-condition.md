# ADR-0020: 거절된 단어는 "사전에 있고 금지에 걸리지 않는 표기"일 때만 다시 보여 준다 (ADR-0006·0014 보완)

- 상태: 승인(Accepted) — 대안 A 채택 (2026-12-04, `docs/ffi-contract.md` §13의 12). 보완 → [ADR-0024](ADR-0024-wrong-start-char-hides-excluded-kind-words.md) (`WrongStartChar`의 조건에 종류 검사 추가)
- 날짜: 2026-12-04
- 결정자: 사용자 결정 (2026-12-04, 오케스트레이터 전달). 제안은 `kid-safety-reviewer` 검토 #1·#2에서 나왔다
- 관련 요구사항: R5, R6
- 관련 ADR: [ADR-0006](ADR-0006-reject-reasons-and-check-order.md)(거절 사유·순서·금지 카테고리 단어 미표시),
  [ADR-0014](ADR-0014-banned-word-not-redisplayed.md)(금지어 미표시),
  [ADR-0016](ADR-0016-reject-reason-excluded-word-kind.md)(`ExcludedWordKind`),
  [ADR-0021](ADR-0021-unified-message-for-hidden-reject-reasons.md)(숨김 사유 문구 통일, 제안)

## 맥락

지금까지의 계약 초안은 **거절 사유만으로** "낸 단어를 다시 보여 줄지"를 정했다. `InvalidInput`·`BannedWord`·
`ExcludedWordKind`·`BannedCategory`는 숨기고, 나머지 여섯 사유는 큰 글씨로 다시 보여 준다.

`kid-safety-reviewer` 검토(2026-12-04, 이슈 #1·#2, 심각도 높음)가 이 방식의 구멍 두 가지를 찾았다.

1. 판정 순서(ADR-0006, ADR-0016)에서 `TooShort`·`WrongStartChar`·`NotNoun`은 `BannedCategory`보다 **앞**이다.
   금지 카테고리 단어를 첫 글자만 틀리게 내거나, 그 단어가 명사가 아니면 앞 사유로 거절되어 단어가 다시 뜬다.
   검토 보고에 따르면 비속어 카테고리 5,412행 가운데 낼 수 있는 명사는 4,107행이고 약 1,300행은 명사가 아니다.
2. `NotInDictionary`는 사전에 없는 말을 다시 보여 준다. 사전에 없는 욕설·변형 욕설·신조어에는 사전의 안전 필터가 닿지 않는다.

`CLAUDE.md` §1.1의 "금지 카테고리 단어와 교사 지정 금지어는 화면에 다시 띄우지 않는다"와 어긋난다.
두 아이가 한 태블릿을 함께 보므로(핫시트) 다시 뜨는 단어는 상대 아이에게도 보인다.

## 결정 기준

- 초등학생 안전: 나쁜 말이 큰 글씨로 다시 뜨는 길이 없어야 한다.
- 초등학생 사용성: 무엇을 고치면 되는지 알 수 있어야 한다(ADR-0006의 취지).
- 판정 순서(아이가 바로 고칠 수 있는 사유부터)를 바꾸지 않는다.
- Rust가 단일 진실 원천: 보여 줄지 말지를 Unity가 판단하지 않는다.
- 구현·테스트 비용, 결정론.

## 대안

### A. 엔진이 단어를 싣는 조건을 좁힌다 (판정 순서 유지)
- `WordRejected.word`에는 다음을 모두 만족하는 표기만 싣는다: 사전 DB에 있다, 금지어가 아니다,
  금지 카테고리(기본 안전 프리셋 5종 + 추가 금지 카테고리)에 걸리지 않는다, 사유가 `ExcludedWordKind`가 아니다.
  그 밖에는 `null`. `NotInDictionary`는 항상 `null`.
- Unity는 `word`가 `null`이면 단어를 따로 띄우지 않는다. 오타를 고칠 수 있게 입력창의 글자는 남긴다
  (`BannedWord`·`ExcludedWordKind`·`BannedCategory`에서는 입력창도 비운다).
- 장점: 순서와 사유별 문구가 그대로다. 판단이 엔진 한 곳에 있다. 계약의 형(`word: Option<String>`)이 바뀌지 않는다.
- 단점: `WrongStartChar`로 거절할 때도 사전을 한 번 조회한다(개발 PC 실측 약 0.1ms).
  사전에 없는 말을 낸 아이는 자기가 친 말을 큰 글씨로 다시 보지 못한다(입력창에는 남는다).

### B. 판정 순서를 바꿔 `BannedCategory`를 앞으로 옮긴다
- 사전 조회와 금지 카테고리 검사를 `TooShort`·`WrongStartChar`보다 먼저 한다.
- 장점: "먼저 걸린 사유"만 보면 되므로 규칙이 단순해 보인다.
- 단점: 승인된 순서(ADR-0006, ADR-0016)를 바꾼다. 첫 글자가 틀린 금지 카테고리 단어에 "쓸 수 없는 단어예요"가 먼저 나와
  아이가 고칠 것(첫 글자)을 알 수 없다. 사전에 없는 말(`NotInDictionary`)의 문제는 풀리지 않는다.

### C. 아무것도 바꾸지 않는다 (사유로만 정함)
- 장점: 구현이 가장 단순하다. 사전에 없는 말도 다시 보여 줘 오타를 알아보기 쉽다.
- 단점: 위 맥락의 두 구멍이 남는다.

### D. 어떤 거절에서도 단어를 다시 보여 주지 않는다
- 장점: 가장 안전하고 단순하다.
- 단점: `AlreadyUsed`·`DeadEndWord`·`WrongStartChar`에서 "어느 단어가 왜"를 보여 줄 수 없어 ADR-0006의 "구체적 안내"가 약해진다.

## 결정

권장안: **A** — 순서와 안내의 구체성을 지키면서 나쁜 말이 다시 뜨는 길을 막는다. 사용자 승인 전까지 제안이다.

사유별 결과:

| 순서 | 사유 | `word` |
|---|---|---|
| 1 | `InvalidInput` | 항상 `null` |
| 2 | `TooShort` | 항상 `null`(사전 DB에는 2음절 이상만 있다) |
| 3 | `WrongStartChar` | 조건을 만족하면 표기, 아니면 `null` |
| 4 | `AlreadyUsed` | 표기(이미 수락됐거나 시작 단어였던 말이다) |
| 5 | `BannedWord` | 항상 `null` (ADR-0014) |
| 6 | `NotInDictionary` | 항상 `null` |
| 7 | `NotNoun` | 금지 카테고리에 걸리지 않으면 표기, 아니면 `null` |
| 8 | `ExcludedWordKind` | 항상 `null` (ADR-0016) |
| 9 | `BannedCategory` | 항상 `null` (ADR-0006) |
| 10 | `DeadEndWord` | 표기(9번을 통과했다) |

## 결과

- 영향받는 문서: `docs/ffi-contract.md` §5.3, `docs/architecture.md` §6.3·§9.4, `docs/game-rules.md` §9 (모두 추천안으로 반영됨).
  승인되면 ADR-0006·ADR-0014의 상태 줄에 "일부 대체됨 → ADR-0020"을 표시한다.
- 영향받는 코드/크레이트: `wordchain-core`(거절 이벤트를 만들 때의 조건, `WrongStartChar`에서의 조회), Unity 화면(`word`가 `null`일 때의 표시와 입력창).
- 추가/수정할 테스트: 금지 카테고리 단어·금지어·사전에 없는 말이 어떤 사유로 거절돼도 `word`가 `null`인지(`qa-rules`).
  계약 예시 왕복(`word_rejected` 예시).
- 되돌리기 비용: 낮다. 필드의 형이 그대로이므로 조건만 되돌리면 된다(승인 뒤라면 "이벤트의 뜻 변경"이라 ABI +1).

## 예시

공통: 직전 단어 `기차`, 허용 첫 글자 `차`.

| 상황 | 입력 | 기대 이벤트 |
|---|---|---|
| 첫 글자가 틀린 보통 명사 | `사과` | `WordRejected(WrongStartChar, word: "사과")` |
| 첫 글자가 틀린 금지 카테고리 단어 | (문서에 적지 않음) | `WordRejected(WrongStartChar, word: null)` |
| 첫 글자가 틀리고 사전에 없는 말 | `사삐삐` | `WordRejected(WrongStartChar, word: null)` |
| 사전에 없는 말 | `차삐삐` | `WordRejected(NotInDictionary, word: null)` — 입력창에는 글자가 남는다 |
| 명사가 아닌 보통 말 | `차갑다` | `WordRejected(NotNoun, word: "차갑다")` |
| 명사가 아닌 금지 카테고리 말 | (문서에 적지 않음) | `WordRejected(NotNoun, word: null)` |
| 한 글자 | `차` | `WordRejected(TooShort, word: null)` |
