# ADR-0042: 화면은 Jetpack Compose로 만든다(단어 입력창은 문제가 나오면 `EditText`로 물러선다) — Android 의존성 묶음

- 상태: 승인(Accepted) — 2026-12-07 사용자 결정(Compose). 보완 → [ADR-0055](ADR-0055-dependency-ble-proximity-library-vendored-aar-no-qr.md) (BLE 라이브러리와 딸린 의존성이 묶음에 더해진다. 코루틴은 1.10.2 이상), [ADR-0060](ADR-0060-play-billing-coffee-donation-behind-adult-gate.md) (`com.android.billingclient:billing-ktx` — About 화면의 후원. "쓰지 않는 것"의 결제 관련 전제가 바뀐다)
- 날짜: 2026-12-07
- 결정자: 사용자 결정 (2026-12-07 승인, 오케스트레이터 전달 — 추천안 그대로) (사용자 요청 2026-12-07 "android 내에서 자체 layout을 이용해 구현". 도구 선택과 의존성 목록은 architect 추천안)
- 관련 요구사항: R2, R6
- 관련 ADR: [ADR-0041](ADR-0041-client-pivot-unity-to-native-android.md)(선회), [ADR-0007](ADR-0007-dependencies.md)(의존성 — Unity 패키지 줄을 이 ADR이 대체), [ADR-0044](ADR-0044-battle-presentation-chat-log-and-balloons.md)(화면 모델), [ADR-0046](ADR-0046-fonts-wonju-fixed-strings-noto-bundled-android.md)(글꼴)

## 맥락

네이티브 Android에서 화면을 만드는 길은 둘이다: XML 레이아웃 + View, 또는 Jetpack Compose. 새 화면에 필요한 것은 채팅 기록(늘어나는 목록, 자동으로 맨 아래로), 풍선 연출(터지는 움직임), 키보드가 올라와도 무너지지 않는 입력 줄, 회전해도 유지되는 상태, 그리고 **한글 조합 입력**이다.

사용자의 말 "자체 layout"은 "Unity가 아닌 Android의 화면 체계"로 읽었다. XML만을 뜻하는지는 확인하지 않았다 — 그래서 이 선택은 사용자 결정 항목이다.

설계에 없는 의존성은 ADR 없이 넣지 않는다(P9). 새 클라이언트의 의존성을 여기에 모은다.

## 결정 기준

- 엔진 이벤트 → 화면 상태 → 화면이라는 한 방향 흐름을 지키기 쉬운가(P1)
- 한글 입력이 안전한가(조합 중인 글자가 깨지지 않는가)
- 풍선 연출·채팅 목록을 외부 그림 없이 만들 수 있는가
- 시험: 기기 없이(개발 PC의 JVM에서) 돌릴 수 있는 범위
- 용량, 새 의존성의 수

## 대안

### A. Jetpack Compose (권장)
- 장점: 화면이 상태의 함수라서 `BattleViewState`(엔진 값만 담은 상태)를 그대로 그리면 된다 — 화면이 값을 따로 들고 있다가 어긋나는 일이 줄어든다. 목록(`LazyColumn`), 움직임, 직접 그리기(`Canvas`)가 한 체계 안에 있어 풍선을 **코드로 그릴** 수 있다. 색·크기 토큰을 Kotlin 상수로 두고 시험할 수 있다(대비 검사). 키보드 여백은 창 여백(`WindowInsets`)으로 다룬다.
- 단점: 의존성이 는다(Compose 묶음). APK가 조금 커진다(`⚠️ 확인 필요`: 재지 않았다). **한글 조합 입력**: 입력 중에 글자를 고치거나 거르면 조합이 끊기는 문제가 알려져 있다(`⚠️ 확인 필요`: 쓰려는 Compose 버전과 대상 기기 키보드에서 확인하지 않았다).

### B. XML 레이아웃 + View
- 장점: `EditText`의 한글 입력이 가장 오래 검증됐다. 의존성이 적다(목록에는 `RecyclerView`가 필요하다). "자체 layout"이라는 말에 글자 그대로 가깝다.
- 단점: 화면 값을 코드로 일일이 밀어 넣어야 해서 상태와 화면이 어긋나기 쉽다. 풍선 연출은 사용자 정의 View를 따로 만들어야 한다. 토큰이 XML과 코드에 나뉜다. 화면 시험에 기기나 추가 도구가 필요하다.

