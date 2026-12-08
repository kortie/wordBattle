# 외부 데이터 저작권 고지 (Third-Party Notices)

이 프로젝트(끝말잇기 배틀)가 앱에 포함해 배포하는 외부 데이터와 그 라이선스입니다.
앱의 크레딧 화면과 사전 DB(`StreamingAssets/dict/`)에 들어가는 라이선스 표기는 이 문서와 같은 내용을 따릅니다.

---

## 1. 국립국어원 사전 데이터

### 원 저작물

| 사전 | 저작자 | 주소 |
|---|---|---|
| 한국어기초사전 | 국립국어원 | https://krdict.korean.go.kr/ |
| 표준국어대사전 | 국립국어원 | https://stdict.korean.go.kr/ |
| 우리말샘 | 국립국어원 | https://opendict.korean.go.kr/ |

### 데이터를 받은 곳

- GitHub 저장소 `spellcheck-ko/korean-dict-nikl` — https://github.com/spellcheck-ko/korean-dict-nikl
  (국립국어원 사이트에서 내려받은 XML을 정리해 둔 저장소. 국립국어원이 관리하는 저장소가 아니며,
  저장소 README에 "국립국어원에서 관리하지 않으며, 내용에 대해 책임을 지지 않습니다"라고 명시되어 있음)
- 받은 날짜: 2026-12-04
- 받은 파일: `korean-dict-nikl-master.zip` (원본은 저장소에 커밋하지 않음, `core/data/raw/`)

### 라이선스

이 저작물은 크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 라이선스에 따라 이용할 수 있습니다.
라이선스 전문을 보려면 https://creativecommons.org/licenses/by-sa/2.0/kr/ 을 방문하거나 다음의 주소로
서면 요청해 주십시오. Creative Commons, PO Box 1866, Mountain View, CA 94042, USA.

국립국어원은 한국어기초사전, 표준국어대사전, 우리말샘의 데이터를 2019년 3월 11일부터
CC-BY-SA 2.0 KR 라이선스로 배포하고 있습니다.

- https://krdict.korean.go.kr/kor/kboardPolicy/copyRightTermsInfo
- https://stdict.korean.go.kr/join/copyrightPolicy.do
- https://opendict.korean.go.kr/service/copyrightPolicy

### 우리가 한 변경 (동일조건변경허락에 따른 고지)

세 사전의 표제어를 끝말잇기용으로 골라내고(명사, 2음절 이상 등) 품사·어휘 구분·카테고리 정보만 남겨
하나의 SQLite 단어 DB로 다시 엮었습니다. 이 가공된 단어 DB도 **같은 라이선스(CC BY-SA 2.0 KR)** 로 배포합니다.
DB 파일에는 라이선스 이용을 제한하는 암호화 등 기술적 보호조치를 하지 않습니다.

### 포함하지 않는 것 (재배포 불가)

원 저장소의 "저작권 관련 주의"에 따라 다음은 앱과 단어 DB에 **넣지 않습니다**.

- **예문**: 표준국어대사전, 우리말샘 사전에 포함된 사전 예문 중 출판물, 신문 등에서 인용된 예문은
  보도·비평·교육·연구 등 저작권법에 명시된 공정 이용의 범위에서 이용할 수 있을 뿐, 오픈소스가 아니며,
  자유로운 사용이 불가합니다.
- **미디어 파일**: 국립국어원 사이트로 링크된 이미지, 동영상, 소리, 발음 등의 미디어 파일은 모두
  오픈소스가 아니며, 재배포 불가능합니다(2019년 7월 기준).

---

## 2. 앱 크레딧 화면 표기 (초안)

외부 링크 금지 원칙(CLAUDE.md §6)에 따라 주소는 눌리지 않는 글자로만 표시합니다.

```
단어 자료 출처
국립국어원 「한국어기초사전」「표준국어대사전」「우리말샘」
(krdict.korean.go.kr · stdict.korean.go.kr · opendict.korean.go.kr)
github.com/spellcheck-ko/korean-dict-nikl 에서 받은 자료를
끝말잇기용으로 고르고 다시 엮었습니다.
라이선스: 크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 (CC BY-SA 2.0 KR)
creativecommons.org/licenses/by-sa/2.0/kr/
고쳐 엮은 단어 자료도 같은 라이선스로 배포합니다.
```

