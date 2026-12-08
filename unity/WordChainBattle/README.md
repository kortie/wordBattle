# WordChainBattle (Unity 클라이언트)

Unity 6000.6.11f1(ADR-0023). 화면과 탱크 연출은 모두 **코드로** 만든다. 장면에는 카메라와 화면 컴포넌트 하나만 있다.
판정·점수·승패·다음 시작 글자는 Rust 엔진(`IWordChainEngine`)이 정하고, 이 프로젝트는 보여 주기만 한다.

## 1. 처음 열 때 (한 번만)

1. Unity Hub에서 이 폴더(`unity/WordChainBattle`)를 연다. `Packages/manifest.json`의 패키지(Newtonsoft Json, Test Framework, uGUI)를 받는다.
2. **TextMeshPro 기본 자원**: `Window > TextMeshPro > Import TMP Essential Resources`.
3. **한글 글꼴(Noto Sans KR, SIL Open Font License 1.1)** — 저장소에는 글꼴 파일을 넣지 않았다.
   1. Google Fonts의 Noto Sans KR 배포본에서 `NotoSansKR` 글꼴 파일(보통·굵게)을 받는다. 라이선스 파일(OFL.txt)도 같이 둔다.
   2. 글꼴 파일을 `Assets/Fonts/`에 넣는다.
   3. 글꼴 파일을 오른쪽 클릭 → `Create > TextMeshPro > Font Asset > SDF`.
   4. 만든 글꼴 자원의 Inspector에서 **Atlas Population Mode = Dynamic**으로 둔다(완성형 11,172자를 미리 굽지 않고 쓸 때 만든다 — architecture.md §9.2).
      Multi Atlas Textures를 켠다.
   5. 이름을 `NotoSansKR SDF`로 하고 **`Assets/Resources/Fonts/NotoSansKR SDF.asset`** 자리로 옮긴다.
      코드가 `Resources.Load("Fonts/NotoSansKR SDF")`로 찾는다. 없으면 TMP 기본 글꼴을 쓰고 경고를 한 번 남긴다(한글이 네모로 보인다).
   6. 굵은 글씨를 진짜 굵은 글꼴로 쓰려면 Bold 파일로 만든 자원을 이 자원의 Font Weights 표(700)에 넣는다. 안 넣으면 TMP가 흉내 낸 굵기로 그린다.
4. **프로젝트 설정**: 메뉴 `Tools > WordChain > Apply Project Settings`.
   - 가로 화면만, Android IL2CPP + arm64(ADR-0015), 인터넷 권한 강제 끔.
     그 설정만으로는 부족하고, Bridge의 `OfflineManifestPostprocessor`가 지운다. 배포 APK는 `./scripts/check-apk-permissions.sh <apk>`로 확인한다.
   - Active Input Handling을 `Input Manager (Old)`로 둔다(이미 Old나 Both면 그대로). 바뀌면 **에디터를 다시 켠다**.
     화면들이 `StandaloneInputModule`을 쓰기 때문이다.
5. **장면 만들기**: 메뉴 `Tools > WordChain > Build Scenes`.
   `Assets/Scenes/{Title,Setup,Battle,Result}.unity`를 만들고 Build Settings 순서(Title이 처음)를 맞춘다. 장면 파일은 손으로 고치지 않고 다시 만든다.

## 2. 네이티브 라이브러리와 사전

- 에디터 Play: `./scripts/build-native.sh editor` → `Assets/Plugins/Editor/`(빌드 산출물, 직접 고치지 않는다).
- Android: `./scripts/build-native.sh android` → `Assets/Plugins/Android/`.
- 사전 DB: `core`에서 `cargo run --release -p dict-builder -- all --out ../unity/WordChainBattle/Assets/StreamingAssets/dict`.
- .so와 사전 DB는 커밋하지 않는다(ADR-0023).

