// 규칙 엔진의 C# 쪽 얼굴 (docs/ffi-contract.md §3.1).
// 화면·입력·연출 스크립트는 이 인터페이스에만 의존한다. 네이티브 호출은 WordChainBridge 한 곳에만 있다.
using System;
using System.Collections.Generic;
using UnityEngine.Scripting;

namespace WordChainBattle.Bridge
{
    /// <summary>
    /// 규칙 엔진. 명령 하나를 보내고 결과를 <b>반환값으로만</b> 받는다(이벤트·콜백 없음 → 재진입이 생기지 않는다).
    /// </summary>
    /// <remarks>
    /// 한 엔진에 대한 호출은 서로 겹치면 안 된다(§8.1). MVP는 모든 호출을 Unity 메인 스레드에서 한다.
    /// </remarks>
    public interface IWordChainEngine : IDisposable
    {
        /// <summary>명령 하나를 적용한다.</summary>
        /// <exception cref="NoStartWordException">이 설정으로는 시작 단어가 없다(프로그램 오류가 아니다 — 설정 화면 안내).</exception>
        /// <exception cref="WordChainEngineException">엔진이 오류 응답(<c>ok:false</c>)을 돌려줬다.</exception>
        /// <exception cref="WordChainProtocolException">응답이 계약과 다르다(모르는 <c>type</c> 등).</exception>
        /// <exception cref="ObjectDisposedException">이미 닫은 엔진이다.</exception>
        EngineResponse Apply(WordChainCommand command);
    }

    /// <summary>성공 응답(§3): 이 명령으로 생긴 이벤트와, 적용한 <b>뒤</b>의 턴 타이머.</summary>
    [Preserve]
    public sealed class EngineResponse
    {
        private static readonly WordChainEvent[] NoEvents = new WordChainEvent[0];

        public EngineResponse(IReadOnlyList<WordChainEvent> events, TurnTimer timer)
        {
            Events = events ?? NoEvents;
            Timer = timer;
        }

        /// <summary>일어난 순서대로. 없으면 빈 목록.</summary>
        public IReadOnlyList<WordChainEvent> Events { get; }

        /// <summary>대결 중이 아니면 <c>null</c>. 표시용이다 — 시간 초과는 <see cref="AttackHitEvent"/>로만 안다.</summary>
        public TurnTimer Timer { get; }
    }

    /// <summary>턴 타이머(§3). 20초라는 숫자를 Unity가 따로 갖지 않게 <see cref="LimitMs"/>를 함께 준다.</summary>
    [Preserve]
    public sealed class TurnTimer
    {
        public TurnTimer(int player, long remainingMs, long limitMs)
        {
            Player = player;
            RemainingMs = remainingMs;
            LimitMs = limitMs;
        }

        /// <summary>지금 턴을 가진 플레이어(0 또는 1).</summary>
        public int Player { get; }

        /// <summary>남은 시간(ms).</summary>
        public long RemainingMs { get; }

        /// <summary>턴 제한시간(ms). 시간 막대의 비율은 이 값으로 계산한다.</summary>
        public long LimitMs { get; }
    }
}
