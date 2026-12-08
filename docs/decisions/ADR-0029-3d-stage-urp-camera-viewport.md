# ADR-0029: 대결 무대는 3D — URP 도입, 카메라 화면 영역으로 uGUI와 겹치고, `IBattleStage`는 그대로 둔다

- 상태: 대체됨(Superseded by [ADR-0044](ADR-0044-battle-presentation-chat-log-and-balloons.md)) — 2026-12-07: 네이티브 Android 선회(ADR-0041)로 3D 무대·URP가 없어졌다. 이전 상태: 승인(Accepted)
- 날짜: 2026-12-04
- 결정자: 사용자 결정 (2026-12-04, 오케스트레이터 전달 — 권장안 승인. 시험 빌드 뒤 Built-in으로 돌아가는 조건 유지)
- 관련 요구사항: R1 (대결 종목), R2 (타격 연출), R6 (저사양 기기, 오프라인, 용량)
- 관련 ADR: [ADR-0007](ADR-0007-dependencies.md)(의존성), [ADR-0015](ADR-0015-android-abi-min-api-app-size.md)·[ADR-0017](ADR-0017-app-size-target-measured-on-apk.md)(APK 100MB), [ADR-0023](ADR-0023-build-environment-ndk-r29-unity-version-artifacts-not-committed.md)(Unity 6000.6.11f1), [ADR-0027](ADR-0027-forfeit-result-shows-no-winner.md)(승자 없는 종료), [ADR-0028](ADR-0028-portrait-default-landscape-allowed.md)(세로 배치, 무대 영역), [ADR-0030](ADR-0030-3d-asset-sources.md)(에셋 출처), [ADR-0031](ADR-0031-toy-diorama-visual-tone-and-safety.md)(표현 수준)

## 맥락

사용자 요청(2026-12-04): "유니티를 쓰니 3d 형태의 모델링으로", "각 에셋들은 좀더 사실적이게".

지금 상태(저장소에서 확인한 사실):

- 렌더 파이프라인: **Built-in**. `GraphicsSettings.asset`의 `m_CustomRenderPipeline`이 비어 있고 `Packages/manifest.json`에 URP 패키지가 없다.
- 색 공간: **Gamma**(`ProjectSettings.asset`의 `m_ActiveColorSpace: 0`).
- 최소 API: 26. 그래픽 API 목록은 비어 있다(Unity 자동 선택).
- 탱크 무대 `TankStage`는 uGUI 도형(`RectTransform`, `Image`)으로 그린다. `IBattleStage`의 네 메서드를 구현한다.
- 3D 내용은 아직 하나도 없다. 그래서 파이프라인을 고르는 비용이 지금 가장 작다.

지켜야 할 것: 종목은 연출일 뿐이고 규칙에 영향을 주지 않는다(`CLAUDE.md` §2.1의 4). 판정은 Rust, 화면은 표시만.

## 결정 기준

- "사실적인 재질·조명"(ADR-0031의 장난감 디오라마)을 낼 수 있는가
- 저사양 태블릿의 프레임 속도, 발열
- APK 크기(지금 약 45MB — 오케스트레이터 전달, 목표 100MB)
- 새 의존성의 수와 되돌리기 비용
- 테스트: 연출 상태를 EditMode에서 확인할 수 있는가

## 대안 1 — 렌더 파이프라인

### A. Built-in 유지 (새 패키지 없음)
- 장점: 의존성이 늘지 않는다. 지금 빌드가 그대로다. Standard 셰이더로 PBR 재질은 된다.
- 단점: 모바일용 최적화(일괄 처리, 품질 조절)를 손으로 해야 한다. 앞으로의 지원이 불확실하다(아래 확인 필요).

### B. URP 도입 (권장)
- `com.unity.render-pipelines.universal`을 더한다(Unity 공식 패키지). 딸려 오는 패키지(core, shader graph 등)가 있다.
- 장점: 모바일을 겨냥한 파이프라인이다. 그림자·렌더 배율·후처리를 품질 등급별 설정 파일로 조절한다. 3D 내용이 없는 지금 바꾸면 옮길 재질이 없다.
- 단점: 새 의존성. APK가 커진다(얼마인지 모름). uGUI·TextMeshPro 화면이 그대로 보이는지 확인해야 한다.

> ⚠️ 확인 필요:
> - Unity 6000.6에서 Built-in 파이프라인이 "지원 종료 예정"으로 분류됐는지 — 그렇게 발표됐다고 알려져 있으나 확인하지 않았다. **이것을 결정 근거로 쓰지 않는다.** 에디터와 공식 문서에서 확인해 이 ADR에 적는다.
> - URP 패키지의 버전(에디터 6000.6.11f1에 맞는 값), 딸려 오는 패키지 목록, 라이선스 표기 의무 — 패키지를 넣을 때 `manifest.json`·`packages-lock.json`과 패키지의 라이선스 파일로 확인해 `architecture.md` §3.3에 적는다.
> - URP를 넣었을 때의 APK 증가량, 지금 uGUI 화면의 변화 — 시험 빌드로 잰다(아래 "사전 확인").