### C. Compose + 단어 입력창만 `EditText`(`AndroidView`)
- 장점: A의 장점을 갖고 가장 위험한 한 곳(한글 입력)만 검증된 부품을 쓴다.
- 단점: 두 체계가 만나는 곳(초점, 키보드 여백, 글꼴·크기 맞추기)에 코드가 든다.

## 결정

**권장안: A로 시작하고, 한글 입력에 문제가 나오면 C로 물러선다**(새 ADR 없이 이 ADR 안의 선택).

### 1. 한글 입력에 대한 규칙 (어느 쪽이든)

1. **입력 중인 글자를 클라이언트가 고치지 않는다.** 걸러 내기·자르기·정규화를 하지 않는다(정규화는 Rust가 한다 — `ffi-contract.md` §2). 글자 수 상한만 둔다(사전의 가장 긴 표제어 이상 — `ffi-contract.md` §1.5).
2. 낱자(ㄱ, ㅏ)와 조합 중인 글자가 그대로 보여야 한다(`architecture.md` §9.2).
3. 입력창의 글자를 프로그램이 바꾸는 때는 둘뿐이다: 숨김 사유 거절에서 비울 때(ADR-0020·0021), 단어가 수락돼 비울 때. 그때는 조합 상태도 함께 끝낸다.
4. 자동 고침·추천 단어·맞춤법 밑줄은 끈다(입력 종류 설정). 키보드가 단어를 대신 내 주지 않게 한다.
5. **확인 절차**(이전 단위 3 — `architecture.md` §12.9): 삼성 키보드와 Gboard에서 받침 있는 글자·겹받침·빠르게 친 글자·조합 중 "내기"를 누른 경우를 본다. 하나라도 글자가 깨지면 C로 바꾼다.

### 2. 화면 구조의 규칙

- Activity 하나. 화면(Title → Setup → Battle → Result, 크레딧)은 그 안에서 바꾼다. 화면 이동용 라이브러리는 넣지 않는다(화면이 다섯 개뿐이다 — 상태 값 하나로 고른다).
- **상태는 화면 밖에 둔다**: 대결 진행(`BattleSession`)과 엔진 핸들은 회전에도 살아남는 보관자(`ViewModel` 수준)가 갖는다. 화면은 읽기만 한다. 그래서 회전해도 대결 상태·입력 중 글자·타이머가 유지된다(ADR-0028의 원칙).
- 화면 코드에는 규칙이 없다: 엔진 값(`next_chars`, `hits`, `timer`)을 그대로 그린다.
- 그림은 **코드로 그린다**(풍선, 말풍선, 아이콘). 외부 그림·아이콘 묶음을 받으려면 받는 것마다 라이선스를 확인하고 따로 승인받는다(ADR-0030의 절차를 승계).
- 색·모양은 자체 토큰(Kotlin 상수)으로 둔다. Material 3 부품을 쓰더라도 색·모양·글꼴은 자체 토큰으로 덮는다. 동적 색(배경 화면에서 뽑는 색)은 쓰지 않는다 — 기기마다 대비가 달라진다.

### 3. 의존성 묶음

| 의존성 | 쓰는 곳 | 비고 |
|---|---|---|
| Kotlin(표준 라이브러리), Android Gradle Plugin, Gradle Wrapper | 빌드 | 버전은 뼈대를 만들 때 정해 버전 목록(version catalog) 한 곳에 고정 |
| Jetpack Compose(BOM): `ui`, `foundation`, `animation`, `material3`, `ui-tooling-preview` | 화면 | `material3`는 기본 부품(버튼·대화 상자)용. 아이콘 확장 묶음(`material-icons-extended`)은 넣지 않는다 |
| `androidx.activity:activity-compose`, `androidx.lifecycle`(ViewModel, 수명 주기) | Activity, 상태 보관, 일시 정지 감지 | |
| `kotlinx-coroutines-android` | `Tick` 반복, 사전 복사(백그라운드) | |
| `kotlinx-serialization-json`(+ 컴파일러 플러그인) | 브리지의 JSON | 아래 §4 |
| 시험: JUnit 4, `kotlinx-coroutines-test` | JVM 단위 시험 | |
| 시험: `androidx.compose.ui:ui-test-junit4`, `androidx.test` 실행기 | 기기 화면 시험(계측 시험) | 게이트는 JVM 단위 시험. 기기 시험은 이전 단위마다 수동 확인과 함께 |
| Rust: `jni` | `wordchain-jni` | ADR-0043 |

