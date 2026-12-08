---
name: dictionary-pipeline
description: 국립국어원 사전 3종(표준국어대사전·우리말샘·한국어기초사전) XML을 통합 DB로 만드는 파이프라인 규칙. 라이선스·출처 표시, 표제어 정제(기호 제거·품사·방언 플래그), 금지 카테고리 매핑, dict-builder 실행, 사전 3종 통합 SQLite DB(스테이징·앱용 2단계) 빌드·번들과 wordchain-dict 검색 API를 다룰 때 사용한다.
---

# 사전 데이터 파이프라인

```
core/data/raw/korean-dict-nikl-master/{stdict,opendict,krdict}/*.xml   ← 원본 (사람이 받아 둠, 커밋 금지)
   │  dict-builder stage   (원본 파일 해시가 바뀐 사전만 다시 적재, 전체 약 5분)
   ▼
core/data/staging/staging.db   ← 세 사전 전체 필드 통합 (약 0.5GB, 커밋 금지)
   │  dict-builder app     (규칙·금지 목록이 바뀔 때마다, 약 13초)
   ▼
unity/.../StreamingAssets/dict/words.sqlite + manifest.json + DATA_LICENSE.txt   ← APK에 번들 (약 22MB)
   │  (첫 실행 시 앱이 persistentDataPath로 복사 — ffi-contract 스킬 §4)
   ▼
wordchain-dict (rusqlite 읽기 전용, mmap·캐시 확대, 네트워크 없음)
```

> **확정 스키마·병합 규칙·통계는 `docs/dictionary-data.md`(§7 성능, §9 스키마, §10 갱신 감지)가 기준이다.**
> 원본을 새로 받았을 때의 절차는 `dict-db-rebuild` 스킬을 따른다.

## 0. 사용자 결정 요약 (2026-12-04)

- 사전 3종(표준국어대사전·우리말샘·한국어기초사전)을 **하나의 DB로 통합**. 단어별 출처 비트(표준 1 / 우리말샘 2 / 기초 4).
- 기본 허용: 세 사전의 명사 전부(우리말샘 전용 일반어, 방언·북한어·옛말 포함) — 각각 대결 전 설정으로 끌 수 있음.
- 고유명사는 **지명만** 허용. 비명사도 DB에 넣어 `NotNoun` 안내.
- 예문·뜻풀이·미디어는 앱 DB에 넣지 않는다(용량, 예문 저작권). 뜻풀이는 스테이징에만(카테고리 판정용).
- 허용 범위가 넓으므로 **안전 카테고리 판정이 핵심**: 방언 등 "‘X’의 방언" 항목은 참조어 X의 안전 카테고리를 물려받는다.
- 기초사전 일부 XML에 XML 비허용 제어 문자가 있다 → 파싱 전에 제거(제거한 위치를 리포트에 기록).

## 1. 출처·라이선스

- 세 사전 모두 CC BY-SA 2.0 KR (확인 근거: `docs/dictionary-data.md`). 받은 곳은 GitHub 미러 `spellcheck-ko/korean-dict-nikl`.
- 고지 문구는 루트 `THIRD_PARTY_NOTICES.md`가 기준. 앱 크레딧·`DATA_LICENSE.txt`·DB `meta` 테이블은 이 문서와 같은 내용을 쓴다.
- 의무: 출처 표시, 라이선스 URI 포함, 가공 DB도 동일 라이선스, DB 암호화 금지. 예문·미디어 파일은 재배포 불가 → 넣지 않는다.

## 2. 비밀·원본 관리

- `.gitignore`에 반드시: `core/data/raw/`, `**/.env`
- API 키는 환경변수/`.env`에서만 읽고 로그·에러 메시지에 출력하지 않는다.
- 빌드 산출물에는 `manifest.json`(원본 버전/날짜, 빌드 날짜, 표제어 수, 인덱스 형식 버전, 해시)을 같이 둔다.

## 3. 정제 규칙

> 필드 이름은 실제 원본을 열어 확인한 뒤 `docs/dictionary-data.md`의 **필드 매핑 표**에 기록한다. 아래는 확인할 항목 목록이다.

| 확인 항목 | 처리 |
|---|---|
| 표제어 표기 기호(붙임표 `-`, 띄어쓰기 표시 `^`, 동형어 번호 등) | 제거 후 `wordchain-hangul`로 NFC 정규화. 원래 표기는 메타로 보존 |
| 품사 | **명사**(일반·고유 여부는 ADR)만 채택 → 그 외는 제외하되 `NotNoun` 판정을 위해 "명사 아님" 집합을 별도로 둘지 ADR 결정 |
| 구 단위(띄어 쓴 구, 관용구) | 제외 |
| 길이 | 정규화 후 2음절 이상, 전부 완성형 한글 |
| 방언 / 북한어 / 옛말 | **제외하지 말고 플래그로 보존** — 런타임 옵션(`RuleOptions`)으로 필터 |
| 동형어(같은 표기, 다른 뜻) | 표기 하나로 병합. 카테고리·플래그는 합집합, 단 "모든 뜻이 방언일 때만 방언" 등 병합 규칙을 문서화 |
| 전문 분야 | 카테고리 매핑 입력값으로 보존 |