## 대안 2 — 3D 화면과 uGUI를 겹치는 방법

### V1. 3D 카메라의 화면 영역(viewport)을 무대 칸에 맞춤 + UI는 지금처럼 Screen Space - Overlay (권장)
- 무대 칸(ADR-0028의 무대 줄 — 세로·가로 배치 모두)의 화면 좌표를 카메라의 화면 영역으로 넣는다. 무대가 접히거나 가려진 동안에는 3D 카메라를 끈다. UI 캔버스는 지금 그대로(`DpCanvasScaler` 유지).
- 장점: 추가 텍스처 메모리가 없다. UI 코드가 거의 그대로다. 무대가 펼쳐질 때(ADR-0028)는 영역 값만 바꾼다.
- 단점: 무대 칸은 사각형이어야 한다(둥근 모서리는 그 위에 UI 테두리 그림을 덮어 만든다). 무대 밖 영역은 UI의 불투명 배경이 덮어야 한다.

### V2. RenderTexture에 그려 UI의 `RawImage`로 표시
- 장점: 무대를 UI 요소처럼 다룬다(둥근 마스크, 움직임). 해상도를 낮춰 그릴 수 있다.
- 단점: 텍스처 메모리와 한 번의 복사 비용. 계단 현상 처리를 따로 맞춰야 한다.

### V3. 캔버스를 Screen Space - Camera로 바꿈
- 장점: UI와 3D가 한 카메라에 있다(3D 물체가 UI 앞에 나올 수 있다).
- 단점: `DpCanvasScaler`와 모든 화면의 배율을 다시 맞춰야 한다. 얻는 것이 지금은 필요 없다.

## 결정

**B(URP) + V1(카메라 화면 영역)** — 승인(2026-12-04). 색 공간은 **Linear**로 바꾼다. `IBattleStage`는 바꾸지 않는다.

URP를 권장하는 까닭은 품질 등급 조절과 모바일 그림자 설정을 설정 파일로 다룰 수 있고, 옮길 3D 내용이 없는 지금이 가장 싸기 때문이다. 다만 **사전 확인(아래)에서 APK 증가나 기기 호환 문제가 크면 A(Built-in)로 돌아간다** — 무대 구조(V1, 조명 원칙, 성능 목표)는 두 파이프라인에서 같다.

### 1. 구조

```
Battle 장면
├── UI 캔버스 (Screen Space - Overlay, DpCanvasScaler)   ← 지금 그대로
│     └── 무대 칸(StageViewport, RectTransform)          ← 비어 있는 구멍. 위치만 알려 준다
└── StageRoot (3D)
      ├── StageCamera        ← 화면 영역 = 무대 칸의 화면 좌표
      ├── 조명 (주 조명 1개)
      └── <종목>Stage (IBattleStage 구현, 3D 물체)
```

- `IBattleStage`의 네 메서드(`OnMatchStarted`, `OnAttackHit`, `OnRoundReset`, `OnMatchEnded`)와 "같은 값으로 두 번 불려도 같은 화면" 규칙은 그대로다. 승자 없는 종료(ADR-0027)의 전달 방식도 지금과 같다.
- 바뀌는 것은 **스테이지를 만드는 쪽**뿐이다: 지금은 `TankStage.Create(RectTransform parent)`로 UI 안에 만든다. 앞으로는 `BattleStageRegistry`가 3D 스테이지를 `StageRoot` 아래에 만든다. 인터페이스가 아니라 생성 코드의 변경이다.
- 스테이지는 엔진을 부르지 않는다(지금과 같음). 3D 물리(충돌·중력 시뮬레이션)로 **결과를 정하지 않는다** — 날아가는 물풍선은 정해진 길을 따라 움직이는 연출이다.
- 무대 안의 글자("철퍽!" 같은 의성어)는 UI 캔버스에 띄우고 3D 위치를 화면 좌표로 바꿔 붙인다. 최소 글자 크기(§9.1)를 지킨다.
- **연출 상태와 그리기를 나눈다**: (hits, hitsToWin, 종료 종류) → "얼룩 몇 개, 풍선 터짐 여부, 기울기" 같은 상태 값은 순수 함수로 두고 EditMode에서 확인한다(지금의 `TankStage.SplatCount`와 같은 방식). 3D 물체는 그 값을 그리기만 한다.

### 2. 조명·그림자 (제안값 — 실기기에서 재고 고친다)