- 저장소: `google()`과 `mavenCentral()`만 쓴다.
- **넣지 않는 것**: 화면 이동 라이브러리, 의존성 주입 도구, 이미지 불러오기 라이브러리, 분석·오류 보고·광고 SDK(네트워크를 쓰는 것은 어떤 것도 — R6), Lottie 등 움직임 재생기, Robolectric(JVM에서 화면 시험이 필요해지면 그때 ADR).
- 닉네임 번호 같은 작은 설정의 저장은 플랫폼 기능(`SharedPreferences`)을 쓴다 — 새 의존성 없음.
- 빠지는 것: `com.unity.nuget.newtonsoft-json`, `com.unity.test-framework`, `com.unity.ugui`, URP(ADR-0029).

> ⚠️ 확인 필요: 위 라이브러리들의 라이선스와 고지 의무는 도입 시점에 실제 메타데이터로 확인해 `architecture.md` §12.2와 `THIRD_PARTY_NOTICES.md`에 적는다(Apache-2.0으로 알려져 있으나 확인하지 않았다). 버전 숫자도 그때 적는다.
>
> ⚠️ 확인 필요: 이 라이브러리들이 병합 manifest에 네트워크 권한을 넣지 않는지는 첫 APK에서 `check-apk-permissions.sh`로 확인한다.

### 4. JSON 라이브러리

| 대안 | 평가 |
|---|---|
| **`kotlinx-serialization-json` (권장)** | `type` 값으로 구체 형을 고르는 것, "있어야 하지만 null 허용"과 "빠지면 오류"를 형 선언으로 표현할 수 있다. JVM 단위 시험에서 그대로 돈다(계약 예시를 읽고 쓰는 시험). 새 의존성 + 컴파일러 플러그인 |
| 플랫폼 내장 `org.json` | 새 의존성이 없다. 다만 JVM 단위 시험에서는 Android의 빈 껍데기라 동작하지 않아 시험용 의존성이 따로 필요하고, 필수·null 검사를 손으로 써야 한다 |
| Moshi, Gson | 리플렉션 기반이거나 코드 생성 도구가 더 필요하다. 얻는 것이 없다 |

브리지가 지킬 것(`ffi-contract.md` §2·§2.1을 Kotlin으로 옮긴 것 — 승인 뒤 그 문서에 적는다): 모르는 필드는 무시, 모르는 `type`·enum 값은 예외(오류 `code`만 일반 오류로), 빠진 필드는 예외, `winner`·`word`·`timer`는 null 허용, `seed`는 부호 없는 64비트로만(`Double`을 거치지 않는다), enum은 문자열로만, 전역 설정이 아닌 브리지 전용 설정 객체.

> ⚠️ 확인 필요: `kotlinx-serialization-json`이 부호 없는 64비트 최댓값(2^64−1)을 JSON 정수로 정확히 쓰고 읽는지는 계약 시험(§4.1의 경계 예시)으로 확인한다. 안 되면 `seed`를 손으로 쓴다(계약은 그대로).

## 결과

- 영향받는 문서: `docs/architecture.md` §12.2(반영함), `docs/ffi-contract.md` §2.1·§3.1(승인 뒤), ADR-0007의 상태 줄(승인 뒤 "일부 대체됨 → ADR-0042").
- 영향받는 코드: `android/`(새로).
- 추가/수정할 테스트: 계약 예시 읽기·쓰기(Kotlin), 한글 입력 확인 절차(§1의 5), 토큰 대비 검사.
- 되돌리기 비용: A → C는 작다(입력창 한 곳). A → B는 크다(화면 전체) — 화면 밖에 둔 상태·브리지·문구는 그대로 남는다.