## 4. 카테고리 매핑 (`docs/categories.md`)

`CategoryId`는 세 가지 근거를 합쳐 부여한다:

1. **사전 전문 분야** → 카테고리 (예: 특정 분야 전체를 "어려운 전문어"로 묶기)
2. **뜻풀이 패턴** → 안전 카테고리 (예: "속되게 이르는 말", "낮잡아 이르는 말", "욕으로 이르는 말" 등 — 실제 문구는 데이터에서 빈도 조사 후 확정)
3. **수작업 목록** `core/tools/dict-builder/lists/{category}.txt` — 패턴으로 못 잡는 단어 추가 / 오분류 제외(allowlist)

- **기본 안전 프리셋 5종**(비속어·욕설, 성적 표현, 폭력·범죄, 혐오·차별, 약물·음주·흡연)은 recall 우선.
  애매하면 포함하고, 포함 근거(규칙 ID)를 단어별로 기록해 kid-safety-reviewer가 검토할 수 있게 한다.
- 수작업 목록 파일 자체에 부적절 단어가 들어가므로, 앱 번들에는 **목록 원본이 아니라 단어별 비트 플래그만** 들어가게 한다.
- 카테고리별 단어 수와 샘플(무작위 20개)을 빌드 리포트로 출력한다.

## 5. 저장 형식: SQLite 2단계 (ADR-0002 + 2026-12-04 결정)

- 스테이징 DB: 원본 파일 / 표제어 / 뜻 테이블. 원본 파일별 크기·SHA-256·파서 규칙 버전을 기록해 바뀐 사전만 다시 적재.
- 앱용 DB: 표기(NFC)를 키로 한 단어 테이블 1개 + `meta`. 품사·어휘 구분·출처·카테고리·난이도는 정수 비트.
  덮개 인덱스 `(first_char, usage_flags, categories)`. 첫/끝 글자는 계산 열로 두어 용량 절감.
- 빌드 결과는 같은 입력이면 **바이트 단위로 같아야** 한다(정렬된 삽입, 고정 `meta` 값 외 타임스탬프는 manifest에만).
- 크레이트: `quick-xml`(스트리밍 파싱), `sha2`(원본 해시), `rusqlite`(`bundled`), `clap`, `serde_json`, `thiserror`.

## 6. `wordchain-dict` API 요구사항 (core의 사전 trait을 구현)

- `lookup(word) -> Option<WordMeta>` — 품사, 카테고리 비트, 방언/북한어/옛말 플래그
- `count_starting_with(ch, filter) -> usize` — 한방단어 판정
- `words_starting_with(ch, filter) -> impl Iterator` — AI 상대, 시작 단어 후보
- `start_word_candidates(difficulty)` — 라운드 시작 단어 풀(난이도 기준은 ADR; 안전 프리셋 무조건 적용, 한방단어 제외)
- 파일 I/O는 이 크레이트에서만. core에는 trait 구현체만 주입한다.

## 7. 명령어 (구현 확정, 2026-12-04)

```bash
cd core
cargo run --release -p dict-builder -- status            # 원본 ↔ 스테이징 해시 비교만 (적재 안 함)
cargo run --release -p dict-builder -- stage [--force]   # 바뀐 사전만 다시 적재 (처음 약 40초, 변경 없으면 약 1초)
cargo run --release -p dict-builder -- app [--out DIR]   # 앱 DB + manifest + DATA_LICENSE + 리포트 (약 40초)
cargo run --release -p dict-builder -- all [--force] [--out DIR]   # stage + app
cargo test -p dict-builder                               # 가상 픽스처만 사용
```

- 기본 경로: `--raw core/data/raw/korean-dict-nikl-master`, `--staging core/data/staging/staging.db`,
  `--out core/data/build/dict`, `--lists core/tools/dict-builder/lists`, `--report core/data/build/report/build_report.json`
- 앱 번들로 내보낼 때만 `--out ../unity/WordChainBattle/Assets/StreamingAssets/dict`.
- 원본이 스테이징과 다르면 `app`은 멈춘다(`--allow-stale`로 무시 — 평소엔 쓰지 않는다).
- 규칙·목록 파일: `lists/{definition_patterns,domain_rules,reference_rules,allowlist,denylist}.txt`. 이 파일들만 바뀌면 `app`만 다시 돌린다.
- `build_report.json`에는 검토용 단어 표본이 들어 있다 → 커밋·번들 금지(`core/data/build/`는 .gitignore).
- 원본을 새로 받았을 때의 전체 절차는 `dict-db-rebuild` 스킬.
