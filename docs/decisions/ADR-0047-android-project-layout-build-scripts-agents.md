# ADR-0047: Android 프로젝트는 저장소 루트의 `android/`, Gradle은 격리된 `GRADLE_USER_HOME`, `.so`는 스크립트가 `jniLibs`에 넣는다 — 에이전트·`CLAUDE.md` 변경안과 이전 순서

- 상태: 승인(Accepted) — 2026-12-07 사용자 결정(추천안 그대로). 같은 날 승인된 ADR로 바뀐 곳: §2 권한 검사는 **허용 목록 방식**([ADR-0054](ADR-0054-ble-permissions-offline-policy-and-kid-safety.md)), §1 폴더에 `app/libs/`(커밋함)와 `nearby/` 패키지([ADR-0055](ADR-0055-dependency-ble-proximity-library-vendored-aar-no-qr.md)·[ADR-0052](ADR-0052-nearby-versus-host-authoritative-over-ble-proximity.md)), §3 `rust-core`의 범위에 `wordchain-ai`([ADR-0050](ADR-0050-ai-opponent-wordchain-ai-crate-and-contract.md)), §4의 `CLAUDE.md` 문안 가운데 "핫시트 1:1"·"네트워크 권한이 없어야"·"ABI 2"는 ADR-0048·0054·0050의 문안이 우선, §5의 단위에 A1~A3·B1~B4가 더해짐(`architecture.md` §12.9). API 수준 26(§2)은 그대로다([ADR-0053](ADR-0053-min-sdk-31-for-ble-proximity.md)). ~~앱 식별자는 아직 정해지지 않았다~~ → **정해졌다(2026-12-07, [ADR-0059](ADR-0059-app-identity-about-screen-version-icon-splash.md)): `applicationId = com.juanstudio.wordchainbattle`, 코드 이름공간은 `app.wordchain`.** 권한 허용 목록은 넷([ADR-0060](ADR-0060-play-billing-coffee-donation-behind-adult-gate.md))
- 날짜: 2026-12-07
- 결정자: 사용자 결정 (2026-12-07 승인, 오케스트레이터 전달). (architect 추천안. `CLAUDE.md`·`.claude/`·`scripts/`·`.gitignore`는 `docs/` 밖이라 **문안만 제안**하고 고치지 않았다 — 승인 뒤 오케스트레이터가 고친다)
- 관련 요구사항: R6
- 관련 ADR: [ADR-0041](ADR-0041-client-pivot-unity-to-native-android.md)(선회), [ADR-0042](ADR-0042-ui-toolkit-jetpack-compose-and-android-dependencies.md)(의존성), [ADR-0043](ADR-0043-kotlin-rust-boundary-jni-crate-abi-2-unchanged.md)(`wordchain-jni`), [ADR-0023](ADR-0023-build-environment-ndk-r29-unity-version-artifacts-not-committed.md)(NDK r29, 산출물 커밋 안 함 — 승계), [ADR-0017](ADR-0017-app-size-target-measured-on-apk.md)(APK 크기 측정)

## 맥락

새 클라이언트를 어디에 두고 어떻게 빌드하는지, 어느 에이전트가 무엇을 쓰는지가 정해져야 구현을 나눠 맡길 수 있다. 지금 스크립트(`scripts/build-native.sh`)는 `.so`를 Unity의 `Plugins/`로 복사하고, 에이전트 표(`CLAUDE.md` §3.2)에는 `unity-client`가 있다.

Gradle은 기본적으로 사용자 홈의 `~/.gradle`을 쓴다. 그곳에는 이 프로젝트와 무관한 설정(초기화 스크립트, 저장소·인증 설정, 다른 프로젝트의 캐시)이 있을 수 있다. 이 프로젝트의 빌드가 그것을 읽거나 거기에 쓰지 않게 하려고 한다.

## 결정 기준

- 빌드가 다시 만들어지는가(같은 입력 → 같은 산출물), 개발 PC의 다른 설정에 묶이지 않는가
- 네이티브 호출·빌드 산출물의 소유가 한 곳인가(쓰기 권한 범위로 지킬 수 있는가)
- 출시 조건(네트워크 권한 없음, APK 100MB 이하)을 스크립트로 확인할 수 있는가
- 옮기는 동안 게이트(시험 통과)가 끊기지 않는가

