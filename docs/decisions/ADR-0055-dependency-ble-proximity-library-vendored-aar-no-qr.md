# ADR-0055: 새 의존성 — BLE Proximity 0.1.0(사용자의 라이브러리)과 그에 딸린 것. 라이브러리 파일은 체크섬과 함께 저장소에 넣는다. QR(ZXing)은 넣지 않는다

- 상태: 승인(Accepted) — 2026-12-07 사용자 결정(라이브러리 파일을 `android/app/libs/`에 체크섬과 함께 커밋, QR 없음 — 추천안 그대로). 보완 → [ADR-0053](ADR-0053-min-sdk-31-for-ble-proximity.md): AAR의 minSdk는 31이고 앱은 26이므로 manifest에 `tools:overrideLibrary`(proximity 패키지만)를 두고 31 미만에서는 라이브러리 클래스를 불러오지 않는다. **BLE Proximity의 라이선스 조건은 아직 정해지지 않았다**(사용자의 라이브러리 — 승인으로 닫히지 않는다) 보완 → [ADR-0067](ADR-0067-ble-link-timeout-10s-and-high-connection-priority.md) (라이브러리 0.1.0 → 0.1.1: 연결 우선순위 HIGH — 2026-12-14)
- 날짜: 2026-12-07
- 결정자: 사용자 결정 (2026-12-07 승인, 오케스트레이터 전달) (**라이브러리 지정은 사용자 요청.** 넣는 방법·QR 제외는 architect 추천안)
- 관련 요구사항: R6
- 관련 ADR: [ADR-0007](ADR-0007-dependencies.md)(의존성 원칙), [ADR-0042](ADR-0042-ui-toolkit-jetpack-compose-and-android-dependencies.md)(Android 의존성 묶음 — 보완), [ADR-0023](ADR-0023-build-environment-ndk-r29-unity-version-artifacts-not-committed.md)(산출물은 커밋하지 않음 — 이 ADR은 그 예외가 아니라 다른 종류의 파일을 다룬다), [ADR-0017](ADR-0017-app-size-target-measured-on-apk.md)(APK 100MB), [ADR-0052](ADR-0052-nearby-versus-host-authoritative-over-ble-proximity.md), [ADR-0053](ADR-0053-min-sdk-31-for-ble-proximity.md), [ADR-0054](ADR-0054-ble-permissions-offline-policy-and-kid-safety.md)

## 맥락

설계에 없는 의존성은 ADR 없이 넣지 않는다(`CLAUDE.md` §5). BLE 대결(ADR-0052)에는 사용자의 라이브러리가 필요하다.

배포 묶음 `proximity-0.1.0/`에 든 것(architect가 폴더 목록과 문서로 확인. 체크섬은 오케스트레이터가 확인):

| 파일 | 쓰임 |
|---|---|
| `proximity-core-0.1.0.aar` | 매칭·확인·세션·게임 데이터 API |
| `proximity-platform-0.1.0.aar` | Android 구현(BLE, 가속도 센서, 권한 선언) |
| `proximity-crypto-0.1.0.jar` | 암호 구현(BouncyCastle 사용). **AAR이 아니라 JAR이다** |
| `proximity-testing-0.1.0.aar` | 가짜 망·가짜 시계·계약 시험 키트(시험에만) |
| `proximity-default.yaml` | 정책 값. 앱의 `assets/`에 넣는다(모든 키가 있어야 읽힌다) |
| `README.md`, `DEPENDENCIES.md`, `SHA256SUMS` | 문서, 체크섬 |

라이브러리가 파일로 배포되므로 딸린 의존성을 앱이 직접 적어야 한다(`DEPENDENCIES.md`): `kotlinx-coroutines-core` 1.10.2, `com.squareup.wire:wire-runtime` 5.5.1, `org.bouncycastle:bcprov-jdk18on` 1.85.

## 결정 기준