| 항목 | 기준 |
|---|---|
| 조명 | 실시간 방향 조명 **1개**. 점·스폿 실시간 조명 없음 |
| 그림자 | 주 조명의 부드러운 그림자 하나(단계 1개, 짧은 거리). 낮은 품질 등급에서는 끄고 물체 아래 둥근 그림자 그림으로 대신한다 |
| 주변광·반사 | 미리 만든 작은 큐브맵 하나(플라스틱·나무의 윤기용). 실시간 반사 없음 |
| 후처리 | 기본은 **없음**. 디오라마의 "배경 흐림"은 후처리가 아니라 **미리 흐리게 만든 배경 그림**으로 낸다 |
| 품질 등급 | 2단계(보통/낮음). 시작할 때 기기 정보로 고르고, 설정 화면에 노출하지 않는다 |
| 색 공간 | Linear. `⚠️ 확인 필요`: 대상 기기에서의 지원(그래픽 API), 바꾼 뒤 UI 색·대비가 달라지는지 — 대비 검사 테스트(ADR-0032)로 확인 |

### 3. 성능 목표 (제안값)

| 항목 | 목표 |
|---|---|
| 프레임 속도 | 보통 등급 60fps, **하한 30fps**(낮음 등급). 입력 중(무대가 작거나 접힘)에도 같다 |
| 화면에 보이는 삼각형 | 무대 하나에 5만 개 이하 |
| 그리기 호출 | 60회 이하(UI 제외) |
| 텍스처 | 한 장 1024² 이하(무대당 합계 16MB 이하, 압축 뒤), 모바일 압축 형식 |
| 뼈대 애니메이션 | 가능하면 쓰지 않는다(장난감은 단단한 물체 — 이동·회전·늘어남으로 연출). 쓰면 무대당 2개 이하 |
| 입자 | 한 번에 200개 이하(물감 방울) |

- 프레임 속도는 규칙에 영향을 주지 않는다. 시간은 Unity가 `Tick(elapsed_ms)`로 넘기고(상한 250ms — `ffi-contract.md` §13의 6) 판정은 엔진이 한다. 프레임이 떨어져도 남은 시간 계산은 같다.

> ⚠️ 확인 필요: "저사양 태블릿"의 기준 기기가 정해져 있지 않다(교실 태블릿을 조사하지 않음 — ADR-0015). 위 수치는 architect의 제안이며 잰 값이 아니다. 기준 기기를 정하면 그 기기에서 재고 고친다.

### 4. 용량

- `architecture.md` §8.2의 "종목당 5MB" 예산은 **그대로** 둔다. 1차 탱크 무대는 코드로 조립하므로(ADR-0030) 모델 파일이 거의 없다.
- URP로 늘어나는 크기는 "Unity 런타임" 항목(25MB 예산)에 넣어 잰다.

### 5. 사전 확인 (구현 전에 `unity-client`가 하는 짧은 시험)

1. URP를 넣고 색 공간을 Linear로 바꾼 빈 무대(정육면체 2개 + 조명 + 그림자)로 APK를 만들어 **크기 증가**를 잰다.
2. 지금 uGUI 화면(글자, 버튼, 입력창)이 그대로 보이는지 본다.
3. 실기기(지금 가진 폴드)에서 프레임 속도를 잰다. `scripts/check-apk-permissions.sh`가 통과하는지(새 패키지가 권한을 더하지 않는지) 본다.
4. 결과를 이 ADR의 "측정" 절과 `architecture.md` §8.2에 적는다. 문제가 크면 A로 돌아간다.

## 결과

- 새 의존성(승인 시): `com.unity.render-pipelines.universal`과 그에 딸린 Unity 패키지. `architecture.md` §3.3 표에 버전·라이선스와 함께 적는다. 다른 패키지(ProBuilder, Cinemachine, 트윈 라이브러리, glTF 가져오기 등)는 **넣지 않는다**(필요해지면 별도 ADR).
- 영향받는 문서: `docs/architecture.md` §2(Unity 쪽 구조), §3.3, §8.2, §9. `.claude/skills/battle-mode/SKILL.md`(디렉터리·"만화풍" 문구 — 오케스트레이터).
- 영향받는 코드(`unity-client`): `Packages/manifest.json`, `ProjectSettings`(파이프라인, 색 공간, 품질), `BattleStageRegistry`, `BattleScreen`(무대 칸 → 카메라 영역), `Stages/TankStage`(3D로 다시 작성), `Editor/WordChainMenu.cs`.
- 추가/수정할 테스트(EditMode): 연출 상태 순수 함수(타격 0~N, `hits_to_win` 3·5, 승자 있음/없음, 같은 값 두 번), 가짜 이벤트 순서로 3D 스테이지가 예외 없이 도는지, 무대 칸 → 카메라 영역 계산.
- 되돌리기 비용: 파이프라인은 3D 재질이 늘수록 커진다(지금은 작다). V1 ↔ V2는 작다(무대 호스트만 바꿈). 엔진·계약·ABI에는 영향이 없다.

## 측정 (사전 확인 뒤 채운다)

| 측정일 | 항목 | 값 | 기기 |
|---|---|---|---|
| — | URP 도입 전후 APK 크기 | — | — |
| — | 빈 무대 프레임 속도 | — | — |
