# ADR-0023: 빌드 환경 — NDK r29, Unity 6000.6.11f1 고정, 빌드 산출물은 커밋하지 않음

- 상태: 승인(Accepted) — r29의 적용 범위 확정(2026-12-04, 사용자 결정): **Rust 네이티브 빌드(`build-native.sh`)에만** 쓴다. 아래 "보충" 절. **일부 대체됨(2026-12-07) → [ADR-0041](ADR-0041-client-pivot-unity-to-native-android.md)·[ADR-0047](ADR-0047-android-project-layout-build-scripts-agents.md)** (Unity 버전 고정·`Plugins/`·`.meta` 부분). NDK r29·산출물 비커밋은 그대로
- 날짜: 2026-12-04
- 결정자: 사용자 결정 (2026-12-04, 오케스트레이터 전달)
- 관련 요구사항: R6
- 관련 ADR: [ADR-0001](ADR-0001-target-platform-android-only.md), [ADR-0007](ADR-0007-dependencies.md)(`cargo-ndk`),
  [ADR-0011](ADR-0011-dictionary-build-pipeline-two-stage.md)(결정론적 사전 빌드),
  [ADR-0015](ADR-0015-android-abi-min-api-app-size.md)(최소 API는 Unity 기본값)

## 맥락

계약 단계에서 빌드 환경 세 가지가 미결정으로 남아 있었다(`docs/ffi-contract.md` §10·§13 끝).
어느 NDK로 네이티브 라이브러리를 빌드할지, Unity 에디터 버전을 고정할지, `.so`·`.meta`·사전 DB를 git에 넣을지다.

## 결정 기준

- 다시 만들 수 있는가(같은 입력 → 같은 산출물), 저장소 크기, 설치·관리 비용, 라이선스(사전 DB는 CC BY-SA 데이터의 가공물).

## 대안

### NDK
- **A. 개발 PC에 이미 설치된 NDK r29 (`~/Android/Sdk/ndk/29.0.14206865`)** — 새로 설치할 것이 없다. Unity가 함께 주는 것과 버전이 다르다.
- B. Unity 내장 NDK r27c — Unity 빌드와 같은 툴체인이다. 스크립트가 Unity 설치 경로에 묶인다.

### Unity 버전
- **A. 6000.6.11f1로 고정** — 개발 PC에 설치된 버전이다. 최소 API의 "Unity 기본값"(ADR-0015)이 한 숫자로 정해진다.
- B. 고정하지 않음 — 버전마다 기본 최소 API와 패키지 동작이 달라질 수 있다.

### 산출물 커밋
- **A. 커밋하지 않고 다시 만든다** — `.so`·`.meta`는 `./scripts/build-native.sh`, 사전 DB는 `/dict-db-rebuild`로 만든다.
  저장소가 작고, 옛 플러그인이 섞일 일이 줄어든다. 저장소를 받은 직후에는 두 가지를 먼저 실행해야 한다.
- B. 커밋한다 — 받자마자 Unity가 열린다. 약 25MB의 이진 파일이 이력에 쌓이고 소스와 어긋날 수 있다.

## 결정

1. **네이티브 라이브러리(Rust, `cargo-ndk`)는 NDK r29(`~/Android/Sdk/ndk/29.0.14206865`)로 빌드한다.** Unity 내장 r27c는 쓰지 않는다.
2. **Unity 에디터는 6000.6.11f1로 고정한다.**
3. **`.so`, 그 `.meta`, 사전 DB(`StreamingAssets/dict/`)는 git에 커밋하지 않는다.** `.gitignore`에 반영됐다. 스크립트와 `/dict-db-rebuild`로 다시 만든다.

> ⚠️ 확인 필요: Unity 6000.6.11f1의 Android(IL2CPP) 빌드 자체가 r29를 받아들이는지는 확인하지 않았다.
> 이 결정이 확실히 덮는 범위는 `build-native.sh`가 쓰는 NDK다. Unity 쪽 NDK 설정을 r29로 바꿀지는 첫 APK 빌드 때 확인한다.
>
> ⚠️ 확인 필요: r29에서 16KB 페이지 정렬에 따로 링커 설정이 필요한지, 설치된 Rust 툴체인이 r29를 지원하는지, Unity 6000.6.11f1의 기본 최소 API 숫자.

## 결과

- 영향받는 문서: `docs/ffi-contract.md` §10·§12·§13(반영함), `docs/architecture.md` §8.1(반영함), `docs/decisions/README.md`.
- 영향받는 코드: `scripts/build-native.sh`(`ffi-bridge` — NDK 경로는 환경 변수 `ANDROID_NDK_HOME`으로 받고 기본값을 위 경로로, 버전이 r29가 아니면 실패),
  `.gitignore`(반영됨).
- `.meta`를 커밋하지 않으므로 플러그인 가져오기 설정(대상 플랫폼·CPU)은 **`Scripts/Bridge/Editor/`의 스크립트가 매번 적용**해야 한다(`docs/ffi-contract.md` §10).
- 추가/수정할 검사: 스크립트의 NDK 버전 확인, 산출물 크기·SHA-256 출력(ADR-0017).
- 되돌리기 비용: 낮다(스크립트의 경로와 `.gitignore`만 고친다).

## 보충 (2026-12-04, 사용자 결정 — 오케스트레이터 전달): r29의 적용 범위

위 본문은 그대로 두고, 결정 1의 범위를 확정한다.

- **NDK r29는 Rust 네이티브 라이브러리 빌드(`./scripts/build-native.sh`, `cargo-ndk`)에만 쓴다.**
- **Unity의 APK 빌드(IL2CPP)가 쓰는 NDK는 이 ADR이 정하지 않는다.** Unity 쪽 NDK 설정을 r29로 바꾸라는 결정이 아니다.
- Unity 6000.6.11f1의 APK 빌드가 r29로 만든 `.so`를 받아들이는지, Unity 쪽 NDK를 따로 맞춰야 하는지는 **첫 APK 빌드 때 확인한다.**
  그때 문제가 드러나면 새 ADR로 정한다(대안 B — Unity 내장 NDK로 네이티브 빌드 — 가 다시 후보가 된다).

위 `⚠️ 확인 필요` 두 항목 가운데 첫째의 "Unity 쪽 NDK 설정을 r29로 바꿀지"는 이 보충으로 닫혔다(바꾸지 않는다, 범위 밖).
"받아들이는지"의 확인은 남아 있다.
