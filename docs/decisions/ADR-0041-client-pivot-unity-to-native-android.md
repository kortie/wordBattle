# ADR-0041: 클라이언트를 Unity에서 네이티브 Android(Kotlin)로 바꾼다 — `unity/`는 동결 뒤 제거, 최소 API 26, Unity 전용 결정은 대체

- 상태: 승인(Accepted) — 2026-12-07 사용자 결정(오케스트레이터 전달: 세부 항목은 모두 추천안). 승인과 함께 정해진 것: **최소 API 26은 그대로**([ADR-0053](ADR-0053-min-sdk-31-for-ble-proximity.md) — BLE 대결만 API 31 이상에서 보인다), **ABI는 3**([ADR-0050](ADR-0050-ai-opponent-wordchain-ai-crate-and-contract.md) — §1 표의 "ABI 버전 2 … 바꾸지 않는다"는 이 ADR만의 범위였다), **동물 테마는 MVP에 두지 않는다**(§4의 사용자 결정 항목 — ADR-0039·0040은 반려), §5의 "네트워크 권한 없음"은 [ADR-0054](ADR-0054-ble-permissions-offline-policy-and-kid-safety.md)의 뜻(인터넷 없음, 블루투스 세 권한만)으로 읽는다, "이 ADR이 결정하지 않는 것"의 기기 2대·AI 상대는 ADR-0048~0052로 정해졌다
- 날짜: 2026-12-07
- 결정자: 사용자 결정 (2026-12-07 승인, 오케스트레이터 전달). **선회 자체는 사용자 요청**(2026-12-07, 오케스트레이터 전달: "게임 디자인이 너무 좋지 않아 유니티 대신 android 내에서 자체 layout을 이용해 구현하는 것으로 선회한다."). 세부(동결·제거 절차, 최소 API, 대체 목록)는 architect 추천안이다
- 관련 요구사항: R1, R2, R6
- 관련 ADR: [ADR-0001](ADR-0001-target-platform-android-only.md)(Android 전용 — 그대로), [ADR-0015](ADR-0015-android-abi-min-api-app-size.md)·[ADR-0017](ADR-0017-app-size-target-measured-on-apk.md)(arm64-v8a, APK 100MB — 그대로. "최소 API는 Unity 기본값"만 대체), [ADR-0023](ADR-0023-build-environment-ndk-r29-unity-version-artifacts-not-committed.md)(Unity 버전 고정만 대체), ADR-0028~0040(아래 표), 함께 제안: [ADR-0042](ADR-0042-ui-toolkit-jetpack-compose-and-android-dependencies.md)(UI 도구), [ADR-0043](ADR-0043-kotlin-rust-boundary-jni-crate-abi-2-unchanged.md)(Rust 경계), [ADR-0044](ADR-0044-battle-presentation-chat-log-and-balloons.md)(화면 모델), [ADR-0045](ADR-0045-r1-change-single-balloon-battle.md)(R1 변경), [ADR-0046](ADR-0046-fonts-wonju-fixed-strings-noto-bundled-android.md)(글꼴), [ADR-0047](ADR-0047-android-project-layout-build-scripts-agents.md)(빌드·에이전트)

## 맥락

사용자가 Unity 클라이언트의 화면 디자인에 만족하지 못해 **Android의 자체 레이아웃으로 다시 만들기로** 했다. 새 화면은 (1) 두 선수의 단어가 채팅처럼 오가고 (2) 선수마다 풍선 3개를 들고 있다가 공격을 당하면 하나씩 터지며 (3) 글꼴은 원주체 (4) 분위기는 "매트한 모던 + 귀여움"이다.

지금 있는 것:

- Rust 쪽(`wordchain-hangul`·`core`·`dict`·`ffi`·`cli`, `dict-builder`)은 구현·시험이 끝나 있고 Unity와 무관하다. 계약은 `docs/ffi-contract.md`(ABI 2)다.
- Unity 쪽(`unity/WordChainBattle/`)에는 화면·배치 계산·3D 무대·동물 테마와, 화면과 무관한 논리(브리지, 사전 복사, `BattleSession`, `GameText`, 시험)가 섞여 있다.
- ADR-0028~0032(승인)와 ADR-0033~0040(제안)은 대부분 Unity의 화면을 전제로 쓴 결정이다.

이 ADR은 **플랫폼을 바꾼다는 것과 그 범위**만 정한다. 무엇으로 화면을 만드는지(ADR-0042), Kotlin이 Rust를 어떻게 부르는지(ADR-0043), 화면이 어떤 모양인지(ADR-0044)는 따로 적었다.

## 결정 기준