- 새로 받은 사람이 저장소만으로 빌드할 수 있는가
- 들어온 파일이 무엇인지 확인할 수 있는가(체크섬, 버전 고정)
- 라이선스·고지 의무를 추정하지 않는가
- APK 100MB, 권한, 오프라인 원칙에 닿는 것이 없는가

## 대안

### 라이브러리 파일을 어디에 두나

| 대안 | 평가 |
|---|---|
| **A. `android/app/libs/`에 넣고 커밋한다 + `SHA256SUMS`를 함께 두고 빌드 전에 검사 (권장)** | 저장소만으로 빌드된다. 무엇이 들어 있는지 체크섬으로 고정된다. 이 파일들은 **이 저장소에서 다시 만들 수 없는 바깥 입력**이라 `.so`·사전 DB(ADR-0023 — 스크립트로 다시 만든다)와 종류가 다르다. 사용자 자신의 라이브러리다 |
| B. 커밋하지 않고 스크립트가 옆 폴더(`../proximity-0.1.0/`)에서 체크섬을 확인하고 복사 | 저장소가 가볍다. 개발 PC의 폴더 배치에 빌드가 묶이고 새로 받은 사람은 빌드할 수 없다 |
| C. 라이브러리 소스 저장소를 Gradle 복합 빌드로 물린다 | 늘 최신이다. 두 저장소의 Kotlin·AGP 버전이 묶이고 빌드가 길어진다. 버전이 고정되지 않는다 |

### QR 합류

| 대안 | 평가 |
|---|---|
| **넣지 않는다 (권장)** | 새 의존성(ZXing)과 **카메라 권한**이 필요 없다. 아이 앱에서 카메라는 개인정보(사진) 걱정을 부른다. ADR-0052가 합류를 부딪히기 + 확인 코드로만 정했다 |
| 넣는다 | 부딪히기 어려운 기기에서 편하다. ZXing(화면에 그리기)과, 찍는 쪽에는 카메라가 필요하다 |

## 결정

**권장안: 라이브러리 파일은 A, QR은 넣지 않는다.**

### 1. 더하는 의존성

| 의존성 | 버전 | 범위 | 라이선스 |
|---|---|---|---|
| `proximity-core`, `proximity-platform` (AAR), `proximity-crypto` (JAR) | 0.1.0 | 앱 | 사용자 소유. 저장소에 라이선스 파일이 없다 — 아래 확인 필요 |
| `proximity-testing` (AAR) | 0.1.0 | **시험에만**(앱에 들어가지 않는다) | 위와 같음 |
| `org.jetbrains.kotlinx:kotlinx-coroutines-core` | 1.10.2 이상 | 앱 | ADR-0042의 묶음에 이미 있다(버전을 이 값 이상으로 맞춘다) |
| `com.squareup.wire:wire-runtime` | 5.5.1 | 앱(라이브러리가 씀 — 앱 코드는 쓰지 않는다) | ⚠️ 확인 필요 |
| `org.bouncycastle:bcprov-jdk18on` | 1.85 | 앱(라이브러리가 씀) | ⚠️ 확인 필요 |
| ZXing 등 QR 라이브러리 | — | **넣지 않는다** | — |

- 저장소 설정은 그대로다: `google()`, `mavenCentral()`뿐. 라이브러리 파일은 `files(...)`로 물린다.
- 앱 코드는 메시지 직렬화에 `kotlinx-serialization-json`(ADR-0042)을 쓴다. wire(프로토콜 버퍼)를 앱의 메시지에 쓰지 않는다.
- `proximity-default.yaml`은 `assets/`에 넣고 **이 프로젝트의 값으로 고친 사본**을 쓴다(ADR-0052: 관전자 0 등). 고친 키와 까닭을 `architecture.md` §12.11의 표에 적는다. 기본값 그대로인 키는 건드리지 않는다.
- 라이브러리를 올릴 때(0.1.0 → 다음 버전): 파일과 `SHA256SUMS`를 함께 바꾸고, 딸린 의존성 버전·권한(ADR-0054의 검사)·`GameModule` 계약 시험을 다시 돌린다. 버전을 올리는 것은 ADR 없이 문서 갱신으로 하되, **권한이나 딸린 의존성이 늘면 ADR 대상**이다.

