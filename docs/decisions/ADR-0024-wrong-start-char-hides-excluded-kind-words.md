# ADR-0024: `WrongStartChar` 거절에서도 이번 대결에서 쓰지 않는 종류의 단어는 다시 보여 주지 않는다 (ADR-0020 보완)

- 상태: 승인(Accepted)
- 날짜: 2026-12-04
- 결정자: 사용자 결정 (2026-12-04, 오케스트레이터 전달). 제안은 `kid-safety-reviewer` 2차 검토 이슈 #7에서 나왔다.
  ABI 번호를 그대로 두는 판단(아래 "ABI 번호")은 오케스트레이터의 위임으로 architect가 정했다
- 관련 요구사항: R5, R6
- 관련 ADR: [ADR-0020](ADR-0020-rejected-word-redisplay-condition.md)(단어를 싣는 조건 — 이 ADR이 조건 하나를 더한다),
  [ADR-0016](ADR-0016-reject-reason-excluded-word-kind.md)(`ExcludedWordKind`는 단어를 싣지 않는다),
  [ADR-0010](ADR-0010-allowed-word-scope.md)(종류 스위치, 고유명사는 지명만),
  [ADR-0022](ADR-0022-safety-filter-allowlist-and-origin-rule.md)(참조어 상속 축소)

## 맥락

ADR-0020은 거절된 단어를 "사전에 있고, 금지어가 아니고, 금지 카테고리에 걸리지 않고, 사유가 `ExcludedWordKind`가 아닌"
표기일 때만 `WordRejected.word`에 싣기로 했다. 네 번째 조건이 **사유**로 적혀 있어 구멍이 남았다.

판정 순서에서 `WrongStartChar`(3번)는 `ExcludedWordKind`(8번)보다 앞이다. 이번 대결에서 끈 종류의 단어(방언·북한어·옛말·
우리말샘 전용)나 지명이 아닌 고유명사(인명 등)를 **첫 글자만 틀리게** 내면 사유가 `WrongStartChar`가 되어 네 번째 조건을
통과하고, 단어가 큰 글씨로 다시 뜬다. `docs/architecture.md` §6.3의 `WrongStartChar` 행에도 종류 검사가 없었다.