- 지금까지의 불변식이 그대로인가: Rust가 판정의 단일 원천, 결정론적 코어, 오프라인·무계정, 안전 프리셋 항상 ON
- 이미 검증된 것(Rust 코어, 계약, 문구, 안전 규칙)을 얼마나 그대로 쓰는가
- 구현·시험 비용, 되돌리기 비용
- 초등학생 사용성, 용량(APK 100MB 이하)

## 대안

### A. 네이티브 Android(Kotlin)로 새 클라이언트를 만들고, Unity는 동결했다가 새 클라이언트가 같은 기능에 이르면 지운다 (권장)
- 장점: 사용자 요청 그대로다. 옮겨 올 논리와 시험의 **참고 원본**이 저장소에 남는다. 새 클라이언트가 막히면 비교할 대상이 있다. Unity 런타임이 빠져 APK가 작아지고 시작이 빨라진다(`⚠️ 확인 필요`: 실제 크기는 첫 빌드에서 잰다).
- 단점: 한동안 클라이언트 폴더가 둘이다. 동결 중인 쪽을 누가 고치지 않게 규칙이 필요하다.

### B. Unity를 곧바로 지우고 새로 만든다
- 장점: 저장소가 바로 깨끗해진다.
- 단점: 저장소에 커밋이 하나도 없다(2026-12-07 현재 모든 파일이 미추적). 지우면 `GameText`·`BattleSession`·시험 등 옮겨 올 원본이 사라진다. **채택하지 않는다.**

### C. Unity 안에서 화면만 다시 만든다(uGUI로 채팅·풍선)
- 장점: 브리지·시험을 그대로 쓴다.
- 단점: 사용자 요청("유니티 대신")과 다르다. Unity 런타임·IL2CPP·INTERNET 권한 자동 삽입 같은 부담이 남는다. **채택하지 않는다.**

## 결정

**권장안: A.**

### 1. 범위

| 영역 | 처리 |
|---|---|
| `wordchain-hangul`, `wordchain-core`, `wordchain-dict`, `wordchain-cli`, `dict-builder`, 사전 DB 형식(스키마 3) | **바꾸지 않는다** |
| `docs/game-rules.md`(규칙, 예시 표, 문구) | 바꾸지 않는다 |
| 명령·이벤트 JSON, 응답 형식, 오류 코드, ABI 버전 2 | 바꾸지 않는다(ADR-0043) |
| `wordchain-ffi`의 C 함수 다섯 개 | 바꾸지 않는다. Kotlin용 JNI 층을 그 위에 얹는다(ADR-0043) |
| Unity 클라이언트(`unity/WordChainBattle/`) | **동결**(아래 §2) |
| 새 클라이언트 | `android/`(저장소 루트 — ADR-0047), Kotlin, 화면은 ADR-0042·0044 |

### 2. `unity/`의 처리 — 동결, 그 뒤 제거

1. **동결**: 이 ADR이 승인되면 `unity/` 아래는 **읽기 전용 참고 자료**다. 어떤 에이전트도 고치지 않는다(쓰기 권한 훅에서 `unity-client`를 없애는 것으로 막는다 — ADR-0047). Unity 빌드·EditMode 시험은 게이트에서 뺀다.
2. **제거 조건**(모두 참일 때 오케스트레이터가 사용자에게 확인하고 지운다):
   - 새 클라이언트의 이전 단위 1~6(ADR-0047 §5, `architecture.md` §12.9)이 끝났다.
   - "옮길 것" 표(`architecture.md` §12.9)의 모든 행이 "옮김" 또는 "버림"으로 닫혔다.
   - `kid-safety-reviewer`의 새 클라이언트 검토에서 미해결 이슈가 0건이다.
   - 배포용 APK가 `scripts/check-apk-permissions.sh`를 통과했다.
3. 제거할 때 함께 지우는 것: `unity/` 전체, `.gitignore`의 Unity 줄, `scripts/build-native.sh`의 `editor` 방식, `.claude/skills/battle-mode`, `THIRD_PARTY_NOTICES.md` §4(Jua — 새 클라이언트는 쓰지 않는다). 모두 `docs/` 밖이라 오케스트레이터가 한다.
4. 글꼴 파일(Noto Sans KR과 그 `OFL.txt`, 원주체, `wonju-outlined-chars.txt`)은 동결 중에 `android/`로 **복사**한다(ADR-0046). 원본은 제거 때 함께 없어진다.

### 3. Android 수준

