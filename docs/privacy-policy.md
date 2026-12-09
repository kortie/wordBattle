# 끝말잇기 배틀 개인정보처리방침

<!--
내부 메모(게시본에서는 이 주석과 맨 아래 "내부용 — 게시 전 확인 목록" 절을 뺀다).
- 이 문서는 저장소의 사실(CLAUDE.md §1·§2.1·§6, ADR-0052·0054·0056·0059·0060, android/ 코드와 병합 manifest)에서만 썼다.
- 법적 요건을 충족한다는 말은 어디에도 적지 않았다. 게시 전에 맨 아래 확인 목록을 닫는다.
- 앱의 저장 항목·권한·결제 흐름·BLE 메시지가 바뀌면 이 문서를 함께 고치고 시행일을 올린다.
-->

- 시행일: 2026-12-09
- 앱: 끝말잇기 배틀 (Android, 앱 식별자 `com.juanstudio.wordchainbattle`, 버전 1.2)
- 제작자: JuanStudio
- 문의: kortie00@gmail.com

끝말잇기 배틀(이하 "앱")은 초등학생을 비롯한 어린이가 쓰도록 만든 끝말잇기 게임입니다.
앱은 **개인정보를 수집하지 않습니다.** 계정도 서버도 없고, 게임은 인터넷 없이 기기 안에서 동작합니다.
아래는 앱이 무엇을 하고 무엇을 하지 않는지를 항목별로 적은 것입니다.

## 1. 수집하는 개인정보

없습니다.

- 회원 가입·로그인·계정이 없습니다.
- 이름(실명) 등을 서버로 보내지 않고, 나이, 사진, 연락처, 위치, 전화번호, 이메일 주소를 묻거나 읽지 않습니다. 이름은 직접 고칠 수 있으며 그 글은 이 기기에만 저장됩니다(2번 항목).
- 광고 ID나 기기 식별자를 읽지 않습니다.
- 제작자가 운영하는 서버가 없습니다. 앱이 제작자에게 보내는 정보가 없습니다.
- 광고가 없고, 앱은 광고 SDK나 사용 분석 SDK를 넣지 않았습니다. (결제 라이브러리에 딸려 든 Google 구성요소는 5번 항목에 적었습니다.)
- 앱에는 **인터넷 권한이 없습니다.** 앱 스스로는 인터넷으로 어떤 것도 보낼 수 없습니다.
- 앱이 쓰는 권한은 Google Play 결제 권한(`com.android.vending.BILLING`)과, "가까운 친구와 대결" 기능이 들어 있는 버전에서의 블루투스 권한 세 가지(`BLUETOOTH_SCAN`, `BLUETOOTH_ADVERTISE`, `BLUETOOTH_CONNECT`)뿐입니다. 위치·카메라·마이크·연락처·저장소 권한은 쓰지 않습니다.

대결 중에 입력한 단어는 기기 안의 사전으로 판정하는 데에만 쓰이고, 대결이 끝나면 남지 않습니다.

## 2. 기기 안에만 저장되는 것

앱은 아래 값만 기기 안의 앱 전용 저장소에 저장합니다. 이 값은 기기 밖으로 나가지 않습니다. 직접 고친 이름은 사용자가 적은 글이라 실명일 수도 있으니 별명을 쓰기를 권합니다.

| 저장하는 것 | 내용 |
|---|---|
| 규칙 설정 스위치 | 두음법칙 역방향 켬/끔, 사전 종류 4가지(방언, 북한어, 옛말, 우리말샘에만 있는 말) 허용 여부, 더 막을 단어 종류(전문어, 종교, 군사, 금속 이름) 선택 |
| 이름 | 앱이 무작위로 만든 이름(동물 이름 + 숫자 4자리)과, 직접 고쳤다면 그 이름(8자 이내). 바꾸거나 "새 이름 받기"를 누를 때까지 유지 |
| 레벨 진행 | 경험치 숫자 하나(레벨은 이 숫자로 계산) |
| 사전 파일 | 앱에 들어 있던 사전 데이터의 복사본(게임 판정용) |

