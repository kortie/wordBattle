# ADR-0058: 새 선택 카테고리 `metal`(금속 이름) — 앱 기본값은 "막기 켜짐", 설정에서 끌 수 있다

- 상태: 승인(Accepted) — 2026-12-07 사용자 지시(오케스트레이터 전달). **"금속류를 막는다"는 사용자 지시**이고, 카테고리 id·비트·기본값·끌 수 있게 하는 것은 오케스트레이터 추천안이다. 판정 규칙(어떤 표기에 비트를 붙이는가)은 `dictionary-data`가 정해 `docs/categories.md`에 적는다
- 날짜: 2026-12-07
- 결정자: 사용자 지시(2026-12-07, 오케스트레이터 전달 — 원문은 "맥락"). 세부는 오케스트레이터 추천안, 문서 정합은 architect
- 관련 요구사항: R5, R2, R3
- 관련 ADR: [ADR-0022](ADR-0022-safety-filter-allowlist-and-origin-rule.md)(선택 카테고리는 기본 허용 — **`metal`만 예외**), [ADR-0056](ADR-0056-smaller-ui-settings-screen-forward-dueum-fixed-random-editable-name.md)(설정 화면 — 선택 카테고리가 3종에서 4종으로), [ADR-0057](ADR-0057-dead-end-words-blocked-only-on-first-move.md)(한방단어 — 같은 날의 짝 결정), [ADR-0011](ADR-0011-dictionary-build-pipeline-two-stage.md)(사전 빌드), [ADR-0020](ADR-0020-rejected-word-redisplay-condition.md)·[ADR-0021](ADR-0021-unified-message-for-hidden-reject-reasons.md)(금지 카테고리 단어의 표시)

## 맥락

사용자 원문(2026-12-07): "규칙에 금속류 언급을 막는것 추가하자(예, 마그네슘)"

- 금속 원소 이름에는 `~슘`·`~늄`·`~륨`처럼 뒤로 이을 단어가 거의 없는 끝글자가 많다. 한방단어를 둘째 수부터 낼 수 있게 되면(ADR-0057) 이 이름들이 "외워 둔 한 단어로 끝내기"가 된다.
- 지금의 카테고리는 안전 프리셋 5종(항상 금지)과 선택 3종(`specialized`·`religion`·`military`, 기본 허용)이다(`docs/categories.md` §1).
- 금속 이름은 아이에게 해로운 말이 아니다. 막는 까닭은 **놀이의 균형**이다 — 안전 프리셋에 넣을 것이 아니다.

## 결정 기준

- 사용자 지시와 같은가(기본으로 막혀 있는가)
- 안전 프리셋("끌 수 없음")의 뜻을 흐리지 않는가
- 엔진·계약이 바뀌는 양
- 교사가 과학 수업 등에서 풀 수 있는가

## 대안

### A. 새 **선택** 카테고리 `metal`, 앱 기본값 "막기 켜짐", 설정에서 끌 수 있다 (채택)
- 엔진에는 지금의 `banned_categories` 경로로 간다. 엔진·JSON 모양·ABI 불변. 사전 DB에 비트 하나가 더해진다.
- 장점: 안전 프리셋과 섞이지 않는다. 교사가 끌 수 있다. 판정·거절·시작 단어·AI 풀이 모두 기존 필터(`filter.allows`)로 따라온다.
- 단점: "선택 카테고리는 기본 허용"(ADR-0022)에 예외가 하나 생긴다. 앱과 사전 DB가 함께 바뀌어야 한다.

### B. 안전 프리셋에 넣는다(항상 금지, 끌 수 없음)
- 단점: 해롭지 않은 말을 "안전" 묶음에 넣는다. 엔진이 항상 적용하는 집합이 바뀌어 코어·시험·문서가 바뀐다. 끌 수 없다.

### C. 금지어 목록(`banned_words`)에 금속 이름을 미리 넣어 둔다
- 단점: 목록을 앱 코드가 들고 있어야 한다(사전과 어긋난다). 금지어는 `BannedWord`(5번)로 사전 검색보다 먼저 걸린다. 합금·변이형을 놓친다.

### D. 아무것도 하지 않는다(한방단어 규칙에 맡긴다)
- 사용자 지시에 어긋난다.

## 결정

**A.**

