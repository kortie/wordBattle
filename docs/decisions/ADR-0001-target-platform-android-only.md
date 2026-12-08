# ADR-0001: 대상 플랫폼은 Android 전용

- 상태: 승인(Accepted) — 미결정 항목(최소 API, 32비트 지원, 용량 목표)은 **[ADR-0015](ADR-0015-android-abi-min-api-app-size.md)에서 확정됨**(2026-12-04). 보완(2026-12-07) → [ADR-0041](ADR-0041-client-pivot-unity-to-native-android.md) (클라이언트는 네이티브 Android), [ADR-0053](ADR-0053-min-sdk-31-for-ble-proximity.md) (최소 API 26 유지, BLE 대결은 API 31 이상에서만 보임), [ADR-0054](ADR-0054-ble-permissions-offline-policy-and-kid-safety.md) (오프라인 = 인터넷 없음, 블루투스 세 권한). 아래 본문은 2026-12-03 기록 그대로다
- 날짜: 2026-12-03
- 결정자: 사용자 결정 (2026-12-03, 오케스트레이터 전달. `CLAUDE.md` §8·§9, `adr-writer` 스킬 §5에 반영됨)
- 관련 요구사항: R6 (교실 태블릿, 오프라인)
- 관련 ADR: [ADR-0002](ADR-0002-dictionary-storage-sqlite.md)(사전 번들 방식), [ADR-0007](ADR-0007-dependencies.md)(`cargo-ndk`)

## 맥락

Rust 코어를 네이티브 라이브러리로 빌드해 Unity에 넣어야 하므로, 지원 플랫폼 수가 곧 빌드 대상(Rust target)·
플러그인 폴더·테스트 기기 수를 결정한다. 처음 초안의 MVP는 "Windows 빌드"였으나, 실제 사용 환경은
교실 태블릿이다. 계약 단계(②) 전에 플랫폼을 정해야 `scripts/build-native.sh`와 `Plugins/` 구조,
사전 파일을 여는 방식(ADR-0002)이 정해진다.

## 결정 기준

- 초등학생 사용 환경(교실 태블릿, 터치 키보드)
- 구현·테스트 비용(빌드 대상 수, 플랫폼별 입력·파일 경로 차이)
- 오프라인·용량

## 대안

### A. Android 전용 (채택)
- 기기용 `aarch64-linux-android`(arm64-v8a)만 필수로 빌드한다. 개발자가 Unity 에디터 Play 모드로
  확인할 수 있도록 개발 PC 호스트용 라이브러리만 추가로 만든다(앱 빌드에는 포함되지 않음).
- 장점: 빌드 대상 1개 + 개발용 1개. 터치 키보드·파일 경로·화면 비율을 한 플랫폼 기준으로만 검증하면 된다.
- 단점: PC(Windows)·iPad만 있는 교실에서는 쓸 수 없다. Android의 `StreamingAssets`는 APK 내부라
  사전 파일을 바로 열 수 없어 복사 절차가 필요하다(ADR-0002).

### B. Windows 먼저, 이후 모바일 (초안의 MVP)
- 장점: 개발 PC에서 바로 실행·디버깅. 사전 파일을 그대로 열 수 있다.
- 단점: 실제 사용 환경(태블릿 터치 입력)을 늦게 검증하게 된다. 나중에 Android를 추가하면 빌드·입력·경로 작업을 다시 한다.

### C. 처음부터 다중 플랫폼 (Windows/macOS/Android/iOS)
- 장점: 어느 교실에서나 사용 가능.
- 단점: Rust target 4종 이상, iOS 정적 링크·서명 등 플랫폼별 작업. MVP 범위를 크게 넘는다.

## 결정

**A. Android 전용.**

- 필수 ABI: **arm64-v8a** (`aarch64-linux-android`).
- 추가 빌드: **에디터 Play 모드용 호스트 빌드 1종만** (개발 PC 아키텍처, `Plugins/Editor/` 아래, Editor 전용 플러그인).
- Windows / macOS / iOS **플레이어 빌드는 만들지 않는다.**
- `wordchain-cli`와 `cargo test`는 개발 PC(호스트)에서 계속 동작해야 한다(플랫폼 결정과 무관한 개발 도구).
- MVP 항목의 "Windows 빌드"는 "Android 빌드(태블릿)"로 바뀐다(`CLAUDE.md` §9에 이미 반영).

### 이 ADR이 결정하지 않는 것 (미결정 — 별도 ADR 필요)

- 최소 Android API 레벨
- 32비트(armeabi-v7a) 지원 여부 — 교실 태블릿 기종 확인 후 결정
- 앱 용량 목표(APK 크기 + 첫 실행 시 복사되는 사전 DB 크기)
- 네이티브 산출물(`.so`)을 git에 커밋할지 여부

> ⚠️ 확인 필요: 앱 장터 배포 시 요구되는 ABI·대상 API 레벨 조건은 배포 경로(장터/사내 배포/직접 설치)가
> 정해진 뒤 공식 문서에서 확인한다. 이 ADR의 근거로 쓰지 않았다.

## 결과

- 영향받는 문서
  - `docs/architecture.md`: 플랫폼 절, 빌드 대상 표, UX 기준(태블릿 화면·터치 키보드 전제)
  - `docs/ffi-contract.md`: 빌드 표(arm64-v8a, Editor 호스트), 사전 경로 전달 방식
  - `CLAUDE.md` §2.2·§4·§9: 이미 Android 기준으로 갱신돼 있음
- 영향받는 코드/크레이트
  - `scripts/build-native.sh [android|editor]` (ffi-bridge)
  - `unity/WordChainBattle/Assets/Plugins/{Android/libs/arm64-v8a, Editor/<호스트>}` (산출물만)
  - `wordchain-ffi`: `crate-type = ["cdylib", "staticlib"]` 중 Android는 `cdylib`만 사용
  - Unity 플레이어 설정: IL2CPP, ARM64 (unity-client / ffi-bridge)
- 추가/수정할 테스트
  - 호스트: `cargo test --workspace`, Unity EditMode 테스트(에디터용 라이브러리 로딩 포함)
  - 기기: 실제 Android 태블릿에서 엔진 생성 → 대결 1판 스모크 테스트(수동 체크리스트로 시작)
- 되돌리기 비용: 낮음~중간. 코어는 플랫폼 중립이므로 플랫폼 추가는 빌드 대상·플러그인 폴더·
  사전 경로 처리 추가로 끝난다. 추가 시 새 ADR을 쓴다.
