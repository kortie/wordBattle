# ADR-0007: 초기 의존성 묶음 채택

- 상태: 승인(Accepted) — 보완 → [ADR-0064](ADR-0064-experience-points-and-levels.md)(새 크레이트 `wordchain-progress`, 외부 의존성 없음, 2026-12-09). 이전 메모: — **일부 대체됨 → [ADR-0012](ADR-0012-dict-builder-dependencies-quick-xml-sha2.md)** (다운로드 클라이언트 `ureq`는 도입하지 않음, 원본 파서는 `quick-xml`로 확정, `sha2` 추가). **일부 대체됨(2026-12-07) → [ADR-0042](ADR-0042-ui-toolkit-jetpack-compose-and-android-dependencies.md)** (Unity 패키지 부분 → Android 의존성). 보완 → [ADR-0043](ADR-0043-kotlin-rust-boundary-jni-crate-abi-2-unchanged.md) (`jni`), [ADR-0050](ADR-0050-ai-opponent-wordchain-ai-crate-and-contract.md) (`rand_core`·`rand_chacha`를 `wordchain-ai`에서도 씀), [ADR-0055](ADR-0055-dependency-ble-proximity-library-vendored-aar-no-qr.md) (BLE 라이브러리)
- 날짜: 2026-12-03
- 결정자: 사용자 결정 (2026-12-03, 오케스트레이터 전달. `CLAUDE.md` §8, `adr-writer` 스킬 §5의 추천 의존성 목록 채택)
- 관련 요구사항: R6 (오프라인), 불변식(결정론적 코어, 설계에 없는 의존성 금지)
- 관련 ADR: [ADR-0001](ADR-0001-target-platform-android-only.md)(`cargo-ndk`), [ADR-0002](ADR-0002-dictionary-storage-sqlite.md)(`rusqlite`, 다운로드 클라이언트)

## 맥락

"설계에 없는 의존성은 ADR 없이 도입하지 않는다"가 프로젝트 규칙이다. 계약 단계(②)에서 시그니처
스텁을 만들려면 최소한 직렬화·에러 타입·난수·사전 접근에 쓸 크레이트가 정해져 있어야 한다.
어떤 크레이트가 **어느 크레이트에만** 들어가는지도 함께 정해야 코어의 불변식(시계·난수·파일 I/O 없음,
런타임 네트워크 없음)이 의존성 수준에서 지켜진다.

## 결정 기준

- 불변식 보존(코어 결정론, 런타임 네트워크 없음)
- Android(NDK) 빌드 가능 여부, 앱 용량
- 구현·테스트 비용, 생태계 표준성

## 대안 (묶음별)

| 용도 | 채택 | 검토한 대안 | 채택 이유 / 대안의 단점 |
|---|---|---|---|
| FFI 메시지 직렬화 | `serde` + `serde_json` | 직접 만든 이진 형식, 다른 직렬화 형식 | JSON은 사람이 읽을 수 있어 계약 문서의 예시를 그대로 테스트로 쓸 수 있다. 이진 형식은 디버깅·C# 쪽 구현 비용이 크다 |
| 에러 타입 | `thiserror` | 손으로 `Error` 구현 | 라이브러리 크레이트의 `unwrap`/`panic` 금지 규칙을 적은 코드로 지킨다 |
| NFC 정규화 | `unicode-normalization` | 한글 자모 결합만 직접 구현 | 자모 분리(NFD) 입력 처리를 직접 구현하면 빠뜨리는 경우가 생기기 쉽다 |
| seed 기반 난수 | `rand_core` + `rand_chacha` | 직접 만든 간단한 생성기, `rand` 전체 | 알고리즘이 고정된 생성기라 같은 seed에서 같은 수열을 기대할 수 있다. `rand` 전체는 OS 난수원 등 코어에 불필요한 기능을 끌어온다 |
| 사전 DB 읽기 | `rusqlite`(`bundled`) | 기기에 있는 SQLite에 링크 | `bundled`는 SQLite 소스를 함께 컴파일하므로 기기 환경에 의존하지 않는다(ADR-0002) |
| 명령줄 옵션 | `clap` | 직접 파싱 | `wordchain-cli`, `dict-builder`의 옵션(`--seed`, `--input`, `--output`)을 표준 방식으로 처리 |
| 원본 내려받기 | `ureq`(권장) | 비동기 HTTP 클라이언트 | 빌드 도구는 동기 호출이면 충분하다. 비동기 런타임 의존성을 피한다 |
| Android 빌드 | `cargo-ndk`(개발 도구) | NDK 툴체인을 직접 설정 | 링커·C 컴파일러 설정을 자동화(`rusqlite bundled`의 C 컴파일 포함) |
| C# JSON 파싱 | `com.unity.nuget.newtonsoft-json` | Unity 내장 `JsonUtility` | 내장 파서는 `type` 태그로 구분되는 다형 이벤트를 다루기 어렵다 |

