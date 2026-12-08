---
name: battle-mode
description: 대결 종목(탱크 대결, 팔씨름, 줄다리기, 로봇 권투 등)의 연출을 추가·수정할 때 사용한다. IBattleStage 구현, BattleStages 프리팹 구성, 타격 횟수(hits)→화면 상태 매핑, 장난감 디오라마 안전 연출 기준(ADR-0031), 종목 등록 체크리스트를 다룬다.
---

# 대결 종목(Battle Mode) 가이드

## 1. 핵심 원칙: 종목은 "연출"일 뿐

- 규칙 엔진은 종목을 모른다. Rust는 `BattleMode` 식별자만 저장하고 이벤트에 실어 보낼 뿐이다.
- **종목 추가 = Unity 프리팹 + `IBattleStage` 구현 추가.** Rust 코드는 바꾸지 않는다.
  (단, `BattleMode` enum에 새 값을 넣는 것은 FFI 계약 변경 → `ffi-contract` 체크리스트 + ADR)
- 종목별로 승리 조건·타격 수를 다르게 하지 않는다. 승패는 항상 `hits_to_win`(기본 3)과 Rust 이벤트로 결정된다.

## 2. 인터페이스

```csharp
public interface IBattleStage {
    void OnMatchStarted(PlayerSlot first, int hitsToWin);   // 초기 자세, 게이지 0
    void OnAttackHit(PlayerSlot attacker, IReadOnlyList<int> hits); // hits[i] = i번 플레이어가 받은 누적 타격 수(계약 확인)
    void OnRoundReset();                                   // 다음 라운드 대기 자세로 (누적 상태는 유지)
    void OnMatchEnded(PlayerSlot winner);                  // 승리/패배 연출
}
```

- 인터페이스의 정확한 시그니처와 `hits` 배열 의미(공격 성공 수 vs 받은 타격 수)는 `docs/architecture.md`/`docs/ffi-contract.md`가 기준이다. 여기와 다르면 문서를 따른다.
- 연출은 **현재 상태에서 다시 그릴 수 있게**(idempotent) 만든다: 같은 `hits`로 두 번 호출돼도 결과 화면이 같아야 한다.
- 스테이지는 엔진을 호출하지 않는다. 이벤트 → `BattleDirector` → `IBattleStage` 단방향.
- 연출 시간 동안 입력을 막을지(타이머 일시정지 포함)는 Rust 규칙(Tick 전달 중단 여부)과 맞물리므로 문서 기준을 따른다.

## 3. 디렉터리

```
Assets/Prefabs/BattleStages/<ModeName>/
  <ModeName>Stage.prefab
  Art/ Anim/ Sfx/
Assets/Scripts/Battle/Stages/<ModeName>Stage.cs   // IBattleStage 구현
Assets/Scripts/Battle/BattleStageRegistry.cs      // BattleMode → 프리팹 매핑 (한 곳)
```

## 4. 종목별 연출 가이드 (hits_to_win = 3 기준)

| 종목 | 타격 1 | 타격 2 | 타격 3 (패배) | 안전 메모 |
|---|---|---|---|---|
| 🪖 탱크 대결 | 물풍선/페인트탄 명중, 탱크에 물감 얼룩 | 얼룩 확대, 탱크가 흔들림 | 탱크가 물감 범벅·풍선 터짐, 운전자가 웃으며 손 흔듦 | 폭발·불·파편·실탄 표현 금지 |
| 💪 팔씨름 | 팔 기울기 1/3 | 2/3 | 손등이 테이블에 닿음, 캐릭터 "으앗!" 넘어짐 | 고통스러운 표정·관절 꺾임 금지 |
| 🪢 줄다리기 | 줄 중앙 표시가 공격자 쪽으로 한 칸 | 두 칸 | 패배 팀 엉덩방아 | 끌려가 다치는 연출 금지 |
| 🤖 로봇 권투 | 스펀지 글러브 명중, 로봇 머리 스프링 "띠용" | 나사 하나 튀어나옴(코믹) | 로봇이 부품 장난감처럼 해체 후 웃는 얼굴 | 인간형 피격 표현 금지, 로봇만 |

공통:
- 장난감 디오라마(ADR-0031): 재질·조명만 사실적, 대상은 장난감. 밝은 색, 피·부상·손상(폭발·불·부서짐)·눈물·조롱 없음, 실제 군용 묘사·위장 무늬 없음. 승자 연출보다 패자 연출이 과하지 않게.
- 효과음은 귀여운 톤("뿅", "철퍽"). 큰 폭발음 금지.
- 승리 화면 문구 예: "OO 승리! 🎉 둘 다 멋졌어요!" — 패자도 격려.
- 텍스트는 TextMeshPro + Noto Sans KR, 최소 크기는 `docs/architecture.md` UX 기준.

## 5. 종목 추가 체크리스트

- [ ] (새 종목이면) `BattleMode` 값 추가 ADR + FFI 계약 갱신
- [ ] `<ModeName>Stage.cs`가 `IBattleStage` 4개 메서드 구현, 같은 입력 재호출 시 화면 동일
- [ ] `BattleStageRegistry`에 등록, Setup 화면 종목 선택지에 아이콘·이름 추가
- [ ] EditMode 테스트: 가짜 이벤트 시퀀스(시작 → 타격 1/2/3 → 종료, 라운드 리셋 포함)로 예외 없이 상태 전이
- [ ] `hits_to_win`이 3이 아닐 때(예: 5)도 게이지가 비례해 동작
- [ ] kid-safety-reviewer 검토 요청(연출 영상/스크린샷 설명 + 문구 목록)
