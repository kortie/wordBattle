// 대결 화면 상태(BattleViewState) → 배치 계산 입력. 순수 함수라 회전 시험(EditMode)에서 세션과 함께 돌린다.
//
// 배치는 세션을 읽기만 한다. 세션은 회전(화면 크기)을 모른다 — 회전으로 엔진에 명령이 가지 않는다(ADR-0028 §6의 R1).
using System;
using WordChainBattle.Visual;

namespace WordChainBattle.Game
{
    /// <summary>화면이 잰 글자 크기(폭 → 값). 없는 값은 null/0(배치가 기본값을 쓴다).</summary>
    public struct BattleMeasures
    {
        /// <summary>안내 판 폭 → 전체 높이(다시 띄운 단어 줄 포함).</summary>
        public Func<float, float> NoticeFullAt;

        /// <summary>안내 판 폭 → 다시 띄운 단어 줄을 접은 높이(첫 글자 칩은 남김).</summary>
        public Func<float, float> NoticeEssentialAt;

        public Func<float, int> WordLinesAt;

        public Func<float, int> TurnLinesAt;

        public float TurnWidth;

        public float TimerCaptionWidth;

        public float NextCaptionWidth;

        /// <summary>세로 '모르겠어요'·"내기" 버튼 폭(잰 값, 0이면 기본값).</summary>
        public float GiveUpWidth;

        public float SubmitWidth;

        /// <summary>세로 고정을 요청했고 세로로 서기를 기다리는 중(최대 2초 — PortraitLockWait.Pending, ADR-0035).</summary>
        public bool AwaitingPortrait;
    }

    /// <summary>대결 화면 배치의 입력을 세션 상태에서 만든다.</summary>
    public static class BattleScreenLayout
    {
        /// <summary>연출 중(시작·타격·라운드 리셋·종료) — 무대를 펼친다(ADR-0028 §4·§5).</summary>
        public static bool IsPresenting(BattlePhase phase)
        {
            return phase == BattlePhase.Intro || phase == BattlePhase.HitPause || phase == BattlePhase.Ending;
        }

        /// <summary>
        /// 제출을 엔진에 넘겨도 되는 배치인가(K-2): 회전 안내 카드나 세로 고정 대기 중에는 키보드의 완료 키로 들어온 제출을 막는다
        /// (안내 카드가 거절 안내를 가려 아이가 결과를 못 본다). 입력창 글자는 그대로 남는다. 판정이 아니다.
        /// </summary>
        public static bool CanSubmit(BattleLayout layout)
        {
            return layout == null || layout.AcceptsSubmit;
        }

        /// <summary>확인 창(또는 오류 창)이 떠 있는가.</summary>
        public static bool HasDialog(BattleViewState view)
        {
            return view.Dialog != BattleDialog.None || view.Phase == BattlePhase.Error;
        }

        /// <param name="noticeHeight">안내 판 내용 높이(폭과 무관한 값 — 시험용). 안내가 없으면 무시한다.</param>
        /// <param name="wordLines">이어야 할 단어의 줄 수(세로에서만 2가 될 수 있다).</param>
        public static BattleLayout Compute(BattleViewState view, ScreenMetrics screen, float noticeHeight, int wordLines)
        {
            var has = view.Notice.Kind != NoticeKind.None;
            return Compute(view, screen, new BattleMeasures
            {
                NoticeFullAt = has ? _ => noticeHeight : (Func<float, float>)null,
                WordLinesAt = _ => screen.Shape == ScreenShape.Portrait ? wordLines : 1,
            });
        }

        /// <summary>화면이 잰 값으로 배치를 계산한다.</summary>
        public static BattleLayout Compute(BattleViewState view, ScreenMetrics screen, BattleMeasures measures)
        {
            var has = view.Notice.Kind != NoticeKind.None;
            return BattleLayout.Compute(new BattleLayoutRequest
            {
                Screen = screen,
                Presenting = IsPresenting(view.Phase),
                DialogOpen = HasDialog(view),
                NoticeFullAt = has ? measures.NoticeFullAt ?? (_ => BattleLayout.NoticeMinHeight) : null,
                NoticeEssentialAt = has ? measures.NoticeEssentialAt : null,
                NoticeShowsChars = has && view.Notice.ShowNextChars,
                WordLines = 1,
                WordLinesAt = measures.WordLinesAt,
                TurnLinesAt = measures.TurnLinesAt,
                TurnWidth = measures.TurnWidth,
                TimerCaptionWidth = measures.TimerCaptionWidth,
                NextCaptionWidth = measures.NextCaptionWidth,
                NextCharCount = view.NextChars.Count,
                GiveUpWidth = measures.GiveUpWidth,
                SubmitWidth = measures.SubmitWidth,
                AwaitingPortrait = measures.AwaitingPortrait,
            });
        }
    }
}