## 대안

### 프로젝트 위치

| 대안 | 평가 |
|---|---|
| **`android/`(저장소 루트) (권장)** | `core/`, `unity/`와 나란하다. 쓰기 권한 범위를 폴더로 나누기 쉽다. `unity/`를 지워도 경로가 바뀌지 않는다 |
| `unity/` 자리에 덮어쓰기 | 동결해 둘 원본이 사라진다(ADR-0041의 대안 B와 같은 문제) |
| `client/android/` | 다른 클라이언트가 생길 때를 대비한 깊이. Android 전용(ADR-0001)이라 필요 없다 |

### Gradle 모듈

| 대안 | 평가 |
|---|---|
| **`:app` 하나, 패키지로 나눔(`bridge` / `game` / `ui`) (권장)** | 화면이 다섯 개인 앱에 맞는 크기. 경계는 패키지 폴더 + 시험으로 지킨다 |
| `:bridge` 모듈을 따로 | 경계가 빌드로 강제된다. 설정이 늘고 얻는 것이 적다. 필요해지면 나중에 떼어 낸다 |

### `.so`를 누가 빌드하나

| 대안 | 평가 |
|---|---|
| **`scripts/build-native.sh`가 빌드해 `jniLibs`에 넣는다(지금과 같은 방식) (권장)** | Gradle은 NDK를 모른다 — "Rust는 r29, Gradle은 무엇"이라는 문제가 없다. 기호·16KB 정렬 검사가 그대로 한 곳에 있다 |
| Gradle 작업이 `cargo`를 부른다 | 한 명령으로 끝난다. Gradle 설정에 Rust·NDK 경로가 들어가고 플러그인(새 의존성)이나 직접 쓴 작업이 필요하다 |

### Gradle 사용자 홈

| 대안 | 평가 |
|---|---|
| **프로젝트 전용 `GRADLE_USER_HOME`을 스크립트가 지정 (권장)** | `~/.gradle`의 초기화 스크립트·저장소 설정·인증 정보가 이 빌드에 끼어들지 않고, 이 빌드가 그곳을 더럽히지 않는다. 캐시를 한 번 더 받는다(디스크) |
| 기본 `~/.gradle` | 캐시를 나눠 쓴다. 개발 PC마다 결과가 달라질 수 있다 |

## 결정

**권장안: 위 네 표의 권장 항목.**

### 1. 폴더 (목표)

```
android/
├── settings.gradle.kts, build.gradle.kts, gradle/(wrapper, libs.versions.toml), gradlew
├── app/
│   ├── build.gradle.kts
│   └── src/
│       ├── main/
│       │   ├── AndroidManifest.xml
│       │   ├── kotlin/<패키지>/
│       │   │   ├── bridge/   # 네이티브 호출은 여기서만 (ffi-bridge 소유)
│       │   │   ├── game/     # 이벤트 → 화면 상태, 문구 표, Tick 시계, 설정 → start_match
│       │   │   └── ui/       # Compose 화면, 토큰, 풍선 그리기
│       │   ├── res/font/     # Noto Sans KR
│       │   ├── assets/dict/  # 사전 DB (dict-builder 산출물 — 커밋 안 함, 직접 편집 금지)
│       │   └── jniLibs/arm64-v8a/libwordchain_jni.so   # build-native.sh 산출물 — 커밋 안 함, 직접 편집 금지
│       ├── wonju/res/font/   # 원주체 (있을 때만 리소스에 더함 — 커밋 안 함, ADR-0046)
│       ├── test/             # JVM 단위 시험 (게이트)
│       └── androidTest/      # 기기 시험
└── .gradle-user-home/        # 격리된 Gradle 사용자 홈 (커밋 안 함)
```

