---
name: adr-writer
description: 설계 결정을 ADR(Architecture Decision Record)로 기록하거나 기존 결정을 바꿀 때 사용한다. 요구사항 R1~R6 변경, 규칙 기본값 확정(공격 성공 정의, 재입력 허용 등), 새 의존성(crate·Unity 패키지) 도입, FFI 계약의 파괴적 변경, CLAUDE.md §8 미결정 사항 정리에 적용한다.
---

# ADR 작성 가이드

## 1. 파일 규칙

- 위치: `docs/decisions/ADR-NNNN-kebab-case-title.md` (NNNN = 4자리, 기존 최대 번호 + 1)
- 번호 확인: `ls docs/decisions/ | sort | tail -1`
- 한 ADR = 한 결정. 관련 결정이 여러 개면 나눠 쓰고 서로 링크한다.
- `docs/decisions/README.md`에 목록(번호, 제목, 상태)을 유지한다.

## 2. 상태 흐름

`제안(Proposed)` → `승인(Accepted)` | `반려(Rejected)`
`승인` → `대체됨(Superseded by ADR-XXXX)`

- 에이전트는 **항상 `제안`으로 작성**한다. `승인`으로 바꾸는 것은 사용자가 승인했다고 오케스트레이터가 알려준 뒤에만.
- 승인된 ADR의 본문은 고치지 않는다. 결정을 바꾸려면 새 ADR을 쓰고 기존 ADR 상태를 `대체됨`으로 바꾼다.

## 3. 템플릿

[template.md](template.md)를 복사해 쓴다.

## 4. 좋은 ADR의 기준

- **맥락**에 왜 지금 결정해야 하는지, 어떤 요구사항(R1~R6)과 관련되는지 적는다.
- **대안**은 최소 2개, 각각 장단점. "아무것도 안 함"도 대안이 될 수 있다.
- 평가 기준은 이 프로젝트 기준으로: 초등학생 사용성 / 공정성(선공 유리 등) / 오프라인·용량 / 구현·테스트 비용 / 결정론.
- **결과**에 이 결정으로 바뀌는 문서·크레이트·테스트를 나열한다(후속 작업 목록).
- 규칙 관련 결정이면 `docs/game-rules.md`에 들어갈 **예시 표**(입력 → 기대 이벤트)를 함께 쓴다.
- 확인되지 않은 사실(라이선스, 플랫폼 제약)은 `⚠️ 확인 필요`로 표시하고 결정 근거로 쓰지 않는다.

## 5. 현재 정리 대상

### 사용자가 결정함 → ADR로 기록만 하면 됨 (2026-12-03)

| 후보 ADR | 결정 내용 |
|---|---|
| 대상 플랫폼 | **Android 전용** (Windows/macOS/iOS 빌드 없음). MVP의 "Windows 빌드"를 Android로 교체 |
| 사전 저장 형식 | **SQLite**. dict-builder가 빌드할 때 외부에서 내려받아 DB로 만들고 앱에 번들 |
| 두음법칙 | 정방향(력→역)·역방향(역→력/녁)을 **각각 켜고 끄는 대결 전 설정**으로. 다음 단어의 **첫 음절에만** 적용 |
| 의존성 | 추천안 채택 (아래 목록) |
| 두음법칙 기본값 | 정방향 ON / 역방향 OFF |
| 오답 처리 | 재입력 허용. 제한시간 기본 20초, 재입력 시 타이머 리셋 없이 이어서 흐름 |
| 한방단어 | 기본 허용, 설정으로 금지 가능(금지 시 대결 시작 시점 기준 판정, 이미 쓴 단어 미제외) |
| 거절 사유 | `InvalidInput` 추가. 순서 InvalidInput → TooShort → WrongStartChar → AlreadyUsed → BannedWord → NotInDictionary → NotNoun → BannedCategory → DeadEndWord (이후 ExcludedWordKind·DeadEndOnFirstMove 추가 — ADR-0016·0025). 사유별 구체적 안내(금지 카테고리 단어는 다시 표시하지 않음) |

추천 의존성 묶음:
- Rust 공통: `serde` + `serde_json`(FFI JSON), `thiserror`(에러 타입)
- `wordchain-hangul`: `unicode-normalization`(NFC)
- `wordchain-core`: `rand_core` + `rand_chacha`(seed로 재현 가능한 난수)
- `wordchain-dict`: `rusqlite`(`bundled`)
- `wordchain-cli`, `dict-builder`: `clap`(명령줄 옵션)
- `dict-builder`: `quick-xml`(XML 스트리밍), `sha2`(원본 해시) — 2026-12-04 확정. `ureq`·`calamine`은 불필요(원본은 사람이 받아 둠)
- 개발 도구: `cargo-ndk`(Android 빌드)
- Unity: `com.unity.nuget.newtonsoft-json`(Unity 공식 패키지, 다형 이벤트 JSON 파싱)

### 기록 완료

결정 기록은 `docs/decisions/README.md`가 기준이다(2026-12-04 기준 ADR-0027까지). 새 ADR 번호는 그 목록의 다음 번호.

### 아직 결정 필요 (2026-12-04 기준)

| 후보 ADR | 주제 |
|---|---|
| 대전 형태 | 팀전, 핫시트 vs 기기 2대 (MVP: 핫시트 1:1) |
| AI 상대 | 난이도별 단어 선택 전략 |