| 항목 | 값 | 근거 |
|---|---|---|
| ABI | arm64-v8a만 | ADR-0015 그대로 |
| APK 크기 목표 | 100MB 이하, 설치 후 사용 공간은 재어 기록 | ADR-0015·0017 그대로 |
| **최소 API(minSdk)** | **26** (Android 8.0) | Unity 프로젝트 설정에 적혀 있던 값(`ProjectSettings.asset`의 `AndroidMinSdkVersion: 26`)과 같다 — 지원 기기 범위가 바뀌지 않는다. `res/font` 글꼴 리소스가 플랫폼 기능이 되는 수준으로 알려져 있다(`⚠️ 확인 필요`) |
| 대상 API(targetSdk)·compileSdk | 프로젝트 뼈대를 만드는 시점의 최신 안정판 | `⚠️ 확인 필요`: 숫자는 뼈대를 만들 때 공식 문서로 확인해 `architecture.md` §12.2에 적는다. 장터 배포 요구 조건도 배포 경로가 정해지면 확인한다 |
| 네이티브 빌드의 API 수준 | minSdk와 **같은 값**을 명시 | `build-native.sh`가 `cargo-ndk` 기본값에 기대지 않게 한다(ADR-0047) |

> ⚠️ 확인 필요: 교실 태블릿 기종 조사는 여전히 하지 않았다(ADR-0015의 같은 항목). 최소 API 26은 "이전과 같은 범위"라는 것 말고는 근거가 없다.
>
> ⚠️ 확인 필요: 쓰려는 도구(Android Gradle Plugin, Compose, NDK r29)가 요구하는 최소 API가 26 이하인지는 버전을 정할 때 확인한다.

### 4. 이 선회로 대체·반려되는 결정

**승인된 ADR** — 본문과 상태 줄은 고치지 않았다. 이 ADR(과 함께 제안한 ADR)이 승인으로 기록되면 상태 줄에 아래 표시를 단다.

| ADR | 처리 | 승계되는 것 |
|---|---|---|
| ADR-0007 (의존성) | 일부 대체 → ADR-0042 (`com.unity.nuget.newtonsoft-json`이 빠지고 Android 의존성 묶음이 들어온다) | Rust 의존성은 그대로 |
| ADR-0015 (Android 세부) | 일부 대체 → 이 ADR ("최소 API는 Unity 기본값", "Unity 플레이어 설정") | arm64-v8a만, 100MB |
| ADR-0023 (빌드 환경) | 일부 대체 → 이 ADR·ADR-0047 ("Unity 6000.6.11f1 고정", `.meta`, `Plugins/` 경로) | NDK r29로 Rust 빌드, `.so`·사전 DB는 커밋하지 않음 |
| ADR-0027 (기권은 승자 표시 없음) | 그대로. `IBattleStage` 언급만 뜻이 없어진다 | 원칙 전부(ADR-0044 §6) |
| ADR-0028 (세로 기본 + 가로 허용) | 일부 대체 → ADR-0044 (배치 2벌의 칸·수치 — §4~§6) | **세로 기본 + 가로 허용, 회전해도 대결 상태·입력 중 글자·타이머 유지**(사용자 결정)는 그대로 |
| ADR-0029 (3D 무대·URP) | 대체됨 → ADR-0044 | 없음 |
| ADR-0030 (3D 에셋 출처) | 대체됨 → ADR-0044 | "외부 에셋은 받는 것마다 라이선스를 확인하고 따로 승인"이라는 절차 |
| ADR-0031 (장난감 디오라마) | 대체됨 → ADR-0044 | 안전 원칙(피·부상·손상 없음, 무기 묘사 없음) — 풍선 연출 규칙으로 옮김. `CLAUDE.md` §6 문구가 바뀐다 |
| ADR-0032 (귀여운 UI 토큰·Jua·아이콘) | 대체됨 → ADR-0044(분위기·토큰의 틀), ADR-0046(글꼴) | 대비 4.5:1, 색만으로 구분하지 않음, 선수 색 + 글 |

**제안 상태였던 ADR 가운데 Unity 화면의 배치·에셋만 다룬 것** — 대상이 없어져 **반려(Rejected)** 로 표시했다(이 ADR과 같은 날, 상태 줄에 이전 상태와 까닭을 남겼다. 본문은 그대로다). 근거는 사용자의 선회 결정이다. 사용자가 선회를 거두면 상태 줄을 "제안"으로 되돌린다.

| ADR | 처리 | 승계되는 것 |
|---|---|---|
| ADR-0033 (칸 겹침 없음·접는 순서) | 반려 | "정보를 담은 칸은 겹치지 않는다", "허용 첫 글자는 항상 보인다" → ADR-0044 §2·§7 |
| ADR-0034 (연출 중 남은 시간 숨김) | 반려 | 내용 전부 → ADR-0044 §5 |
| ADR-0035 (가로 키보드 배치·회전 안내) | 반려 | "들어가지 않는 가로는 대결 화면만 세로 고정" → ADR-0044 §7 |
| ADR-0036 (세로 좁은 폭의 입력 줄) | 반려 | "입력 글자 4자 이상 보임" → ADR-0044 §7 |
| ADR-0038 (원주체, TMP 정적 에셋) | 반려 | 고정 문구 한정, 32dp 이상, 라이선스 확보가 출시 조건 → ADR-0046 |