`kid-safety-reviewer` 2차 검토(2026-12-04, 이슈 #7, 심각도 중간)가 찾았다. 검토의 판단:

- `CLAUDE.md` §6 위반은 아니다. 금지어와 금지 카테고리는 그대로 걸러지므로 기본 안전 프리셋 5종의 단어가 뜨는 길은 없다.
- ADR-0016의 의도와 어긋난다. 그 ADR이 단어를 싣지 않기로 한 이유("실존 인물의 이름일 수 있다")는 금지 카테고리 검사로
  해소되지 않는다. 교사가 방언·북한어·옛말을 껐다면 그 종류를 화면에서 빼려는 뜻인데, 첫 글자만 틀리면 뜬다.
- 끈 종류 단어의 안전은 거의 참조어 상속에 기대는데, ADR-0022의 상속 축소로 이 방어가 얇아졌다.

핫시트라서 다시 뜨는 단어는 상대 아이에게도 보인다.

## 결정 기준

- 초등학생 안전: ADR-0016·0020이 숨기기로 한 단어가 다른 사유를 거쳐 다시 뜨는 길이 없어야 한다.
- 초등학생 사용성: 첫 글자가 틀렸다는 안내와 허용 첫 글자 목록은 그대로 보여야 한다.
- 판정 순서(ADR-0006, ADR-0016)와 계약의 형을 바꾸지 않는다.
- Rust가 단일 진실 원천: 보여 줄지 말지를 Unity가 판단하지 않는다.
- 구현·테스트 비용, 결정론.

## 대안

### A. `WrongStartChar`의 싣는 조건에 종류 검사를 더한다
- `WrongStartChar`로 거절할 때, 조회한 `info`가 `info.has_noun() && !filter.kind_allowed(&info)`이면 `word: null`.
  이 식은 판정 순서 8번(`ExcludedWordKind`)에 걸리는 조건과 같다.
- 명사 뜻이 없는 보통 말(`has_noun()`이 거짓)은 지금처럼 싣는다. 첫 글자가 맞았다면 `NotNoun`으로 거절되어 단어가 실렸을 말이다.
- 장점: 순서·사유·문구·필드의 형이 그대로다. `WrongStartChar`에서는 이미 사전을 조회하므로 추가 비용이 없다.
  "첫 글자가 맞았다면 숨겨졌을 단어는 첫 글자가 틀려도 숨긴다"로 규칙이 한 문장이 된다.
- 단점: 끈 종류의 단어를 첫 글자가 틀리게 낸 아이는 자기 단어를 큰 글씨로 다시 보지 못한다(입력창에는 남는다).

### B. 아무것도 바꾸지 않는다
- 장점: 구현 변경이 없다.
- 단점: 위 맥락의 구멍이 남는다. ADR-0016과 ADR-0020의 취지가 사유 하나에서 어긋난다.

### C. `WrongStartChar`에서는 단어를 항상 싣지 않는다
- 장점: 가장 단순하다. 조회도 필요 없다.
- 단점: 가장 흔한 거절에서 "어느 단어가 왜"를 보여 줄 수 없다(ADR-0006의 "구체적 안내"가 약해진다).

### D. 판정 순서를 바꿔 종류 검사를 `WrongStartChar` 앞으로 옮긴다
- 장점: "먼저 걸린 사유"만 보면 된다.
- 단점: 승인된 순서를 바꾼다. 아이가 고칠 것(첫 글자)을 알 수 없게 된다. ADR-0020이 대안 B를 버린 이유와 같다.

## 결정

**A.** `WrongStartChar`로 거절할 때 `word`를 싣는 조건은 다음과 같다(ADR-0020의 조건에 4번을 더한 것).

1. 금지어가 아니다.
2. 사전 DB에 있는 표기다(`lookup(w)`가 `Some(info)`).
3. 금지 카테고리에 걸리지 않는다(`!filter.category_banned(&info)`).
4. **명사 뜻이 있다면 이번 대결에서 낼 수 있는 종류다**(`!(info.has_noun() && !filter.kind_allowed(&info))`).

하나라도 아니면 `word: null`이다. 4번에 걸리는 것은 이번 대결에서 끈 종류(방언·북한어·옛말·우리말샘 전용)의 명사와
지명이 아닌 고유명사(인명 등)다. 고유명사는 설정과 무관하게 늘 걸린다.

다른 사유의 조건은 ADR-0020 그대로다. `NotNoun`은 `has_noun()`이 거짓일 때만 나오므로 4번이 필요 없다.
`AlreadyUsed`·`DeadEndWord`의 단어는 8번을 이미 통과했거나 수락됐던 말이다.

입력창과 문구는 바뀌지 않는다. 사유가 `WrongStartChar`이므로 문구는 "첫 글자가 달라요…"이고 입력창의 글자는 남는다
(`docs/game-rules.md` §9). 입력창을 비우는 것은 사유가 `BannedWord`·`ExcludedWordKind`·`BannedCategory`일 때뿐이다.

### ABI 번호 — `1`을 유지한다

`docs/ffi-contract.md` §7의 표는 "같은 명령에 대한 이벤트의 뜻 변경"을 +1로 적는다. 이 변경은 글자 그대로는 그 행에 든다.
그래도 올리지 않는다. 이유:

- **전달 형식이 바뀌지 않는다.** 필드·형·enum 값·이벤트 순서·사유가 모두 같다. `wrong_start_char`의 `word`는 ADR-0020부터
  `null`일 수 있었고, 이번에는 `null`이 되는 경우가 늘 뿐이다. C# 브리지와 화면 코드는 고칠 것이 없다.
- **버전 번호가 막으려는 사고가 생길 수 없다.** 번호는 한 APK 안에서 네이티브 라이브러리와 C#이 어긋난 것을 잡는 장치다(§7).
  아직 APK를 한 번도 빌드·배포하지 않았고, `.so`는 저장소에 없으며 스크립트로 다시 만든다(ADR-0023).
- 올리면 Rust 상수, C# 상수, "ABI 1"이라고 적은 문서 여러 곳을 함께 고쳐야 하는데 얻는 것이 없다.

남는 위험: 옛 `.so`가 `Plugins/`에 남은 채 실행하면 버전 검사에 걸리지 않고 옛 동작(단어 표시)이 나온다.
`wordchain-core`의 "단어 비표시" 테스트와, 소스를 받은 뒤 `build-native.sh`를 다시 돌리는 절차(ADR-0023)로 막는다.

이 판단은 "첫 배포 전"이라는 조건에 기댄다. 첫 APK를 기기에 배포한 뒤에 같은 종류의 변경이 생기면 §7의 표대로 +1 한다.

## 결과

- 영향받는 문서: `docs/ffi-contract.md` §5.3(조건 4와 예시), §7(예외 기록), §11(테스트 행), `docs/architecture.md` §6.3·§9.4·§10,
  `docs/game-rules.md` §9·표 B·표 H, `docs/decisions/README.md`. ADR-0020의 상태 줄에 "보완 → ADR-0024"를 표시한다.
- 영향받는 코드/크레이트: `wordchain-core`(`WrongStartChar` 거절 이벤트를 만들 때의 조건 한 줄). `wordchain-ffi`·C# 브리지·Unity 화면은 변경 없음.
- 추가/수정할 테스트(`rust-core`, `qa-rules`): 아래 예시 표의 행. 종류 스위치 네 개 각각과 인명 전용 표기에 대해
  `WrongStartChar`의 `word`가 `None`인지, 스위치가 켜져 있으면 `Some`인지, 명사가 아닌 말은 `Some`인지.
- 되돌리기 비용: 낮다(조건 한 줄).

## 예시

공통: 직전 단어 `기차`, 허용 첫 글자 `[차]`. `정구지`는 방언으로만, `제갈량`은 인명으로만 실린 표기라고 가정한다
(`docs/game-rules.md` 표 H와 같은 가정 — 픽스처로 확인).

| 상황 | 입력 | 기대 이벤트 |
|---|---|---|
| 방언 OFF, 첫 글자가 틀린 방언 전용 명사 | `정구지` | `WordRejected(WrongStartChar, word: null)` |
| 방언 ON(기본), 같은 단어 | `정구지` | `WordRejected(WrongStartChar, word: "정구지")` |
| 설정과 무관, 첫 글자가 틀린 인명 전용 표기 | `제갈량` | `WordRejected(WrongStartChar, word: null)` |
| 첫 글자가 틀린 지명 | `제주도` | `WordRejected(WrongStartChar, word: "제주도")` |
| 첫 글자가 틀린, 명사가 아닌 보통 말 | `뜨겁다` | `WordRejected(WrongStartChar, word: "뜨겁다")` |
| 첫 글자가 틀린 보통 명사 | `사과` | `WordRejected(WrongStartChar, word: "사과")` |
| 방언 OFF, 일반어 뜻과 방언 뜻이 함께 있는 표기, 첫 글자 틀림 | (픽스처) | `WordRejected(WrongStartChar, word: 표기)` — `kind_allowed`가 참 |