저장하지 않는 것:

- **금지어 목록**: 설정 화면에서 넣은 금지어는 앱이 켜져 있는 동안에만 유지되고 저장하지 않습니다.
- **대결 기록**: 낸 단어, 이긴 횟수, 날짜 같은 기록은 저장하지 않습니다. 남는 것은 위 표의 경험치 숫자 하나뿐입니다.
- **후원(결제) 여부·구매 정보**: 앱은 저장하지 않습니다.

앱은 Android의 자동 백업을 쓰지 않도록 설정되어 있습니다. 앱을 삭제하면 위 값은 모두 지워집니다.

## 3. 블루투스(근거리 무선) 사용 — "가까운 친구와 대결" 기능을 쓸 때

이 항목은 가까이 있는 두 기기로 대결하는 기능이 들어 있는 버전에서, 그 기능을 쓸 때에만 해당합니다. 이 기능이 없는 버전은 블루투스 권한을 요청하지 않습니다. 권한을 허용하지 않아도 컴퓨터(AI)와의 대결은 그대로 할 수 있습니다.

- 블루투스 권한은 이 기능에 들어갈 때에만, 앱의 안내 화면(어른과 함께) 뒤에 묻습니다.
- 두 기기는 블루투스로 직접 이어집니다. 서버나 인터넷을 거치지 않습니다.
- 두 기기 사이에 오가는 것은 대결을 진행하는 데 필요한 내용뿐입니다: 낸 단어와 '모르겠어요'·'그만하기' 같은 행동, 점수, 차례, 남은 시간, 받아들여진 단어의 기록.
- 이름은 **무작위로 만들어진 이름의 동물 번호와 숫자 4자리만** 보냅니다. 직접 고친 이름은 상대 기기로 보내지 않습니다. 이 번호는 "새 이름 받기"를 누르기 전까지 같습니다. 레벨과 경험치도 상대 기기로 보내지 않습니다.
- 금지어 목록은 상대 기기로 보내지 않습니다.
- 부딪히기가 잘 안 될 때를 위해 방 번호(숫자 6자리)로 들어가는 방법이 있을 수 있습니다. 방 번호는 방을 만든 기기의 화면에만 보이고, 무선 신호에 실어 알리지 않으며, 저장하거나 기록하지 않습니다. 방이 닫히면 쓸모가 없어집니다.
- 기기 이름을 화면에 보이거나 보내지 않으며, 자유롭게 글을 주고받는 기능(채팅)과 관전 기능이 없습니다.
- **위치 권한을 쓰지 않습니다.** 주변 기기를 찾는 권한에는 "위치 파악에 쓰지 않음"(`neverForLocation`) 표시를 답니다.

## 4. 결제(후원)

앱의 About 화면에는 제작자를 후원하는 버튼(상품 이름 `coffee`)이 하나 있습니다. 후원해도 앱의 기능이 달라지지 않으며, 다른 화면에서는 후원을 권하지 않습니다.

- 결제 창은 **어른 확인(곱셈 문제)** 을 통과한 뒤에만 열립니다.
- 결제는 **Google Play**가 처리합니다. 결제에 쓰이는 Google 계정과 결제 수단 정보는 Google이 다루며, 제작자와 앱은 카드 번호·계좌·주소 같은 결제 정보를 받지 않습니다.
- 앱은 결제를 마무리(소모 처리)하는 데 필요한 구매 확인 값을 Google Play에서 받아 그 자리에서만 쓰고, 저장하거나 기록하지 않습니다.
- 앱은 어른 확인을 통과한 뒤에만 기기의 Google Play 결제 서비스에 연결합니다. 그때 끝나지 않은 후원 결제가 있으면 마무리합니다. 앱을 켜는 것만으로는 결제 서비스에 연결하지 않으며, 앱이 인터넷으로 직접 보내는 것은 없습니다.
- Google Play를 통한 결제에는 Google의 개인정보처리방침이 적용됩니다: https://policies.google.com/privacy

