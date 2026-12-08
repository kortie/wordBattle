# 사전 데이터: 출처·라이선스·구조·조합·성능 (v6, 앱 DB 스키마 v3)

> 상태: **구현 반영** (v1 2026-12-03, v2~v4 2026-12-04 — dictionary-data 에이전트). 스키마·조합 방식·파이프라인 형태는 사용자 결정과 ADR 승인 후 확정한다.
> 이용 조건 문구는 아래 표의 공식 페이지에서 **직접 확인한 원문**을 인용한 것이다(확인 날짜는 표에 적었다).
> 공식 페이지에서 확인하지 못한 항목은 `⚠️ 확인 필요`로 표시하고 이유를 적었다.
> v2에서 바뀐 점: 사용자가 받은 사전 3종(XML)을 실제로 분석했다(§3~§9). 사용자 결정(2026-12-04): **세 사전을 조합**하고 **하나의 DB**로 합친다.
> 이 결정은 R3("표준국어대사전 등재어만") 변경이 필요하며, ADR은 architect가 쓴다. 이 문서는 그 판단 근거 자료다.
> v3(2026-12-04): §9·§10의 스키마·병합 규칙·변경 감지를 **Rust `dict-builder`로 구현**하고 확정본으로 바꿨다. 실데이터 실측은 §14. §1~§8의 Python 분석 수치는 비교용으로 그대로 둔다.
> v4(2026-12-04): ADR-0022(allowlist A안 + 원어 구분 B안, `safe_without_allowlist`, 선택 카테고리 기본 허용)를 반영해 앱 DB를 **스키마 v2**로 올렸다(§9.2). 첫 글자 요약 표, no-WAL 고정, 최대 음절 수를 더했다. 어휘 구분 기본값은 CLAUDE.md §1.1·ADR-0010의 **기본 허용**으로 문구를 맞췄다(§5·§8.1의 "기본 OFF" 권장은 폐기된 분석 당시 의견).
> v5(2026-12-04): 2차 안전 검토(추천안 승인)를 반영했다. D10 결정에 따라 `idx_words_first`를 지우고 **스키마 v3**(`user_version = 3`)으로 올렸다(DB 27.5 MB → 14.3 MB, §9.2·§14.2). D11 변경, 기준 DB 비교(`--baseline`·`--update-baseline`)를 더했다. 카테고리 쪽 변경은 `docs/categories.md` v3.
> v6(2026-12-04): 3차 안전 검토(추천안 승인)를 반영했다. 참조어 정규화가 표준국어대사전의 뜻 번호(`「1」`, `[Ⅰ]`)를 떼지 못해 순수 변이형 사슬이 끊기던 문제를 고쳤고(`docs/categories.md` §4.1), denylist 13건·allowlist 58건(+기존 1건 비트 보강)을 더했다(같은 문서 §5.3). 앱 DB **스키마는 v3 그대로**이며 비트 값만 바뀌었다(§14.2). FFI ABI는 2로 올라갔지만(ADR-0025) 앱 DB 형식과는 무관하다. 기본 안전 프리셋은 MVP에서 해제 수단이 없다.
> v7(2026-12-07): 선택 카테고리 **`metal`(비트 11, 값 2048, "금속 이름")** 을 더했다(ADR-0058, `docs/categories.md` §1·§3.4). 앱은 기본으로 금지하고 설정에서 끌 수 있다. 빈 비트에 카테고리를 더한 것이라 **스키마는 v3 그대로**다(런타임은 카테고리 id를 `meta.flags`에서 읽는다). 바뀐 것은 270행의 `categories` 비트뿐이다(§14.2).
> 이번 판에서 라이선스 문구(§2)는 다시 확인하지 않았다. §2의 확인 날짜가 그대로 기준이다.

---

## 0. 결론 요약

| 질문 | 답 | 근거 |
|---|---|---|
| 세 사전 데이터를 가공해 **APK에 번들 재배포**할 수 있나? | **가능 (조건부)**. ① 저작자 표시 ② 라이선스 사본 또는 URI 동봉 ③ 가공한 DB는 **같은 라이선스(CC BY-SA 2.0 KR)** ④ 기술적 보호조치 금지. 용례·멀티미디어는 넣지 않는다 | §2 |
| 지금 가진 원본 | GitHub `spellcheck-ko/korean-dict-nikl` 미러의 XML (국립국어원 공식 배포처 아님). 표준 436,578항목 / 우리말샘 1,204,559항목 / 기초 53,671항목 | §1.4, §4 |
| 끝말잇기용 명사(2음절 이상, 전부 완성형 한글, 정규화 후) | 표준 212,931 / 우리말샘 429,036 / 기초 27,843 → **합집합 430,317** | §4 |
| 우리말샘이 표준을 포함하나? | **거의 그렇다.** 표준 뜻 509,134개 중 502,241개(98.6%)가 같은 뜻 번호로 우리말샘에 있다 | §4.4 |
| "우리말샘 감수 여부/참여 표제어" 표시 | **XML에 없음**(전체 태그를 전수 조사함). "표준 미수록 일반어"로만 근사할 수 있다 | §3.3, §8 |
| 앱 DB 예상 크기 | **약 21.9 MB**(VACUUM 후, 인덱스 포함), zip 압축 시 약 6.8 MB. 표준만 넣으면 10.3 MB | §6.4 |
| 파이프라인 권장 | **2단계**: 원본 XML → 스테이징 SQLite(1회, Python 기준 약 5분 20초) → 앱 DB(SQL, **약 13초**). 카테고리 규칙을 고칠 때마다 XML을 다시 읽지 않아도 된다 | §6, §7 |
| 런타임 조회 | 인덱스가 있으면 단어 존재 확인 약 13 µs, 첫 글자 개수 약 48~190 µs(Python 측정). 인덱스가 없으면 첫 글자 개수 35~190 **ms**. XML 직접 검색은 질의 1번에 66초 이상(표준만) → 런타임 불가 | §6.5 |
| 가장 큰 안전 위험 | ① 우리말샘의 표준 미수록 일반어 111,307개는 감수 표시가 없다 ② 방언 명사 뜻의 95.6%는 뜻풀이가 "‘X’의 방언" 한 줄이라 뜻풀이 패턴으로 못 잡는다(참조어로 전파해야 함) | §8 |

---

## 1. 데이터 확보 경로

### 1.1 확인한 페이지

> `https://stdict.korean.go.kr/...` 주소는 현재 `https://kdict.korean.go.kr/standard/...`로 넘어간다(302). 아래는 실제로 열린 최종 주소다.

| ID | 페이지 | URL | 확인 날짜 |
|---|---|---|---|
| S1 | 국어사전 통합 누리집 **저작권 정책** | https://kdict.korean.go.kr/info/copyright | 2026-12-03 |
| S2 | 국어사전 통합 누리집 **이용 약관** (2026-09-18 시행본) | https://kdict.korean.go.kr/info/terms | 2026-12-03 |
| S3 | 표준국어대사전 **오픈 API 소개** | https://kdict.korean.go.kr/standard/openapi/openApiInfo.do | 2026-12-03 |
| S4 | 표준국어대사전 **도움말(FAQ)** | https://kdict.korean.go.kr/standard/help/helpList.do | 2026-12-03 |
| S5 | 표준국어대사전 공지 「《표준국어대사전》 서비스가 달라집니다.」 (2019-03-08 게시, 게시물 번호 1129) | https://kdict.korean.go.kr/standard/notice/noticeView.do (POST `boardNo=1129`) | 2026-12-03 |
| S6 | 공지 「국립국어원 국어사전 통합 회원 운영 방식 및 이용 약관 변경 안내(9. 18.(금)~)」 (번호 9405) | https://kdict.korean.go.kr/standard/notice/noticeView.do (POST `boardNo=9405`) | 2026-12-03 |
| S7 | 표준국어대사전 **사전 통계** | https://kdict.korean.go.kr/standard/statistic/dicStat.do | 2026-12-03 |
| S8 | 통합 누리집 개발 지원(Open API) 안내 | https://kdict.korean.go.kr/info/openapi | 2026-12-03 |
| S9 | CC BY-SA 2.0 KR 이용허락규약(법률 전문) | https://creativecommons.org/licenses/by-sa/2.0/kr/legalcode | 2026-12-03 |
| S10 | 우리말샘 도움말 | https://opendict.korean.go.kr/service/helpList | 2026-12-03 |
| S11 | 우리말샘 오픈 API 소개 | https://opendict.korean.go.kr/service/openApiInfo | 2026-12-03 |
| S12 | 우리말샘 **저작권 정책** | https://opendict.korean.go.kr/service/copyrightPolicy | 2026-12-04 |
| S13 | 한국어기초사전 **저작권 정책** | https://krdict.korean.go.kr/kor/kboardPolicy/copyRightTermsInfo | 2026-12-04 |

### 1.2 공식 경로 ① 사전 내려받기 (전체 데이터)

S4(도움말) 원문:

> "표준국어대사전 전체를 내려받고 싶어요. 어떻게 해야 하나요?
> 표준국어대사전 '들어가기'를 통해 회원 서비스를 이용할 수 있습니다. 회원 들어가기 후, '내 정보 관리 > 사전 내려받기' 메뉴를 보면 [전체 내려받기] 버튼이 있습니다. [전체 내려받기] 버튼 클릭 시, 표준국어대사전 전체 사전 정보를 MS 엑셀 파일 형식으로 내려받을 수 있습니다. 또한 '자세히 찾기' 전체 검색으로 표준국어대사전 전체 사전 정보를 내려받을 수 있습니다."

> "사전 내용을 내려받고 싶을 경우 표준국어대사전 회원으로 가입한 후 들어가기(로그인)를 해야 합니다."

| 항목 | 상태 |
|---|---|
| 전체 데이터 제공 여부 | **확인됨** — [전체 내려받기] 버튼 (S4) |
| 형식 | 공식 도움말(S4)은 "MS 엑셀". 그런데 미러 저장소 README는 "XML ZIP 파일을 받습니다"라고 하고, 실제로 받은 파일도 XML이다. `⚠️ 확인 필요` — 공식 화면(로그인 필요)에서 현재 형식을 확인하지 못했다. 도움말 문구가 오래된 것일 수 있다 |
| 신청/로그인 | **확인됨** — 회원 가입 + 로그인 필요 (S4) |
| 자동화(스크립트 로그인) | **채택하지 않음** — 공식 문서에 자동 내려받기 방법이 없고 약관(S2) 제12조 ①7, ② 소지. 원본은 사람이 받아 `core/data/raw/`에 둔다(§10.3) |

### 1.3 공식 경로 ② 오픈 API

S3 원문: "오픈 API 서비스를 이용하기 위해서는 먼저 인증 키를 발급받아야 합니다." / S8 원문: "오픈 API로 제공하는 데이터와 이용 정책은 사전별로 다를 수 있습니다."
`start` 1~1000, `num` 10~100 제한 때문에 전체 수집에는 맞지 않는다. 갱신분 확인(`update_s`/`update_e`) 보조 용도로만 검토. 호출 한도는 `⚠️ 확인 필요`(로그인 필요).

### 1.4 실제로 받은 원본 (2026-12-04)