라이브러리나 사전이 없으면 시작 화면에 "어른에게 알려 주세요" 문구와 "다시 해 보기" 버튼이 나온다(로그에는 실패 종류만 남긴다).

## 3. 화면 흐름

`Title`(엔진 준비 → 시작하기 / 자료 출처) → `Setup`(선수·종목 → 규칙 → 금지 단어·카테고리) → `Battle` → `Result`(한 번 더 / 설정 바꾸기 / 처음으로).
어느 장면에서 Play를 눌러도 `AppRoot`가 생기고, 엔진이 준비되지 않았으면 Title로 간다.

## 4. 코드 구조 (asmdef)

| 어셈블리 | 폴더 | 내용 |
|---|---|---|
| `WordChainBattle.Bridge` | `Scripts/Bridge` | ffi-bridge 소유. `IWordChainEngine`, 명령·이벤트, 가짜 엔진 |
| `WordChainBattle.Battle` | `Scripts/Battle` | `IBattleStage`, `TankStage`, 화면 공통 도구(`Ui`, `UiSizes`, `DpCanvasScaler`, `KoreanFont`) |
| `WordChainBattle.Game` | `Scripts/Game` | 흐름(MonoBehaviour 없음): `BattleSession`, `MatchSetup`, `TickClock`, `EngineStartup`, `GameText`(모든 문구) |
| `WordChainBattle.Input` | `Scripts/Input` | `WordInputBox`(TMP 입력창) |
| `WordChainBattle.UI` | `Scripts/UI` | `AppRoot`, 화면 4개 |
| `WordChainBattle.EditorTools` | `Scripts/Editor` | 위 메뉴 |

- 흐름은 `Game` 어셈블리에 있어 `FakeWordChainEngine`으로 EditMode 테스트할 수 있다(테스트 폴더는 qa-rules 소유).
- 아이에게 보이는 문구는 `GameText` 한 곳에만 있다. 거절 문구는 `docs/game-rules.md` §9와 글자 그대로 같아야 한다.
- 글자 크기는 `UiSizes`(architecture.md §9.1의 최솟값 이상). dp는 `DpCanvasScaler`가 화면 dpi/160으로 맞춘다.

## 5. 테스트

```bash
Unity -batchmode -projectPath unity/WordChainBattle -runTests -testPlatform EditMode
```

## 6. 글꼴 넣은 뒤 확인할 것

글꼴 파일(Noto Sans KR)이 아직 없어서 아래는 확인하지 못했다. 글꼴 자원을 넣은 뒤(§1-3) 확인한다.

- **크레딧(할 일)**: 지금 자료 출처 화면에는 글꼴 줄이 없다(`GameText.FontCredits`가 비어 있다 — 추정으로 쓰지 않는다).
  글꼴을 넣을 때 architecture.md §3.3 "글꼴 추가 시 할 일"을 따른다:
  1. 받은 배포본의 `OFL.txt`를 글꼴 파일과 함께 둔다.
  2. 그 `OFL.txt`의 저작권 줄을 글자 그대로 루트 `THIRD_PARTY_NOTICES.md`의 글꼴 절에 옮긴다(오케스트레이터).
  3. `GameText.FontCredits`에 2번과 같은 문구를 넣는다(주석 "임시: 글꼴 배포본의 OFL.txt로 교체" 자리).
  4. OFL 전문을 앱에 싣는 방법을 정한다.
- **기호가 네모로 보이지 않는지**: 화면에서 쓰는 한글 밖의 기호는 `★`(공격 성공·대결 끝 배지), `!`(거절 안내 배지),
  `→`(이어 온 단어, 두음법칙 설정 글자), `「」`(자료 출처), `·`(카테고리 이름, 자료 출처), `/`(공격 성공 "1 / 3"). 그림 문자(이모지)는 쓰지 않는다.