### 2. 저장소에 두는 방법

- 위치: `android/app/libs/`(AAR 3개 + JAR 1개), 같은 폴더에 `SHA256SUMS`. `README.md`·`DEPENDENCIES.md`도 함께 둔다(출처 기록).
- Gradle 빌드 전에 체크섬을 검사한다(스크립트 `scripts/gradlew.sh`가 하거나 Gradle 작업으로 — 구현자가 정한다). 맞지 않으면 빌드 실패.
- `THIRD_PARTY_NOTICES.md`에 라이브러리와 딸린 의존성을 적는다(오케스트레이터 — 라이선스가 확인된 뒤. 확인 전에는 이름과 버전만).

> ⚠️ 확인 필요: **BLE Proximity의 라이선스.** 소스 저장소 루트에 `LICENSE`·`NOTICE` 파일이 없다(architect가 파일 목록으로 확인). 사용자 자신의 라이브러리이므로 이 앱에 넣는 것 자체는 사용자가 정하면 되지만, 이 저장소나 APK를 **밖에 내놓을 때 어떤 조건으로 싣는지**는 사용자가 알려 줘야 한다.
>
> ⚠️ 확인 필요: `wire-runtime` 5.5.1과 `bcprov-jdk18on` 1.85의 라이선스·고지 의무. 받은 배포본의 메타데이터(POM, 들어 있는 라이선스 파일)로 확인해 적는다. 알려진 내용만으로 적지 않는다.
>
> ⚠️ 확인 필요: `wire-runtime`이 끌어오는 의존성(예: 입출력 라이브러리)의 목록·버전·라이선스. Gradle의 의존성 트리로 확인한다. 여기에 네트워크 라이브러리가 들어 있으면 이 ADR을 다시 본다.
>
> ⚠️ 확인 필요: 문서 두 곳이 다르다 — `DEPENDENCIES.md`는 `kotlinx-coroutines-core`, `README.md`는 `kotlinx-coroutines-android`를 적는다. 어느 것이 필요한지 라이브러리 쪽에 확인한다(ADR-0042의 묶음에는 코루틴이 있고 Android용을 쓸 예정이라 둘 다 채워질 가능성이 크지만 확인 전이다).
>
> ⚠️ 확인 필요: APK에 더해지는 크기. AAR·JAR과 `bcprov`(암호 라이브러리 전체)의 크기를 재지 않았다. 코드 줄이기(R8) 뒤의 크기를 첫 빌드에서 재어 `architecture.md` §12.6의 표에 적는다. 줄이기 규칙이 라이브러리와 맞는지(필요한 클래스가 지워지지 않는지)도 그때 확인한다.

## 결과

- 영향받는 문서: `docs/architecture.md` §12.11(반영함. 승인되면 §12.2의 의존성 표·§12.6의 용량 표에 옮긴다), `THIRD_PARTY_NOTICES.md`(오케스트레이터), ADR-0047의 폴더 그림(`app/libs/` 추가)과 커밋하지 않는 목록(`app/libs/`는 **커밋한다**).
- 영향받는 코드: `android/app/build.gradle.kts`, `android/app/libs/`, `assets/proximity-default.yaml`.
- 추가/수정할 테스트: 체크섬 검사(파일을 한 바이트 바꾸면 빌드 실패), 의존성 트리에 목록 밖의 것이 없는지, `proximity-testing`이 배포 APK에 들어가지 않는지, 권한 검사(ADR-0054).
- 되돌리기 비용: 낮다(`libs/`와 의존성 세 줄, `nearby/` 패키지를 뺀다).
