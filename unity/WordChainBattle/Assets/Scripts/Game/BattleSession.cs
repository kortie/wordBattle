// 대결 한 판의 흐름(프레젠터). MonoBehaviour가 아니다 — FakeWordChainEngine으로 EditMode에서 그대로 시험한다.
//
// 지키는 것:
// - 엔진은 IWordChainEngine으로만 부른다. 판정·점수·승패·다음 첫 글자·남은 시간은 모두 엔진 값이다.
// - 시간: 화면이 매 프레임 Update(Time.unscaledDeltaTime)를 부르면, Playing 단계에서만 tick을 보낸다(ffi-contract §4.4).
//   시작·타격·라운드 리셋·승패 연출 중과 앱이 뒤로 간 동안에는 보내지 않는다. 거절 안내·확인 창이 떠 있어도 보낸다.
// - 거절: 사유별 문구(GameText), 단어는 엔진이 실어 준 때만, 숨김 사유 3종은 입력창을 비운다(architecture.md §9.4).
// - 아이의 입력·금지어를 로그에 남기지 않는다(ffi-contract §6.4).
using System;
using System.Collections.Generic;
using UnityEngine;
using WordChainBattle.Battle;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game
{
    /// <summary>연출 시간(초). 이 동안 tick을 보내지 않으므로 아이의 턴 시간에 들어가지 않는다.</summary>
    public sealed class BattleTiming
    {
        public float IntroSeconds { get; set; } = 1.5f;

        /// <summary>타격 연출(물풍선이 날아가 맞고 흔들림) + 새 라운드 준비.</summary>
        public float HitSeconds { get; set; } = 2.5f;

        /// <summary>승패 연출을 보여 준 뒤 결과 화면으로 가기까지.</summary>
        public float EndingSeconds { get; set; } = 3.5f;
    }

    /// <summary>대결 한 판.</summary>
    public sealed class BattleSession
    {
        /// <summary>화면에 보여 줄 "이번 라운드에서 이어 온 단어"의 최대 수.</summary>
        public const int MaxRoundWords = 6;

        private readonly IWordChainEngine _engine;
        private readonly IBattleStage _stage;
        private readonly MatchSetup _setup;
        private readonly BattleTiming _timing;
        private readonly TickClock _clock = new TickClock();
        private readonly BattleViewState _view = new BattleViewState();
        private readonly List<WordChainEvent> _deferredEvents = new List<WordChainEvent>();
        private readonly List<string> _roundWords = new List<string>();
        private TurnTimer _deferredTimer;
        private bool _hasDeferredTimer;
        private float _pauseLeft;
        private bool _appPaused;

        public BattleSession(IWordChainEngine engine, IBattleStage stage, MatchSetup setup, BattleTiming timing = null)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _stage = stage ?? new NullBattleStage();
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _timing = timing ?? new BattleTiming();
            _view.PlayerNames = setup.PlayerNames();
        }

        /// <summary>화면이 그릴 상태.</summary>
        public BattleViewState View => _view;

        /// <summary>대결이 끝났으면 그 결과(<see cref="BattlePhase.Ending"/> 이후).</summary>
        public MatchOutcome Outcome { get; private set; }

        /// <summary>상태가 바뀔 때마다 는다.</summary>
        public int Revision { get; private set; }

        /// <summary>마지막 오류의 code(개발자용, 아이에게 보이지 않는다).</summary>
        public string LastErrorCode { get; private set; }

        // ───────────────────────── 명령 ─────────────────────────

        /// <summary>대결을 시작한다(start_match). seed는 호출자가 만든다.</summary>
        public void Start(ulong seed)
        {
            if (_view.Phase != BattlePhase.NotStarted)
            {
                throw new InvalidOperationException("the match was already started");
            }

            EngineResponse response;
            try
            {
                response = _engine.Apply(new StartMatchCommand(_setup.ToMatchConfig(seed)));
            }
            catch (NoStartWordException)
            {
                // 프로그램 오류가 아니다 — 설정 화면에서 금지 설정을 줄이도록 안내한다(ffi-contract §6.1).
                _view.Phase = BattlePhase.StartFailed;
                Touch();
                return;
            }
            catch (Exception e) when (IsEngineFailure(e))
            {
                Fail(e);
                return;
            }

            Handle(response);
        }

        /// <summary>단어를 낸다(지금 턴의 선수로). Playing이 아니거나 빈 문자열이면 아무것도 하지 않는다.</summary>
        public void Submit(string text)
        {
            if (!_view.InputEnabled || string.IsNullOrEmpty(text))
            {
                return;
            }

            _view.InputText = text;
            Send(new SubmitWordCommand(_view.CurrentPlayer, text));
        }

        /// <summary>아이가 입력창을 고쳤다. 떠 있던 거절·차례 안내는 다음 입력을 시작하면 사라진다(architecture.md §9.4의 8).</summary>
        public void OnInputEdited(string text)
        {
            text = text ?? string.Empty;
            if (text == _view.InputText)
            {
                return;
            }

            _view.InputText = text;
            if (_view.Notice.Kind == NoticeKind.Rejected || _view.Notice.Kind == NoticeKind.NotYourTurn)
            {
                _view.Notice = BattleNotice.None;
            }

            Touch();
        }

        /// <summary>'모르겠어요'를 눌렀다 — 한 번 더 묻는다.</summary>
        public void RequestGiveUp()
        {
            if (_view.InputEnabled && _view.Dialog == BattleDialog.None)
            {
                _view.Dialog = BattleDialog.ConfirmGiveUp;
                Touch();
            }
        }

        /// <summary>'모르겠어요' 확인 — 지금 턴의 선수가 턴을 포기한다(give_up_turn).</summary>
        public void ConfirmGiveUp()
        {
            if (_view.Dialog != BattleDialog.ConfirmGiveUp)
            {
                return;
            }

            _view.Dialog = BattleDialog.None;
            if (_view.InputEnabled)
            {
                Send(new GiveUpTurnCommand(_view.CurrentPlayer));
            }
            else
            {
                Touch();
            }
        }

        /// <summary>"그만하기"를 눌렀다 — 누가 그만하는지 묻는다.</summary>
        public void RequestForfeit()
        {
            if (_view.InputEnabled && _view.Dialog == BattleDialog.None)
            {
                _view.Dialog = BattleDialog.ChooseForfeit;
                Touch();
            }
        }

        /// <summary><paramref name="player"/>가 대결 전체를 기권한다(forfeit). 상대가 이긴다(엔진 기준. 화면은 승자를 보이지 않는다 — ADR-0027).</summary>
        public void ConfirmForfeit(int player)
        {
            if (_view.Dialog != BattleDialog.ChooseForfeit)
            {
                return;
            }

            _view.Dialog = BattleDialog.None;
            if (_view.InputEnabled)
            {
                Send(new ForfeitCommand(player));
            }
            else
            {
                Touch();
            }
        }

        /// <summary>확인 창을 닫는다.</summary>
        public void CancelDialog()
        {
            if (_view.Dialog != BattleDialog.None)
            {
                _view.Dialog = BattleDialog.None;
                Touch();
            }
        }

        /// <summary>앱이 뒤로 가거나 돌아왔다(OnApplicationPause로만 판단 — ffi-contract §4.4의 4).</summary>
        public void SetAppPaused(bool paused)
        {
            _appPaused = paused;
            if (!paused)
            {
                _clock.DropNextFrame();
            }
        }

        /// <summary>매 프레임 부른다.</summary>
        /// <param name="unscaledDeltaSeconds">Time.unscaledDeltaTime</param>
        public void Update(float unscaledDeltaSeconds)
        {
            if (_appPaused)
            {
                return;
            }

            switch (_view.Phase)
            {
                case BattlePhase.Playing:
                    var elapsed = _clock.Consume(unscaledDeltaSeconds);
                    if (elapsed > 0)
                    {
                        Send(new TickCommand(elapsed));
                    }

                    break;

                case BattlePhase.Intro:
                case BattlePhase.HitPause:
                case BattlePhase.Ending:
                    if (unscaledDeltaSeconds > 0f && !float.IsNaN(unscaledDeltaSeconds))
                    {
                        // 연출 시간은 프레임 상한(250ms)과 상관없이 실제로 흐른 만큼 줄인다.
                        _pauseLeft -= unscaledDeltaSeconds;
                    }

                    if (_pauseLeft <= 0f)
                    {
                        EndPause();
                    }

                    break;
            }
        }

        // ───────────────────────── 응답 처리 ─────────────────────────

        private void Send(WordChainCommand command)
        {
            EngineResponse response;
            try
            {
                response = _engine.Apply(command);
            }
            catch (Exception e) when (IsEngineFailure(e))
            {
                Fail(e);
                return;
            }

            Handle(response);
        }

        private void Handle(EngineResponse response)
        {
            var deferring = IsPausedPhase(_view.Phase) && (_deferredEvents.Count > 0 || _hasDeferredTimer);
            foreach (var ev in response.Events)
            {
                if (deferring)
                {
                    _deferredEvents.Add(ev);
                    continue;
                }

                Apply(ev);

                // 타격 뒤의 round_reset / match_ended는 타격 연출이 끝난 뒤에 보여 준다.
                if (ev is AttackHitEvent)
                {
                    deferring = true;
                }
            }

            if (deferring)
            {
                _deferredTimer = response.Timer;
                _hasDeferredTimer = true;
            }
            else
            {
                ApplyTimer(response.Timer);
            }

            Touch();
        }

        private void Apply(WordChainEvent ev)
        {
            switch (ev)
            {
                case MatchStartedEvent started:
                    OnMatchStarted(started);
                    break;
                case WordAcceptedEvent accepted:
                    OnWordAccepted(accepted);
                    break;
                case WordRejectedEvent rejected:
                    OnWordRejected(rejected);
                    break;
                case TimerWarningEvent warning:
                    if (warning.Player == _view.CurrentPlayer)
                    {
                        _view.TimeRunningLow = true;
                    }

                    break;
                case AttackHitEvent hit:
                    OnAttackHit(hit);
                    break;
                case RoundResetEvent reset:
                    OnRoundReset(reset);
                    break;
                case MatchEndedEvent ended:
                    OnMatchEnded(ended);
                    break;
                case CommandIgnoredEvent ignored:
                    if (ignored.Reason == IgnoreReason.NotYourTurn)
                    {
                        _view.Notice = new BattleNotice(NoticeKind.NotYourTurn, null, GameText.NotYourTurn, NoticeIcon.None, null, false, null, null);
                    }

                    break;
            }
        }

        private void OnMatchStarted(MatchStartedEvent ev)
        {
            _view.HitsToWin = ev.HitsToWin;
            _view.Hits = new[] { 0, 0 };
            _view.Round = 1;
            StartRound(ev.FirstPlayer, ev.StartWord, ev.NextChars);
            _view.Notice = new BattleNotice(NoticeKind.MatchStart, GameText.MatchStartBanner, string.Empty, NoticeIcon.None, null, false, null, null);
            _stage.OnMatchStarted(PlayerSlots.FromIndex(ev.FirstPlayer), ev.HitsToWin);
            BeginPause(BattlePhase.Intro, _timing.IntroSeconds);
        }

        private void OnWordAccepted(WordAcceptedEvent ev)
        {
            _roundWords.Add(ev.Word);
            TrimRoundWords();
            _view.RoundWords = _roundWords.ToArray();
            _view.CurrentWord = ev.Word;
            _view.NextChars = ev.NextChars;
            _view.CurrentPlayer = ev.NextPlayer;
            _view.TimeRunningLow = false;
            _view.Notice = BattleNotice.None;
            _view.Dialog = BattleDialog.None;
            ClearInput();
        }

        private void OnWordRejected(WordRejectedEvent ev)
        {
            var entry = GameText.Reject(ev.Reason);

            // 단어는 엔진이 실어 준 때만, 그리고 표에서 "표시"인 사유만(ADR-0020). 입력 문자열로 대신 띄우지 않는다.
            var word = entry.MayRedisplayWord ? ev.Word : null;
            _view.Notice = new BattleNotice(NoticeKind.Rejected, null, entry.Message, entry.Icon, word, entry.ShowNextChars, null, ev.Reason);

            if (entry.ClearInput)
            {
                // 금지어·끈 종류·금지 카테고리: 그 문자열을 화면 어디에도 남기지 않는다.
                ClearInput();
            }
        }

        private void OnAttackHit(AttackHitEvent ev)
        {
            _view.Hits = (int[])ev.Hits.Clone();
            _view.TimeRunningLow = false;
            _view.Dialog = BattleDialog.None;
            ClearInput();
            var message = ev.Cause == HitCause.Timeout ? GameText.HitByTimeout : GameText.HitByGiveUp;
            _view.Notice = new BattleNotice(NoticeKind.Hit, GameText.HitTitle, message, NoticeIcon.Hit, null, false, ev.Attacker, null);
            _stage.OnAttackHit(PlayerSlots.FromIndex(ev.Attacker), _view.Hits);
            BeginPause(BattlePhase.HitPause, _timing.HitSeconds);
        }

        private void OnRoundReset(RoundResetEvent ev)
        {
            _view.Round = ev.Round;
            StartRound(ev.FirstPlayer, ev.StartWord, ev.NextChars);
            _view.Notice = BattleNotice.None;
            _stage.OnRoundReset();
            if (_view.Phase == BattlePhase.HitPause)
            {
                _view.Phase = BattlePhase.Playing;
            }
        }

        private void OnMatchEnded(MatchEndedEvent ev)
        {
            _view.Hits = (int[])ev.Hits.Clone();
            _view.Dialog = BattleDialog.None;
            _view.TimeRunningLow = false;
            ClearInput();
            Outcome = new MatchOutcome(ev.Winner, ev.Reason, (int[])ev.Hits.Clone(), _view.HitsToWin, _view.PlayerNames);

            // 대결 화면의 종료 안내에는 이긴 선수 이름을 붙이지 않는다(kid-safety #6). 이름은 결과 화면에서만.
            _view.Notice = new BattleNotice(NoticeKind.MatchOver, GameText.MatchOverBanner, string.Empty, NoticeIcon.Hit, null, false, null, null);

            var shown = Outcome.ShownWinner;
            if (shown.HasValue)
            {
                _stage.OnMatchEnded(PlayerSlots.FromIndex(shown.Value));
            }
            else
            {
                // 승자를 보여 주지 않는 종료(no_start_word, forfeit — ADR-0027): 승리·패배 연출 없이 둘 다 대기 자세로.
                _stage.OnRoundReset();
            }

            BeginPause(BattlePhase.Ending, _timing.EndingSeconds);
        }

        private void StartRound(int firstPlayer, string startWord, IReadOnlyList<string> nextChars)
        {
            _roundWords.Clear();
            _roundWords.Add(startWord);
            _view.RoundWords = _roundWords.ToArray();
            _view.CurrentWord = startWord;
            _view.NextChars = nextChars;
            _view.CurrentPlayer = firstPlayer;
            _view.TimeRunningLow = false;
            _view.Dialog = BattleDialog.None;
            ClearInput();
        }

        private void ApplyTimer(TurnTimer timer)
        {
            if (timer == null)
            {
                // 대결 중이 아니다(match_ended 뒤 등 — ffi-contract §3) → 남은 시간을 숨긴다(architecture.md §9.5).
                // 값(RemainingMs 등)은 지우지 않는다. 타격 연출 중에는 이 함수가 연출 뒤로 미뤄지므로 직전 값에서 멈춰 보인다.
                _view.TimerVisible = false;
                return;
            }

            _view.TimerVisible = true;
            _view.CurrentPlayer = timer.Player;
            _view.RemainingMs = timer.RemainingMs;
            _view.LimitMs = timer.LimitMs;
        }

        private void BeginPause(BattlePhase phase, float seconds)
        {
            _view.Phase = phase;
            _pauseLeft = Math.Max(0f, seconds);
        }

        private void EndPause()
        {
            _pauseLeft = 0f;
            var phase = _view.Phase;

            if (phase == BattlePhase.Ending)
            {
                _view.Phase = BattlePhase.Finished;
                Touch();
                return;
            }

            if (phase == BattlePhase.Intro)
            {
                _view.Notice = BattleNotice.None;
                _view.Phase = BattlePhase.Playing;
            }

            // HitPause: 미뤄 둔 round_reset / match_ended를 이제 보여 준다.
            var deferred = _deferredEvents.ToArray();
            _deferredEvents.Clear();
            var timer = _deferredTimer;
            var hadTimer = _hasDeferredTimer;
            _deferredTimer = null;
            _hasDeferredTimer = false;

            foreach (var ev in deferred)
            {
                Apply(ev);
            }

            if (hadTimer)
            {
                ApplyTimer(timer);
            }

            if (_view.Phase == BattlePhase.HitPause)
            {
                // 계약상 오지 않는 경우(타격 뒤에 아무것도 없음)에도 멈춰 있지 않게.
                _view.Phase = BattlePhase.Playing;
            }

            Touch();
        }

        private void ClearInput()
        {
            if (_view.InputText.Length != 0)
            {
                _view.InputText = string.Empty;
            }

            _view.InputRevision++;
        }

        private void TrimRoundWords()
        {
            while (_roundWords.Count > MaxRoundWords)
            {
                _roundWords.RemoveAt(0);
            }
        }

        private void Fail(Exception e)
        {
            var engineException = e as WordChainEngineException;
            LastErrorCode = engineException != null ? engineException.Code : e.GetType().Name;

            // ObjectDisposed·알 수 없는 응답도 이 엔진으로는 더 진행할 수 없다고 본다.
            _view.EngineUnusable = engineException == null || engineException.EngineUnusable
                || engineException.Code == WordChainErrorCodes.DictError;
            _view.Phase = BattlePhase.Error;
            _view.Dialog = BattleDialog.None;
            ClearInput();

            // 개발자용 기록: code만 남긴다(message·명령 JSON·입력 단어는 남기지 않는다).
            Debug.LogWarning("[WordChain] engine failure: " + LastErrorCode);
            Touch();
        }

        private void Touch()
        {
            Revision++;
        }

        private static bool IsPausedPhase(BattlePhase phase)
        {
            return phase == BattlePhase.HitPause || phase == BattlePhase.Intro || phase == BattlePhase.Ending;
        }

        private static bool IsEngineFailure(Exception e)
        {
            return e is WordChainEngineException
                || e is WordChainProtocolException
                || e is ObjectDisposedException
                || e is InvalidOperationException;
        }
    }
}