## 3. 글꼴: Noto Sans KR

| 항목 | 내용 |
|---|---|
| 글꼴 | Noto Sans KR Regular·Bold (OTF, 한국어 부분 집합), 버전 2.004 |
| 받은 곳 | github.com/notofonts/noto-cjk 저장소의 `Sans/SubsetOTF/KR/` (2026-12-04) |
| 저작권 | © 2014-2021 Adobe (http://www.adobe.com/). — 글꼴 파일의 이름표(name table) 저작권 항목 그대로 |
| 라이선스 | SIL Open Font License 1.1 — 전문은 `unity/WordChainBattle/Assets/Fonts/NotoSansKR/OFL.txt` (같은 저장소 `Sans/LICENSE` 사본) |
| 앱에 넣는 방식 | 글꼴 파일에서 TextMeshPro 글꼴 에셋(Dynamic)을 만들어 앱에 넣는다. 글꼴 자체를 따로 팔지 않는다. |

- OFL.txt에는 저작권 줄이 따로 없어서 저작권 표기는 글꼴 파일 안의 값을 옮겼다.
- 앱 크레딧 화면에도 위 저작권과 라이선스 이름을 표시한다(`GameText.FontCredits`).

## 4. 글꼴: Jua (주아체)

| 항목 | 내용 |
|---|---|
| 글꼴 | Jua Regular (TTF) — **현재 앱에 쓰지 않음(예비)**. 원주체로 바꾸는 제안(ADR-0038)에 따라 코드에서 빠졌고, 원주체 라이선스가 확인되기 전까지 파일만 남겨 둔다 |
| 받은 곳 | github.com/google/fonts 저장소의 `ofl/jua/` (2026-12-04) |
| 저작권 | Copyright 2018 The Jua Project Authors — 같은 폴더 OFL.txt 첫 줄 그대로 |
| 디자이너 | Woowahan Brothers (같은 폴더 METADATA.pb) |
| 라이선스 | SIL Open Font License 1.1 — 전문은 `unity/WordChainBattle/Assets/Fonts/Jua/OFL.txt`. 사용 제한 글꼴 이름(Reserved Font Name) 지정 없음 |

## 5. 글꼴: 원주체 (Wonju TTF) — ⚠️ 라이선스 문서 미확보, 출시 전 확인 필요

| 항목 | 내용 |
|---|---|
| 글꼴 | 원주체 Regular (TTF), Version 1.000 Build 20260506 — 32dp 이상 제목 등 고정 문구용(ADR-0038, 제안) |
| 받은 곳 | 사용자가 저장소 최상위에 둔 `cts_6554_file03.zip`(2026-12-07). 내려받은 원래 페이지는 아직 모름 |
| 저작권 | Copyright © 2026 Wonju City Government. All Rights Reserved. — 글꼴 파일 이름표(name table) 저작권 항목 그대로 |
| 상표 | Wonju TTF is a trademark of Wonju City Government. — 이름표 그대로 |
| 제작 | Tlab Inc. ((주)티랩) — 이름표 그대로. 이름표의 제작사 웹 주소는 앱 크레딧에 싣지 않는다(ADR-0038 §4) |
| 라이선스 | **확인되지 않음.** 이름표에 라이선스 항목이 없고 zip에 라이선스 파일이 없다. 2차 출처가 OFL 1.1이라고 하지만 공식 원문을 보지 못했으므로 근거로 쓰지 않는다 |
| 앱에 넣는 방식 | 필요한 글자만 담은 정적 TextMeshPro 글꼴 에셋. 원본 TTF는 에셋에 넣지 않는다. TTF와 에셋은 라이선스 확인 전까지 커밋하지 않는다(`.gitignore`) |

- 출시 조건: 원주시 또는 제작사의 공식 라이선스 문서를 받아 이 절과 `GameText.WonjuFontCredits`를 그 문서대로 고친다. 그 전까지는 개발·기기 확인용으로만 쓴다.