## 5. 앱에 들어 있는 다른 회사의 구성요소

- 앱은 Google Play 결제 라이브러리(Play Billing Library 9.1.0)를 씁니다. 이 라이브러리에는 Google의 다른 구성요소(Google Play 서비스 라이브러리 일부, 데이터 전송 라이브러리 등)의 코드가 함께 들어 있습니다.
- 이 앱에는 인터넷 권한도 위치 권한도 없으므로, 이 구성요소들은 앱 안에서 인터넷으로 데이터를 보내거나 위치를 읽을 수 없습니다.
- 결제 라이브러리는 기기에 설치된 Google Play 스토어 앱과 통신합니다. 그 과정에서 Google이 처리하는 정보에는 Google의 개인정보처리방침이 적용됩니다.

## 6. 어린이의 개인정보

앱은 초등학생을 비롯한 만 14세 미만 어린이가 쓸 수 있도록 만들었습니다. 앱은 어린이에게서도, 어른에게서도 개인정보를 수집하지 않습니다.
이름을 직접 고칠 때 실명을 적더라도 그 글은 그 기기에만 저장되고 화면에 보이며, 다른 기기·제작자에게 전해지지 않습니다. 같은 기기를 다른 사람이 쓰면 그 이름이 보일 수 있으니, 실명 대신 별명이나 만들어진 이름을 쓰기를 권합니다. 설정 화면의 "새 이름 받기"로 언제든 새 이름으로 바꿀 수 있습니다.
후원 결제는 어른이 하도록 만들었습니다.

## 7. 제3자 제공과 처리 위탁

제작자는 개인정보를 수집하지 않으므로, 다른 곳에 제공하거나 처리를 맡기는 개인정보가 없습니다.
후원 결제는 이용자가 Google Play를 통해 Google과 직접 하는 거래입니다.

## 8. 이용자의 권리와 지우는 방법

제작자는 이용자의 개인정보를 가지고 있지 않으므로, 열람·정정·삭제해 드릴 정보가 없습니다. 기기에 저장된 설정 값은 직접 지울 수 있습니다.

- 앱을 삭제하면 기기에 저장된 값이 모두 지워집니다.
- 이름만 지우려면 이름 고치는 창의 "새 이름 받기"를, 이름과 레벨 진행을 함께 지우려면 설정 화면의 "처음으로 되돌리기"를 누릅니다.
- 앱을 남긴 채 지우려면 기기의 설정 → 앱 → 끝말잇기 배틀 → 저장공간 → 데이터 삭제를 누릅니다.
- 결제 내역·환불은 Google Play에서 확인하고 요청합니다.

문의: JuanStudio, kortie00@gmail.com

## 9. 방침의 변경

이 방침을 바꾸면 바뀐 내용과 새 시행일을 이 문서가 게시된 주소에 올립니다. 앱이 다루는 정보의 범위가 달라지는 변경은 앱 업데이트 설명에도 적습니다.

---

# Word Chain Battle (끝말잇기 배틀) — Privacy Policy

- Effective date: 2026-12-09
- App: 끝말잇기 배틀 (Word Chain Battle) for Android, application ID `com.juanstudio.wordchainbattle`, version 1.2
- Developer: JuanStudio
- Contact: kortie00@gmail.com

Word Chain Battle (the "app") is a Korean word-chain game made for elementary school children.
The app **does not collect personal information.** There are no accounts and no servers, and the game runs on the device without the internet.

## 1. Personal information we collect

None.

- There is no sign-up, login, or account.
- The app does not send names to any server, and does not ask for or read age, photos, contacts, location, phone numbers, or email addresses.
- The app does not read the advertising ID or device identifiers.
- The developer operates no server. The app sends nothing to the developer.
- There are no ads, and the app does not include advertising SDKs or usage analytics SDKs. (Google components that come with the billing library are described in section 5.)
- The app has **no internet permission.** The app itself cannot send anything over the internet.
- The only permissions the app uses are the Google Play billing permission (`com.android.vending.BILLING`) and, in versions that include the "play with a nearby friend" feature, three Bluetooth permissions (`BLUETOOTH_SCAN`, `BLUETOOTH_ADVERTISE`, `BLUETOOTH_CONNECT`). It does not use location, camera, microphone, contacts, or storage permissions.

