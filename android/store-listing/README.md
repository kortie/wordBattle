# 스토어 등록 그래픽

Google Play 등록용 그림. 글꼴은 저장소의 Noto Sans KR만 쓴다(원주체 사용 금지). 필요: 헤드리스 Chrome(`/usr/bin/google-chrome`, 다른 경로면 `CHROME` 환경변수), 파이썬 PIL.

| 파일 | 설명 |
|------|------|
| `icon.svg` / `icon.html` | 앱 아이콘(말풍선 2개) 원본. `ic_launcher_*.xml`을 옮긴 것 |
| `icon-512.png` | 512×512 RGBA |
| `feature-graphic-1024x500.png` | 1024×500, 알파 없음 (`feature.html`에서 렌더) |
| `frame/template.html` | 스크린샷 틀(캡션 + 둥근 휴대폰 화면) |
| `screenshots/NN-이름.png` | 1080×1920, 알파 없음 |
| `screenshots.txt` | 스크린샷 입력 목록 |

## 렌더

```bash
cd android/store-listing
python3 -I render.py graphics                     # 아이콘 + 피처 그래픽
python3 -I render.py list screenshots.txt         # 목록 일괄 렌더
python3 -I render.py single 캡처.png 출력.png "캡션"   # 한 장만
```

## 목록 파일 형식

한 줄에 `캡처경로<TAB>캡션`. 빈 줄과 `#`로 시작하는 줄은 무시. 번호(NN)는 줄 순서대로 매겨진다.
캡처는 1080×2340 또는 1080×2400 세로 실제 화면이며 내용은 바꾸지 않고 그대로 줄여 넣는다.
다시 렌더하기 전에 `screenshots/` 안의 옛 파일을 지우면 번호가 꼬이지 않는다.

```
/경로/battle.png<TAB>단어를 주고받아요!
```
