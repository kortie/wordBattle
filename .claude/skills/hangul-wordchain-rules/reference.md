# 두음법칙 상세 표와 테스트 벡터

## 1. 변환 대상 중성 집합

- **i/y 계열**: ㅑ(2) ㅕ(6) ㅖ(7) ㅛ(12) ㅠ(17) ㅣ(20)
- 그 밖: ㅏ ㅐ ㅒ ㅓ ㅔ ㅗ ㅘ ㅙ ㅚ ㅜ ㅝ ㅞ ㅟ ㅡ ㅢ

```text
fn next_chars(c, forward, reverse):
    (cho, jung, jong) = decompose(c)
    out = [c]
    if forward:
        if cho in {ㄴ, ㄹ} and jung in IY:  out += compose(ㅇ, jung, jong)
        elif cho == ㄹ:                     out += compose(ㄴ, jung, jong)
    if reverse:
        if cho == ㅇ and jung in IY:        out += compose(ㄹ, jung, jong), compose(ㄴ, jung, jong)
        elif cho == ㄴ and jung not in IY:  out += compose(ㄹ, jung, jong)
    return dedup_keep_order(out)
```

> `ㄹ + ㅒ/ㅢ/ㅘ` 등 실제 단어에 거의 없는 조합도 규칙대로 변환한다(일관성 우선).
> 표에 없는 특례가 필요하면 ADR로 추가한다.

## 2. 정방향 테스트 벡터 (`dueum_forward = true`, `dueum_reverse = false`)

| 끝글자 | 기대 `next_chars` |
|---|---|
| 력 | 력, 역 |
| 녀 | 녀, 여 |
| 뇨 | 뇨, 요 |
| 뉴 | 뉴, 유 |
| 니 | 니, 이 |
| 녁 | 녁, 역 |
| 례 | 례, 예 |
| 료 | 료, 요 |
| 률 | 률, 율 |
| 리 | 리, 이 |
| 림 | 림, 임 |
| 라 | 라, 나 |
| 락 | 락, 낙 |
| 래 | 래, 내 |
| 로 | 로, 노 |
| 론 | 론, 논 |
| 뢰 | 뢰, 뇌 |
| 루 | 루, 누 |
| 릉 | 릉, 능 |
| 르 | 르, 느 |
| 나 | 나 (ㄴ+ㅏ는 변환 없음) |
| 노 | 노 |
| 가 | 가 |
| 역 | 역 (역방향 변환 없음) |

## 3. 역방향 테스트 벡터 (`dueum_forward = false`, `dueum_reverse = true`)

| 끝글자 | 기대 `next_chars` |
|---|---|
| 역 | 역, 력, 녁 |
| 이 | 이, 리, 니 |
| 요 | 요, 료, 뇨 |
| 유 | 유, 류, 뉴 |
| 예 | 예, 례, 녜 |
| 나 | 나, 라 |
| 노 | 노, 로 |
| 능 | 능, 릉 |
| 력 | 력 (정방향 OFF이므로 변환 없음) |
| 가 | 가 |
| 아 | 아 (ㅇ+ㅏ는 대상 아님) |

## 4. 두 방향 모두 ON

| 끝글자 | 기대 `next_chars` |
|---|---|
| 력 | 력, 역 |
| 역 | 역, 력, 녁 |
| 로 | 로, 노 |
| 노 | 노, 로 |
| 녀 | 녀, 여 |

## 5. 두 방향 모두 OFF

모든 글자에 대해 `next_chars(c) == [c]`.

## 6. 정규화 테스트 벡터

| 입력 | 정규화 결과 | 비고 |
|---|---|---|
| `"기 차"` | `기차` | 중간 공백 |
| `"  기차\t"` | `기차` | 앞뒤 공백·탭 |
| `"기차"`(NFD: U+1100 U+1175 U+110E U+1161) | `기차` | 자모 분리 입력 |
| `"기차1"` | `InvalidInput` | 숫자 혼입 |
| `"ㄱ차"` | `InvalidInput` | 호환 자모(낱자) |
| `"기"` | `TooShort` | 1음절 |