Words typed during a match are used only to check them against the dictionary on the device, and are not kept after the match ends.

## 2. What is stored only on the device

The app stores only the following in its private app storage. These values never leave the device. An edited name is text the user typed and could be a real name, so we recommend a nickname.

| Stored item | Content |
|---|---|
| Rule setting switches | Reverse initial-sound rule on/off, whether four kinds of dictionary words are allowed (dialect, North Korean words, archaic words, words found only in the open dictionary), and the selection of extra word categories to block (technical terms, religion, military, metal names) |
| Name | The random name the app made (an animal name and four digits) and, if you edited it, that name (up to 8 characters). Kept until you change it or press "get a new name" |
| Level progress | One experience-points number (the level is calculated from it) |
| Dictionary file | A copy of the dictionary data bundled with the app (used to judge words) |

Not stored:

- **Banned word list**: words added on the settings screen are kept only while the app is running and are not saved.
- **Match history**: words played, win counts, and dates are not saved. The only thing kept is the one experience-points number in the table above.
- **Donation (purchase) status or purchase details**: not saved by the app.

The app is configured not to use Android's automatic backup. Uninstalling the app erases all of the above.

## 3. Bluetooth (short-range wireless) — when using "play with a nearby friend"

This section applies only to versions that include the two-device nearby match feature, and only while that feature is used. Versions without the feature do not request Bluetooth permissions. Matches against the computer (AI) work without these permissions.

- Bluetooth permissions are requested only when entering this feature, after an in-app explanation screen (to be read with an adult).
- The two devices connect directly over Bluetooth. No server or internet connection is involved.
- Only what is needed to run the match is exchanged: submitted words and actions such as "I don't know" and "quit", scores, turns, remaining time, and the list of accepted words.
- For the name, **only the animal number and four digits of the randomly generated name** are sent. An edited name is never sent to the other device. This number stays the same until you press "get a new name". Level and experience points are not sent either.
- The banned word list is not sent to the other device.
- For cases where bumping devices does not work well, there may be a way to join by room number (six digits). The room number is shown only on the screen of the device that created the room, is not broadcast in the wireless advertisement, and is neither stored nor logged. It becomes useless once the room closes.
- The app does not show or send the device name, and has no free-text messaging (chat) and no spectators.
- **Location permission is not used.** The permission for finding nearby devices is declared with the `neverForLocation` flag.

## 4. Payment (donation)

The About screen has one button for supporting the developer (product name `coffee`). A donation does not change any feature of the app, and no other screen asks for donations.

- The purchase screen opens only after an **adult check (a multiplication question)** is passed.
- Payment is handled by **Google Play.** The Google account and payment method information are handled by Google. The developer and the app do not receive card numbers, bank accounts, addresses, or other payment information.
- To complete (consume) a purchase, the app receives a purchase confirmation value from Google Play, uses it only at that moment, and does not save or log it.
- The app connects to the Google Play billing service on the device only after the adult check is passed, and then completes any unfinished donation purchase. Starting the app does not connect to the billing service, and the app itself sends nothing over the internet.
- Google's Privacy Policy applies to purchases made through Google Play: https://policies.google.com/privacy

## 5. Third-party components in the app

- The app uses the Google Play Billing Library (9.1.0). That library brings code from other Google components with it (parts of the Google Play services libraries, a data transport library, and others).
- Because this app has neither internet permission nor location permission, these components cannot send data over the internet or read location from within the app.
- The billing library communicates with the Google Play Store app installed on the device. Google's Privacy Policy applies to information Google handles in that process.

## 6. Children's information

The app is made so that elementary school children, including children under 14, can use it. The app does not collect personal information from children or from adults.
If a child types a real name when editing the name, that text is saved only on that device and shown on its screen, and is not passed to another device or to the developer. Another person using the same device may see it, so we recommend a nickname or the generated name instead of a real name. You can change to a new name at any time with "get a new name" on the settings screen.
Donation purchases are meant to be made by an adult.