- `<패키지>`(= 앱 식별자 `applicationId`, 코드의 네임스페이스)는 **사용자가 정한다.** Unity 프로젝트의 값은 자리 표시(`com.example.wordchainbattle`)였다. JNI 함수의 기호 이름이 패키지 이름에서 나오고(ADR-0043 §2), 앱 식별자가 바뀌면 기기에서는 다른 앱이 된다(복사된 사전·저장된 닉네임이 새로 시작). 그래서 **이전 단위 1을 시작하기 전에 정하는 것을 권한다.** 정해지지 않으면 자리 표시 값으로 시작하고 출시 전에 바꾼다(그때 Rust의 JNI 함수 이름도 함께 바꾼다).
- 폴더 이름(`kotlin/`, `wonju/`)과 Gradle 파일의 세부는 구현자가 조정할 수 있다. 정해진 것은 "누가 어느 폴더를 쓰는가"와 "산출물은 손으로 고치지 않는다"다.

### 2. 빌드

| 단계 | 명령(제안) | 하는 일 |
|---|---|---|
| 사전 DB | `cargo run --release -p dict-builder -- all --out ../android/app/src/main/assets/dict` | 출력 폴더만 바뀐다(`/dict-db-rebuild` 스킬의 경로도) |
| 네이티브(기기) | `./scripts/build-native.sh android` | `wordchain-jni`를 `aarch64-linux-android`로 빌드(`--profile ffi-release`, NDK r29) → 검사 → `android/app/src/main/jniLibs/arm64-v8a/` → 크기·SHA-256 출력 |
| 네이티브(개발 PC) | `./scripts/build-native.sh host` | 개발 PC용 `libwordchain_jni.so`를 빌드해 JVM 단위 시험이 읽는 자리에 둔다(앱에 들어가지 않는다). Unity의 `editor` 방식을 대신한다 |
| 시험 | `./scripts/gradlew.sh :app:testDebugUnitTest` | JVM 단위 시험(게이트) |
| APK | `./scripts/gradlew.sh :app:assembleRelease`(서명은 아래) | |
| 권한 검사 | `./scripts/check-apk-permissions.sh <apk>` | **그대로 쓴다.** 통과가 출시 조건 |

`scripts/build-native.sh`에서 바뀌는 것(`ffi-bridge`):

- 빌드 대상 크레이트: `wordchain-ffi` → `wordchain-jni`. 산출물 이름 `libwordchain_jni.so`.
- 복사 위치: Unity `Plugins/` → `android/app/src/main/jniLibs/arm64-v8a/`.
- **API 수준을 minSdk(26 — ADR-0041 §3)와 같은 값으로 명시**한다(`cargo-ndk`의 기본값이나 스크립트의 대체값 24에 기대지 않는다). minSdk를 한 곳에서 읽어 오는 방법은 구현자가 정한다.
- 기호 검사: 기대 목록이 "JNI 함수 4개(+ 첫 빌드에서 확인된 `wc_*`의 내보내짐 여부)"로 바뀐다(ADR-0043의 확인 항목). 그 밖의 기호가 있으면 실패 — 그대로.
- 16KB 정렬 검사, NDK r29 확인, 경로 바꿔 넣기(`--remap-path-prefix`), 임시 파일에 쓰고 이름 바꾸기: 그대로.
- `editor` 방식과 Unity 가져오기 설정 안내는 `unity/`를 지울 때 함께 지운다.

`scripts/gradlew.sh`(새로 — `ffi-bridge`):

- `GRADLE_USER_HOME`이 지정돼 있지 않으면 **`android/.gradle-user-home/`** 으로 정하고 `android/gradlew`를 부른다. Gradle은 항상 이 스크립트로 부른다(사용자 홈의 `~/.gradle`을 읽지도 쓰지도 않는다).
- 사실: **첫 빌드는 Gradle 배포본과 의존성을 인터넷에서 받는다.** 이것은 개발 PC의 빌드 때 일이고 앱의 런타임 네트워크 금지(R6)와는 다른 문제다. 받은 뒤에는 `--offline`으로 빌드할 수 있다.
- 저장소는 `google()`과 `mavenCentral()`뿐(ADR-0042). 버전은 버전 목록 한 곳에 고정한다. 받은 파일의 해시 고정(Gradle의 의존성 검증)은 첫 출시 전에 켜는 것을 권한다.

**네트워크 권한**:

- 앱의 `AndroidManifest.xml`은 네트워크 권한을 선언하지 않는다. 라이브러리에서 병합돼 들어오는 경우에 대비해 네 권한(`INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`)에 **제거 표시**를 넣는다.
- Unity의 `OfflineManifestPostprocessor`와 "Development Build는 권한이 남는다"는 예외는 없어진다. **디버그 APK와 배포용 APK 둘 다** 검사를 통과해야 한다(권장).
- 코드에 네트워크 API(`java.net`, `HttpURLConnection`, 웹뷰, 주소 열기 인텐트)를 쓰지 않는다 — 시험이나 정적 검사로 고정한다(Unity의 `BundledAssetUrlTests`가 하던 일을 대신한다).

**용량**: APK와 사전 DB의 크기를 빌드 뒤 출력하고 100MB를 넘으면 알린다(`architecture.md` §12.6에 기록 — ADR-0017 그대로).

**서명**: 배포용 서명 키는 저장소에 넣지 않는다. 보관 방법은 배포 경로와 함께 사용자가 정한다(이 ADR의 범위 밖).

**커밋하지 않는 것**(`.gitignore`에 더할 줄 — 오케스트레이터): `android/app/src/main/jniLibs/`, `android/app/src/main/assets/dict/`, `android/app/src/wonju/`, `android/.gradle-user-home/`, `android/.gradle/`, `android/**/build/`, `android/local.properties`, 서명 키 파일(`*.jks`, `*.keystore`). Gradle Wrapper(`gradlew`, `gradle/wrapper/`)는 커밋한다.

> ⚠️ 확인 필요: Android Gradle Plugin·Kotlin·Compose·Gradle의 버전과 그 조합이 서로 맞는지, 그것들이 요구하는 JDK 버전, 개발 PC에 설치된 Android SDK(`~/Android/Sdk`)의 플랫폼·빌드 도구 버전. 뼈대를 만들 때 확인해 적는다.
>
> ⚠️ 확인 필요: Gradle이 `GRADLE_USER_HOME`을 바꿔도 `~/.gradle`의 어떤 파일도 읽지 않는지(전역 초기화 스크립트 포함)는 문서로 다시 확인하지 않았다. 첫 빌드에서 확인한다.

### 3. 에이전트 (`CLAUDE.md` §3.2의 표 — 제안 문안)

| 에이전트 | 역할 | 쓰기 권한 범위 |
|----------|------|----------------|
| `architect` | (그대로) | `docs/` |
| `rust-core` | (그대로) | `core/crates/wordchain-{core,hangul,cli}` |
| `dictionary-data` | (그대로) | (그대로) |
| `ffi-bridge` | C ABI, **JNI 층**, 네이티브 빌드, **Kotlin 브리지**(JSON, 사전 복사) | `core/crates/wordchain-ffi`, **`core/crates/wordchain-jni`**, **`android/app/src/*/kotlin/**/bridge/`**(시험 포함), `scripts/` |
| **`android-client`** (`unity-client`를 대신한다) | Kotlin·Compose 화면(Title → Setup → Battle → Result, 크레딧), 입력, 풍선 연출, 이벤트 → 화면 상태, 문구 표 | `android/` (단, `bridge/` 패키지, `jniLibs/`, `assets/dict/` 제외) |
| `qa-rules` | (그대로) | `**/tests/`, 시험 파일(`android/app/src/test/`, `androidTest/` 포함) |
| `kid-safety-reviewer` | (그대로) | 없음 |

`android-client` 에이전트의 원칙(에이전트 정의 파일에 들어갈 내용 — 제안):

1. 클라이언트는 보여 주기만 한다. 판정·점수·승패·다음 첫 글자·남은 시간은 엔진 값만 쓴다. Kotlin에서 끝글자 계산·두음법칙·사전 조회·입력 정규화를 하지 않는다.
2. 엔진은 `WordChainEngine` 인터페이스로만 쓴다. `System.loadLibrary`·`external fun`은 `bridge/` 밖에 두지 않는다.
3. 시간은 주입한 단조 시계로 재어 `tick`으로 보낸다. 시간 초과는 엔진 이벤트로만 안다.
4. 말풍선에는 엔진이 준 단어만. 거절 안내는 `docs/game-rules.md` §9의 표 그대로(ADR-0044 §3).
5. 최소 글자 크기·터치 영역은 `docs/architecture.md`를 따른다. 풍선 연출은 ADR-0044 §4.
6. 의존성 추가는 ADR 대상이다(ADR-0042의 목록 밖이면 보고하고 멈춘다).
7. 시험은 JVM 단위 시험 먼저, 엔진은 가짜 구현으로.

