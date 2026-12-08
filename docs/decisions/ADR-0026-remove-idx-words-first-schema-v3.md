# ADR-0026: 앱 DB에서 인덱스 `idx_words_first`를 빼고 스키마 버전을 3으로 올린다 (ADR-0022 일부 대체)

- 상태: 승인(Accepted)
- 날짜: 2026-12-04
- 결정자: 사용자 결정 (2026-12-04, 오케스트레이터 전달). 사용자가 승인한 것은 "측정해서 나빠지지 않으면 뺀다"이고,
  `dictionary-data`의 측정이 그 조건을 채웠다(아래 "측정"). 스키마 버전을 올린 것은 `dictionary-data`의 판단이다(`docs/architecture.md` §5.6의 D17이 맡긴 것)
- 관련 요구사항: R6 (오프라인, 앱 용량)
- 관련 ADR: [ADR-0022](ADR-0022-safety-filter-allowlist-and-origin-rule.md)(인덱스에 `pos_flags`를 더한 모양을 "구현된 대로" 승인 — 그 부분을 대체),
  [ADR-0002](ADR-0002-dictionary-storage-sqlite.md)(SQLite), [ADR-0015](ADR-0015-android-abi-min-api-app-size.md)·[ADR-0017](ADR-0017-app-size-target-measured-on-apk.md)(용량 목표),
  [ADR-0025](ADR-0025-no-dead-end-word-on-first-move.md)(첫 글자 목록 조회를 쓰는 제안이 있다)

## 맥락

앱 DB의 `idx_words_first(first_char, usage_flags, categories, pos_flags)`는 "첫 글자별 허용 단어 수"를 세려고 만든 인덱스다.
그 뒤 빌드 때 만드는 요약 표 `first_char_summary`가 그 일을 맡게 됐다(`docs/ffi-contract.md` §13의 8). 인덱스는 쓸 곳이 거의 없어졌는데
크기는 약 13.2MB로 앱 DB의 절반이었다. ADR-0022는 이 인덱스를 구현된 모양대로 승인했으므로, 빼는 것은 그 승인의 일부를 뒤집는다.

## 결정 기준

- 앱 용량(APK 100MB 이하 — ADR-0015·0017)
- 런타임 속도가 나빠지지 않을 것: 단어 조회, 사전 열기, 대결 시작, 등급 단어 조회
- 사전 형식이 바뀐 것을 라이브러리가 알아챌 수 있을 것

## 대안

### A. 인덱스를 뺀다 (채택)
- 장점: 앱 DB가 약 13.2MB 줄어든다. 측정에서 느려진 항목이 없다.
- 단점: 앞으로 "첫 글자 + 비트 조건"으로 `words`를 직접 세는 질의가 생기면 느리다(지금은 요약 표로 센다).

### B. 인덱스를 남긴다
- 장점: 변경이 없다.
- 단점: 쓰이지 않는 13.2MB가 APK에 들어간다.

### C. 인덱스를 빼되 스키마 버전은 2로 둔다
- 장점: 라이브러리의 버전 상수를 고치지 않는다.
- 단점: 형식이 다른 두 DB가 같은 번호를 갖는다. 어느 DB가 기기에 복사돼 있는지 번호로 구분할 수 없다.

## 결정

**A.** `idx_words_first`를 앱 DB에서 뺀다. 스키마 버전(`PRAGMA user_version`, `meta.schema_version`)을 **3**으로 올리고,
`wordchain-dict`는 3만 연다(2는 `dict_schema_mismatch`).

- 첫 글자별 개수는 `first_char_summary`로 센다(그대로). 첫 글자로 시작하는 단어 목록이 필요하면 기본키 범위로 읽는다.
- ABI 버전은 바뀌지 않는다(`1`). 사전 형식 버전은 ABI와 별개다(`docs/ffi-contract.md` §7).
- `WordLookup` trait과 허용 판정 식(`docs/architecture.md` §5.3)은 바뀌지 않는다.

### 측정 (`docs/dictionary-data.md` §14.2·§14.4, 개발 PC, release, 중앙값)

| 항목 | 인덱스 있음(v2) | 없음(v3) |
|---|---|---|
| 앱 DB 크기 | 27.5 MB | **14.3 MB**(14,340,096 B) |
| 사전 열기 | 약 31~35 ms | 약 30~32 ms |
| 단어 조회(파일 캐시가 데워진 상태) | 약 4.0~4.2 µs | 약 3.8~3.9 µs |
| `StartMatch` 전체 | 약 22~23 ms | 약 17.6~20 ms |
| `graded_words` | 약 5.9~6.6 ms | 약 5.6~6.7 ms |
| 첫 글자 목록(기본키 범위, 단어 수 상위 300글자) | 약 1.30~1.34 ms/글자 | 약 1.26~1.33 ms/글자 |

두 DB의 질의 계획이 같았다(기본키, `idx_words_graded`). `StartMatch`는 목표 100ms(`docs/ffi-contract.md` §8.2) 안이다.

> ⚠️ 확인 필요: 위 값은 모두 개발 PC의 것이다. Android 실기기에서는 재지 않았다.

## 결과

- 영향받는 문서: `docs/ffi-contract.md` §8.2(실측), §9.4(스키마 버전 3), `docs/architecture.md` §5.4·§5.6(D11, D17 닫음)·§5.7·§11,
  `docs/decisions/README.md`, ADR-0022의 상태 줄. `docs/dictionary-data.md`는 `dictionary-data`가 이미 고쳤다(v5)
- 영향받는 코드/크레이트: `dict-builder`(인덱스 삭제, `APP_SCHEMA_VERSION` 3), `wordchain-dict`(`SUPPORTED_SCHEMA_VERSION` 3) — `dictionary-data`가 반영했다고 보고했다.
  `wordchain-core`·`wordchain-ffi`·C#은 변경 없음
- 기기에 v2 DB가 복사돼 있으면: manifest의 해시가 달라져 다시 복사된다(`docs/ffi-contract.md` §9.2). 복사 전의 v2 DB를 새 라이브러리가 열면 `dict_schema_mismatch`다
- 추가/수정할 테스트: `user_version`이 2인 DB를 열면 `SchemaMismatch`인지. 요약 표로 센 값과 전체 행을 센 값이 같은지(기존)
- 되돌리기 비용: 낮다. 인덱스를 다시 만들고 스키마 버전을 4로 올린다