## 7. Sharing with third parties and outsourcing

Because the developer collects no personal information, there is none to share with or entrust to others.
A donation purchase is a transaction the user makes directly with Google through Google Play.

## 8. Your rights and how to delete data

The developer holds no personal information about users, so there is nothing to access, correct, or delete on our side. You can erase the settings stored on your device yourself.

- Uninstalling the app erases everything it stored on the device.
- To erase only the name, press "get a new name" in the name window. To erase the name and level progress together, press "reset to the start" on the settings screen.
- To erase it while keeping the app: device Settings → Apps → 끝말잇기 배틀 → Storage → Clear data.
- Purchase history and refunds are handled through Google Play.

Contact: JuanStudio, kortie00@gmail.com

## 9. Changes to this policy

When this policy changes, the changes and the new effective date are posted at the address where this document is published. Changes that affect what information the app handles are also noted in the app's update description.

---

# 내부용 — 게시 전 확인 목록 (게시본에서 뺀다)

> ⚠️ GitHub Pages로 이 파일을 그대로 게시하면 이 절과 맨 위 HTML 주석도 공개된다. 게시용 페이지에는 위의 한국어·영어 본문만 담는다.

> 이 절은 공개 문서의 일부가 아니다. 공개 URL에 올릴 때는 위의 한국어·영어 본문만 올린다.

## 근거로 삼은 것 (2026-12-08 저장소 상태)

| 본문의 말 | 근거 |
|---|---|
| 인터넷 권한 없음, 권한 목록 | `android/app/src/main/AndroidManifest.xml`(`INTERNET` 등 네 권한 `tools:node="remove"`), **디버그** 병합 manifest(`android/app/build/intermediates/merged_manifests/debug/…`)의 `uses-permission`은 `com.android.vending.BILLING`과 앱 내부 권한 `…DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`뿐. 허용 목록은 ADR-0054·0060, `scripts/check-apk-permissions.sh` |
| 저장 항목 | `game/RulesStore.kt`의 키 7개(스위치 5개 + 카테고리 목록 2개), `bridge/DictionaryInstaller.kt`(`filesDir/dict/`). 그 밖의 저장 코드 없음 |
| 이름·금지어 저장 안 함 | `game/PlayerName.kt`, `AppViewModel.kt`, ADR-0056 §2의 4·§3 |
| 자동 백업 | manifest `android:allowBackup="false"` |
| 결제 | `billing/CoffeeSupport.kt`·`PlayBillingGateway.kt`, ADR-0060 |
| 딸린 Google 구성요소 | 병합 manifest의 `com.google.android.datatransport.*` 서비스·리시버, `GoogleApiActivity`, `game/GameText.kt`의 오픈소스 목록(Play 서비스 base·basement·tasks·location·places-placereport, datatransport, Firebase encoders) |
| BLE로 오가는 것 | ADR-0052(action·view·event, social 없음, 관전자 없음), ADR-0056 §3(이름 형식 `a<번호>-<숫자4>`), ADR-0054 |

## 게시 전에 닫아야 하는 것

> ⚠️ 법률 검토 권장: 이 문서가 한국 「개인정보 보호법」(처리방침의 필수 기재 사항, 만 14세 미만 아동 관련 조항, 개인정보 보호책임자 표시 등)과 미국 COPPA, 그 밖의 배포 국가 법령의 요건을 충족하는지는 **확인하지 않았다.** "수집하지 않는다"는 사실 서술만 했고, 법적 요건 충족을 단정하지 않았다. 배포 국가 범위도 정해지지 않았다.

> ⚠️ 확인 필요: **공개 URL의 호스팅 위치.** Play Console은 개인정보처리방침의 공개 URL을 요구한다. 이 파일을 어디에 올릴지(사용자 결정)와, 본문 9번의 "이 문서가 게시된 주소"가 그 주소와 맞는지 확인한다.

