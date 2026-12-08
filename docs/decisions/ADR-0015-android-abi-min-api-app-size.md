# ADR-0015: Android 세부 — arm64-v8a만 지원, 최소 API는 Unity 기본값, 앱 용량 목표 100MB 이하

- 상태: 승인(Accepted) — 용량을 재는 기준은 [ADR-0017](ADR-0017-app-size-target-measured-on-apk.md)에서 확정(APK 크기). **일부 대체됨(2026-12-07) → [ADR-0041](ADR-0041-client-pivot-unity-to-native-android.md)** (최소 API: Unity 기본값 → 26). 보완 → [ADR-0053](ADR-0053-min-sdk-31-for-ble-proximity.md) (26 유지, BLE 대결은 API 31 이상에서만 보임), [ADR-0054](ADR-0054-ble-permissions-offline-policy-and-kid-safety.md) (블루투스 세 권한). arm64-v8a·100MB는 그대로
- 날짜: 2026-12-04
- 결정자: 사용자 결정 (2026-12-04, 오케스트레이터 전달. `CLAUDE.md` §8에 반영됨)
- 관련 요구사항: R6 (교실 태블릿, 오프라인)
- 관련 ADR: [ADR-0001](ADR-0001-target-platform-android-only.md)(Android 전용 — **이 ADR이 그 "결정하지 않는 것" 중 최소 API·32비트·용량 목표를 채움**), [ADR-0002](ADR-0002-dictionary-storage-sqlite.md)(사전 DB 번들·첫 실행 복사), [ADR-0010](ADR-0010-allowed-word-scope.md)(DB 행 수)

## 맥락

ADR-0001은 Android 전용과 필수 ABI(arm64-v8a)까지만 정하고, 최소 API 레벨, 32비트(armeabi-v7a) 지원,
앱 용량 목표를 미결정으로 남겼다. 이 값들이 있어야 `scripts/build-native.sh`의 빌드 대상, Unity 플레이어 설정,
사전 DB의 크기 예산이 정해진다. 사전 3종 통합(ADR-0009)으로 앱 DB가 약 22MB가 되어 용량 기준도 필요해졌다.

## 결정 기준

- 구현·테스트 비용(빌드 대상 수, 검증할 기기 종류)
- 교실 태블릿에서 설치·실행 가능한가
- 용량(설치 파일 크기, 기기 저장 공간)

## 대안

### ABI

| 선택지 | 평가 |
|---|---|
| **arm64-v8a만 (채택)** | 빌드 대상 1개. `rusqlite bundled`의 C 컴파일도 한 번. 32비트 전용 기기에서는 설치되지 않는다 |
| arm64-v8a + armeabi-v7a | 구형 32비트 태블릿 지원. 빌드·테스트가 두 배, `.so`가 두 개 들어가 용량이 늘어난다 |

### 최소 API 레벨

| 선택지 | 평가 |
|---|---|
| **Unity 기본값 (채택)** | 따로 관리할 값이 없다. Unity가 지원하는 범위를 그대로 따른다 |
| 특정 값으로 낮춤/높임 | 기기 조사에 근거해야 한다. 근거 자료(교실 태블릿 기종)가 없다 |

### 용량 목표

| 선택지 | 평가 |
|---|---|
| 목표 없음 | 그림·소리 자산이 늘어도 기준이 없다 |
| **100MB 이하 (채택)** | 사전 DB(약 22MB)를 넣고도 연출 자산에 여유가 있다 |
| 더 작은 목표(예: 50MB) | 대결 종목 3~4종의 자산에 제약이 크다 |

## 결정

1. **arm64-v8a만 지원**한다. 32비트(armeabi-v7a)는 **지원하지 않는다.**
2. **최소 API 레벨은 Unity 기본값**을 쓴다.
3. **앱 전체 용량 목표는 100MB 이하**다. 참고 수치: 앱 DB 약 22MB, APK 안에서 압축되면 약 7MB.

### 기록 시 보완한 세부 (사용자 결정 범위 밖 — 계약·구현 단계에서 확정)

- "Unity 기본값"은 **프로젝트에 쓰는 Unity 에디터 버전의 플레이어 설정에서 최소 API 레벨을 바꾸지 않는다**는 뜻으로 기록한다.
  실제 숫자는 Unity 버전에 따라 정해지므로, Unity 버전을 정한 뒤 `docs/architecture.md`의 플랫폼 절에 숫자를 적는다.