## 결정

`adr-writer` 스킬 §5의 추천 의존성 묶음을 채택한다. **크레이트별 허용 범위**는 아래 표와 같다.

| 의존성 | 사용 가능한 곳 | 사용 금지 |
|---|---|---|
| `serde`, `serde_json` | Rust 공통(FFI JSON) | — |
| `thiserror` | Rust 공통 | — |
| `unicode-normalization` | `wordchain-hangul` | 다른 크레이트에서 직접 사용 금지(한글 처리는 `wordchain-hangul`을 통해서만) |
| `rand_core`, `rand_chacha` | `wordchain-core` | OS 난수·시각으로 seed를 만드는 기능 사용 금지(seed는 `MatchConfig.seed`로만 주입) |
| `rusqlite`(`bundled`) | `wordchain-dict` (`dict-builder`가 DB를 만들 때 같은 크레이트를 직접 쓸지 `wordchain-dict`를 거칠지는 `dictionary-data` 설계에서 정한다 — 새 의존성이 아니므로 이 ADR 범위로 본다) | `wordchain-core`, `wordchain-hangul` |
| `clap` | `wordchain-cli`, `dict-builder` | 라이브러리 크레이트 |
| 다운로드 클라이언트(`ureq` 권장) | `dict-builder` **만** | 앱에 들어가는 모든 크레이트(`wordchain-{core,hangul,dict,ffi}`) |
| 원본 파서 | `dict-builder` 만 | — |
| `cargo-ndk` | 개발·빌드 환경(`scripts/build-native.sh`) | — |
| `com.unity.nuget.newtonsoft-json` | Unity `Scripts/Bridge` | — |

### 확정을 미룬 것

- **`dict-builder`의 원본 파서 크레이트**: 원본 형식을 확인한 뒤 확정한다.
  `docs/dictionary-data.md` §1.2에 따르면 공식 전체 데이터는 엑셀 파일이므로 엑셀 파서(`calamine` 등)가 후보이고,
  오픈 API(XML/JSON)를 쓰게 되면 `quick-xml` 등이 후보다. 실제 파일 형식(확장자·열 구성)은 아직 확인되지 않았다.
  확정 시 이 ADR을 보완하는 새 ADR을 쓴다.
- 다운로드 클라이언트는 `ureq`를 **권장**으로 채택한 상태다. 다만 원본 획득 방식이 미결정이고(ADR-0002),
  "사람이 파일을 받아 `core/data/raw/`에 두는 방식"으로 정해지면 다운로드 클라이언트 자체가 필요 없다.
  그 경우 도입하지 않는다(획득 방식 ADR에서 정리).
- 버전은 이 ADR에서 고정하지 않는다. 도입 시점의 안정 버전을 `Cargo.lock`으로 고정하고, 주 버전 변경은 PR 설명에 적는다.

> ⚠️ 확인 필요: 각 크레이트·패키지의 라이선스와 앱 크레딧 표기 의무는 도입 시점에 실제 메타데이터로 확인해
> `docs/architecture.md`의 의존성 절에 기록한다. 이 ADR은 라이선스를 근거로 쓰지 않았다.

- 속성 기반 테스트 도구(`proptest` 등)와 그 밖의 테스트용 의존성은 이 묶음에 없다. 필요하면 별도 ADR.

## 결과

- 영향받는 문서
  - `docs/architecture.md`: 크레이트 경계와 의존성 표(위 "사용 가능한 곳" 표를 옮김)
  - `docs/ffi-contract.md`: JSON 태그 방식(`serde`), C# 파서
- 영향받는 코드/크레이트
  - `core/Cargo.toml`(workspace 의존성), 각 크레이트의 `Cargo.toml`
  - `unity/WordChainBattle/Packages/manifest.json`(Newtonsoft 패키지)
  - `scripts/build-native.sh`(`cargo-ndk` 사용)
- 추가/수정할 테스트
  - 결정론: 같은 seed → 같은 시작 단어·이벤트 로그(qa-rules)
  - 의존성 경계 확인: `wordchain-ffi`의 의존성 트리에 다운로드 클라이언트가 없고,
    `wordchain-core`의 의존성 트리에 `rusqlite`가 없는지(`cargo tree`로 확인하는 검사를 제안)
  - `docs/ffi-contract.md`의 JSON 예시를 Rust·C# 양쪽 테스트가 그대로 파싱/생성하는지
- 되돌리기 비용: 항목별로 낮음~중간. `serde_json`·Newtonsoft는 FFI 계약 전반에 걸쳐 있어 교체 비용이 가장 크다.