> ⚠️ 확인 필요: **BLE 대결은 아직 구현되지 않았다.** `nearby/` 패키지와 `android/app/libs/`의 라이브러리가 없고, manifest에 블루투스 권한이 없으며, "친구 폰과 대결" 버튼은 준비 중 화면으로 간다. 본문 3번은 설계(ADR-0052·0054·0056)를 조건부로 적은 것이다. 구현 뒤에 실제 메시지·권한·라이브러리(BLE Proximity)의 동작을 보고 다시 맞춘다. 특히 라이브러리가 무선 광고에 싣는 값(기기 이름·고정 ID가 없다는 것은 라이브러리 문서의 말이며 확인 전이다), social 메시지 차단, 권한 안내 화면.

> ⚠️ 확인 필요: **배포용(release) APK의 권한.** 위 근거는 디버그 병합 manifest다. 배포 APK에 `scripts/check-apk-permissions.sh`를 돌려 같은 결과인지 확인한다(출시 조건).

> ⚠️ 확인 필요: **Play Console 데이터 보안 양식과의 일치.** 양식의 답과 이 문서가 같아야 한다. Play Billing Library와 딸린 구성요소(datatransport, Play 서비스 라이브러리)를 쓰는 앱이 양식에서 무엇을 신고해야 하는지는 Google의 공식 안내로 확인한다(ADR-0060 §6의 같은 항목). 본문 5번은 "앱에 인터넷·위치 권한이 없어 앱 안에서는 보낼 수 없다"까지만 적었고, 결제 라이브러리가 Play 스토어 앱에 넘기는 값과 Google이 그것을 어떻게 다루는지는 확인하지 않았다.

> ⚠️ 확인 필요: **Google Play 가족 정책**과 아동 대상 앱의 인앱 결제·SDK 요건(ADR-0060 §6, 출시 조건). 결과에 따라 본문 4·5·6번이 바뀔 수 있다.

> ⚠️ 확인 필요: **자동 백업.** `allowBackup="false"`가 기기 간 직접 옮기기(새 기기로 데이터 이전)까지 막는지는 확인하지 않았다. 본문은 "자동 백업을 쓰지 않도록 설정"이라고만 적었다. 옮겨지더라도 대상은 본문 2번의 설정 스위치와 사전 복사본이다.

> ⚠️ 확인 필요: **결제 라이브러리가 스스로 기기에 남기는 값**이 있는지(캐시 등)는 확인하지 않았다. 본문은 "앱은 저장하지 않는다"고만 적었다.

> ⚠️ 사용자 확인: 본문 9번의 알리는 방법(게시 주소에 올림 + 앱 업데이트 설명)은 architect 제안이다. 앱 안에는 알림 수단이 없다.

> ⚠️ 사용자 확인: 문의 메일 `kortie00@gmail.com`은 ADR-0059에서 앱의 공개 연락처로 받은 주소다. 공개 웹 문서에도 그대로 싣는 것으로 적었다.

## 설계와 코드가 달랐던 곳 (2026-12-08 모두 설계대로 고침)

| 곳 | 설계 | 코드 | 본문 |
|---|---|---|---|
| Play Billing에 연결하는 때 | 어른 확인을 통과한 뒤에만(ADR-0060 §2의 7·§3) | **2026-12-08 고침**: 앱 시작 경로에서 `billing/` 객체를 만들지 않고, 어른 확인 통과 뒤 게이트웨이를 만들어 연결 → 남은 구매 마무리. 시험 `CoffeeDonationTest`·`BillingBoundaryTest` | 4번은 설계·코드와 같다 |
| 어른 확인 문제 | 두 자리 × 두 자리(ADR-0060) | **2026-12-08 고침**: 12~19 × 12~19 | "곱셈 문제"라고만 적었다 |
| About의 문의 메일 | 길게 눌러 고르기·복사 없음(ADR-0059 §3) | **2026-12-08 고침**: `SelectionContainer` 제거, 평범한 글자 | 방침과 무관 |