1. **카테고리**: id **`metal`**, 비트 **11**(값 **2048**), 화면 이름 "금속 이름". 분류는 **선택**이다(`CAT_SAFETY_MASK`는 31 그대로).
2. **무엇에 붙는가**: 금속 원소 이름과 합금 이름(예: 마그네슘). 판정 규칙은 `dictionary-data`가 뜻풀이 패턴으로 정하고 `docs/categories.md`에 규칙 ID·적중 수와 함께 적는다. 이 ADR은 규칙 문자열을 정하지 않는다.
3. **앱 기본값**: **막기 켜짐.** 설정 화면 "어른과 함께 정해요"의 "더 막을 종류"에 다른 선택 카테고리와 함께 있고 **끌 수 있다**. 값은 기기에 저장한다(ADR-0056의 다른 스위치와 같다). 저장값이 없으면 켜짐.
4. **계약**: 켜져 있으면 클라이언트가 `banned_categories`에 `"metal"`을 넣는다(AI 대결, BLE 호스트). 유효한 id 목록에 `metal`이 더해진다. **엔진은 `metal`을 스스로 금지하지 않는다** — `banned_categories`가 `[]`이면 금속 이름은 허용이다(CLI·시험의 기본은 지금 그대로). ABI는 바뀌지 않는다(유효한 id는 `docs/categories.md`와 DB의 `meta.flags`가 정한다 — `ffi-contract.md` §4.1).
5. **거절**: 9번 `BannedCategory`. 문구는 숨김 사유 공통 문구("이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요"), 단어는 다시 띄우지 않고(`word: null`) 입력창을 비운다(ADR-0020·0021 그대로). 금속만을 위한 문구는 두지 않는다.
6. **딸려 바뀌는 것**(기존 규칙의 결과 — 새 규칙이 아니다): 막기가 켜진 대결에서 금속 이름은 허용 단어가 아니므로 ① 이을 단어 수·한방단어 판정에서 빠지고 ② 시작 단어로 나오지 않고 ③ AI가 내지 않는다.
7. **사전 DB**: 재빌드가 필요하다(`dict-builder`, `/dict-db-rebuild`). **앱과 DB는 함께 나간다** — `metal`을 모르는 DB에 `"metal"`을 보내면 `invalid_config`다. 사전 스키마 버전을 올릴지는 `dictionary-data`가 정한다(열 구성은 그대로이고 `meta.flags`에 비트가 더해진다).

> ⚠️ 확인 필요(`dictionary-data`): 비트가 붙는 표기 수, 그 가운데 낼 수 있는 명사·기초사전 등급어의 수, **흔한 생활어가 함께 막히는지**(표기 단위 합집합이라 금속 뜻이 하나라도 있는 동형어 표기 전체가 막힌다 — 다른 선택 카테고리처럼 `all` 모드로 둘지 포함), 시작 단어 후보 수의 변화. 재기 전에는 "과차단 없음"이라 적지 않는다.
>
> ⚠️ 확인 필요: 숨김 문구만 보이므로 아이는 왜 `마그네슘`이 안 되는지 알 수 없다. 설정 화면의 안내로 충분한지는 `kid-safety-reviewer` 검토 대상이다.

## 결과

- 영향받는 문서: `docs/categories.md` §1·§3(`dictionary-data` 소유 — 비트 표와 규칙), `docs/dictionary-data.md`(DB 변경 기록), `docs/ffi-contract.md` §4.1의 유효 id 주·§14.2, `docs/architecture.md` §12.12.2 — 반영함(categories·dictionary-data 문서 제외). `CLAUDE.md` §6(문안은 오케스트레이터에게 보고).
- 영향받는 코드: `dict-builder`(`flags.rs`, 규칙 파일), `wordchain-dict`(`meta.flags` 대조), Android 설정 화면·`MatchSetup`·저장값. `wordchain-core`는 바뀌지 않는다.
- 추가/수정할 테스트:
  - `dict-builder`: 픽스처에 금속 이름 → 비트 2048, 안전 비트는 그대로. 금속 뜻이 없는 표기에 붙지 않는다.
  - Kotlin `MatchSetup`: 저장값 없음 → `banned_categories`에 `metal` 포함 / 끄면 빠진다 / 안전 프리셋 5종은 여전히 적지 않는다.
  - `qa-rules`: 아래 예시 표. 금속 막기가 켜진 설정에서 시작 단어·AI의 단어에 금속 이름이 없다.
  - 수용 시험(ADR-0051)은 **앱 기본 설정**(금속 막기 켜짐 + ADR-0057)으로 다시 잰다.
- 상태 표시: ADR-0022에 "보완 → ADR-0058(선택 카테고리 `metal`은 앱 기본값이 금지)", ADR-0056에 "보완 → ADR-0058(선택 카테고리 4종)".
- 되돌리기 비용: 낮다(앱 기본값을 끔으로). 비트는 DB에 남아도 해가 없다.

## 예시

기본 앱 설정(금속 막기 켜짐). `마그네슘`이 사전의 명사이고 `metal` 비트가 붙었다고 본다(픽스처).

| 상황 | 입력 | 기대 이벤트 |
|---|---|---|
| 끝글자 `마`, 금속 막기 **켜짐** | `SubmitWord(P0, "마그네슘")` | `WordRejected(BannedCategory, word: null)` — 턴 유지, 타이머 이어짐. 화면은 숨김 문구, 입력창 비움 |
| 같은 상황, 금속 막기 **끔** (둘째 수) | `SubmitWord(P0, "마그네슘")` | `WordAccepted(P0, 마그네슘, next_chars: [슘])` — 한방단어여도 둘째 수라 수락(ADR-0057) |
| 금속 막기 끔, **첫 수**, `마그네슘`이 한방단어 | `SubmitWord(P0, "마그네슘")` | `WordRejected(DeadEndOnFirstMove, word: "마그네슘")` |
| 금속 막기 켜짐, 첫 글자가 틀림 | `SubmitWord(P0, "마그네슘")` (허용 첫 글자 `[차]`) | `WordRejected(WrongStartChar, word: null)` — 3번이 먼저, 금지 카테고리 표기라 단어는 싣지 않는다(ADR-0020) |
| `banned_categories: ["metal"]`인데 DB에 `metal` 비트 정의가 없음 | `StartMatch` | 오류 `invalid_config`, 상태 불변 |