**보류로 표시한 ADR** — ADR-0039(동물 테마)·ADR-0040(테마 고르기). 둘은 같은 날의 **사용자 요청**("귀여운 동물느낌으로", "설정에서 동물형태를 고를수 있게")에서 나왔다. 사용자가 새 화면의 분위기를 "매트한 모던 + 귀여움"으로 말했지만 동물 테마를 그만둔다고 말하지는 않았다. 그래서 architect가 반려로 정하지 않고 **상태를 "제안 — 보류"로** 두었다. Unity 구현분(코드로 그린 귀·마스코트, 설정 1쪽의 고르기)은 대상이 없어졌다.
- **사용자 결정 항목**: 새 클라이언트에 동물 테마를 둘 것인가. 권장: **MVP에는 두지 않는다**(새 화면의 틀 — 채팅·풍선 — 을 먼저 맞추고, 원하면 그 뒤에 "풍선 장면의 변형"(ADR-0045)과 함께 새 ADR로 설계한다). 두지 않기로 하면 ADR-0039·0040을 반려로 바꾼다.

**그대로 제안으로 남는 ADR**: ADR-0037(`WrongStartChar` 문구를 "이 글자로 시작해 볼까요?"로) — 문구의 결정이라 플랫폼과 무관하다. 근거에 든 Unity 배치만 뜻이 없어졌다. 새 화면에서도 허용 첫 글자가 안내의 "아래"에 있다고 보장하지 않으므로(ADR-0044 §3) 권장은 그대로다.

닉네임 목록: "토끼 → 수달"은 ADR-0039에 딸린 제안(테마 동물과 겹침)이고 승인되지 않았다. 새 클라이언트는 **승인된 목록**(고래, 병아리, 거북이, 딸기, 토끼, 포도, 펭귄, 다람쥐)으로 시작한다. Unity 코드에는 "수달"이 들어가 있으므로 옮길 때 주의한다. 동물 테마를 두기로 하면 그때 "수달"로 바꾼다.

### 5. 바뀌지 않는 불변식

P1~P9(`architecture.md` §1)는 문장의 "Unity"를 "클라이언트(Android)"로 읽어 그대로 적용한다. 특히:

- 판정·점수·승패·다음 첫 글자·남은 시간은 엔진의 이벤트·응답 값만 쓴다. Kotlin에서 끝글자 계산·두음법칙·사전 조회를 하지 않는다.
- 네이티브 호출은 한 곳(브리지 패키지)에서만. 화면은 인터페이스(`WordChainEngine`)에만 기댄다.
- 런타임 네트워크 호출 없음, 배포 APK에 네트워크 권한 없음(`check-apk-permissions.sh` 통과가 출시 조건 — 그대로).

## 결과

- 영향받는 문서: `docs/architecture.md`(§12 새 절, 머리말·§11에 표시 — 이번에 반영. §2·§3.3·§8·§9는 승인 뒤 옮긴다), `docs/ffi-contract.md`(§2.1·§3.1·§8.1의 C# 부분, §9·§10의 Unity 경로 — **승인 뒤 ② 계약 단계에서** `ffi-bridge`와 함께 고친다. JSON·C 함수·ABI는 그대로), `docs/decisions/README.md`(반영함), `CLAUDE.md` §2·§3.2·§4·§5·§6·§8·§9(문안은 ADR-0047 — 오케스트레이터가 승인 뒤 고친다).
- 영향받는 코드: 새 `android/` 프로젝트, 새 크레이트 `wordchain-jni`(ADR-0043), `scripts/`. `unity/`는 고치지 않는다.
- 추가/수정할 테스트: Unity EditMode 시험 가운데 화면과 무관한 것을 Kotlin 단위 시험으로 옮긴다(목록은 `architecture.md` §12.8·§12.9). 게이트는 `cargo test --workspace` + Android 단위 시험.
- 되돌리기 비용: 동결 중에는 낮다(`unity/`가 그대로 있다). 제거 뒤에는 높다 — 그래서 제거에 조건을 달았다.

## 이 ADR이 결정하지 않는 것

- 앱 식별자(`applicationId`). Unity 프로젝트에는 자리 표시 값(`com.example.wordchainbattle`)이 들어 있었다. **사용자가 정한다**(ADR-0047 §1).
- 배포 경로(장터 / 직접 설치), 서명 키의 보관.
- 팀전, 기기 2대, AI 상대(`CLAUDE.md` §8의 미결정 그대로).