| 항목 | 내용 |
|---|---|
| 받은 곳 | GitHub `spellcheck-ko/korean-dict-nikl` (https://github.com/spellcheck-ko/korean-dict-nikl). 오케스트레이터가 받아 `THIRD_PARTY_NOTICES.md`에 기록 |
| 공식성 | **공식 배포처 아님.** 미러 README 원문: "이 저장소는 국립국어원에서 관리하지 않으며, 내용에 대해 책임을 지지 않습니다." |
| 위치 | `core/data/raw/korean-dict-nikl-master/` (gitignore됨, 확인함) |
| 신뢰 | **신뢰하지 않는 입력**으로 취급. 폴더 안 `update.py`는 실행하지 않았다. 분석 스크립트는 저장소 밖 임시 폴더에서 `python3 -I`로만 실행 |
| 원본 기준일(파일 안 표기) | 표준 `<lastBuildDate>20260605 …`, 우리말샘 `<lastBuildDate>20260602…`, 기초 `creationDate 2026/06/19` |
| 일치성 점검 | 표준 XML `<total>436578`. 단위별(단어 362,247 / 구 63,009 / 속담 7,436 / 관용구 3,886)이 공식 통계 S7(2026-12-03 열람: 단어 362,526, 구 63,216)과 0.1% 안쪽으로 맞는다. 명사 표제어(동형어 구분) 270,033 vs S7 명사 270,183. 기준일 차이로 보이는 수준이며, 미러가 원본을 크게 바꾼 흔적은 없다(공식 해시가 없어 완전한 검증은 불가) |

| 사전 | 폴더 | 파일 수 | 크기(바이트) |
|---|---|---|---|
| 한국어기초사전 | `krdict/` | 11 | 386,463,425 |
| 표준국어대사전 | `stdict/` | 89 | 688,715,471 |
| 우리말샘 | `opendict/` | 25 | 1,861,037,682 |
| 합계 | | 124 | 2,936,216,578 |

---

## 2. 라이선스 / 이용 조건

### 2.1 저작권 정책 (S1, 2026-12-03 확인) — 원문 인용

> "본 누리집에서 별도로 명시되지 않은 모든 자료는 '크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 라이선스'에 따라 배포되며 이용될 수 있습니다."

> "'크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 라이선스'가 적용되는 본 누리집의 자료는 누구나 상업적 용도까지 포함하여 자유롭게 이용할 수 있으며 저작자의 특별한 허가가 필요하지 않습니다. 다만, 저작물을 이용하기 위해서는 다음의 조건을 지켜야 합니다.
> 저작자 표시: 자료를 사용할 때 저작자를 필수로 표시해야 합니다.
> 동일조건변경허락: 자료를 변경하여 새로운 저작물을 만들 때, 그 저작물도 동일한 라이선스로 배포해야 합니다."

> "텍스트 자료가 아닌 이미지, 동영상, 음악, 소리, 발음 등 다중 매체(멀티미디어) 파일 자료는 상업적 이용 허용 여부와 저작물 변경의 허용 여부가 개별적으로 설정되어 있으므로 개별적으로 설정된 저작권 정책에 따라 해당 저작물을 이용해야 합니다. 그리고 텍스트 자료 중 출전이 있는 용례는 원저작자가 저작권을 소유하고 있으므로 원저작권자에게 문의하셔서 이용 허락을 받아야 합니다."

### 2.2 우리말샘(S12)·한국어기초사전(S13) 저작권 정책 (2026-12-04 확인) — 원문 인용

S12(우리말샘):

> "본 누리집에서 별도로 명시되지 않은 모든 자료는 ‘크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 라이선스’에 따라 배포되며 이용될 수 있습니다."
> "저작자 표시: 자료를 사용할 때 저작자를 필수로 표시해야 합니다."
> "동일조건변경허락: 자료를 변경하여 새로운 저작물을 만들 때, 그 저작물도 동일한 라이선스로 배포해야 합니다."
> "텍스트 자료 중 출전이 있는 용례는 원저작자가 저작권을 소유하고 있으므로 원저작권자에게 문의하셔서 이용 허락을 받아야 합니다."

S13(한국어기초사전):

> "본 누리집에서 별도로 명시되지 않은 모든 자료는 ‘크리에이티브 커먼즈 저작자표시-동일조건변경허락2.0 대한민국 라이선스’에 따라 배포되며 이용될 수 있습니다."
> "텍스트 자료가 아닌 이미지, 동영상, 음악, 소리, 발음 등 다중 매체(멀티미디어) 파일 자료는 상업적 이용 허용 여부와 저작물 변경의 허용 여부가 개별적으로 설정되어 있으므로"

- 두 페이지 모두 웹 가져오기 도구로 읽은 본문에서 인용했다. S13 본문에서는 "출전이 있는 용례" 문장을 찾지 못했다(우리는 용례를 아예 쓰지 않으므로 영향 없음).
- 결론: **세 사전 모두 CC BY-SA 2.0 KR**(확인됨). 앱 DB에는 표제어와 플래그만 넣고 용례·멀티미디어·뜻풀이는 넣지 않는다.

### 2.3 이용 약관 (S2) — 원문 인용

적용 범위(제1조): "표준국어대사전 (stdict.korean.go.kr)", "우리말샘 (opendict.korean.go.kr)" 등. 시행: "본 약관은 2026년 9월 18일부터 시행됩니다."

제7조 ①: "누리집에 게시된 텍스트 저작물은 원칙적으로 '크리에이티브 커먼즈 저작자 표시-동일조건변경허락2.0 대한민국 라이선스'를 적용합니다. 따라서 누리집에 게시된 저작물 중 저작권 사항을 별도로 명시하지 않은 자료는 '크리에이티브 커먼즈 저작자 표시-동일조건변경허락2.0 대한민국 라이선스'에 따라 상업적 용도까지 포함하여 누구나 자유롭게 이용할 수 있으며 저작자의 특별한 허가가 필요하지 않습니다."

제12조 ①: "2. 누리집의 저작권 정책을 위배하여 국어원 및 제3자의 저작권 등 기타 권리를 침해하는 행위" / "7. 서비스 운영을 고의로 방해하거나 서비스의 안정적 운영을 방해할 수 있는 정보 및 광고성 정보를 게시하는 행위 또는 (불법) 스팸을 전송하는 행위" / "11. 누리집 서비스를 이용하여 상품을 판매하거나 기타 영리 활동을 하는 행위"

### 2.4 2019 개편 공지 (S5) — 원문 인용

> "표준국어대사전 저작권을 국민 모두에게 개방하여 표준국어대사전 전체 내용을 누구나 자유롭게 활용할 수 있게 되었습니다."
> "《우리말샘》에 좀 더 많은 정보가 담길 수 있는 옛말, 방언, 북한어는 삭제하였습니다. 이들은 모두 《우리말샘》에서 찾아보실 수 있습니다."

→ 실측(§4.3): 표준 XML의 뜻 `type`은 **전부 "일반어"**(509,134개). 방언·북한어·옛말은 우리말샘에만 있다.

### 2.5 CC BY-SA 2.0 KR 이용허락규약 (S9) — 우리에게 해당하는 조항 원문

제3조: "저작물의 복제, 편집저작물을 작성하거나 데이터베이스를 제작하기 위한 저작물의 이용, 편집저작물이나 데이터베이스에 포함되어 있는 저작물의 복제 / 2차적 저작물의 작성 및 복제 / 저작물(편집저작물 또는 데이터베이스에 포함된 저작물을 포함) 및 그 복제물의 배포, 전송, 전시, 공연 및 방송 / 2차적 저작물 및 그 복제물의 배포, 전송, 전시, 공연 및 방송"

제4조: "귀하가 배포, 전송, 전시, 공연 및 방송하는 모든 저작물의 복제물이나 음반에 본 이용허락서의 복제물이나 이에 대한 통일자원식별부호(Uniform Resource Identifier)를 포함시켜야 합니다." / "귀하는 본 이용허락의 조건을 위반하는 방식으로 저작물에 대한 접근이나 저작물의 이용을 통제하는 기술적 보호조치를 이용하여 저작물을 배포, 전송, 전시, 공연 및 방송하여서는 안 됩니다."

제1조(정의) 중: "그러나 편집저작물 및 데이터베이스를 구성하는 저작물은 본 이용허락을 적용함에 있어서 2차적 저작물이 되지 않습니다."

### 2.6 판정표

| 우리 행위 | 판정 | 근거 |
|---|---|---|
| XML에서 명사만 골라 SQLite로 재구성(세 사전 병합 포함) | 허용 | S9 제3조 |
| 뜻풀이 패턴으로 카테고리 비트 산출(뜻풀이 원문은 번들 안 함) | 허용 | S9 제3조 |
| SQLite를 APK에 넣어 배포 | 허용(조건 준수 시) | S9 제3조 |
| 출처 표시, 라이선스 URI 동봉 | **의무** | S1, S12, S13, S9 제4조 |
| 가공 DB의 라이선스 | **CC BY-SA 2.0 KR** | S1 "동일조건변경허락" |
| DB 암호화·추출 방지 | **금지** | S9 제4조 |
| 용례(출전 있는 것), 멀티미디어 | **사용하지 않음** | S1, S12 |

`⚠️ 확인 필요 (법률 해석)`: 동일조건변경허락이 단어 DB에만 미치는지 앱 전체에도 미치는지(U4).

---

## 3. 원본 구조와 필드 매핑 (실측, 2026-12-04)

### 3.0 공통 정규화 규칙 (실측으로 확인한 표기 기호)

| 기호/형태 | 예(구조 설명용) | 처리 |
|---|---|---|
| 동형어 번호: 표제어 끝 숫자 | 표준 `사과01`(2자리), 우리말샘 `사과001`(3자리). 기초는 별도 속성 `homonym_number` | 끝 숫자 제거, 번호는 메타(스테이징)에 보존 |
| 붙임표 `-` | `가나다-순`, 접사 `햇-`, 어미 `-는데` | 제거(접사·어미는 품사로 걸러짐) |
| 띄어쓰기 표시 `^` | `윗몸^일으키기` | 제거 |
| 공백 | 구·속담·관용구 | 단위(`word_unit`)가 단어/어휘가 아니면 제외. 정규화 시 공백 제거 |
| 가운뎃점 `·`, 괄호, 한자, 로마자, 낱자(`ㄱ`) | `러셀·아인슈타인^선언`, `생눈(을) 뽑다` | 정규화 후 완성형 한글(U+AC00~U+D7A3)이 아닌 글자가 있으면 제외 |
| 옛한글(사용자 정의 영역 U+E000대 문자) | 우리말샘 옛말 일부 | 완성형 검사에서 제외됨 |
| 순서 | 동형어 번호 제거 → `-`·`^` 제거 → NFC → 공백 제거 → 완성형 검사 → 2음절 이상 | 구현은 `wordchain-hangul` 함수 사용(CLAUDE.md §5) |

**XML 정합성 문제(실측)**: 기초사전 4개 파일(`001`·`002`·`003`·`005.xml`)의 7줄에 XML 1.0에서 허용되지 않는 제어 문자(U+0008 등, 아랍어 대역어 안)가 있어 엄격한 파서(expat)가 실패한다.
분석에서는 읽기 전에 C0 제어 문자(탭·개행 제외)를 바이트 단위로 지웠다(UTF-8에서 안전). Rust 파서도 같은 처리 또는 관대한 모드가 필요하다(§10.4).

### 3.1 표준국어대사전 (`stdict/*.xml`, 88파일 — v3에서 정정)

구조: `<channel>` 아래 `<item>` 하나 = 표제어 하나(동형어는 별개 item). 품사(`pos_info`)는 item 안에 여러 개일 수 있고, 뜻(`sense_info`)은 `pos_info/comm_pattern_info` 아래에 있다.

```xml
<channel> <title/> <lastBuildDate>20260605 …</lastBuildDate> <total>436578</total>
  <item>
    <target_code>…</target_code>                         <!-- 표제어 ID -->
    <word_info>
      <word><![CDATA[가나다-순]]></word>                  <!-- 기호·동형어 번호 포함 원형 -->
      <word_unit>단어</word_unit>                         <!-- 단어/구/속담/관용구 -->
      <word_type>혼종어</word_type>                       <!-- 고유어/한자어/외래어/혼종어 -->
      <original_language_info>…</original_language_info>  <!-- 원어(한자 등) -->
      <pos_info>
        <pos>명사</pos>
        <comm_pattern_info>
          <sense_info>
            <sense_code>…</sense_code>                     <!-- 뜻 ID (우리말샘 target_code와 같은 번호 체계) -->
            <type>일반어</type>
            <definition>…</definition>
            <cat_info><cat>언어</cat></cat_info>           <!-- 전문 분야, 0~n개 -->
            <!-- example_info, lexical_info(동의어 등), multimedia_info 는 사용 안 함 -->
          </sense_info>
        </comm_pattern_info>
      </pos_info>
    </word_info>
  </item>
```

### 3.2 우리말샘 (`opendict/*.xml`, 25파일)

구조: `<item>` 하나 = **뜻 하나**(같은 표제어의 여러 뜻이 item 여러 개로 나뉨). 품사·어휘 구분·전문 분야·지역이 모두 `senseInfo`에 있다.

```xml
<channel> <lastBuildDate>20260602…</lastBuildDate> <total>50000</total>   <!-- total은 파일별 -->
  <item>
    <target_code>…</target_code>          <!-- 뜻 ID. 표준과 겹치는 뜻은 표준 sense_code와 같은 번호 -->
    <group_code>…</group_code> <group_order>1</group_order>
    <link>…</link>
    <wordInfo>
      <word><![CDATA[힌작]]></word>        <!-- 동형어 번호는 3자리 숫자 접미 -->
      <word_unit>어휘</word_unit>          <!-- 어휘/구/속담/관용구 -->
      <word_type>고유어</word_type>
    </wordInfo>
    <senseInfo>
      <sense_no>001</sense_no>
      <pos>명사</pos>                      <!-- 구 단위는 pos 없음. '관·명' 같은 복합 품사 있음 -->
      <type>방언</type>                    <!-- 일반어/방언/북한어/옛말 (= API type3) -->
      <definition>‘흔적’의 방언</definition>
      <definition_original>‘<word_no>…</word_no>흔적’의 방언</definition_original>  <!-- 참조어 번호 내장 -->
      <region_info><region>경북</region></region_info>
      <cat_info><cat>…</cat></cat_info>
      <!-- relation_info(비슷한말·방언·상위어 등), norm_info(순화·외래어 표기), history_info(옛말 역사) 등 -->
    </senseInfo>
  </item>
```

### 3.3 한국어기초사전 (`krdict/*.xml`, 11파일, LMF 형식)

구조: `<LexicalResource><Lexicon>` 아래 `<LexicalEntry>` 하나 = 표제어 하나. 값은 모두 `<feat att="…" val="…"/>` 속성 쌍이다. 속담·관용구는 같은 id를 가진 별도 `LexicalEntry`(품사·등급 없음)로 들어 있다.

```xml
<LexicalResource dtdVersion="16">
  <GlobalInformation> <feat att="creationDate" val="2026/06/19 …"/> </GlobalInformation>
  <Lexicon>
    <LexicalEntry att="id" val="…">
      <feat att="homonym_number" val="1"/>      <!-- 0 = 동형어 없음 -->
      <feat att="lexicalUnit" val="단어"/>       <!-- 단어/구/관용구/속담/문법‧표현 -->
      <feat att="partOfSpeech" val="명사"/>
      <Lemma><feat att="writtenForm" val="…"/></Lemma>
      <feat att="vocabularyLevel" val="초급"/>   <!-- 초급/중급/고급/없음 -->
      <feat att="semanticCategory" val="삶 > 친족 관계"/>
      <feat att="origin" val="…"/>               <!-- 원어(한자). 고유어/한자어 구분 필드는 없음 -->
      <Sense att="id" val="1">
        <feat att="definition" val="…"/>
        <!-- SenseExample, Equivalent(11개 언어 대역어), Multimedia 는 사용 안 함 -->
      </Sense>
    </LexicalEntry>
```

### 3.4 필드 매핑 표

| 우리 필드 | 표준 (`stdict`) | 우리말샘 (`opendict`) | 기초 (`krdict`) |
|---|---|---|---|
| 표제어 원형(기호 포함) | `item/word_info/word` | `item/wordInfo/word` | `LexicalEntry/Lemma/feat@writtenForm` |
| 동형어 번호 | `word` 끝 2자리 숫자 | `word` 끝 3자리 숫자 | `feat@homonym_number` (0=없음) |
| 표제어 ID | `item/target_code` | `item/group_code`(묶음) | `LexicalEntry@val` |
| 뜻 ID | `sense_info/sense_code` | `item/target_code` (표준과 같은 번호 체계) | `Sense@val` (항목 안 순번) |
| 구성 단위 | `word_unit`: 단어/구/속담/관용구 | `word_unit`: 어휘/구/속담/관용구 | `feat@lexicalUnit`: 단어/구/관용구/속담/문법‧표현 |
| 품사 | `pos_info/pos` (표제어-품사 단위) | `senseInfo/pos` (뜻 단위, 복합 품사 `관·명` 등 있음) | `feat@partOfSpeech` (표제어 단위) |
| 어휘 구분(type3) | `sense_info/type` — **실측 전부 "일반어"** | `senseInfo/type`: 일반어/방언/북한어/옛말 | 없음(전부 일반어로 취급) |
| 고유어/한자어 | `word_info/word_type` | `wordInfo/word_type` | 없음(`origin`에 한자 원어만) |
| 원어 | `original_language_info/{original_language,language_type}` | 같음 | `feat@origin` |
| 전문 분야 | `sense_info/cat_info/cat` (67종, "없음" 포함) | `senseInfo/cat_info/cat` (67종) | 없음. 대신 `semanticCategory`(의미 범주, 138종+), `subjectCategiory`(주제, 원문 철자 그대로) |
| 뜻풀이 | `sense_info/definition` (`definition_original`은 내부 링크 태그 포함) | `senseInfo/definition` | `Sense/feat@definition` |
| 지역(방언) | 없음 | `senseInfo/region_info/region` (23종) | 없음 |
| 어휘 등급 | 없음 | 없음 | `feat@vocabularyLevel`: 초급/중급/고급/없음 |
| 표준 수록 여부 | (자기 자신) | **필드 없음** → 뜻 ID가 표준 `sense_code`와 일치하는지로 판정(§4.4) | 없음 |
| 감수 여부 / 참여자 제안 표시 | — | **필드 없음** (전체 25파일 태그 전수 조사: 해당 태그 없음). `⚠️ 확인 필요`: 웹 화면에는 구분이 있는지 | — |
| 참조어(‘X’의 방언 등) | — | `definition_original` 안 `<word_no>` + `relation_info` | — |
| 원본 기준일 | `channel/lastBuildDate` | `channel/lastBuildDate` | `GlobalInformation/feat@creationDate` |

---

## 4. 통계 (실측, 2026-12-04)

정규화: `dictionary-pipeline` 스킬 §3(동형어 번호·`-`·`^` 제거 + NFC + 공백 제거). "끝말잇기 명사" = 품사가 정확히 `명사`, 단위가 단어/어휘, 정규화 후 전부 완성형 한글, 2음절 이상.

### 4.1 사전별 규모

| 항목 | 표준 | 우리말샘 | 기초 |
|---|---|---|---|
| 항목 수(XML 단위) | 436,578 item(표제어) | 1,204,559 item(**뜻**) | 53,671 LexicalEntry(+속담·관용구 하위 항목) |
| 뜻 수 | 509,134 | 1,204,559 | 73,712 |
| 표제어(동형어 구분) | 436,578 | 989,871 | 56,552 |
| 단위: 단어(어휘) / 구 / 속담 / 관용구 | 362,247 / 63,009 / 7,436 / 3,886 | 568,173 / 407,458 / 9,612 / 4,649 | 51,554 / 1,120 / 656 / 2,227 (+문법‧표현 996) |
| 명사 표제어(동형어 구분) | 270,033 | 439,263 | 30,227 |
| 명사 정규화 표기 | 213,810 | 433,300 | 28,391 |
| **2음절 이상 완성형 한글 명사(정규화 표기)** | **212,931** | **429,036** | **27,843** |
| 탈락: 완성형 아닌 글자 포함 | 98 | 2,805 | 40 |
| 탈락: 1음절 | 781 | 1,459 | 508 |

### 4.2 고유어/한자어 (명사 표제어, 동형어 구분)

| 사전 | 고유어 | 한자어 | 외래어 | 혼종어 |
|---|---|---|---|---|
| 표준 | 36,168 | 186,633 | 20,161 | 27,071 |
| 우리말샘 | 119,666 | 220,507 | 43,536 | 62,943 |
| 기초 | (필드 없음) | | | |

### 4.3 어휘 구분 (2음절 이상 한글 명사의 뜻 / 표기)

| 사전 | 일반어 | 방언 | 북한어 | 옛말 |
|---|---|---|---|---|
| 표준 | 302,191 뜻 / 212,931 표기 | 0 | 0 | 0 |
| 우리말샘 | 444,216 / 323,305 | 75,646 / 69,814 | 47,895 / 45,063 | 3,155 / 3,077 |
| 기초 | 35,445 / 27,843 (구분 필드 없음) | — | — | — |

표기 단위 조합(표준+우리말샘): 일반어만 313,533 / 방언만 62,829 / 북한어만 39,882 / 옛말만 2,555 / 방언+일반어 5,831 / 북한어+일반어 4,205 / 그 밖의 조합 1,451.

### 4.4 표준 ↔ 우리말샘 뜻 번호 일치

- 표준 뜻 509,134개 중 **502,241개(98.6%)** 가 우리말샘 `target_code`와 같은 번호로 존재한다 → 우리말샘은 표준을 사실상 포함한다.
- 우리말샘 뜻 중 표준과 번호가 겹치지 않는 것: 702,318개(방언·북한어·옛말 + 표준 미수록 일반어).

### 4.5 기초사전 어휘 등급 (2음절 이상 한글 명사, 표기 단위)

| 초급 | 중급 | 고급 | 없음 |
|---|---|---|---|
| 1,241 | 5,316 | 20,283 | 1,445 |

### 4.6 세 사전 표제어 중복 (2음절 이상 한글 명사, 정규화 표기 단위)

```
합집합 430,317
            표준 212,931        우리말샘 429,036        기초 27,843
세 사전 모두                  26,849
표준∩우리말샘 (기초 제외)    184,853
표준∩기초 (우리말샘 제외)        641
우리말샘∩기초 (표준 제외)        301
표준만                           588
우리말샘만                   217,033   ← 방언·북한어·옛말 + 표준 미수록 일반어
기초만                            52   (예: '-적' 파생 명사, 최근 외래어 등)
```

- 우리말샘에 일반어 뜻이 있으면서 표준에 없는 표기: **111,605**, 그중 기초에도 없는 것 **111,307** ("우리말샘 전용 일반어", §5).
- 우리말샘 전용 일반어의 전문 분야 상위: 없음 32,123 / 지명 14,877 / 의학 7,464 / 정보·통신 4,664 / 생명 4,163 / 역사 3,743 (표기는 여러 분야에 중복 집계).

### 4.7 병합 시 충돌 규모

| 항목 | 수 |
|---|---|
| 명사 표기 중 동형어(원형이 다른 표제어) 2개 이상 | 43,305 |
| 같은 표기에 명사 뜻과 비명사 뜻이 함께 있음 | 7,256 |
| 어떤 사전에선 명사, 다른 사전엔 표기가 있으나 명사 뜻이 없음 | 2,235 |
| `NotNoun` 후보: 2음절 이상 한글 단어 단위 표기 중 어느 사전에도 명사 뜻이 없음 | 120,777 (그중 일반어 뜻 있음 80,869) |
| 우리말샘 복합 품사(`관·명` 등)만 있고 `명사` 뜻이 없는 표기 | 1,947 (현재 규칙에선 제외) |

---

## 5. 조합 방안

모든 대안에서 공통: 표기(정규화)를 키로 하나의 `words` 테이블에 병합하고, 단어마다 **출처 비트**(`source_flags`: 표준 1 / 우리말샘 2 / 기초 4)와 **어휘 구분 비트**(`usage_flags`: 일반어 1 / 방언 2 / 북한어 4 / 옛말 8)를 둔다.
출처 비트는 판정 규칙(옵션)과 앱 크레딧·리포트에 모두 필요하므로 **두는 것을 권장**한다. 비용은 행당 1바이트 수준이다.

| | A. 표준 중심 + 확장은 설정 (권장) | B. 우리말샘 전체를 기본 허용 | C. 사전별 DB 파일 분리 |
|---|---|---|---|
| 기본 허용 단어 | 표준 ∪ 기초의 일반어 명사 **213,284** | 일반어 명사 전체 **324,591** (우리말샘 전용 일반어 111,307 포함) | 표준 DB만 기본(212,931) |
| 우리말샘 전용 일반어 | 설정으로만 허용(기본 OFF) | 기본 허용 | 별도 DB 파일을 켜야 허용 |
| 방언/북한어/옛말 | 설정(기본 OFF, CLAUDE.md §1.1) | 같음 | 같음 |
| 번들 크기 | 21.9 MB 한 파일(전체 포함, 필터는 런타임) | 21.9 MB | 표준 10.3 MB + 확장 약 12 MB(두 파일 질의 병합 필요) |
| R3와의 거리 | 가장 가까움(기본값이 표준 등재어 + 기초 52단어) | 멂 | 가까움 |
| 아이 경험 | "사전에 있는데 안 돼요"가 생길 수 있음(우리말샘 전용어) | 낯선 전문어·지명·신어가 정답으로 통과 → AI 상대가 이상한 단어를 냄 | A와 같음 |
| 안전 위험 | 낮음(감수된 표준 + 학습용 기초가 기본) | **높음**: 감수 표시 없는 11만 단어가 기본 허용 | 낮음 |
| 구현 복잡도 | 낮음(비트 필터 하나) | 낮음 | 높음(두 DB 결합, 한방단어 집계도 두 번) |

> **v4 주석**: 이 표의 "기본 OFF" 권장은 채택되지 않았다. 사용자 결정(CLAUDE.md §1.1, ADR-0010)에 따라 방언·북한어·옛말·우리말샘 전용 일반어는 **기본 허용**이고, 대결 전 설정으로 끌 수 있다.

권장(당시): **A**. 이유는 (1) R3 변경 폭이 가장 작고, (2) 감수 표시가 없는 데이터가 기본으로 열리지 않으며, (3) 한 파일·비트 필터라 구현이 단순하다.
기초사전은 표기 수로는 거의 더해 주는 것이 없고(52개), **어휘 등급(`difficulty`)을 주는 역할**이 핵심이다. 시작 단어 후보: 초급 1,241 + 중급 5,275(안전 프리셋·한방단어 제외 전).

판정 규칙(안 A, 런타임 필터 예):
`허용 = (usage_flags & 허용_구분_마스크) != 0 AND (source_flags & 허용_출처_마스크) != 0 AND (categories & 금지_카테고리) == 0`
- 기본: 구분 마스크 = 일반어, 출처 마스크 = 표준|기초. "우리말샘 일반어 허용"을 켜면 출처 마스크에 우리말샘 추가.
- `⚠️` 이 식은 "단어 단위" 근사다. 표준에서 온 일반어 뜻과 우리말샘에서 온 방언 뜻이 같은 표기에 섞이면 출처·구분 조합을 뜻 단위로 구분하지 못한다. 실측상 영향은 작다(§4.3 조합 표). 정밀하게 하려면 `usage_flags`를 출처별로 나눈 비트(예: 우리말샘 일반어 전용 비트 16)를 하나 더 둔다 → 스키마 §9.2에 반영.

---

## 6. 성능 비교 (실측)

### 6.1 측정 환경

| 항목 | 값 |
|---|---|
| CPU | Intel Core i9-14900 (32 스레드). **측정은 모두 단일 스레드** |
| 메모리 / 저장장치 | 62 GiB / NVMe SSD. 원본 XML은 측정 전에 한 번 읽어 OS 페이지 캐시에 올린 상태(warm) |
| OS | Linux 7.0.0-43-generic |
| 언어·라이브러리 | Python 3.12.3, `xml.etree.ElementTree.iterparse`(C 가속, 항목마다 `clear()`), Python `sqlite3`(SQLite 3.45.1), sqlite3 CLI 3.50.6 |
| 날짜 | 2026-12-04 |
| 스크립트 위치 | 저장소 밖 임시 폴더(세션 스크래치패드 `dict-analysis/`), 커밋하지 않음 |

> **주의**: 모든 수치는 Python 측정값이다. Rust(`quick-xml` + `rusqlite`) 구현의 절대 시간은 다를 것이고(보통 XML 파싱은 더 빠를 것으로 예상하나 **미측정**), 비교에서 의미 있는 것은 **단계 사이의 상대 비율**이다.
> SQLite 조회 시간은 엔진(C) 시간이 대부분이라 Rust에서도 비슷한 크기일 것으로 예상하지만, Python 호출 오버헤드(질의당 약 3 µs)가 포함되어 있다.

### 6.2 빌드 파이프라인

| 단계 | 표준 | 우리말샘 | 기초 | 합계 | 비고 |
|---|---|---|---|---|---|
| (a) XML 스트리밍 파싱 + 필드 추출 1회 | 66.7 s | 177.3 s | 36.3 s | **280.3 s** | 최대 메모리 14 MB (스트리밍 확인) |
| (b) XML → 스테이징 SQLite 적재 | 72.5 s | 191.1 s | 37.4 s | 301.0 s + 인덱스 18.5 s = **319.5 s** | 1,790,526행, **494 MiB**(518,488,064 B), 최대 메모리 40 MB |
| (c) 스테이징 → 앱 DB (SQL `INSERT … SELECT … GROUP BY`) | | | | **12.9 s** + VACUUM 1.1 s | 430,317행 |
| (참고) 1단계 방식: XML → 메모리 집계 → 앱 DB 바로 | | | | **309.4 s** | 최대 메모리 137 MB, 결과 크기 동일(21.9 MB) |
| (참고) 원본 124파일 SHA-256 | | | | **10.8 s** | `sha256sum`, 2.94 GB |

- 스테이징 DB는 예문·멀티미디어·대역어·활용형·역사 정보를 **넣지 않은** 크기다(용례는 라이선스상 재배포 불가이고 분석에도 필요 없음). 뜻풀이는 카테고리 패턴 매칭에 필요하므로 넣었다.
- 스테이징 적재 비용은 파싱 대비 +14%(39 s)뿐이다. 즉 "한 번 변환해 두는" 추가 비용은 작고, 그 뒤 앱 DB 재생성은 **XML 재파싱(309 s) 대비 약 24배 빠르다(13 s)**.

### 6.3 반복 작업 시나리오 (Python 기준 추정 = 위 실측의 합)

| 작업 | 1단계 방식(매번 XML) | 2단계 방식(스테이징) |
|---|---|---|
| 처음 빌드 | 309 s | 320 s + 13 s = 333 s |
| 카테고리 규칙·수작업 목록 수정 후 재빌드 | 309 s | **13 s** |
| 스키마(열) 변경 후 재빌드 | 309 s | 13 s (스테이징에 있는 필드라면) |
| 원본 1개 사전만 갱신(예: 기초) | 309 s | 해당 사전만 재적재 37 s + 13 s |
| 안전 검토용 임의 질의(예: "뜻풀이에 '낮잡아'가 있는 우리말샘 전용 일반어") | XML 전체 재파싱 필요(수 분) | SQL 한 줄(수 초) |

### 6.4 앱 DB 크기 (d) — APK에 들어갈 크기

모두 2음절 이상 한글 명사, 같은 열 구성(§9.2 초안), `meta` 테이블 포함. zip은 deflate 9 압축(APK 내 압축 여부는 아래 주의).

| 변형 | 행 수 | VACUUM 전 | **VACUUM 후** | zip 압축 |
|---|---|---|---|---|
| v1 초안 스키마(`first_char`·`last_char` 열 + `idx_first_char`), 세 사전 전체 | 430,317 | 23.7 MB | **21.9 MB** | 6.8 MB |
| v1 + 덮개 인덱스 `(first_char, usage_flags, categories)` | 430,317 | 24.7 MB | 22.9 MB | 6.9 MB |
| v2 `first_char`·`last_char`를 가상 생성 열로(저장 안 함) + 인덱스 | 430,317 | 19.8 MB | 18.4 MB | 6.1 MB |
| v1, 첫 글자 인덱스 없음 | 430,317 | 15.5 MB | 13.6 MB | 4.0 MB |
| v1, 표준만 | 212,931 | 11.1 MB | 10.3 MB | 3.2 MB |
| v1, 표준 ∪ 기초 표기만 | 213,284 | 11.4 MB | 10.5 MB | 3.3 MB |
| (참고) v1 + 첫 뜻풀이 열 | 430,317 | 73.0 MB | 69.8 MB | 25.2 MB |

- 뜻풀이를 넣으면 3배 이상 커진다 → **앱 DB에 뜻풀이를 넣지 않는다**(크기 + 안전: 부적절한 뜻풀이 문구가 기기에 남지 않음).
- 방언·우리말샘 전용어까지 모두 넣어도 21.9 MB다. 필터는 런타임 비트로 하므로 "표준만 번들"과의 차이는 약 11.6 MB.
- `⚠️ 확인 필요`: Unity Android 빌드에서 `StreamingAssets`가 APK 안에서 압축되는지(압축 시 다운로드 크기는 zip 열에 가깝다). 첫 실행 복사 후 기기 저장 공간은 VACUUM 후 크기 그대로 쓴다.

### 6.5 조회 시간 (e)

대상: v1 앱 DB(430,317행, 첫 글자 2,074종). 단어 존재 확인 = 있는 단어 5,000 + 없는 단어 5,000 무작위. 첫 글자 개수 = `count(*) … WHERE first_char=? AND (usage_flags & 1)!=0 AND (categories & 1)=0`, 2,074개 글자 모두.

| 질의 | SQLite 기본 캐시(2 MB) | 캐시 64 MB + mmap | 비고 |
|---|---|---|---|
| 단어 존재 확인, 기본키(`WITHOUT ROWID`) | 102 µs | **12.6 µs** | sqlite3 CLI 일괄 조인 측정은 질의당 약 2 µs(Python 오버헤드 제외) |
| 단어 존재 확인, 인덱스 없는 일반 테이블(전체 스캔) | 207 ms | — | 약 16,000배 느림 |
| 첫 글자 개수, `idx_first_char` | 391 µs | 187 µs | |
| 첫 글자 개수, 덮개 인덱스 | 154 µs | **48 µs** | 테이블을 읽지 않음 |
| 첫 글자 개수, 인덱스 없음 | 193 ms | 36 ms | |
| 전체 "첫 글자 → 허용 단어 수" 표 1회(`GROUP BY first_char`, StartMatch 캐시용) | 724 ms (인덱스) / 465 ms (인덱스 없음) | 355 ms / **72 ms(덮개 인덱스)** / 209 ms(인덱스 없음) | 대결 시작 때 1회 |
| DB 열기 + 첫 질의 | 0.9 ms | — | |
| (참고) 전체 43만 단어를 메모리 해시로 읽기 | 1.6 s | — | 이후 조회 0.8 µs. 메모리 수십 MB → 모바일에선 비권장 |
| **XML 선형 탐색**(표준 89파일을 스트리밍하며 단어 1개 확인 + 첫 글자 개수) | **66.2 s / 질의** | | 우리말샘까지 하면 약 4~5분 |
| (참고) `grep`으로 우리말샘 원문 바이트 검색 | 0.28 s | | 구조·품사·정규화를 모름 → 판정에 쓸 수 없음 |

결론:
- 런타임에서 XML 직접 검색은 질의당 1분 이상이라 **불가능**하다. 앱은 SQLite(ADR-0002)가 맞다.
- 기본키 + **덮개 인덱스 `(first_char, usage_flags, categories)`** 가 조회·집계 모두 가장 빠르고, 크기 증가는 +1 MB(4.7%)다.
- `wordchain-dict`는 열 때 `PRAGMA cache_size`(수 MB~수십 MB)와 `mmap_size`를 설정하는 것을 권장한다(기본 2 MB 캐시에서는 존재 확인이 8배 느림). 구체 값은 Android 실기기에서 다시 잰다.

---

## 7. 권장안 — 파이프라인 형태 (결정은 사용자)

**원본 XML → 스테이징 DB 변환을 한다(2단계).**

1. `dict-builder stage`: 원본 XML(세 사전) → **스테이징 SQLite**(구현: `core/data/staging/staging.db`, 669 MiB, 커밋 금지). 원본이 바뀐 사전만 다시 적재한다.
2. `dict-builder app`(구현 이름. 초안의 `build`): 스테이징 → **앱 DB**(기본 `core/data/build/dict/words.sqlite`, 25.9 MB, `--out`으로 변경) + `manifest.json` + 라이선스 표기 파일. 카테고리 규칙·수작업 목록은 이 단계에서만 적용한다.

근거(§6):
- 추가 비용이 작다: 스테이징 적재는 파싱 대비 +14%(+39 s), 디스크 0.5 GB(로컬 전용).
- 반복이 빠르다: 카테고리·안전 목록 수정은 자주 일어나는데, 재빌드가 309 s → 13 s.
- 검토가 쉽다: kid-safety-reviewer·dictionary-data가 SQL로 의심 단어를 바로 뽑을 수 있다(§8의 수치도 이렇게 뽑았다).
- 사전 간 병합(동형어·출처 비트·참조어 전파)은 SQL `GROUP BY`/조인으로 표현하는 편이 XML 스트림 위에서 직접 하는 것보다 단순하고 검증하기 쉽다.

1단계 방식이 나은 경우: 디스크 0.5 GB를 쓰기 싫고 카테고리 규칙을 거의 바꾸지 않을 때. 실측상 첫 빌드 시간 차이는 7%(309 s vs 333 s)뿐이다.

**앱 DB 형태 권장**: 한 파일, `WITHOUT ROWID` 기본키(`word`), 덮개 인덱스 `(first_char, usage_flags, categories)`, 뜻풀이 없음, 세 사전 전체를 넣고 필터는 런타임 비트(§5 안 A). → 구현은 사용자 승인(§9)에 따라 `first_char`·`last_char`·`syllables`를 **가상 생성 열**로 두었다(§9.2, 실측 비교 §14.4).

---

## 8. 안전 카테고리 관점의 위험 요소 (kid-safety-reviewer 검토 요청)

> 아래 수치는 **분석용 임시 패턴**(카테고리 규칙 아님)으로 뽑았다. 최종 규칙은 `docs/categories.md`에서 정한다. 이 문서에는 단어 자체를 적지 않았다.

### 8.1 우리말샘 전용 일반어 (111,307 표기)

- XML에 감수/참여 구분이 **없다**(§3.4). 표준과 뜻 번호가 겹치지 않는 일반어를 "참여·확장 표제어"로 근사할 수밖에 없다.
- 표준 미수록 표기 중 임시 패턴에 걸린 수(표기 단위, 모든 어휘 구분 포함):

| 임시 패턴 | 전체 표기 | 그중 표준 미수록 |
|---|---|---|
| P1 속되게 이르는 / 속된 말 / 속어 | 1,196 | 287 |
| P2 낮잡아 / 얕잡아 / 비하 | 3,114 | 991 |
| P3 욕으로 / 욕하여 / 욕설 | 114 | 31 |
| P4 성 관련 어휘 | 990 | 402 |
| P5 폭력·범죄 어휘 | 1,217 | 444 |
| P6 약물·음주·흡연 어휘 | 1,361 | 606 |
| P7 차별·멸시 | 266 | 96 |

- 우리말샘 전용 일반어에는 신어·통신 용어·지명(14,877)·인명이 많아, 패턴으로 못 잡는 비속어·은어가 섞여 있을 가능성이 표준보다 높다. → 안 A(기본 OFF)를 권장했던 주된 이유. **v4 주석**: 사용자 결정으로 기본 허용이 됐으므로(ADR-0010) 이 위험은 안전 프리셋 필터(뜻풀이 패턴·참조어 상속·denylist)로 막는다.

### 8.2 방언·북한어·옛말은 뜻풀이가 "참조"뿐이다

| 구분 | 명사 뜻 | "‘X’의 방언/북한어/옛말" 꼴 | 참조어 X가 위험 패턴에 걸림 | 그중 자기 뜻풀이로는 안 걸림 |
|---|---|---|---|---|
| 방언 | 75,646 | 72,286 (95.6%) | 5,764 | **5,714** |
| 북한어 | 47,895 | 20,769 (43.4%) | 323 | 292 |
| 옛말 | 3,155 | 2,521 (79.9%) | 86 | 84 |

→ 뜻풀이 패턴만 쓰면 방언형 비속어 등이 **빠진다**. 규칙 제안: **참조어의 카테고리를 참조하는 단어에 전파**(`definition_original`의 `<word_no>` 또는 "‘X’의" 문자열을 정규화해 연결). 방언 옵션은 기본 허용이므로(ADR-0010) 반드시 필요하다. 구현은 `docs/categories.md` §4.

### 8.3 그 밖의 위험

| # | 위험 | 규모 | 제안 |
|---|---|---|---|
| R-a | 동형어 병합 시 카테고리 합집합 → 무해한 동형어까지 막힘(과차단) | 동형어 있는 명사 표기 43,305 중 일부 | recall 우선 원칙상 허용. 과차단 단어는 allowlist로 구제, 리포트에 따로 모음 |
| R-b | 뜻풀이 문구가 다양함 | "~게 이르는 말" 빈도 상위: 낮잡아 2,760 / 속되게 2,024 / 놀림조로 803 / 낮추어 365 / 비속하게 78 / 비난조로 52 / 욕하여 48 | `docs/categories.md` 패턴 후보로 넘김 |
| R-c | 고유 명사(전문 분야 인명·지명·책명) | 38,459 표기(임시 집계) | 실존 인물(범죄자 등)이 포함될 수 있음. 별도 카테고리로 둘지 결정 필요 |
| R-d | 기초사전은 학습용이라 안전하다는 가정 | 기초 표기 중 임시 패턴 해당 수백 개(P1 169, P2 201 등) | 기초 등급이 있다고 시작 단어로 바로 쓰지 말고 안전 프리셋을 반드시 적용 |
| R-e | 뜻풀이 원문·수작업 목록이 번들에 들어가는 것 | — | 앱 DB에는 비트만(§6.4, 스킬 §4) |

---

## 9. 통합 DB 스키마 (확정, 2026-12-04 구현)

구현: `core/tools/dict-builder/src/{staging.rs,app.rs,flags.rs}`. 비트 정의는 `flags.rs`가 원천이며 앱 DB `meta.flags`(JSON)에 그대로 들어간다.

### 9.1 스테이징 DB (`core/data/staging/staging.db`, 빌드 전용, 커밋 금지)

`PRAGMA user_version = 1`(스테이징 스키마 버전). 버전이 다르면 표를 모두 지우고 다시 만든다.

```sql
CREATE TABLE stage_meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);   -- stage_rules_version 등
CREATE TABLE source_file (           -- 원본 갱신 감지(§10)
  path TEXT PRIMARY KEY,             -- 'stdict/001.xml' 처럼 원본 폴더 기준 상대 경로
  dict TEXT NOT NULL, bytes INTEGER NOT NULL, sha256 TEXT NOT NULL,
  source_build_date TEXT,            -- lastBuildDate / creationDate
  item_count INTEGER NOT NULL, entry_count INTEGER NOT NULL, sense_count INTEGER NOT NULL,
  duplicate_senses INTEGER NOT NULL, control_chars_removed INTEGER NOT NULL,
  rules_version INTEGER NOT NULL,    -- 파서·정규화 규칙 버전(STAGE_RULES_VERSION)
  staged_at TEXT NOT NULL);
CREATE TABLE control_char (path TEXT, dict TEXT, byte_offset INTEGER, line INTEGER, byte INTEGER);
CREATE TABLE entry (                 -- 표제어(동형어 구분)
  dict TEXT NOT NULL, entry_id TEXT NOT NULL, source_path TEXT NOT NULL,
  raw_word TEXT NOT NULL, norm TEXT, norm_error TEXT, syllables INTEGER, homonym INTEGER,
  word_unit TEXT, word_type TEXT, orig_lang TEXT, vocab_level TEXT, sem_cat TEXT,
  PRIMARY KEY (dict, entry_id));
CREATE TABLE sense (                 -- 뜻. 용례·대역어·멀티미디어는 읽지도 저장하지도 않는다
  dict TEXT NOT NULL, sense_id TEXT NOT NULL, entry_id TEXT NOT NULL,
  pos TEXT, sense_type TEXT, cats TEXT, regions TEXT,   -- cats/regions는 '|' 구분
  definition TEXT,
  PRIMARY KEY (dict, sense_id));
CREATE INDEX idx_entry_norm ON entry(norm);
CREATE INDEX idx_sense_entry ON sense(dict, entry_id);
-- app 단계가 매번 다시 만드는 검토용 표(docs/categories.md §6)
CREATE TABLE review_word (...);  CREATE TABLE review_hit (...);
```

초안과 다른 점:
- `sense.ref_norm`은 두지 않았다. 참조어는 app 단계에서 뜻풀이를 분석해 뽑는다. 참조 규칙을 바꿔도 다시 적재하지 않기 위해서다.
- 항목 ID 규칙:
  - 우리말샘은 `<item>` 하나가 뜻 하나라서 `entry_id`를 원본 표기(동형어 번호 포함)로 둔다.
  - 기초사전 `sense_id`는 `항목val/뜻val`이다. 같은 val이 다시 나오면(속담 하위 항목) `~n`을 붙인다.

### 9.2 앱 DB (`words.sqlite`, 번들)

`PRAGMA application_id = 0x57434442`('WCDB'), `PRAGMA user_version = 3`(`APP_SCHEMA_VERSION`, v4에서 1→2, v5에서 2→3: `idx_words_first` 삭제), page_size 4096, **저널 모드 DELETE(no-WAL)**.

```sql
CREATE TABLE words (
  word         TEXT NOT NULL PRIMARY KEY,   -- NFC 정규화 표기, 2음절 이상 (예: 사과나무)
  pos_flags    INTEGER NOT NULL,
  usage_flags  INTEGER NOT NULL,
  source_flags INTEGER NOT NULL,
  categories   INTEGER NOT NULL,            -- docs/categories.md §1
  difficulty   INTEGER,                     -- 기초 등급 1 초급 / 2 중급 / 3 고급 (낼 수 있는 명사 뜻 기준 최솟값), 없으면 NULL
  safe_without_allowlist INTEGER NOT NULL,  -- v2: allowlist·원어 구분(B안) 전에도 안전 5종 0이면 1 (시작 단어·AI 풀 전용)
  first_char TEXT    GENERATED ALWAYS AS (substr(word, 1, 1))  VIRTUAL,
  last_char  TEXT    GENERATED ALWAYS AS (substr(word, -1, 1)) VIRTUAL,
  syllables  INTEGER GENERATED ALWAYS AS (length(word))        VIRTUAL
) WITHOUT ROWID;
-- v3: idx_words_first 삭제(D10). 첫 글자 개수는 first_char_summary, 첫 글자 목록은 기본키 범위(word >= c AND word < c 다음 글자)로 읽는다
-- v2: 등급 단어(시작 단어 후보) 전용 부분 덮개 인덱스 (약 2.6만 행, 565,248 B)
CREATE INDEX idx_words_graded ON words(word, difficulty, pos_flags, usage_flags, source_flags, categories, safe_without_allowlist)
  WHERE difficulty IS NOT NULL;
CREATE TABLE first_char_summary (            -- v2: 첫 글자별 단어 수 요약 (words를 GROUP BY 한 결과)
  first_char  TEXT    NOT NULL,              -- wordchain_hangul::first_syllable
  pos_flags   INTEGER NOT NULL,
  usage_flags INTEGER NOT NULL,
  categories  INTEGER NOT NULL,
  word_count  INTEGER NOT NULL,
  PRIMARY KEY (first_char, pos_flags, usage_flags, categories)
) WITHOUT ROWID;
CREATE TABLE meta (key TEXT NOT NULL PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID;
```

- **첫 글자 요약 표(v2)**: 런타임은 "첫 글자 c로 시작하고 현재 필터(낼 수 있는 명사·어휘 구분·금지 카테고리)를 통과하는 단어 수"를
  `SELECT SUM(word_count) FROM first_char_summary WHERE first_char=? AND pos_flags&19 AND usage_flags&? AND categories&?=0`으로 센다.
  필터 조합이 대결마다 달라도 행 수가 작아(첫 글자당 평균 15행) 바로 합할 수 있다. 실측 36,707행, 2,484글자, 532,480 B(§14.2).
  `words`를 직접 센 값과 같음을 테스트로 확인한다(`first_char_summary_matches_full_count`).
- **no-WAL(v2에서 고정)**: 앱은 DB를 읽기 전용으로 연다. WAL이면 `-wal`/`-shm` 파일이 필요해 읽기 전용 위치에서 열기 어렵다.
  빌더는 롤백 저널로 쓰고 `VACUUM INTO`로 내보낸다. 헤더 바이트 18·19가 1(레거시)이고 옆 파일이 남지 않음을 테스트로 고정했다(`app_db_is_not_wal_and_leaves_no_side_files`).
- **`idx_words_graded`(v2)**: `graded_words`가 표 전체를 훑지 않고 등급 행만 표기 순으로 읽게 한다(정렬 없음, 테스트로 고정). 개발 PC에서 235 ms → 14~25 ms.
  같은 v2 안에서 더한 인덱스라 런타임은 이 인덱스가 없어도 동작한다(느릴 뿐).
- **`safe_without_allowlist`(v2)**: 정의와 쓰임은 `docs/categories.md` §9. v1 DB에는 이 열이 없다(빌더의 이전 DB 비교는 1로 간주).

| 비트 | `pos_flags` | `usage_flags` | `source_flags` |
|---|---|---|---|
| 1 | 일반 명사 | 일반어(표준·기초 뜻) | 표준국어대사전 |
| 2 | 지명 | 방언 | 우리말샘 |
| 4 | 지명 아닌 고유 명사(인명·책명·기타) | 북한어 | 한국어기초사전 |
| 8 | 의존 명사(낼 수 없음) | 옛말 | — |
| 16 | 명사 겸 다른 품사(`관·명` 등) | 우리말샘 전용 일반어 | — |
| 32 | 명사 아닌 품사 | — | — |

- **낼 수 있는 명사** = `pos_flags & 19 != 0`(일반 명사·지명·복합 품사 명사). `pos_flags`가 이 비트 없이 4만 있으면 "이번 대결에서 쓰지 않는 종류"이고, 8·32만 있으면 `NotNoun`이다.
  - 근거: 사용자 결정(2026-12-04). 의존 명사는 비명사, 복합 품사 명사는 명사, 비지명 고유명사는 플래그로 남긴다.
  - 고유 명사 구분은 사전의 분야(`cat`)로 한다. `인명`·`책명`·`고유명 일반`은 4, `지명`은 2.
  - 이유: 지명은 교과서·지도에 나오는 학습 어휘라 끝말잇기에 자연스럽다. 인명·작품명은 수가 많고, 초등학생이 사전 등재 여부를 예측하기 어렵다.
- `usage_flags`, `source_flags`는 **낼 수 있는 명사 뜻**에서 모은다. 그런 뜻이 없으면 모든 뜻에서 모은다.
  - 일반어 비트가 있으면 우리말샘 전용 일반어 비트는 떼어 낸다.
  - 리포트의 "기본 허용" = 낼 수 있는 명사 + `categories & 31 == 0`(어휘 구분은 따지지 않음, `WordRow::is_default_allowed`).
  - 런타임 기본 설정은 방언·북한어·옛말·우리말샘 전용 일반어를 **모두 허용**한다(CLAUDE.md §1.1, ADR-0010). 그래서 기본 대결의 허용 집합은 리포트의 "기본 허용"과 같다. 설정으로 어떤 구분을 끄면 `usage_flags & 허용_구분_마스크 != 0`을 더한다(일반어만 켠 경우 수는 §14.3).
- **첫 글자 인덱스 삭제(v3, D10 결정)**: v2까지는 `idx_words_first(first_char, usage_flags, categories, pos_flags)`가 있었다(13,180,928 B, DB의 절반).
  - 런타임(`wordchain-dict`)은 이 인덱스를 쓰지 않았다. 개수는 `first_char_summary`, 등급 단어는 `idx_words_graded`, 존재 확인은 기본키로 읽는다.
  - 첫 글자로 시작하는 목록이 필요하면 기본키 범위(`word >= c AND word < 다음 코드포인트`)로 읽는다. `words`는 `WITHOUT ROWID`라 기본키 순서가 곧 표기 순서다(테스트로 질의 계획 고정).
  - 측정과 판단은 §14.2·§14.4.1.
- `meta` 키: `schema_version`, `format`(=`wordchain-words-sqlite`), `source`, `source_via`, `source_build_dates`, `source_sha256`(파일 해시 요약), `rules_sha256`, `stage_rules_version`, `license`, `license_url`, `attribution`(=`THIRD_PARTY_NOTICES.md` 원문), `word_count`, `flags`, `max_syllables`, `max_syllables_playable`(v2), `first_char_summary_rows`(v2).
  - **빌드 시각은 넣지 않는다**(결정론). 빌드 시각은 `manifest.json`의 `build_time_utc`에만 넣는다.

### 9.2.1 런타임 읽기 (`wordchain-dict`, 2026-12-04 구현)

- `SqliteDictionary::open(path)`: `file:…?immutable=1` URI, `READ_ONLY | NO_MUTEX | URI`로 연다. `PRAGMA query_only = 1`도 건다.
  - `immutable=1`은 조회마다 드는 파일 잠금·변경 감지를 없앤다(개발 PC에서 순차 조회 약 60 µs → 10 µs). 대신 **열어 둔 동안 파일을 바꿔치면 안 된다**. 앱은 DB에 쓰지 않으므로 맞는 조건이다.
  - 확인 순서: SQLite 파일 → `application_id` → `user_version == 3`(`SUPPORTED_SCHEMA_VERSION`, v2 DB는 `SchemaMismatch`) → 표 3개(`words`, `first_char_summary`, `meta`) → `meta.flags`의 카테고리와 안전 프리셋 5종 id.
    `user_version`만 `DictOpenError::SchemaMismatch`, 나머지는 `DictOpenError::Open`.
  - 카테고리 id ↔ 비트는 `meta.flags.categories`에서 읽는다(하드코딩 없음).
  - 열 때 `first_char_summary` 전체(36,707행, 약 0.7 MB)를 메모리에 올린다. `count_allowed_by_first_char`는 이것만 쓴다.
- `graded_words`는 `idx_words_graded`로 표기의 코드포인트 순(BINARY 정렬)으로 읽는다. `lookup`은 기본키 조회이며 입력은 `normalize_word`의 결과여야 한다(DB 키가 같은 형태임을 실 DB 전수로 확인).
- `words_starting_with(first, offset, limit)`(ADR-0025, 2026-12-04 구현)는 기본키 범위 조회다: `word >= first AND word < first||U+10FFFF`, BINARY 정렬, `LIMIT/OFFSET`. 필터 없음. 실 DB(v4) 측정: StartMatch(기본 설정) release 중앙값 12.3 ms(최대 12.9 ms, 10회), debug 42 ms. StartMatch 한 번의 호출 수는 seed 0~9 모두 1회. 기본 설정의 시작 단어 후보 6,020개(기준 100 이상 5,625개) 가운데 "한방단어가 아닌 이을 단어" 조건에서 떨어지는 후보 0개(끝글자 607종 전수 확인).
- 캐시 크기·mmap은 기본값이다. 실기기에서 정한다(architecture §5.6 D8).

### 9.3 병합·충돌 규칙 (확정)

| 필드 | 규칙 |
|---|---|
| 키 | 정규화 표기(§9.5). 동형어와 세 사전을 한 행으로 |
| 포함 범위 | 단어 단위(`단어`/`어휘`, 기초사전은 단위 없음) 표제어 중 2음절 이상. 비명사도 넣는다(`NotNoun` 판정용). 구·속담 단위는 행으로 넣지 않고 카테고리 근거로만 쓴다 |
| 품사 | 뜻별 품사 비트의 합집합 |
| 어휘 구분·출처 | 위 9.2 |
| 난이도 | 기초사전의 낼 수 있는 명사 뜻 등급 최솟값 |
| 카테고리 | `docs/categories.md` §4 |

### 9.4 단계 수

두 단계(`stage` → `app`). 근거는 §6·§7이고, Rust 실측은 §14.

### 9.5 표제어 정규화 순서 (`src/headword.rs`)

1. 동형어 번호 제거: 끝의 ASCII 숫자. 표준·우리말샘만이다. 기초사전 표제어에는 번호가 붙지 않는다.
2. `-`·`^` 제거.
3. `wordchain_hangul::normalize_word`: NFC 정규화와 공백 제거. 완성형 한글이 아닌 글자가 있으면 오류로 보고 `entry.norm_error`에 남기고 앱 DB에서 뺀다.
4. `wordchain_hangul::syllable_count >= 2`이면 앱 DB 대상이다.

---

## 10. 원본 갱신과 재빌드 (구현됨)

### 10.1 입력 감지

- `stage` 시작 시 원본 파일 전체의 크기·SHA-256을 병렬로 계산한다(2.94 GB에 1.2 s).
- **사전 단위**로 `source_file`과 비교한다.
- 다시 적재하는 경우는 다음과 같다. 각 경우의 이유를 화면에 출력한다.
  - 처음 적재
  - 파일 목록이 바뀜(추가·삭제)
  - 크기·해시가 바뀜
  - `STAGE_RULES_VERSION`이 바뀜
- 다시 적재할 때는 그 사전 행을 지우고 한 트랜잭션으로 다시 넣는다. 도중에 실패하면 이전 상태로 남는다.
- `--force`는 모두 다시 적재한다.
- 기초사전 XML의 제어 문자(C0 중 탭·LF·CR 제외)는 파싱 전에 바이트 단위로 지운다. 위치(파일, 바이트 오프셋, 줄, 값)는 `control_char` 표와 빌드 리포트에 남는다.
- `app`은 기본으로 원본을 다시 해시해 스테이징과 비교한다. 다르면 **빌드를 멈춘다**(`StaleStaging`). `--allow-stale`로 무시하고, `--skip-raw-check`로 비교를 생략한다.
- 같은 스테이징과 같은 규칙 파일이면 `words.sqlite`가 바이트 단위로 같다.
  - 방법: 메모리 DB에 정렬 순서로 넣고, `ANALYZE` 후 `VACUUM INTO`로 쓴다.
  - 테스트 `deterministic_output`이 이를 보장하고, 실데이터에서도 같은 sha256을 확인했다(§14.2).

### 10.2 재빌드 소요 시간 (Rust 실측, §14)

| 변경 | 명령 | 시간 |
|---|---|---|
| 카테고리 규칙·목록만 | `app` | 약 36~44 s |
| 원본 변화 없음 | `stage` | 1.2 s(해시만, 모두 건너뜀) |
| 기초사전만 갱신 | `stage` + `app` | 약 3 s + 40 s |
| 표준만 갱신 | `stage` + `app` | 약 8 s + 40 s |
| 우리말샘만 갱신 | `stage` + `app` | 약 19 s + 40 s |
| 전체(`--force`, 규칙 버전 변경) | `all --force` | 약 40 s + 40 s |

### 10.3 갱신 절차 (사람)

1. 새 원본을 `core/data/raw/korean-dict-nikl-master/{stdict,opendict,krdict}/`에 둔다. 출처·날짜를 `THIRD_PARTY_NOTICES.md`와 이 문서 §1.4에 갱신한다.
2. `cd core && cargo run --release -p dict-builder -- all`을 실행한다.
3. 빌드 리포트의 `diff_from_baseline.newly_safety_flagged`·`safety_cleared`·`added_with_safety_category`를 kid-safety-reviewer에게 넘긴다(`diff_from_previous`는 같은 규칙으로 재빌드하면 0이라 검토 기준으로 쓰지 않는다). 검토가 끝나면 `--update-baseline`으로 기준을 옮긴다.
4. 앱 번들로 복사한다: `--out ../unity/WordChainBattle/Assets/StreamingAssets/dict`로 다시 실행하거나, `core/data/build/dict/`의 세 파일을 복사한다. 손으로 편집하지 않는다.

### 10.4 명령 (`core/`에서 실행)

```bash
cargo run --release -p dict-builder -- status            # 원본과 스테이징 비교만
cargo run --release -p dict-builder -- stage [--force]   # XML → staging.db (바뀐 사전만)
cargo run --release -p dict-builder -- app [--out DIR] [--allow-stale] [--skip-raw-check] [--baseline FILE] [--update-baseline]
cargo run --release -p dict-builder -- all [--force] [--out DIR]   # stage + app
cargo test -p dict-builder                               # 픽스처 테스트
```

공통 옵션: `--raw DIR`(원본), `--staging FILE`, `--threads N`(0=자동, 최대 8). `app` 옵션: `--lists DIR`(규칙 폴더), `--report FILE`, `--review-dir DIR`(검토용 텍스트 9종, `docs/categories.md` §6.2 — 부적절한 단어가 그대로 들어가므로 **저장소 밖** 경로만 쓴다), `--baseline FILE`(검토 기준 DB, 기본 `core/data/build/baseline/words.sqlite`, 없으면 직전 DB로 채움), `--update-baseline`(이번 결과를 새 기준으로 복사 — 검토가 끝난 빌드에서만).

| 산출물 | 위치(기본) | 커밋 | 번들 |
|---|---|---|---|
| `staging.db` | `core/data/staging/` | 금지(.gitignore) | 아니오 |
| `words.sqlite`, `manifest.json`, `DATA_LICENSE.txt` | `core/data/build/dict/` | 금지(.gitignore) | 예(StreamingAssets로 복사) |
| `build_report.json` | `core/data/build/report/` | 금지(.gitignore) | **아니오**(단어 표본 포함) |
| 기준 DB `words.sqlite` | `core/data/build/baseline/` | 금지(.gitignore) | 아니오 |
| 규칙·목록 | `core/tools/dict-builder/lists/` | 예 | **아니오** |

### 10.5 의존성

`dict-builder`는 작업 공간 의존성만 쓴다: `wordchain-hangul`, `quick-xml`, `rusqlite`(bundled), `sha2`, `serde_json`, `clap`, `thiserror`. 병렬 처리는 표준 라이브러리 스레드(`std::thread::scope`)로 했다. `rayon`이나 `regex`는 추가하지 않았다.

---

## 11. 앱 크레딧·번들 표기

`THIRD_PARTY_NOTICES.md` §2(오케스트레이터 작성)를 따른다. 번들 파일:

| 위치 | 내용 |
|---|---|
| `words.sqlite`의 `meta` 테이블 | `source`(세 사전), `source_via`(미러 URL), `source_build_dates`, `license`=CC BY-SA 2.0 KR, `license_url`, `attribution` |
| `manifest.json` | 위 항목 + 원본 파일 해시 요약, 규칙·목록 해시, 빌드 날짜, 표제어 수, 스키마 버전 |
| `DATA_LICENSE.txt` | 출처 표기 + 라이선스 URI (S9 제4조) |
| DB 파일 | 암호화·난독화하지 않음 |

---

## 12. 비밀·원본 관리 점검 (2026-12-04)

- `.gitignore`: `**/.env`, `**/.env.*`, `core/data/raw/` 있음(확인됨).
- `core/data/staging/`, `core/data/build/` 도 `.gitignore`에 있음(2026-12-04 재확인).
- 테스트 픽스처(`core/tools/dict-builder/tests/fixtures/`)는 직접 지어낸 가상 항목뿐이다. 실제 원본의 뜻풀이·용례를 옮기지 않았다.

---

## 13. 미확인·결정 필요 목록

| # | 항목 | 상태 |
|---|---|---|
| U1 | 공식 "전체 내려받기" 현재 형식(엑셀 vs XML ZIP) | `⚠️ 확인 필요`(로그인 필요). 미러 자료는 XML |
| U2 | 공식 내려받기 화면의 별도 이용 조건 문구 | `⚠️ 확인 필요` |
| U3 | 오픈 API 호출 한도 | `⚠️ 확인 필요`(현재 계획에선 불필요) |
| U4 | 동일조건변경허락 적용 범위(DB만 vs 앱 전체) | `⚠️ 확인 필요`(법률 해석) |
| U5 | 표준에 방언·북한어·옛말이 남아 있는지 | **확인됨: 없음**(뜻 509,134개 전부 일반어) |
| U6 | 우리말샘 감수/참여 구분 | **XML에 없음**(확인됨). 웹 화면 구분 여부는 `⚠️ 확인 필요` |
| U7 | 미러 원본과 공식 원본의 동일성 | 공식 통계와 0.1% 이내 일치. 해시 검증은 불가 |
| D1 | 조합 방안(§5 A/B/C)과 "우리말샘 전용 일반어" 기본값 | **결정됨**: 한 DB, 네 구분 모두 기본 허용(ADR-0010) |
| D2 | 파이프라인 1단계 vs 2단계(§7) | **결정됨: 2단계**(구현 §10) |
| D3 | `NotNoun` 집합을 앱 DB에 넣을지 | **결정됨: 넣음**(비명사 전용 118,839행) |
| D4 | 고유 명사(인명·지명·책명) 처리 | **결정됨**: 지명은 낼 수 있음, 그 밖은 플래그(§9.2) |
| D5 | 원본 파서 `quick-xml`, 해시 `sha2` 도입 | ADR (ADR-0007 보완) |
| D6 | 앱 용량 목표 | ADR-0001 미결정 항목 |
| D7 | 선택 카테고리(전문어·종교·군사)의 기본값 | **결정됨**: 셋 다 기본 허용, 군사 `all`(ADR-0022, `docs/categories.md` §1). 2026-12-07 추가한 금속 이름(`metal`)은 **앱 기본 금지, 끌 수 있음**(ADR-0058) |
| D8 | 라운드 시작 단어의 "이을 단어 수" 기준값 | 사용자 결정(§14.5) |
| D9 | 동형어 합집합으로 막히는 기초 어휘 처리(allowlist 검토 vs 원어 구분 규칙) | **결정됨**: 둘 다(A안 allowlist 326건 + B안 원어 구분), ADR-0022, `docs/categories.md` §4.2·§5.1 |
| D10 | `idx_words_first` 유지 여부 | **결정됨: 삭제**(2차 검토 추천안 승인, 2026-12-04). 측정에서 퇴행 없음 → 스키마 v3, DB −13.18 MB(§14.2) |
| D11 | allowlist로 뺀 비트를 그 말의 변이형(방언 등)에도 풀어 줄지 | **결정됨: 풀어 주지 않음**(2차 검토 추천안 승인, 2026-12-04). 참조어의 allowlist 비트만으로 막힌 행 2,025(v2 대비 새로 막힘 1,227), 기초사전 표기 57, 초급·중급 0(`docs/categories.md` §4). 3차 검토에서 기초사전 표기 56개(명사)는 allowlist로 개별 구제(`docs/categories.md` §5.3) |

---

## 14. Rust `dict-builder` 실측 (2026-12-04)

### 14.1 환경

- 원본: §1.4와 같은 파일(124개, 2,936,216,578 B). 표준 xml은 **88파일**이다(§3.1·§6.5의 "89파일"을 정정한다).
- 빌드: `--release`, 8 작업 스레드.

### 14.2 시간·크기

| 단계 | 결과 |
|---|---|
| `stage`(처음, 전체) | **39.6 s**. 해시 1.2 s, 표준 6.4 s, 우리말샘 17.4 s, 기초 1.8 s, 그 밖에 색인·ANALYZE. 최대 RSS 약 2.0 GB |
| `stage` 다시 실행(변경 없음) | **1.2 s**, 세 사전 모두 건너뜀. RSS 0.7 GB |
| `app` | **36~44 s**(원본 재해시 1.2 s 포함). 스테이징 읽기·집계·규칙 약 28~32 s, DB 쓰기 2.8 s, 검토 표 3 s. 최대 RSS 1.5 GB |
| 스테이징 DB | 701,329,408 B (669 MiB) |
| `words.sqlite`(VACUUM 후) | v1 25,862,144 B → **v2 27,525,120 B (26.3 MiB)**(`idx_words_graded` 포함) |
| v2 내부 크기(dbstat) | `words` 13,205,504 B, `idx_words_first` 13,180,928 B, `idx_words_graded` 565,248 B, `first_char_summary` 532,480 B(36,707행), `meta` 16,384 B, 통계 표 16,384 B |
| **`words.sqlite` v3**(VACUUM 후, `idx_words_first` 삭제) | **14,340,096 B (13.7 MiB)**, v2 대비 −13,185,024 B. sha256 `0a2c583cfd2f4dda93346fe6f87a9ab26434131d42648dbb46ab5c184130ef74` |
| **`words.sqlite` v4**(3차 검토 반영, 스키마 v3 그대로) | **14,340,096 B (13.7 MiB)**, 크기 변화 없음. sha256 `ffda82c46d7c14b3064264149e4ca10509c0842d7c6c56dce4a0517047c2b19f` |
| **`words.sqlite` v5**(2026-12-07, `metal` 추가 — ADR-0058, 스키마 v3 그대로) | **14,348,288 B (13.7 MiB)**, v4 대비 +8,192 B(첫 글자 요약 표 36,613 → 36,783행). sha256 `66a8f140ef3fb189a15c54a55ab53a2841f174d6cbcf72d3148b2896430914c9`. v4와 비교: 행 수 같음, `metal` 비트만 270행에 붙음, 다른 열·다른 비트 변화 0. 두 번 빌드해 같은 sha256 확인. 출력은 `core/data/build/dict/`(앱 assets 복사는 `scripts/copy-dict.sh`) |
| v4 번들 | 4차 안전 확인 "번들 가능" 뒤 `unity/WordChainBattle/Assets/StreamingAssets/dict/`로 내보냄(같은 sha256). 기준 DB(`core/data/build/baseline/words.sqlite`)도 v4로 갱신. 다음 빌드 대기 항목은 `docs/categories.md` §8.3 |
| `app`(v4) | 약 53 s(집계·규칙 43.5 s, DB 쓰기 1.8 s, 검토 표 3.3 s, 원본 재해시 1.2 s) |
| v3 내부 크기(dbstat) | `words` 13,209,600 B, `idx_words_graded` 565,248 B, `first_char_summary` 528,384 B, `meta` 16,384 B, 통계 표 16,384 B, 스키마 4,096 B |
| `app`(v3) | 약 53 s(집계·규칙 43.1 s, DB 쓰기 1.9 s, 검토 표 3.2 s, 원본 재해시 1.2 s) |
| `app`(v2) | **약 51 s**(집계·규칙 42.3 s — 3중 해석과 B안 포함, DB 쓰기 3.0 s, 검토 표 3.1 s) |
| 최대 음절 수(v2) | 전체 **22**, 낼 수 있는 명사 **22**(`meta.max_syllables`, `max_syllables_playable`) |
| 결정론 | 같은 입력으로 `app`을 두 번 실행하면 sha256이 같다(실데이터, v2 재확인 `aa44d243…5730dd`, v3 세 번 재빌드 모두 `0a2c583c…130ef74`, v4 두 번 재빌드 모두 `ffda82c4…7c2b19f`) |

Python 분석치와 비교:
- `app` 약 13 s(SQL만) → Rust 36~44 s. Rust는 뜻풀이 패턴 269개, 참조어 분석, 검토 표, 리포트를 모두 포함한다.
- `stage` 약 5분 20초 → 39.6 s.

### 14.3 단어 수

| 항목 | 수 |
|---|---|
| 스테이징 표제어 / 뜻 | 표준 436,578 / 509,134, 우리말샘 989,871 / 1,204,559, 기초 56,555 / 76,833 |
| 앱 DB 행(2음절 이상 단어 단위 표기) | **551,092** |
| 낼 수 있는 명사(`pos & 19`) | **420,276** |
| 기본 허용(낼 수 있는 명사 + 안전 5종 통과, 어휘 구분 무관) = **런타임 기본값** | v1 396,912 → v2 398,726 → v3 398,020 → **v4 398,042** |
| `safe_without_allowlist = 0` | v2 28,448행(그중 기본 허용 1,866) → **v4 27,745행(그중 기본 허용 745)** |
| 일반어만 켠 설정(일반어만 + 안전 5종 통과 + 낼 수 있는 명사, v1 측정) | 184,872 |
| 비명사 전용 행(`NotNoun`) | 118,839 |
| 비지명 고유명사 전용 행 | 11,977 |
| 지명 전용 행 | 19,579 |
| 의존 명사 비트 | 947 |
| 복합 품사 명사 비트 | 3,267 |
| 제거한 제어 문자 | 7개(전부 `krdict/001.xml`의 0x08) |

출처 조합(낼 수 있는 명사):

| 조합 | 수 |
|---|---|
| 우리말샘만 | 216,292 |
| 표준+우리말샘 | 176,134 |
| 세 사전 모두 | 27,461 |
| 우리말샘+기초 | 317 |
| 기초만 | 65 |
| 표준만 | 7 |

어휘 구분(낼 수 있는 명사, 비트별):

| 구분 | 수 |
|---|---|
| 일반어 | 203,984 |
| 우리말샘 전용 일반어 | 110,325 |
| 방언 | 69,907 |
| 북한어 | 45,106 |
| 옛말 | 3,084 |

난이도(낼 수 있는 명사): 초급 1,241 / 중급 5,275 / 고급 19,933.

카테고리별 수는 `docs/categories.md` §7에 있다.

Python 분석과 다른 점과 이유:

| 항목 | Python(§4) | Rust | 이유 |
|---|---|---|---|
| 기초 표제어 수 | 53,671항목(§0), 56,552 | 56,555 | Rust는 속담 하위 항목(같은 val 반복)도 `~n`으로 따로 적재한다 |
| 기초 뜻 수 | 73,712 | 76,833 | 위 하위 항목의 뜻 포함 |
| 명사 합집합 | 430,317 | 명사 비트가 있는 행 432,827 / 낼 수 있는 명사 420,276 | Rust는 복합 품사(`관·명` 등, +3,267)를 명사로 세고, 의존 명사(947)와 비지명 고유명사 전용(11,977)을 "낼 수 있음"에서 뺐다(사용자 결정) |
| 출처별 명사 | 표준 212,931 / 우리말샘 429,036 / 기초 27,843 | 212,916 / 432,753 / 27,912 | 같은 이유(복합 품사 포함, 단어 단위만) |
| 앱 DB 크기 | 21.9 MB(명사만 추정) | 25.9 MB | 비명사 118,839행 + 비지명 고유명사 포함 |

### 14.4 런타임 질의 (앱 DB, Python sqlite3 3.45.1)

| 질의 | 결과 |
|---|---|
| 단어 존재·메타(`WHERE word=?`) | 기본키 탐색, 평균 **101 µs**(Python 호출 비용 포함) |
| 첫 글자별 기본 허용 수(`first_char=? AND usage/categories/pos 조건`) | (v2) `idx_words_first` 사용. 2,484글자 평균 0.58 ms, 자주 쓰는 첫 글자 평균 **9~12 ms**. v3에서는 이 인덱스가 없고 런타임은 요약 표로 센다(§14.4.1) |
| 같은 질의, 생성 열을 STORED로 바꾼 경우 | 평균 8.2 ms, DB 31.4 MB(+5.5 MB). 덮개 인덱스는 여전히 쓰지 않음 |

판단:
- 가상 열을 유지한다. 턴마다 한 번 셀 때 12 ms는 충분하다.
- 한방단어 판정·AI 후보처럼 자주 세야 하면, `wordchain-dict`가 첫 글자별 개수를 로딩 시 한 번 계산해 메모리에 두는 편이 낫다. 이 판단은 `wordchain-dict` 설계에 맡긴다.

### 14.4.1 `wordchain-dict` 실측 (Rust, release, 개발 PC, 2026-12-04)

`cargo test -p wordchain-dict --release --test dict real_db_timings -- --nocapture` (실 DB가 있을 때만 돈다).

| 항목 | 시간 |
|---|---|
| `SqliteDictionary::open`(요약 표 적재 포함) | 2~44 ms(파일 캐시 상태에 따라) |
| `count_allowed_by_first_char`(기본 설정, 2,031글자, 합 398,726) | **약 1 ms**(전체 `words`를 세면 약 1,050 ms — 결과가 같음을 실 DB로 확인) |
| `lookup`(표본 2,035개, 흩어진 키) | 평균 **50~65 µs**(있음·없음 비슷). 같은 키 근처를 이어서 찾으면 약 10 µs |
| `graded_words(중급 이하)` 6,516개 | 14~25 ms |
| **`StartMatch` 전체**(카테고리 해석 + 첫 글자 표 + 등급 단어 + 시작 단어 후보 + 선택) | 첫 회 **13.7 ms**, 중앙값 12.2 ms(10회) |

- 개선 전(같은 날, 요약 표를 매번 읽고 등급 인덱스·`immutable` 없음): `StartMatch` 중앙값 268 ms, `graded_words` 235 ms, `count` 46 ms.
- 흩어진 키 조회의 50 µs는 대부분 SQLite 페이지 캐시(기본 2 MB)에 없는 페이지를 읽는 비용이다. 한 턴에 몇 번만 조회하므로 충분하다. 실기기 측정은 남았다.

**D10 측정(v3 결정 근거, 2026-12-04, release, 개발 PC, 같은 데이터로 인덱스 있는 DB와 없는 DB를 번갈아 측정, 중앙값)** — 측정용 임시 예제는 지웠다.

| 항목 | `idx_words_first` 있음 | 없음(v3) |
|---|---|---|
| `SqliteDictionary::open` | 약 31~35 ms | 약 30~32 ms |
| `lookup`(흩어진 키) | 약 4.0~4.2 µs/단어 | 약 3.8~3.9 µs/단어 |
| `StartMatch` 전체 | 약 22~23 ms | 약 17.6~20 ms |
| `graded_words` | 약 5.9~6.6 ms | 약 5.6~6.7 ms |
| 첫 글자 목록(기본키 범위, 단어 수 상위 300글자) | 약 1.30~1.34 ms/글자 | 약 1.26~1.33 ms/글자 |

- 두 DB의 질의 계획은 같았다(기본키, `idx_words_graded`). 인덱스를 지워도 느려진 항목이 없어 지웠다.
- 이 표의 `lookup`이 위 표(50~65 µs)보다 빠른 것은 파일 캐시가 데워진 상태에서 반복 측정했기 때문이다. 두 열의 비교에만 쓴다.

### 14.5 라운드 시작 단어 후보 (사용자 결정 2026-12-04 반영, 리포트 `start_word_candidates`)

정의:
- 후보: 기초사전 초급·중급 + 일반어 + 기본 허용 + 낼 수 있는 명사.
- 이을 단어 수: 끝 음절의 다음 글자 후보로 시작하는 기본 허용 단어 수. 다음 글자 후보는 `wordchain_hangul::next_chars`, 두음법칙 기본값으로 구한다.

| 후보 | 수 | 이을 단어 ≥10 | ≥30 | ≥100 | ≥300 | ≥1,000 | ≥3,000 | 중앙값 |
|---|---|---|---|---|---|---|---|---|
| 초급 | 1,142 | 1,127 | 1,103 | 1,053 | 960 | 599 | 184 | 1,148 |
| 중급 | 4,894 | 4,816 | 4,732 | 4,571 | 4,093 | 2,395 | 783 | 961 |
| 초급+중급 | 6,036 | 5,943 | 5,835 | 5,624 | 5,053 | 2,994 | 967 | 993 |

v2(2026-12-04, 후보에 `safe_without_allowlist = 1` 조건 추가, ADR-0022):

| 후보 | 수 | 이 조건으로 빠짐 | 이을 단어 ≥10 | ≥100 | 중앙값 |
|---|---|---|---|---|---|
| 초급 | 1,142 | 72 | 1,127 | 1,053 | 1,150 |
| 중급 | 4,893 | 255 | 4,815 | 4,571 | 977 |
| 초급+중급 | 6,035 | 327 | 5,942 | 5,624 | 999 |

- 여기서 "기본 허용 단어"는 어휘 구분 필터를 적용하지 않은 수다(방언 등 포함). 런타임 기본값도 네 구분을 모두 허용하므로(ADR-0010) 같은 수다. 설정으로 구분을 끄면 더 작아진다.
- 제안: 기준을 **이을 단어 100개 이상**으로 하면 초급+중급 5,624개가 남는다(93%). 런타임 필터를 반영한 최종 기준은 `wordchain-dict` 구현 때 같은 방식으로 다시 잰다.

v3(2026-12-04, 2차 검토 반영 빌드):

| 후보 | 수 | `safe_without_allowlist`로 빠짐 | 이을 단어 ≥10 | ≥100 | 중앙값 |
|---|---|---|---|---|---|
| 초급 | 1,144 | 86 | 1,129 | 1,054 | 1,150 |
| 중급 | 4,893 | 306 | 4,815 | 4,571 | 963 |
| 초급+중급 | 6,037 | 392 | 5,944 | 5,625 | 993 |

후보 구성(이을 단어 100개 이상 5,625개 기준, 규칙은 바꾸지 않고 측정만, 2026-12-04):

| 항목 | 수 | 비율 |
|---|---|---|
| 초급 / 중급 | 1,054 / 4,571 | 18.7% / 81.3% |
| 외래어(기초사전 원어에 로마자가 있거나 어종이 모두 "외래어") | 605 | 10.8%(초급 11.5%, 중급 10.6%) |
| 한자어(외래어가 아니고 원어가 한자로만 된 표제어가 있음) | 3,289 | 58.5% |
| 한자어 중 추상 개념어(기초사전 의미 범주 "개념 >") | 576 | 10.2%(초급 11.3%, 중급 10.0%) |
| 추상 개념어 전체(어종 무관) | — | 초급 20.7%, 중급 15.2% |

- 기초사전 표제어 다수에 의미 범주가 없어서 추상 개념어 비율은 **하한값**이다.
- 아이에게 낯선 외래어·한자 추상어가 시작 단어로 나오는 문제를 줄이려면 후보 조건(의미 범주·어종·초급 우선 등)을 바꿔야 하며, 이는 규칙 변경이라 사용자 결정이 필요하다.
