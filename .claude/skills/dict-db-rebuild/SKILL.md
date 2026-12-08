---
name: dict-db-rebuild
description: 국립국어원 사전 원본(korean-dict-nikl 미러)을 새로 받았거나, 금지 카테고리 규칙·allowlist·denylist를 고쳐서 앱용 단어 DB(words.sqlite)를 다시 만들어야 할 때 사용한다. 원본 교체 → stage → app → 이전 DB와 차이 확인 → 라이선스 고지 갱신 → 안전 검토 요청까지의 절차.
---

# 사전 DB 다시 만들기 (`/dict-db-rebuild`)

> 규칙의 근거는 `dictionary-pipeline` 스킬과 `docs/dictionary-data.md`, `docs/categories.md`.
> 이 스킬은 **절차**만 다룬다. 실행·코드 수정은 `dictionary-data` 에이전트 범위다.

## 0. 어떤 경우인가

| 바뀐 것 | 할 일 |
|---|---|
| 원본 XML(새로 받음) | 1 → 2 → 3 → 4 → 5 → 6 전부 |
| `core/tools/dict-builder/lists/*.txt`(패턴·allowlist·denylist) | 3 → 4 → 6 (stage 불필요) |
| dict-builder 코드(파서) | 2(`--force`) → 3 → 4 → 6 |

## 1. 원본 교체 (사람이 한다)

1. GitHub `spellcheck-ko/korean-dict-nikl`에서 zip을 받는다(에이전트가 대신 받지 않는다 — 사용자 결정).
2. 기존 `core/data/raw/korean-dict-nikl-master/`를 다른 이름으로 옮겨 두고 새 zip을 같은 경로에 푼다.
   - zip 안의 `update.py` 등 스크립트는 **실행하지 않는다**.
   - 원본과 zip은 커밋하지 않는다(`.gitignore`: `core/data/raw/`, `/*.zip`).
3. 미러 README의 라이선스 문구가 바뀌었는지 확인한다. 바뀌었으면 **멈추고 사용자에게 보고**(추정으로 고치지 않는다).

## 2. 1단계 — 스테이징

```bash
cd core
cargo run --release -p dict-builder -- status    # 어느 사전이 바뀌었는지 확인
cargo run --release -p dict-builder -- stage     # 바뀐 사전만 다시 적재 (파서 수정 시 --force)
```

- 제어 문자 제거 수, 사전별 표제어·뜻 수를 기록해 둔다(이전 값과 ±5% 넘게 다르면 원인 확인).

## 3. 2단계 — 앱 DB (먼저 기본 출력 폴더에)

```bash
cargo run --release -p dict-builder -- app       # → core/data/build/dict/, 리포트 → core/data/build/report/
```

- 처음부터 Unity 폴더로 내보내지 않는다. 검토 후 4단계에서 복사.
- 리포트(`build_report.json`)의 **이전 DB와의 차이**(추가·삭제 단어 수, 카테고리별 수 변화, 시작 단어 후보 수)를 확인한다.
- 같은 입력으로 두 번 돌리면 `manifest.json`의 `db.sha256`이 같아야 한다(결정론).

## 4. 점검 → 번들 반영

1. `cargo test -p dict-builder` 통과.
2. 크기: `words.sqlite` 30MB 이하 권장(APK 100MB 예산, ADR-0015·0017).
3. 안전 수치가 크게 변하면(카테고리별 ±10%) 6단계 검토 전 번들 반영 금지.
4. 통과하면 앱 번들로 내보낸다.
   ```bash
   cargo run --release -p dict-builder -- app --out ../unity/WordChainBattle/Assets/StreamingAssets/dict
   ```
   DB 해시가 바뀌면 앱이 다음 실행 때 persistentDataPath로 다시 복사한다(ffi-contract 스킬 §4).

## 5. 라이선스·출처 갱신

- `THIRD_PARTY_NOTICES.md`의 **받은 날짜**를 고친다. `DATA_LICENSE.txt`와 DB `meta.attribution`은 이 파일을 빌드 때 그대로 넣으므로 3단계를 다시 돌린다.
- `docs/dictionary-data.md`의 통계(§14 실측)를 새 값으로 갱신한다.

## 6. 안전 검토 요청

- `kid-safety-reviewer`에게 리포트 경로와 바뀐 수치를 넘겨 검토를 요청한다(단어 자체는 대화에 늘어놓지 않는다).
- 검토 결과는 `lists/allowlist.txt`·`denylist.txt` 수정 → 3단계부터 다시.

## 7. 끝나고 보고

사용자에게: 원본 기준일, 표제어·허용 단어 수 변화, DB 크기·해시, 안전 검토 결과, 커밋 대상 파일 목록(커밋은 사용자가 요청할 때만).