- **줄 높이**: 대결 화면 안내 판은 Noto Sans KR의 줄 높이(글자 크기 × 약 1.45)로 계산했다(`BattleScreen.cs` 맨 위 주석).
  960×600dp에서 가장 긴 안내(`DeadEndOnFirstMove` 문구 2줄 + 다시 보여 주는 단어)와 `WrongStartChar`(문구 + 단어 + 첫 글자 칩)가
  판 안에 들어가고 "…"로 잘리지 않는지 본다. 설정 화면 2쪽 왼쪽 단의 두 줄 버튼(88dp)도 본다.
- **차례 글자**: 대결 화면 위 띠의 "{이름} 차례예요"는 36dp에서 28dp까지 자동으로 줄어든다(글자 칸 298dp).
  가장 긴 이름("1번 선수 차례예요", "2번 선수 차례예요")이 960dp 화면에서 잘리지 않고 28dp 이상으로 보이는지 본다.
- **선수 이름 목록**(`GameText.PlayerNameOptions`, 번호 순서 고정 — 저장 값): 1번 선수, 2번 선수, 고래, 병아리, 거북이, 딸기, 수달, 포도, 펭귄, 다람쥐.
  6번은 "토끼"였다가 "수달"로 바뀌었다(제안 ADR-0039 §6 — 테마 동물은 닉네임에 넣지 않는다. 저장된 6번은 수달로 읽힌다).
  닉네임을 더할 때는 테마 동물(강아지·토끼·코끼리)과 예정 테마(고양이)를 피한다(시험 T9).

## 6.1 동물 테마(제안 ADR-0039·0040)

- 테마는 앱 전체에 하나(강아지 기본·토끼·코끼리). 설정 1쪽 맨 아래 "화면 꾸미기"에서 고르고, 고른 즉시 기기 안(`PlayerPrefs`의 `wordchain.ui.themeIndex`)에 번호로만 저장한다. 엔진에는 보내지 않는다.
- 테마가 바꾸는 것: 바탕색, 바탕 무늬(흰색 반투명), 주 버튼 하나의 귀, 마스코트 얼굴. 기능 색(버튼·선수·경고·글자)과 크기·배치·문구는 바꾸지 않는다.
- 꾸밈: Title·Setup·Result에만. Battle은 바탕색만. 모두 코드로 그린다(`ProceduralSprites` 도형, `MascotView`, `ButtonEarLayout`). 그림 파일 없음.

## 7. 실기기에서 확인할 것

- 숨김 사유(금지어·끈 종류·금지 카테고리)로 입력창을 비운 뒤, **화면 키보드 쪽에 조합 중이던 글자나 추천 단어 줄이 남지 않는지**.
  남으면 금지된 문자열이 키보드에 보이는 것이므로 입력창을 비울 때 키보드를 닫았다 여는 등의 처리를 따로 설계한다.
- **금지어 입력을 키보드가 학습하는지**(다음에 아이가 입력할 때 추천 단어로 뜨는지). 입력창은 자동 고침을 끈 상태다
  (`ContentType.Standard`). 학습 자체를 끄는 옵션(개인화 학습 끄기)은 Unity 6의 `TMP_InputField`·`TouchScreenKeyboard`에 없어서 설정하지 못했다.
  학습된다면 교사용 안내(시크릿 키보드 모드 등)나 다른 입력 방식을 설계한다.
- **화면 키보드가 떠 있는 동안** 거절 안내·지금 단어·허용 첫 글자·남은 시간이 가려지지 않고 보이는지(키보드가 화면 아래쪽을 덮는다).
- **키보드 위의 기본 입력 줄**(Android가 입력창 대신 키보드 위에 띄우는 한 줄)도 숨김 사유로 거절된 뒤 비워지는지.
  안 비워지면 `TMP_InputField.shouldHideMobileInput` 등으로 그 줄을 숨기는 방안을 설계한다.
- 대비: 색은 sRGB 값으로 계산했다(`UiColors` 주석). 실제 화면 밝기·색 공간(Linear)에서 글자가 잘 읽히는지 본다.