- Unity 플레이어 설정: IL2CPP, 대상 아키텍처는 ARM64만 켠다(ARMv7 끔).
- `scripts/build-native.sh android`는 `aarch64-linux-android`만 빌드한다. `Plugins/Android/libs/armeabi-v7a/`는 만들지 않는다.
  에디터 Play 모드용 호스트 빌드(ADR-0001)는 그대로다.
- `ffi-contract` 스킬 §5 빌드 표의 "구형 32비트 기기(선택)" 행은 이 결정과 맞지 않으므로 지워야 한다(오케스트레이터).
- **용량을 재는 기준(제안)**: 목표 100MB는 **설치 파일(APK) 크기**에 적용하고, 첫 실행 복사(ADR-0002) 뒤의
  **기기 사용 공간(설치된 앱 + 복사된 사전 DB)** 은 따로 재어 기록한다. 사전 DB는 복사 뒤 압축되지 않은 크기 그대로 한 번 더 공간을 쓴다.
  어느 쪽에 100MB를 적용할지는 사용자 확인이 필요하다(아래).
- 빌드할 때 APK 크기와 사전 DB 크기를 출력해 목표 초과를 바로 알 수 있게 하는 것을 제안한다(ffi-bridge / unity-client).

> ⚠️ 확인 필요: "약 22MB"는 명사 430,317행만 넣고 잰 값이다(`docs/dictionary-data.md` §6.4, 덮개 인덱스 포함 시 22.9MB).
> 명사가 아닌 표제어를 넣기로 했으므로(ADR-0010) 실제 크기는 더 크다. 아직 재지 않았다.

> ⚠️ 확인 필요: "APK 안 압축 시 약 7MB"는 zip(deflate 9)으로 잰 값이다. Unity의 Android 빌드에서 `StreamingAssets`가
> APK 안에서 실제로 압축되는지는 확인되지 않았다(`docs/dictionary-data.md` §6.4).

> ⚠️ 확인 필요: Unity 기본 최소 API 레벨의 실제 숫자, 앱 장터에 올릴 경우 요구되는 대상 API·ABI 조건은
> Unity 버전과 배포 경로가 정해진 뒤 공식 문서에서 확인한다. 이 ADR의 근거로 쓰지 않았다.

> ⚠️ 확인 필요: 교실 태블릿 기종 조사는 하지 않았다. 32비트 전용 기기나 Unity 기본 최소 API보다 낮은 기기가 있으면 그 기기에서는 쓸 수 없다.

### 이 ADR이 결정하지 않는 것

- Unity 에디터 버전
- 100MB를 설치 파일 크기에 적용할지, 설치 뒤 기기 사용 공간에 적용할지
- 네이티브 산출물(`.so`)과 사전 DB를 git에 커밋할지(ADR-0001·0002의 남은 미결정)
- 배포 경로(장터 / 직접 설치)

## 결과

- 영향받는 문서
  - `docs/architecture.md`: 플랫폼 절(ABI, 최소 API, 용량 예산표: 사전 DB / 네이티브 라이브러리 / 종목별 자산)
  - `docs/ffi-contract.md`: 빌드 표(arm64-v8a, Editor 호스트만)
  - `.claude/skills/ffi-contract/SKILL.md` §5: 32비트 행 삭제(오케스트레이터)
  - ADR-0001: 상태 줄에 "미결정 항목 확정 → ADR-0015" 표시(본문은 수정하지 않음)
- 영향받는 코드/크레이트
  - `scripts/build-native.sh`(ffi-bridge): 대상 1종
  - Unity 플레이어 설정(unity-client / ffi-bridge)
  - 대결 종목 자산(unity-client): 용량 예산 안에서 제작
- 추가/수정할 테스트
  - 빌드 산출물에 `arm64-v8a` 라이브러리만 들어 있는지
  - APK 크기와 첫 실행 뒤 사용 공간 측정(수동 체크리스트로 시작)
  - 실제 arm64 태블릿에서 설치 → 사전 복사 → 대결 1판 스모크 테스트
- 되돌리기 비용: 낮음~중간. 32비트 추가는 빌드 대상·플러그인 폴더 추가로 끝나지만 테스트 기기가 늘어난다.
  추가 시 새 ADR을 쓴다.