함께 고칠 것(오케스트레이터): `.claude/agents/unity-client.md` → `android-client.md`, `.claude/agents/ffi-bridge.md`(범위), `.claude/hooks/enforce-write-scope.sh`를 부르는 줄들, `.claude/skills/ffi-contract/SKILL.md` §4·§5(C# → Kotlin, `Plugins/` → `jniLibs/`), `.claude/skills/battle-mode`(ADR-0045), `.claude/skills/dict-db-rebuild`(출력 경로).

### 4. `CLAUDE.md` 변경안 (문안 제안 — 오케스트레이터가 승인 뒤 반영)

| 절 | 바꿀 내용 |
|---|---|
| 머리말 | "화면/연출/입력: **Android 네이티브(Kotlin, Jetpack Compose)**", "게임 규칙·판정·사전 검색: Rust(네이티브 라이브러리, **JNI로 Kotlin에 노출**)". "탱크 대결·팔씨름 같은 대결 장면" → "풍선 대결 장면" |
| §1 R1 | ADR-0045 §1의 문안 |
| §2 그림 | 위 상자를 "Android (Kotlin)": `Screens: Title → Setup(금지어/카테고리) → Battle(채팅 + 풍선) → Result`, `Layout: 세로 기본 + 가로 허용`, `bridge.NativeEngine ── JNI ──┐`. 아래 상자에 `wordchain-jni (cdylib, JNI 함수만 — wc_* 를 감쌈)`를 `wordchain-ffi` 위에 더한다 |
| §2.1 | 1번 "Unity는" → "클라이언트는". 4번을 "대결 연출은 풍선 하나: 종목은 규칙에 영향을 주지 않는다. `BattleMode`는 계약에 남아 있고 클라이언트는 `tank`를 보낸다(ADR-0045)"로. 5번에 "JNI 층도 얇게: 문자열은 UTF-8 바이트 배열, Rust 포인터는 핸들 하나만 Kotlin으로 나간다" |
| §2.2 | `unity/WordChainBattle/…` 묶음을 §1의 `android/` 나무로. `core/crates`에 `wordchain-jni` 추가. `unity/`는 "동결(읽기 전용 참고) — 제거 조건은 ADR-0041 §2"로 한 줄 |
| §2.3 | 주석의 "Unity가" → "클라이언트가". 끝줄 "ABI 2 — ADR-0025"는 그대로 |
| §3 표 | ③의 담당 `unity-client` → `android-client`, 게이트 "`cargo test`, **Android 단위 시험**(`:app:testDebugUnitTest`) 통과" |
| §3.2 | 위 §3의 표 |
| §3.3 | `battle-mode` 줄을 지우거나 "풍선 장면 변형을 더할 때"로. `ffi-contract` 줄 "Rust↔Kotlin 경계 함수(JNI), JSON 메시지, 네이티브 빌드" |
| §4 | Unity 명령 줄을 지우고: 사전 출력 경로를 `../android/app/src/main/assets/dict`로, `./scripts/build-native.sh [android|host]`, `./scripts/gradlew.sh :app:testDebugUnitTest`, `./scripts/gradlew.sh :app:assembleDebug`, `./scripts/check-apk-permissions.sh <apk>` |
| §5 Rust | "`#![forbid(unsafe_code)]` — 단, `wordchain-ffi`와 `wordchain-jni`만 예외" |
| §5 Unity / C# → **Android / Kotlin** | "판정 로직을 Kotlin에 중복 구현하지 않는다. 화면 표시용 값(다음 첫 글자, 남은 풍선)도 엔진 이벤트 값을 쓴다." / "네이티브 호출은 `bridge` 패키지 한 곳에서만. 다른 코드는 `WordChainEngine` 인터페이스에 의존." / "글꼴: 단어·입력·안내·본문은 번들한 Noto Sans KR(완성형 11,172자). 제목 등 고정 문구는 원주체(외곽선이 있는 2,350자 + ASCII만 — 범위 밖 글자가 있으면 문구 전체를 Noto로, ADR-0046). 원주체는 공식 라이선스 문서 확보가 출시 조건이고 그 전에는 커밋하지 않는다." / "말풍선에는 엔진이 수락한 단어만 넣는다. 거절은 기록에 남기지 않는다(ADR-0044)." / "글꼴 라이선스 표기는 추정하지 않고 넣은 배포본의 문서에서 옮긴다." |
| §6 | 연출 문단: "대결 연출은 **풍선**: 풍선은 물건이다(얼굴·캐릭터 없음). 터질 때 색종이·별 조각이 흩어질 뿐 불·파편·무기·화면 번쩍임이 없다. 풍선을 잃은 쪽을 놀리는 표현이 없다(ADR-0044)." 권한 문장: "배포용 APK는 네트워크 권한이 없어야 한다(manifest에 선언하지 않고 병합분은 제거 표시, `scripts/check-apk-permissions.sh` 통과가 출시 조건)" |
| §8 | 새 줄(승인되면 `[x]`): 클라이언트 선회(ADR-0041~0047), R1 변경(ADR-0045). 열린 줄: 앱 식별자, 원주체 라이선스 |
| §9 | 2번 "Android 빌드(태블릿), 핫시트 1:1, **풍선 대결**". 4번 "이후: 풍선 장면 변형(선택) → AI 상대" |

### 5. 이전 순서 (자세한 표는 `architecture.md` §12.9)

| 단위 | 내용 | 주 담당 | 끝났다는 기준 |
|---|---|---|---|
| 0 | ② 계약: `ffi-contract.md`에 JNI 절·Kotlin 규칙 반영, 앱 식별자 확정 | `architect` + `ffi-bridge` | 사용자 승인 |
| 1 | 뼈대 + JNI 브리지 스모크: `wordchain-jni`, `android/` 뼈대, Kotlin 브리지(JSON·가짜 엔진·사전 복사), 스크립트, 글꼴 확인 화면 | `ffi-bridge`, `android-client` | 기기에서 사전 복사 → 엔진 생성 → `start_match` → `submit_word` 왕복. 계약 시험 통과. 권한 검사 통과 |
| 2 | Setup(닉네임, 규칙, 금지 설정) + Title | `android-client` | `start_match` 설정이 Unity 때와 같은 JSON |
| 3 | Battle — 채팅 기록, 힌트, 입력, 거절 안내, 남은 시간, `Tick` | `android-client` | ADR-0044의 C1~C3·C5·C7~C10, 한글 입력 확인 |
| 4 | 풍선(배경층, 머리 줄, 터지는 연출, 판 바뀜) | `android-client` | C4·C5, 안전 검토 |
| 5 | Result(승리 / 기권 / 시작 단어 없음), "한 번 더!" | `android-client` | C6 |
| 6 | Credits, 글꼴 표기, 출시 조건 점검(권한, 용량, 원주체 라이선스) | `android-client`, 오케스트레이터 | 검토 이슈 0건 |
| 7 | `unity/` 제거(ADR-0041 §2의 조건) | 오케스트레이터 | 사용자 확인 |

단위마다 `qa-rules`(시험)와 `kid-safety-reviewer`(문구·화면)가 본다 — 무엇을 보는지는 `architecture.md` §12.9.

## 결과

- 영향받는 문서: `docs/architecture.md` §12.2·§12.6·§12.9(반영함). `CLAUDE.md`, `.claude/agents/*`, `.claude/skills/*`, `.claude/hooks/*`, `scripts/*`, `.gitignore`, `THIRD_PARTY_NOTICES.md` — 오케스트레이터(승인 뒤). `docs/ffi-contract.md` §10(승인 뒤).
- 영향받는 코드: 새 `android/`, `scripts/build-native.sh`(수정), `scripts/gradlew.sh`(새로).
- 추가/수정할 테스트: 스크립트의 기호·정렬 검사, 권한 검사(디버그·배포), "네트워크 API를 쓰지 않는다" 검사, 의존성 트리 검사(`wordchain-jni`).
- 되돌리기 비용: 낮다(폴더와 스크립트의 경로).
