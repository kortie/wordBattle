// 대결 화면 배치(순수 함수 — ADR-0028 §4·§5, architecture.md §9.6).
//
// 입력: 화면(dp, 안전 영역, 키보드 높이), 연출 중인가, 확인 창이 떠 있는가, 그리고 화면이 잰 글자 크기(안내 높이, 단어·차례 글 줄 수,
//       남은 시간 문구 폭, "이 글자로 시작해요" 폭). 잰 값은 폭에 따라 달라지므로 "폭 → 값" 함수로 받는다(없으면 상수 값).
// 출력: 각 칸의 사각형과 보임 여부. 화면 요소를 만들거나 지우지 않는다 — BattleScreen이 이 값으로 위치만 옮긴다(회전 유지, §6).
//
// 원칙(기기 점검 2026-12-04): **칸끼리 겹치지 않는다.** 자리가 모자라면 덜 중요한 줄부터 접고 높이를 다시 계산한다.
//   늘 보이는 것: 입력 줄, 누구 차례인지(차례 글), 남은 시간, 허용 첫 글자(④ 줄 또는 안내 카드 안의 칩), 떠 있는 안내.
//   접는 순서: 빈 안내 자리 → 안내 속 다시 띄운 단어 줄 → (안내가 첫 글자 칩을 보이면) ④ 줄을 접고 남은 시간을 단어 카드 옆으로
//             → 단어 카드의 단어(차례 글만 남김) → 마지막 수단으로 안내 높이를 줄임(NoticeCompact).
//
// 세로(위에서부터): ① 위 줄(그만하기, 선수 배지) 또는 점수 한 줄 ② 무대(남는 높이) ③ 단어 카드(차례 + 이어야 할 단어)
//   ④ [이 글자로 시작해요 + 첫 글자 | 남은 시간] ⑤ 안내 ⑥ 입력 줄 → 키보드. 아래에서부터 쌓고 남는 높이를 위에 준다.
//   - 무대가 96dp보다 작으면 접는다(투명하게 — 스테이지 연출 코루틴은 계속 돈다).
//   - 위 줄이 안 들어가면 점수만 한 줄로 작게 보인다(그만하기는 키보드를 내리면 보인다). 그것도 안 되면 숨긴다(kid-safety 2026-12-04 #3).
// 가로: 키보드 없음 → ① 위 줄 ② 무대 ③ 단어 줄 [차례·단어 | 첫 글자] ⑤ 안내 ⑥ 입력 줄.
//   들어가지 않거나 키보드가 있으면 "가로 좁은 배치"(LandscapeKeyboard): 오른쪽 열에 [차례 글 / 남은 시간],
//   왼쪽에 [단어 | 첫 글자] — 안내가 뜨면 단어 자리에 안내(칩을 보이는 안내면 왼쪽 전체). 그것도 안 들어가면 "세로로 돌려 주세요".
// 연출(시작·타격·라운드 리셋·종료): ④·단어 칸·남은 시간을 숨기고(연출 중 시간은 흐르지 않는다 — 기기 점검 G),
//   안내 카드는 늘 보이게 두고(kid-safety #9) 무대를 펼친다. 자리가 모자라면 입력 줄 자리까지 쓰고(InputCovered — 입력은 막혀 있다),
//   가로는 [무대 | 안내]로 나란히 둔다.
// 세로 좁은 폭(내용 폭 420dp 미만 또는 입력창 글자 칸이 176dp 미만이 될 때 — ADR-0036): 입력 줄은 [입력창][내기]만,
//   '모르겠어요'는 남은 시간과 함께 ④ 줄 오른쪽 열(위: 남은 시간 숫자·막대, 아래: '모르겠어요')로 올라간다. 남은 시간 문구는 뺀다.
//   ④ 줄을 접으면(안내가 칩을 보일 때) 그 열이 단어 카드 옆으로 함께 간다.
//   '모르겠어요'의 자리는 폭·키보드 높이로만 정한다(kid-safety 3차 #2 — 한 차례 안에서 안내가 뜨고 져도 자리를 옮기지 않는다):
//   기준 안내(문구 두 줄 + 첫 글자 칩 줄, 또는 문구 두 줄)가 떠도 남은 시간 옆에 들어가는 높이일 때만 위로 올리고, 아니면 늘 입력 줄이다
//   (<see cref="GiveUpFitsBesideTimer"/>). 그때 입력창이 좁아지면(360dp에서 88dp) 화면이 친 글자의 끝(커서 쪽)을 보인다. 360dp 폭에서는 [첫 글자 | 숫자·막대 | '모르겠어요'] 한 줄이 최소 크기로 들어가지 않아
//   (336 − 104 − 148 − 16 = 68dp < 칩 두 개 148dp) 오른쪽 열에 위아래로 쌓는다. 칩이 한 줄에 다 안 들어가면 칩을 여러 줄로.
// 대결 화면 세로 고정(ADR-0035): 가로 좁은 배치가 키보드 위에 들어가지 않는 기기에서는 대결 화면을 세로로 고정한다(BattleOrientation).
//   고정을 요청한 뒤 아직 가로로 그려지는 동안에는 회전 안내 대신 PortraitPending(차례 글 + 남은 시간만, 입력 줄은 투명)을 쓰되
//   최대 2초(PortraitLockWait)까지다. 그 뒤에도 가로면(창 나눔 등 고정이 듣지 않는 환경) 회전 안내 카드로 넘긴다(kid-safety 3차 #3).
// 6dp쯤 모자라는 극단 경우(kid-safety 3차 #4): 칸 사이 여백(6dp → 2dp)에서 먼저 흡수하고, 남는 것은 안내 판의 안쪽 위아래 여백(4dp씩)에서만 뺀다.
//   글자 크기는 줄이지 않는다. 그래도 모자랄 때만 안내 판을 내용보다 낮춘다(NoticeCompact).
using System;
using System.Collections.Generic;

namespace WordChainBattle.Visual
{
    /// <summary>대결 화면 배치의 종류.</summary>
    public enum BattleArrangement
    {
        /// <summary>세로(키보드 있음/없음 모두).</summary>
        Portrait,

        /// <summary>가로 기본 배치(키보드가 없거나, 있어도 키보드 위가 넉넉할 때).</summary>
        Landscape,

        /// <summary>가로 좁은 배치(키보드가 떠 있거나 기본 배치가 들어가지 않을 때): 오른쪽 열 [차례 / 남은 시간].</summary>
        LandscapeKeyboard,

        /// <summary>가로 좁은 배치도 들어가지 않는다 → "세로로 돌려 주세요"(+ 키보드 닫기 버튼).</summary>
        RotatePrompt,

        /// <summary>대결 화면을 세로로 고정했는데 아직 가로로 그려지는 프레임(ADR-0035) — 회전 안내 없이 차례 글·남은 시간만.</summary>
        PortraitPending,
    }

    /// <summary>배치 계산의 입력.</summary>
    public struct BattleLayoutRequest
    {
        public ScreenMetrics Screen;

        /// <summary>시작·타격·라운드 리셋·종료 연출 중(입력이 막혀 있다).</summary>
        public bool Presenting;

        /// <summary>확인 창('모르겠어요', 그만하기, 오류)이 떠 있다.</summary>
        public bool DialogOpen;

        /// <summary>안내 판 내용 높이(dp, 폭과 무관한 상수 — 시험용). 0이면 안내가 없다. <see cref="NoticeFullAt"/>가 있으면 그것을 쓴다.</summary>
        public float NoticeHeight;

        /// <summary>안내 판 폭 → 내용 전체 높이(다시 띄운 단어 줄 포함). null이면 <see cref="NoticeHeight"/>.</summary>
        public Func<float, float> NoticeFullAt;

        /// <summary>안내 판 폭 → 꼭 필요한 높이(다시 띄운 단어 줄을 접은 높이, 첫 글자 칩은 남김). null이면 전체 높이.</summary>
        public Func<float, float> NoticeEssentialAt;

        /// <summary>안내 카드가 허용 첫 글자 칩을 문구 아래에 보인다(WrongStartChar).</summary>
        public bool NoticeShowsChars;

        /// <summary>이어야 할 단어의 줄 수(폭과 무관한 상수 — 시험용). <see cref="WordLinesAt"/>가 있으면 그것을 쓴다.</summary>
        public int WordLines;

        /// <summary>단어 글 칸 폭 → 줄 수(48dp 아래로 줄이지 않고 두 줄로 나눈다 — ADR-0028 §2). null이면 <see cref="WordLines"/>.</summary>
        public Func<float, int> WordLinesAt;

        /// <summary>차례 글("○○ 차례예요", 24dp)을 한 줄로 쓴 폭. 0이면 어디든 한 줄에 들어간다고 본다.</summary>
        public float TurnWidth;

        /// <summary>차례 글 칸 폭 → 줄 수. null이면 <see cref="TurnWidth"/>로 어림한다.</summary>
        public Func<float, int> TurnLinesAt;

        /// <summary>남은 시간 칸 문구("남은 시간"·"시간이 얼마 안 남았어요" 중 긴 것, 18dp) 폭. 0이면 기본 폭.</summary>
        public float TimerCaptionWidth;

        /// <summary>"이 글자로 시작해요"(18dp) 폭. 0이면 한 줄에 들어간다고 본다.</summary>
        public float NextCaptionWidth;

        /// <summary>허용 첫 글자 칩 수(두음법칙 역방향이면 3개까지). 0이면 2로 본다.</summary>
        public int NextCharCount;

        /// <summary>세로 '모르겠어요' 버튼 폭(글자 폭 + 여백, 잰 값). 0이면 <see cref="BattleLayout.DefaultGiveUpWidth"/>.</summary>
        public float GiveUpWidth;

        /// <summary>세로 "내기" 버튼 폭(잰 값). 0이면 <see cref="BattleLayout.DefaultSubmitWidth"/>.</summary>
        public float SubmitWidth;

        /// <summary>
        /// 세로 고정을 요청했고 아직 세로로 서기를 기다리는 중이다(최대 2초 — <see cref="PortraitLockWait.Pending"/>, ADR-0035).
        /// 참이면 가로 프레임에서 회전 안내 대신 PortraitPending을 쓴다. 고정 "요청"만으로는 참이 아니다(2초가 지나면 거짓 → 회전 안내).
        /// </summary>
        public bool AwaitingPortrait;
    }

    /// <summary>대결 화면 배치 결과.</summary>
    public sealed class BattleLayout
    {
        // ── 세로(ADR-0028 §4, 360×640dp 기준) ──
        public const float PortraitMargin = 12f;
        public const float PortraitTopMargin = 6f;
        public const float PortraitTopBar = 56f;
        public const float PortraitForfeitWidth = 116f;
        public const float PortraitInputRow = 72f;

        /// <summary>점수 한 줄(위 줄이 들어가지 않을 때, 18dp 글자 한 줄).</summary>
        public const float ScoreLine = 30f;

        /// <summary>세로 넓은 폭에서 내용 열의 최대 폭(가운데 정렬).</summary>
        public const float MaxColumnWidth = 600f;

        /// <summary>차례 글("○○ 차례예요", 24dp — kid-safety #6) 한 줄 높이.</summary>
        public const float TurnStrip = 36f;

        /// <summary>단어 카드의 단어 한 줄(48dp) 높이.</summary>
        public const float WordLine = 68f;

        public const float WordCardPadding = 4f;

        /// <summary>"이 글자로 시작해요"(18dp) 한 줄 높이.</summary>
        public const float CaptionLine = 27f;

        /// <summary>첫 글자 칩(48dp 글자 + 위아래 6) 높이.</summary>
        public const float ChipRow = 60f;

        /// <summary>칩 줄 사이(여러 줄일 때).</summary>
        public const float ChipRowGap = 4f;

        /// <summary>칩 사이(가로).</summary>
        public const float ChipGap = UiSizes.MinGap;

        /// <summary>첫 글자 칸 안에서 칩 줄의 왼쪽·오른쪽 여백 합(8 + 4).</summary>
        public const float ChipInsetX = 12f;

        // ── 세로 좁은 폭(ADR-0036) ──

        /// <summary>내용 폭이 이보다 좁으면 '모르겠어요'를 입력 줄에서 ④ 줄로 올린다.</summary>
        public const float NarrowPortraitWidth = 420f;

        /// <summary>입력창 글자 칸의 하한(32dp 글자 4자 + 안쪽 여백 — K-A 기준).</summary>
        public const float MinInputFieldWidth = 176f;

        /// <summary>'모르겠어요'(24dp) 버튼 폭 기본값(글자 약 120 + 여백 28).</summary>
        public const float DefaultGiveUpWidth = 148f;

        /// <summary>"내기"(28dp) 버튼 폭 기본값.</summary>
        public const float DefaultSubmitWidth = 84f;

        /// <summary>가로 입력 줄의 버튼 폭(글자 32·28dp).</summary>
        public const float LandscapeSubmitWidth = 160f;

        public const float LandscapeGiveUpWidth = 220f;

        /// <summary>입력 줄 안 칸 사이(누를 수 있는 것 사이 8dp).</summary>
        public const float InputRowGap = UiSizes.MinGap;

        /// <summary>문구 없는 남은 시간 칸(숫자 40dp 한 줄 + 막대): 높이, 숫자와 막대를 나란히 둘 폭.</summary>
        public const float CompactTimerHeight = 60f;

        /// <summary>좁은 칸(<see cref="CompactTimerWidth"/>)에서 숫자 위·막대 아래로 쌓을 때의 높이.</summary>
        public const float CompactTimerStackHeight = 72f;

        /// <summary>문구 없는 남은 시간 칸의 최소 폭(숫자 "20초" 약 88dp + 여백 — 막대는 숫자 아래).</summary>
        public const float CompactTimerWidth = 104f;

        /// <summary>오른쪽 열을 쌓을 때(남은 시간 위, '모르겠어요' 아래) 열의 최소 폭(숫자 92 + 막대 40 + 여백).</summary>
        public const float StackedAuxMinWidth = 148f;

        /// <summary>점수 한 줄의 최소 높이(18dp 글자가 들어가는 높이 — 위 여백까지 써서라도 보인다, 기기 점검 D3).</summary>
        public const float ScoreLineMin = 26f;

        // ── 가로(ADR-0028 §5) ──
        public const float LandscapeMargin = 16f;
        public const float LandscapeTopMargin = 8f;
        public const float LandscapeTopBar = 76f;
        public const float LandscapeForfeitWidth = 150f;
        public const float LandscapeInputRow = 88f;

        /// <summary>남은 시간 칸 폭: 넓은 화면(내용 폭 860dp 이상)은 [문구·막대 | 숫자], 좁으면 [문구 / 막대·숫자]. 문구가 넘치지 않게 넓힌다.</summary>
        public const float WideTimerWidth = 320f;

        public const float NarrowTimerWidth = 176f;

        public const float WideTimerMinContent = 860f;

        /// <summary>좁은 남은 시간 칸의 높이 하한: 문구 한 줄(27) + 숫자 40dp 칸(60) + 여백.</summary>
        public const float NarrowTimerHeight = 93f;

        // ── 가로 좁은 배치(키보드) ──
        public const float CompactInputRow = 72f;

        /// <summary>자리가 모자랄 때의 입력 줄(대결 버튼 최소 64dp).</summary>
        public const float TightInputRow = 64f;

        public const float CompactNoticeMin = 64f;

        /// <summary>가로 좁은 배치의 첫 글자 칸 폭 하한(칩 두 개).</summary>
        public const float NextColumnMin = 160f;

        // ── 공통 ──
        public const float NoticeMinHeight = 72f;

        /// <summary>이 폭 이상인 안내 판만 왼쪽에 그림 배지(56dp)를 둔다. 좁으면 배지 없이 글을 넓게.</summary>
        public const float NoticeBadgeMinWidth = 480f;

        /// <summary>이보다 낮으면 입력 중에는 무대를 접는다(ADR-0028 §4).</summary>
        public const float StageMinHeight = 96f;

        /// <summary>연출 때 무대 높이의 하한.</summary>
        public const float StagePresentMin = 120f;

        /// <summary>가로 연출에서 [무대 | 안내]로 나눌 때 무대 폭 하한.</summary>
        public const float StageSideMinWidth = 200f;

        public const float Gap = 6f;

        /// <summary>자리가 조금 모자랄 때 칸 사이 여백을 줄이는 하한(칸끼리 붙어 보이지 않게).</summary>
        public const float MinCellGap = 2f;

        /// <summary>안내 판 안쪽 위아래 여백(한쪽). 모자랄 때 글자 대신 이 여백만 잘린다(BattleScreen이 같은 값을 쓴다).</summary>
        public const float NoticePaddingY = 4f;

        /// <summary>
        /// '모르겠어요' 자리를 정할 때의 기준 안내 높이(kid-safety 3차 #2): 첫 글자 거절 안내 = 위아래 여백 8 + 문구 두 줄 78 + 4 + 칩 줄 56.
        /// </summary>
        public const float ReferenceChipNoticeHeight = 2 * NoticePaddingY + 78f + 4f + 56f;

        /// <summary>기준 안내 높이(칩 없는 거절 안내): 위아래 여백 8 + 문구 두 줄 78.</summary>
        public const float ReferenceNoticeHeight = 2 * NoticePaddingY + 78f;

        /// <summary>누를 수 있는 것 사이(입력 줄 ↔ 위 칸, 키보드 위). <see cref="UiSizes.MinGap"/> 이상.</summary>
        public const float TouchGap = 8f;

        public const float BottomMargin = 12f;

        // ── 회전 안내 안쪽 ──
        public const float PromptPadding = 6f;
        public const float PromptMessageLine = 39f;
        public const float PromptButtonWidth = 240f;

        /// <summary>회전 안내 버튼을 줄일 때의 하한(터치 48dp — K-6).</summary>
        public const float PromptButtonMin = UiSizes.MinTouch;

        public ScreenShape Shape { get; private set; }

        public BattleArrangement Arrangement { get; private set; }

        /// <summary>위 줄(그만하기 + 배지 2개)을 보이는가.</summary>
        public bool TopBarVisible { get; private set; }

        public LayoutBox TopBar { get; private set; }

        public LayoutBox Forfeit { get; private set; }

        /// <summary>선수 배지(점수)를 보이는가. 위 줄이 없어도 점수 한 줄(<see cref="BadgesCompact"/>)로 보일 수 있다.</summary>
        public bool BadgesVisible { get; private set; }

        /// <summary>배지가 점수 한 줄(이름 + 숫자, 18dp)인가.</summary>
        public bool BadgesCompact { get; private set; }

        public LayoutBox Badge0 { get; private set; }

        public LayoutBox Badge1 { get; private set; }

        /// <summary>무대를 보이는가(접힘이면 거짓 — 연출 코루틴은 계속 돈다).</summary>
        public bool StageVisible { get; private set; }

        /// <summary>연출 때 펼친 무대인가.</summary>
        public bool StageExpanded { get; private set; }

        public LayoutBox Stage { get; private set; }

        /// <summary>단어 칸(선수 색 테두리 판)을 보이는가.</summary>
        public bool WordVisible { get; private set; }

        /// <summary>단어 칸의 바탕(세로: 단어 카드, 가로: 단어 줄의 왼쪽).</summary>
        public LayoutBox WordPanel { get; private set; }

        /// <summary>이어야 할 단어 글 칸. 비어 있으면 단어를 접었다(차례 글만 남김).</summary>
        public LayoutBox Word { get; private set; }

        /// <summary>차례 글("○○ 차례예요") 칸. 회전 안내 때는 비어 있다(안내 카드 안의 <see cref="PromptTurn"/>).</summary>
        public LayoutBox Turn { get; private set; }

        /// <summary>"이 글자로 시작해요" + 첫 글자 칩. 비어 있으면 첫 글자는 안내 카드 안에 있다(또는 연출 중).</summary>
        public LayoutBox NextChars { get; private set; }

        /// <summary>세로 ④의 첫 글자 칸 바탕(가로는 비어 있다 — 단어 줄 바탕 위에 놓인다).</summary>
        public LayoutBox NextPanel { get; private set; }

        /// <summary>"이 글자로 시작해요"의 줄 수(칸이 좁으면 2).</summary>
        public int NextCaptionLines { get; private set; } = 1;

        /// <summary>④ 칸에서 한 줄에 두는 칩 수(넘치면 여러 줄).</summary>
        public int NextChipsPerRow { get; private set; } = 3;

        /// <summary>세로 좁은 폭 배치(ADR-0036)인가.</summary>
        public bool NarrowPortrait { get; private set; }

        /// <summary>남은 시간 칸에 문구("남은 시간")를 보이는가. 세로 좁은 폭에서는 숫자·막대·색만.</summary>
        public bool TimerCaptionVisible { get; private set; } = true;

        /// <summary>'모르겠어요'가 입력 줄 안에 있는가(아니면 남은 시간 옆 — <see cref="GiveUp"/>).</summary>
        public bool GiveUpInInputRow { get; private set; } = true;

        /// <summary>'모르겠어요' 버튼(화면 좌표). 비어 있으면 숨김(좁은 폭의 연출 중).</summary>
        public LayoutBox GiveUp { get; private set; }

        /// <summary>입력창(화면 좌표, 입력 줄 안).</summary>
        public LayoutBox InputField { get; private set; }

        /// <summary>"내기" 버튼(화면 좌표, 입력 줄 안).</summary>
        public LayoutBox Submit { get; private set; }

        /// <summary>제출을 받는 배치인가(회전 안내·세로 고정 대기 중에는 제출을 막는다 — K-2).</summary>
        public bool AcceptsSubmit => !PromptVisible && Arrangement != BattleArrangement.PortraitPending;

        /// <summary>남은 시간 칸. 연출 중에는 비어 있다(숨김).</summary>
        public LayoutBox Timer { get; private set; }

        public bool NoticeVisible { get; private set; }

        public LayoutBox Notice { get; private set; }

        /// <summary>안내 카드에 다시 띄운 단어 줄을 보이는가(자리가 모자라면 가장 먼저 접는다 — kid-safety #1).</summary>
        public bool NoticeShowsWord { get; private set; }

        /// <summary>
        /// 허용 첫 글자 칩을 안내 판 안(문구 바로 아래)에 그리는가. 거짓이면 칩은 <see cref="NextChars"/> 칸에만 있다
        /// (가로 좁은 배치에서 안내 판을 줄여야 할 때 — 줄인 판에서 칩이 잘리지 않게).
        /// </summary>
        public bool NoticeChipsInside { get; private set; } = true;

        /// <summary>안내 판이 내용보다 낮다(마지막 수단). 화면은 글자를 줄이지 않는다.</summary>
        public bool NoticeCompact { get; private set; }

        /// <summary>
        /// 자리가 조금 모자라 안내 판에서 뺀 안쪽 여백(dp, 0~8). 글자(문구·칩)는 그대로 판 안에 있다(kid-safety 3차 #4).
        /// </summary>
        public float NoticePaddingTrimmed { get; private set; }

        /// <summary>안내 판 왼쪽에 그림 배지를 두는가(판 폭이 넉넉할 때).</summary>
        public bool NoticeBadge => Notice.Width >= NoticeBadgeMinWidth;

        /// <summary>입력 줄. 회전 안내 중에도 자리를 지킨다(입력창의 초점·키보드를 잃지 않게 — 안내가 그 위를 덮는다).</summary>
        public LayoutBox Input { get; private set; }

        /// <summary>연출 중 무대·안내가 입력 줄 자리까지 쓴다 → 화면은 입력 줄을 투명하게 한다(객체는 그대로라 초점·키보드가 남는다).</summary>
        public bool InputCovered { get; private set; }

        public bool PromptVisible { get; private set; }

        public LayoutBox Prompt { get; private set; }

        /// <summary>회전 안내 카드 안(상대 좌표): 차례 글.</summary>
        public LayoutBox PromptTurn { get; private set; }

        /// <summary>회전 안내 카드 안(상대 좌표): "화면을 세로로 돌려 주세요".</summary>
        public LayoutBox PromptMessage { get; private set; }

        /// <summary>회전 안내 카드 안(상대 좌표): "키보드 닫기" 버튼.</summary>
        public LayoutBox PromptButton { get; private set; }

        /// <summary>안전 영역 안에서 누를 것·글자를 두는 범위.</summary>
        public LayoutBox Content { get; private set; }

        public static float PortraitColumnWidth(ScreenMetrics screen)
        {
            return Math.Min(screen.Safe.Width - 2 * PortraitMargin, MaxColumnWidth);
        }

        /// <summary>안내 판의 기본 폭(세로: 내용 열, 가로: 내용 폭).</summary>
        public static float NoticeWidth(ScreenMetrics screen)
        {
            return screen.Shape == ScreenShape.Portrait ? PortraitColumnWidth(screen) : screen.Safe.Width - 2 * LandscapeMargin;
        }

        /// <summary>④ 줄(또는 가로 첫 글자 칸) 높이: 여백 + 문구 줄 + 칩 줄.</summary>
        public static float NextRowHeight(int captionLines, int chipRows = 1)
        {
            var rows = Math.Max(1, chipRows);
            return 4f + Math.Max(1, captionLines) * CaptionLine + 2f + rows * ChipRow + (rows - 1) * ChipRowGap + 4f;
        }

        /// <summary>칩 하나의 폭(글자 + 좌우 8).</summary>
        public static float ChipWidth(float size)
        {
            return size + 16f;
        }

        /// <summary>폭 <paramref name="width"/>의 첫 글자 칸에서 한 줄에 들어가는 칩 수(1 이상, <paramref name="count"/> 이하).</summary>
        public static int ChipsPerRow(float width, int count, float size = UiSizes.MinCoreWord)
        {
            var n = Math.Max(1, count);
            var per = (int)Math.Floor((width - ChipInsetX + ChipGap) / (ChipWidth(size) + ChipGap));
            return Math.Max(1, Math.Min(n, per));
        }

        /// <summary>칩 줄 수.</summary>
        public static int ChipRows(float width, int count, float size = UiSizes.MinCoreWord)
        {
            var n = Math.Max(1, count);
            var per = ChipsPerRow(width, n, size);
            return (n + per - 1) / per;
        }

        /// <summary>칩 <paramref name="count"/>개를 한 줄에 두는 폭.</summary>
        public static float ChipsWidth(int count, float size = UiSizes.MinCoreWord)
        {
            var n = Math.Max(1, count);
            return ChipInsetX + n * ChipWidth(size) + (n - 1) * ChipGap;
        }

        /// <summary>세로 좁은 폭인가(ADR-0036): 내용 폭 420dp 미만이거나 버튼 둘을 두면 입력창이 176dp 아래로 줄어든다.</summary>
        public static bool IsNarrowPortrait(float columnWidth, float giveUpWidth, float submitWidth)
        {
            return columnWidth < NarrowPortraitWidth || columnWidth - giveUpWidth - submitWidth - 2 * InputRowGap < MinInputFieldWidth;
        }

        /// <summary>좁은 남은 시간 칸 폭(문구가 한 줄에 들어가게).</summary>
        public static float NarrowTimerWidthFor(float captionWidth)
        {
            return Math.Max(NarrowTimerWidth, (float)Math.Ceiling(captionWidth) + 20f);
        }

        /// <summary>넓은 남은 시간 칸 폭(숫자 칸 104 + 여백).</summary>
        public static float WideTimerWidthFor(float captionWidth)
        {
            return Math.Max(WideTimerWidth, (float)Math.Ceiling(captionWidth) + 136f);
        }

        public static BattleLayout Compute(BattleLayoutRequest request)
        {
            var layout = new BattleLayout { Shape = request.Screen.Shape };
            var m = new Measures(request);
            if (layout.Shape == ScreenShape.Portrait)
            {
                layout.ComputePortrait(request, m);
            }
            else
            {
                layout.ComputeLandscape(request, m);
            }

            layout.PlaceInputRow(m);
            return layout;
        }

        // ───────────────────────── 세로 ─────────────────────────

        private void ComputePortrait(BattleLayoutRequest r, Measures m)
        {
            Arrangement = BattleArrangement.Portrait;
            var screen = r.Screen;
            var safe = screen.Safe;
            var colW = PortraitColumnWidth(screen);
            var x = safe.X + (safe.Width - colW) / 2f;
            var stageX = safe.X + PortraitMargin;
            var stageW = safe.Width - 2 * PortraitMargin;
            var bottom = screen.KeyboardOpen ? screen.UsableBottom + TouchGap : safe.Y + BottomMargin;
            var top = safe.Top - PortraitTopMargin;
            Content = new LayoutBox(stageX, bottom, stageW, top - bottom);
            Input = new LayoutBox(x, bottom, colW, PortraitInputRow);
            NarrowPortrait = IsNarrowPortrait(colW, m.GiveUpWidth, m.SubmitWidth);
            TimerCaptionVisible = !NarrowPortrait;

            if (r.Presenting)
            {
                // 좁은 폭의 '모르겠어요'는 남은 시간과 함께 숨는다(ADR-0036 §2). 넓은 폭은 입력 줄과 함께(입력은 막혀 있다).
                GiveUpInInputRow = !NarrowPortrait;
                ComputePresenting(m, x, colW, stageX, stageW, top, PortraitTopBar, PortraitForfeitWidth, sideBySide: false);
                return;
            }

            var wideTimerW = Math.Min(NarrowTimerWidthFor(r.TimerCaptionWidth), colW * 0.62f);
            var count = m.NextCharCount;

            // 오른쪽 열(남은 시간, 좁은 폭이면 + '모르겠어요').
            Aux AuxFor(bool giveUpInRow)
            {
                if (!NarrowPortrait)
                {
                    return Aux.TimerOnly(wideTimerW, NarrowTimerHeight);
                }

                if (giveUpInRow)
                {
                    return Aux.TimerOnly(CompactTimerWidth, CompactTimerStackHeight);
                }

                var side = Aux.SideBySide(CompactTimerWidth, m.GiveUpWidth);
                if (colW - side.Width - Gap >= ChipsWidth(Math.Min(2, count)))
                {
                    return side;
                }

                return Aux.Stacked(Math.Max(StackedAuxMinWidth, m.GiveUpWidth));
            }

            (float H, int Lines, int PerRow) NextRow(Aux aux)
            {
                var nextW = colW - aux.Width - Gap;
                var lines = r.NextCaptionWidth + 16f <= nextW ? 1 : 2;
                var rows = ChipRows(nextW, count);
                return (Math.Max(NextRowHeight(lines, rows), aux.Height), lines, ChipsPerRow(nextW, count));
            }

            var avail = top - (Input.Top + TouchGap);

            // '모르겠어요' 자리는 폭·키보드 높이로만 정한다(kid-safety 3차 #2): 안내가 있든 없든, 차례마다 같은 자리.
            // 좁은 폭에서 기준 안내가 떠도 남은 시간 옆에 들어가면 위, 아니면 늘 입력 줄(넓은 폭은 늘 입력 줄 안).
            var inRow = !NarrowPortrait || !GiveUpFitsBesideTimer(r, colW, avail);

            // 접는 순서대로 후보를 늘어놓고 처음으로 들어가는 것을 쓴다.
            var plans = new List<PortraitPlan>();
            if (!m.HasNotice)
            {
                // 빈 안내 자리는 점수 한 줄까지 들어갈 때만 비워 둔다(빈 자리보다 점수가 쓸모 있다).
                plans.Add(new PortraitPlan(NoticeMinHeight, false, false, true, ScoreLine + Gap, inRow, reserved: true));
                plans.Add(new PortraitPlan(0f, false, false, true, 0f, inRow));
                plans.Add(new PortraitPlan(0f, false, false, false, 0f, inRow));
            }
            else
            {
                var full = Math.Max(NoticeMinHeight, m.NoticeFull(colW));
                var essential = Math.Max(CompactNoticeMin, m.NoticeEssential(colW));
                plans.Add(new PortraitPlan(full, true, false, true, 0f, inRow));
                plans.Add(new PortraitPlan(essential, false, false, true, 0f, inRow));
                if (r.NoticeShowsChars)
                {
                    plans.Add(new PortraitPlan(essential, false, true, true, 0f, inRow));
                    plans.Add(new PortraitPlan(essential, false, true, false, 0f, inRow));
                }
                else
                {
                    plans.Add(new PortraitPlan(essential, false, false, false, 0f, inRow));
                }
            }

            float CardHeight(PortraitPlan p)
            {
                var aux = AuxFor(p.GiveUpInRow);
                var w = (p.Merged ? colW - aux.Width - Gap : colW) - 24f;
                var cardH = p.WordFull
                    ? m.TurnLines(w) * TurnStrip + m.WordLines(w) * WordLine + 2 * WordCardPadding
                    : m.TurnLines(w) * TurnStrip + 2 * WordCardPadding;
                return p.Merged ? Math.Max(cardH, aux.Height) : cardH;
            }

            float StackHeight(PortraitPlan p, float gap = Gap)
            {
                var row = p.Merged ? 0f : NextRow(AuxFor(p.GiveUpInRow)).H + gap;
                return (p.Notice > 0f ? p.Notice + gap : 0f) + row + CardHeight(p);
            }

            var cellGap = Gap;
            var chosen = plans[plans.Count - 1];
            var found = false;
            foreach (var plan in plans)
            {
                if (StackHeight(plan) + plan.NeedsAbove <= avail + 0.01f)
                {
                    chosen = plan;
                    found = true;
                    break;
                }
            }

            if (!found && m.HasNotice)
            {
                // 조금 모자라면(kid-safety 3차 #4): 칸 사이 여백(6 → 2dp)에서 먼저, 남는 것은 안내 판의 안쪽 위아래 여백에서만 뺀다.
                // 글자 크기는 줄이지 않고, 문구 마지막 줄과 칩 글자는 판 안에 온전히 남는다(BattleScreen.RenderNotice가 여백을 고르게 줄인다).
                var shortage = StackHeight(chosen) - avail;
                var gaps = chosen.Merged ? 1 : 2;
                var fromGaps = Math.Min(Math.Max(0f, shortage), gaps * (Gap - MinCellGap));
                cellGap = Gap - fromGaps / gaps;
                var fromPadding = shortage - fromGaps;
                if (fromPadding <= 2 * NoticePaddingY + 0.01f)
                {
                    NoticePaddingTrimmed = Math.Max(0f, fromPadding);
                    chosen = new PortraitPlan(chosen.Notice - NoticePaddingTrimmed, false, chosen.Merged, false, 0f, chosen.GiveUpInRow);
                }
                else
                {
                    // 마지막 수단: 안내 판을 남는 높이로 줄인다(글자는 줄이지 않는다 — 화면이 넘침을 허용).
                    cellGap = MinCellGap;
                    var rest = StackHeight(new PortraitPlan(0f, false, chosen.Merged, false, 0f, chosen.GiveUpInRow), cellGap);
                    var capped = Math.Max(0f, avail - rest - cellGap);
                    chosen = new PortraitPlan(capped, false, chosen.Merged, false, 0f, chosen.GiveUpInRow);
                    NoticeCompact = true;
                }
            }

            GiveUpInInputRow = chosen.GiveUpInRow;
            var auxChosen = AuxFor(chosen.GiveUpInRow);
            var auxX = x + colW - auxChosen.Width;

            // 아래에서부터 쌓는다.
            var y = Input.Top + TouchGap;
            NoticeShowsWord = chosen.NoticeWord;
            if (chosen.Notice > 0f)
            {
                Notice = new LayoutBox(x, y, colW, chosen.Notice);
                NoticeVisible = m.HasNotice;
                y = Notice.Top + cellGap;
            }

            if (!chosen.Merged)
            {
                var row = NextRow(auxChosen);
                NextCaptionLines = row.Lines;
                NextChipsPerRow = row.PerRow;
                NextPanel = new LayoutBox(x, y, colW - auxChosen.Width - Gap, row.H);
                NextChars = NextPanel;
                PlaceAux(auxChosen, auxX, y, row.H);
                y += row.H + cellGap;
            }

            var card = CardHeight(chosen);
            WordVisible = true;
            if (chosen.Merged)
            {
                WordPanel = new LayoutBox(x, y, colW - auxChosen.Width - Gap, card);
                PlaceAux(auxChosen, auxX, y, card);
            }
            else
            {
                WordPanel = new LayoutBox(x, y, colW, card);
            }

            PlaceCardText(m, chosen.WordFull);
            y = WordPanel.Top + Gap;

            // 위: ① 위 줄 → 점수 한 줄 → 없음. 남는 높이는 무대(96dp 이상일 때만 보인다).
            // 점수 한 줄은 위 여백(안전 영역 안)까지 써서라도 들어가면 보인다(기기 점검 D3: 65dp쯤 빈 자리에 점수가 없었다).
            var room = top - y;
            var scoreRoom = safe.Top - y;
            if (room >= PortraitTopBar)
            {
                TopBarVisible = true;
                TopBar = new LayoutBox(x, top - PortraitTopBar, colW, PortraitTopBar);
                PlaceTopBar(PortraitForfeitWidth, 0f);
                Stage = new LayoutBox(stageX, y, stageW, TopBar.Y - Gap - y);
            }
            else if (scoreRoom >= ScoreLineMin - 0.01f)
            {
                var lineH = Math.Min(ScoreLine, scoreRoom);
                var lineY = room >= ScoreLine ? top - ScoreLine : y;
                PlaceScoreLine(new LayoutBox(x, lineY, colW, lineH));
                Stage = new LayoutBox(stageX, y, stageW, Math.Max(0f, lineY - Gap - y));
            }
            else
            {
                Stage = new LayoutBox(stageX, y, stageW, top - y);
            }

            StageVisible = Stage.Height >= StageMinHeight;

            // 확인 창이 뜨면 남은 시간을 맨 위 오른쪽으로 옮긴다(창이 가리지 않게 — 창은 그 아래 영역에).
            if (r.DialogOpen)
            {
                var timerW = NarrowPortrait ? auxChosen.Width : wideTimerW;
                Timer = new LayoutBox(x + colW - timerW, top - NarrowTimerHeight, timerW, NarrowTimerHeight);
            }
        }

        /// <summary>
        /// 좁은 세로 폭에서 '모르겠어요'를 남은 시간 옆(④ 줄)에 둘 높이가 있는가 — 폭·키보드 높이(= <paramref name="avail"/>)로만 정한다
        /// (kid-safety 3차 #2). 지금 안내가 있든 없든 기준 안내 두 가지로 잰다: ⓐ 첫 글자 거절 안내(④ 줄을 접고 남은 시간 열을 단어 카드 옆으로)
        /// ⓑ 칩 없는 두 줄 안내(④ 줄 + 차례 글 한 줄). 둘 다 들어가야 위로 올린다. 기준보다 긴 안내는 접는 순서(단어 → 여백 → 판 높이)로 맞춘다.
        /// </summary>
        public static bool GiveUpFitsBesideTimer(BattleLayoutRequest r, float colW, float avail)
        {
            var giveUpW = r.GiveUpWidth > 0f ? r.GiveUpWidth : DefaultGiveUpWidth;
            const int referenceChips = 2;
            var side = Aux.SideBySide(CompactTimerWidth, giveUpW);
            var aux = colW - side.Width - Gap >= ChipsWidth(referenceChips) ? side : Aux.Stacked(Math.Max(StackedAuxMinWidth, giveUpW));

            var nextW = colW - aux.Width - Gap;
            var captionLines = r.NextCaptionWidth + 16f <= nextW ? 1 : 2;
            var nextRow = Math.Max(NextRowHeight(captionLines, ChipRows(nextW, referenceChips)), aux.Height);
            var turnCard = TurnStrip + 2 * WordCardPadding;

            var withChipNotice = ReferenceChipNoticeHeight + Gap + Math.Max(turnCard, aux.Height);
            var withNotice = ReferenceNoticeHeight + Gap + nextRow + Gap + turnCard;
            return Math.Max(withChipNotice, withNotice) <= avail + 0.01f;
        }

        /// <summary>오른쪽 열을 놓는다: 남은 시간(+ 좁은 폭이면 '모르겠어요').</summary>
        private void PlaceAux(Aux aux, float x, float y, float height)
        {
            switch (aux.Kind)
            {
                case AuxKind.SideBySide:
                    Timer = new LayoutBox(x, y, CompactTimerWidth, height);
                    var buttonH = Math.Min(height, UiSizes.MinBattleButton);
                    GiveUp = new LayoutBox(x + CompactTimerWidth + InputRowGap, y + (height - buttonH) / 2f, aux.Width - CompactTimerWidth - InputRowGap,
                        buttonH);
                    break;
                case AuxKind.Stacked:
                    // 위: 남은 시간(숫자·막대), 아래: '모르겠어요'(64dp). 둘 사이 8dp.
                    GiveUp = new LayoutBox(x, y, aux.Width, UiSizes.MinBattleButton);
                    Timer = new LayoutBox(x, GiveUp.Top + InputRowGap, aux.Width, height - UiSizes.MinBattleButton - InputRowGap);
                    break;
                default:
                    Timer = new LayoutBox(x, y, aux.Width, height);
                    break;
            }
        }

        private enum AuxKind
        {
            TimerOnly,
            SideBySide,
            Stacked,
        }

        /// <summary>④ 줄(또는 단어 카드) 오른쪽 열의 모양.</summary>
        private readonly struct Aux
        {
            private Aux(AuxKind kind, float width, float height)
            {
                Kind = kind;
                Width = width;
                Height = height;
            }

            public AuxKind Kind { get; }

            public float Width { get; }

            /// <summary>열이 필요로 하는 최소 높이.</summary>
            public float Height { get; }

            public static Aux TimerOnly(float width, float height)
            {
                return new Aux(AuxKind.TimerOnly, width, height);
            }

            /// <summary>[남은 시간 | '모르겠어요'] 한 줄.</summary>
            public static Aux SideBySide(float timerWidth, float giveUpWidth)
            {
                return new Aux(AuxKind.SideBySide, timerWidth + InputRowGap + giveUpWidth, Math.Max(CompactTimerHeight, UiSizes.MinBattleButton));
            }

            /// <summary>남은 시간 위, '모르겠어요' 아래.</summary>
            public static Aux Stacked(float width)
            {
                return new Aux(AuxKind.Stacked, width, CompactTimerHeight + InputRowGap + UiSizes.MinBattleButton);
            }
        }

        /// <summary>단어 카드 안: 위에 차례 글(줄 수만큼), 아래에 단어. 단어를 접으면 차례 글이 카드를 채운다(세로 가운데).</summary>
        private void PlaceCardText(Measures m, bool wordFull)
        {
            var inner = WordPanel.Inset(12f, WordCardPadding, 12f, WordCardPadding);
            var turnH = Math.Min(inner.Height, m.TurnLines(inner.Width) * TurnStrip);
            if (wordFull)
            {
                Turn = new LayoutBox(inner.X, inner.Top - turnH, inner.Width, turnH);
                Word = new LayoutBox(inner.X, inner.Y, inner.Width, inner.Height - turnH);
            }
            else
            {
                Turn = inner.Centered(inner.Width, turnH);
                Word = LayoutBox.Empty;
            }
        }

        private readonly struct PortraitPlan
        {
            public PortraitPlan(float notice, bool noticeWord, bool merged, bool wordFull, float needsAbove, bool giveUpInRow, bool reserved = false)
            {
                Notice = notice;
                NoticeWord = noticeWord;
                Merged = merged;
                WordFull = wordFull;
                NeedsAbove = needsAbove;
                GiveUpInRow = giveUpInRow;
                Reserved = reserved;
            }

            /// <summary>안내 칸 높이(0이면 없음).</summary>
            public float Notice { get; }

            public bool NoticeWord { get; }

            /// <summary>④ 줄을 접고 남은 시간(좁은 폭이면 + '모르겠어요')을 단어 카드 옆에 둔다(안내 카드가 첫 글자 칩을 보일 때만).</summary>
            public bool Merged { get; }

            public bool WordFull { get; }

            /// <summary>이 후보를 쓰려면 위에 더 남아야 하는 높이.</summary>
            public float NeedsAbove { get; }

            /// <summary>'모르겠어요'가 입력 줄 안에 있다.</summary>
            public bool GiveUpInRow { get; }

            /// <summary>안내가 없는데 비워 둔 자리.</summary>
            public bool Reserved { get; }
        }

        // ───────────────────────── 입력 줄 ─────────────────────────

        /// <summary>
        /// 입력 줄 안의 칸(화면 좌표). 세로: ['모르겠어요'][입력창][내기], 좁은 폭은 [입력창][내기](ADR-0036).
        /// 가로: [입력창][내기]['모르겠어요'](ADR-0028 §5).
        /// </summary>
        private void PlaceInputRow(Measures m)
        {
            var portrait = Shape == ScreenShape.Portrait;
            var g = portrait ? m.GiveUpWidth : LandscapeGiveUpWidth;
            var s = portrait ? m.SubmitWidth : LandscapeSubmitWidth;
            var row = Input;
            if (GiveUpInInputRow)
            {
                var fieldW = Math.Max(0f, row.Width - g - s - 2 * InputRowGap);
                if (portrait)
                {
                    GiveUp = new LayoutBox(row.X, row.Y, g, row.Height);
                    InputField = new LayoutBox(GiveUp.Right + InputRowGap, row.Y, fieldW, row.Height);
                }
                else
                {
                    // 가로: [입력창][내기]['모르겠어요'] — 내기는 입력창 바로 오른쪽.
                    InputField = new LayoutBox(row.X, row.Y, fieldW, row.Height);
                    Submit = new LayoutBox(InputField.Right + InputRowGap, row.Y, s, row.Height);
                    GiveUp = new LayoutBox(row.Right - g, row.Y, g, row.Height);
                    return;
                }
            }
            else
            {
                InputField = new LayoutBox(row.X, row.Y, Math.Max(0f, row.Width - s - InputRowGap), row.Height);
            }

            Submit = new LayoutBox(row.Right - s, row.Y, s, row.Height);
        }

        // ───────────────────────── 연출(공통) ─────────────────────────

        /// <summary>
        /// 연출: ④·단어 칸·남은 시간은 숨기고, 안내 카드는 보이게 두고, 남는 자리에 무대를 펼친다.
        /// 모자라면 입력 줄 자리까지 쓰고(InputCovered), 그래도 모자라면 가로는 [무대 | 안내], 세로는 안내 높이를 줄인다.
        /// </summary>
        private void ComputePresenting(Measures m, float x, float w, float stageX, float stageW, float top, float topBarH, float forfeitW,
            bool sideBySide)
        {
            StageVisible = true;
            StageExpanded = true;
            WordVisible = false;
            NextCaptionLines = 1;
            NoticeShowsWord = true; // 연출 중 안내 높이는 전체 높이로 잰다(모자라면 NoticeCompact)

            var noticeH = m.HasNotice ? Math.Max(CompactNoticeMin, m.NoticeFull(w)) : 0f;
            foreach (var cover in new[] { false, true })
            {
                var y = cover ? Input.Y : Input.Top + TouchGap;
                var notice = LayoutBox.Empty;
                if (noticeH > 0f)
                {
                    notice = new LayoutBox(x, y, w, noticeH);
                    y = notice.Top + Gap;
                }

                if (top - y < StagePresentMin)
                {
                    continue;
                }

                InputCovered = cover;
                SetNotice(notice);
                PlaceStageWithTopBar(x, w, stageX, stageW, y, top, topBarH, forfeitW);
                return;
            }

            InputCovered = true;
            var regionBottom = Input.Y;
            var regionH = top - regionBottom;
            if (sideBySide && noticeH > 0f && w - StageSideMinWidth - Gap >= 280f)
            {
                var noticeW = Math.Min(w - StageSideMinWidth - Gap, Math.Max(320f, w * 0.45f));
                var h = Math.Min(Math.Max(CompactNoticeMin, m.NoticeFull(noticeW)), regionH);
                NoticeCompact = h < m.NoticeFull(noticeW) - 0.5f;
                SetNotice(new LayoutBox(x + w - noticeW, top - h, noticeW, h));
                Stage = new LayoutBox(x, regionBottom, w - noticeW - Gap, regionH);
                return;
            }

            var capped = noticeH > 0f ? Math.Max(Math.Min(noticeH, regionH - Gap - StagePresentMin), Math.Min(CompactNoticeMin, regionH)) : 0f;
            NoticeCompact = capped < noticeH - 0.5f;
            var yy = regionBottom;
            if (capped > 0f)
            {
                SetNotice(new LayoutBox(x, yy, w, capped));
                yy = Notice.Top + Gap;
            }

            Stage = new LayoutBox(stageX, yy, stageW, top - yy);
        }

        private void PlaceStageWithTopBar(float x, float w, float stageX, float stageW, float y, float top, float topBarH, float forfeitW)
        {
            if (top - y >= topBarH + Gap + StagePresentMin)
            {
                TopBarVisible = true;
                TopBar = new LayoutBox(x, top - topBarH, w, topBarH);
                PlaceTopBar(forfeitW, 0f);
                Stage = new LayoutBox(stageX, y, stageW, TopBar.Y - Gap - y);
            }
            else
            {
                Stage = new LayoutBox(stageX, y, stageW, top - y);
            }
        }

        private void SetNotice(LayoutBox box)
        {
            Notice = box;
            NoticeVisible = !box.IsEmpty;
        }

        // ───────────────────────── 가로 ─────────────────────────

        private void ComputeLandscape(BattleLayoutRequest r, Measures m)
        {
            var screen = r.Screen;
            var safe = screen.Safe;
            var contentW = safe.Width - 2 * LandscapeMargin;
            var x = safe.X + LandscapeMargin;
            var top = safe.Top - LandscapeTopMargin;
            var bottom = screen.KeyboardOpen ? screen.UsableBottom + TouchGap : safe.Y + BottomMargin;
            Content = new LayoutBox(x, bottom, contentW, top - bottom);

            if (r.Presenting)
            {
                Arrangement = screen.KeyboardOpen ? BattleArrangement.LandscapeKeyboard : BattleArrangement.Landscape;
                var inputH = screen.KeyboardOpen ? CompactInputRow : LandscapeInputRow;
                if (!screen.KeyboardOpen && top - bottom < LandscapeInputRow + TouchGap + StagePresentMin + 200f)
                {
                    inputH = CompactInputRow;
                }

                Input = new LayoutBox(x, bottom, contentW, inputH);
                ComputePresenting(m, x, contentW, x, contentW, top, LandscapeTopBar, LandscapeForfeitWidth, sideBySide: true);
                return;
            }

            if (!screen.KeyboardOpen)
            {
                // 입력 줄은 88dp가 기본, 자리가 모자라면 72dp. 그래도 안 들어가면(겹치지 않게) 가로 좁은 배치.
                if (TryLandscapeStack(r, m, x, contentW, bottom, top, LandscapeInputRow, requireRoomy: true)
                    || TryLandscapeStack(r, m, x, contentW, bottom, top, CompactInputRow, requireRoomy: false))
                {
                    return;
                }

                ComputeLandscapeCompact(r, m, x, contentW, bottom, top);
                return;
            }

            // 키보드 위가 넉넉하면(태블릿) 세로와 같은 규칙: 위 줄과 무대(96dp 이상)를 보인다.
            if (TryLandscapeStack(r, m, x, contentW, bottom, top, CompactInputRow, requireRoomy: true))
            {
                return;
            }

            ComputeLandscapeCompact(r, m, x, contentW, bottom, top);
        }

        /// <summary>가로 기본 배치. requireRoomy면 위 줄·무대(96dp 이상)가 다 들어갈 때만 쓴다. 겹쳐야 들어가면 거짓.</summary>
        private bool TryLandscapeStack(BattleLayoutRequest r, Measures m, float x, float contentW, float bottom, float top, float inputH,
            bool requireRoomy)
        {
            Reset();
            Arrangement = BattleArrangement.Landscape;
            Input = new LayoutBox(x, bottom, contentW, inputH);
            var y0 = Input.Top + TouchGap;
            var wide = contentW >= WideTimerMinContent;
            var timerW = wide ? WideTimerWidthFor(r.TimerCaptionWidth) : NarrowTimerWidthFor(r.TimerCaptionWidth);

            // 단어 줄: 왼쪽 55% [차례 / 단어], 오른쪽 45% [이 글자로 시작해요 / 칩]. 위 줄이 없으면 남은 시간이 그 오른쪽.
            float RowHeight(float rowW)
            {
                var leftW = rowW * 0.55f - 16f;
                var nextW = rowW * 0.45f - 12f;
                NextCaptionLines = r.NextCaptionWidth + 12f <= nextW ? 1 : 2;
                NextChipsPerRow = ChipsPerRow(nextW, m.NextCharCount);
                var left = m.TurnLines(leftW) * TurnStrip + WordLine + 2 * WordCardPadding;
                return Math.Max(left, NextRowHeight(NextCaptionLines, ChipRows(nextW, m.NextCharCount)));
            }

            var rowWithBar = RowHeight(contentW);
            var rowWithoutBar = Math.Max(RowHeight(contentW - timerW - Gap), NarrowTimerHeight);

            var notices = new List<(float H, bool Word)>();
            if (m.HasNotice)
            {
                notices.Add((Math.Max(NoticeMinHeight, m.NoticeFull(contentW)), true));
                notices.Add((Math.Max(CompactNoticeMin, m.NoticeEssential(contentW)), false));
            }
            else
            {
                notices.Add((NoticeMinHeight, false)); // 빈 안내 자리
                notices.Add((0f, false));
            }

            foreach (var (noticeH, noticeWord) in notices)
            {
                var y = y0 + (noticeH > 0f ? noticeH + Gap : 0f);
                var room = top - y;
                bool topBar;
                float rowH;
                if (room >= rowWithBar + Gap + LandscapeTopBar)
                {
                    topBar = true;
                    rowH = rowWithBar;
                }
                else if (room >= rowWithoutBar)
                {
                    topBar = false;
                    rowH = rowWithoutBar;
                }
                else
                {
                    continue;
                }

                var stageBottom = y + rowH + Gap;
                var stageTop = topBar ? top - LandscapeTopBar - Gap : top;
                var stageVisible = stageTop - stageBottom >= StageMinHeight;
                if (requireRoomy && (!topBar || !stageVisible))
                {
                    continue;
                }

                if (noticeH > 0f)
                {
                    Notice = new LayoutBox(x, y0, contentW, noticeH);
                    NoticeVisible = m.HasNotice;
                }

                NoticeShowsWord = noticeWord;
                RowHeight(topBar ? contentW : contentW - timerW - Gap); // 문구 줄 수를 이 폭으로 다시 정한다
                WordVisible = true;
                WordPanel = new LayoutBox(x, y, topBar ? contentW : contentW - timerW - Gap, rowH);
                Stage = new LayoutBox(x, stageBottom, contentW, stageTop - stageBottom);
                StageVisible = stageVisible;
                SplitWordRow(m);

                TopBarVisible = topBar;
                if (topBar)
                {
                    TopBar = new LayoutBox(x, top - LandscapeTopBar, contentW, LandscapeTopBar);
                    PlaceTopBar(LandscapeForfeitWidth, timerW);
                    Timer = new LayoutBox(TopBar.Right - timerW, TopBar.Y, timerW, TopBar.Height);
                }
                else if (r.DialogOpen)
                {
                    // 확인 창이 뜨면 남은 시간을 맨 위 오른쪽으로(창이 그 아래 넓은 곳에 놓이게 — 세로와 같다).
                    Timer = new LayoutBox(x + contentW - timerW, top - NarrowTimerHeight, timerW, NarrowTimerHeight);
                }
                else
                {
                    Timer = new LayoutBox(x + contentW - timerW, WordPanel.Y, timerW, rowH);
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// 가로 좁은 배치(키보드 — 실기기 확인된 배치를 겹침 없이 정리). 오른쪽 열 [차례 글 / 남은 시간]은 늘 같은 자리,
        /// 왼쪽은 [단어 | 첫 글자]. 안내가 뜨면 단어 자리에 안내를 둔다(첫 글자 칸은 남긴다 — kid-safety #1).
        /// 안내가 첫 글자 칩을 보이면(WrongStartChar) 왼쪽 전체가 안내다. 들어가지 않으면 회전 안내.
        /// </summary>
        private void ComputeLandscapeCompact(BattleLayoutRequest r, Measures m, float x, float contentW, float bottom, float top)
        {
            var timerW = NarrowTimerWidthFor(r.TimerCaptionWidth);
            // 오른쪽 열 폭: 차례 글이 한 줄에 들어가게(긴 닉네임), 내용 폭의 절반까지.
            var rightW = Math.Min(Math.Max(timerW, (float)Math.Ceiling(r.TurnWidth) + 16f), contentW * 0.5f);
            rightW = Math.Max(rightW, Math.Min(timerW, contentW * 0.5f));
            var turnH = m.TurnLines(rightW - 16f) * TurnStrip;
            var rightH = turnH + 4f + NarrowTimerHeight;
            var leftW = contentW - rightW - Gap;
            var nextW = Math.Min(Math.Max(NextColumnMin, (float)Math.Ceiling(r.NextCaptionWidth) + 16f), leftW * 0.45f);
            var captionLines = r.NextCaptionWidth + 16f <= nextW ? 1 : 2;
            var rowH = Math.Max(NextRowHeight(captionLines, ChipRows(nextW, m.NextCharCount)), WordLine + 2 * WordCardPadding + 8f);

            foreach (var inputH in new[] { CompactInputRow, TightInputRow })
            {
                Reset();
                Arrangement = BattleArrangement.LandscapeKeyboard;
                Input = new LayoutBox(x, bottom, contentW, inputH);
                var regionBottom = Input.Top + TouchGap;
                var regionH = top - regionBottom;
                if (regionH < Math.Max(rightH, rowH) - 0.01f)
                {
                    // 입력 줄을 줄여도 기본 칸이 안 들어가면 회전 안내(입력 줄 72dp 기준으로 판단).
                    if (inputH == CompactInputRow)
                    {
                        break;
                    }

                    continue;
                }

                var rightX = x + contentW - rightW;
                Turn = new LayoutBox(rightX + 8f, top - turnH, rightW - 16f, turnH);
                Timer = new LayoutBox(rightX, top - turnH - 4f - NarrowTimerHeight, rightW, NarrowTimerHeight);
                NextCaptionLines = captionLines;
                NextChipsPerRow = ChipsPerRow(nextW, m.NextCharCount);

                if (!m.HasNotice)
                {
                    WordVisible = true;
                    WordPanel = new LayoutBox(x, top - rowH, leftW - nextW - Gap, rowH);
                    Word = WordPanel.Inset(12f, WordCardPadding, 12f, WordCardPadding);
                    NextChars = new LayoutBox(x + leftW - nextW, top - rowH, nextW, rowH);
                    return;
                }

                var noticeW = r.NoticeShowsChars ? leftW : leftW - nextW - Gap;
                var full = Math.Max(CompactNoticeMin, m.NoticeFull(noticeW));
                var essential = Math.Max(CompactNoticeMin, m.NoticeEssential(noticeW));
                float h;
                if (full <= regionH)
                {
                    h = full;
                    NoticeShowsWord = true;
                }
                else if (essential <= regionH)
                {
                    h = essential;
                }
                else if (inputH == CompactInputRow)
                {
                    continue; // 입력 줄을 64dp로 줄여 본다
                }
                else
                {
                    h = regionH;
                    NoticeCompact = true;
                    if (r.NoticeShowsChars)
                    {
                        // 줄인 안내 판의 아래쪽(칩)이 잘리지 않게, 칩은 안내 밖 첫 글자 칸으로 뺀다(K-5 — 문구가 길 때).
                        NoticeChipsInside = false;
                        noticeW = leftW - nextW - Gap;
                        NextChars = new LayoutBox(x + leftW - nextW, top - rowH, nextW, rowH);
                    }
                }

                // 안내는 입력 줄 바로 위(눈이 머무는 곳). 첫 글자 칸은 위에 붙여 늘 보인다.
                SetNotice(new LayoutBox(x, regionBottom, noticeW, h));
                if (!r.NoticeShowsChars)
                {
                    NextChars = new LayoutBox(x + leftW - nextW, top - rowH, nextW, rowH);
                }

                return;
            }

            if (r.AwaitingPortrait)
            {
                ComputePortraitPending(m, x, contentW, bottom, top, timerW);
                return;
            }

            ComputeRotatePrompt(r, m, x, contentW, bottom, top, timerW);
        }

        /// <summary>
        /// 세로 고정 대기(ADR-0035): 대결 화면을 세로로 고정했는데 아직 가로로 그려진다. 회전 안내 카드 없이 차례 글과 남은 시간만 보이고,
        /// 입력 줄은 자리를 지키되 투명하다(초점·글자는 남는다, 제출은 막힌다 — <see cref="AcceptsSubmit"/>).
        /// </summary>
        private void ComputePortraitPending(Measures m, float x, float contentW, float bottom, float top, float timerW)
        {
            Reset();
            Arrangement = BattleArrangement.PortraitPending;
            Input = new LayoutBox(x, bottom, contentW, TightInputRow);
            InputCovered = true;
            var regionBottom = Input.Top + TouchGap;
            var timerH = Math.Max(0f, Math.Min(NarrowTimerHeight, top - regionBottom));
            Timer = new LayoutBox(x + contentW - timerW, top - timerH, timerW, timerH);
            var turnW = contentW - timerW - Gap;
            var turnH = Math.Min(m.TurnLines(turnW) * TurnStrip, Math.Max(0f, top - regionBottom));
            Turn = new LayoutBox(x, top - turnH, turnW, turnH);
        }

        /// <summary>회전 안내: 안내 카드 [차례 글 / "세로로 돌려 주세요" / 키보드 닫기] + 오른쪽에 남은 시간(시간은 계속 흐른다).</summary>
        private void ComputeRotatePrompt(BattleLayoutRequest r, Measures m, float x, float contentW, float bottom, float top, float timerW)
        {
            Reset();
            Arrangement = BattleArrangement.RotatePrompt;
            var promptW = contentW - timerW - Gap;

            // 입력 줄은 자리를 지키고 안내가 통째로 덮는다(객체는 그대로라 초점이 남는다). '모르겠어요'가 삐져나와 눌리지 않게 안내 폭으로 좁힌다.
            Input = new LayoutBox(x, bottom, promptW, CompactInputRow);
            PromptVisible = true;
            Prompt = new LayoutBox(x, bottom, promptW, top - bottom);
            var timerH = Math.Min(Math.Max(NarrowTimerHeight, Prompt.Height * 0.5f), Prompt.Height);
            Timer = new LayoutBox(x + contentW - timerW, top - timerH, timerW, timerH);

            // 카드 안(상대 좌표): 위에서부터 차례 글 → 문구 → 버튼(아래, 키보드가 떠 있을 때만).
            var inner = new LayoutBox(0f, 0f, Prompt.Width, Prompt.Height).Inset(PromptPadding + 8f, PromptPadding, PromptPadding + 8f, PromptPadding);
            var parts = PromptParts(inner.Height, m.TurnLines(inner.Width) * TurnStrip, r.Screen.KeyboardOpen);
            PromptTurn = parts.Turn > 0f ? new LayoutBox(inner.X, inner.Top - parts.Turn, inner.Width, parts.Turn) : LayoutBox.Empty;
            var buttonW = Math.Min(PromptButtonWidth, inner.Width);
            PromptButton = parts.Button > 0f ? new LayoutBox(inner.X + (inner.Width - buttonW) / 2f, inner.Y, buttonW, parts.Button) : LayoutBox.Empty;
            var messageBottom = parts.Button > 0f ? PromptButton.Top + 4f : inner.Y;
            var messageTop = parts.Turn > 0f ? PromptTurn.Y - 2f : inner.Top;
            PromptMessage = new LayoutBox(inner.X, messageBottom, inner.Width, Math.Max(0f, messageTop - messageBottom));
        }

        /// <summary>
        /// 회전 안내 카드 안 높이 나누기(K-6). 낮아지면 줄이는 순서: 차례 글(접음) → 버튼 높이(64 → 48dp) → 문구.
        /// 문구("화면을 세로로 돌려 주세요")가 가장 오래 남는다. 차례 글은 접혀도 남은 시간 칸은 옆에 보인다.
        /// </summary>
        public static (float Turn, float Message, float Button) PromptParts(float innerHeight, float turnHeight, bool withButton)
        {
            var button = withButton ? UiSizes.TouchHeight : 0f;
            var buttonGap = withButton ? 4f : 0f;
            var turn = turnHeight;
            var turnGap = 2f;
            float Message()
            {
                return innerHeight - (turn > 0f ? turn + turnGap : 0f) - (button > 0f ? button + buttonGap : 0f);
            }

            if (Message() < PromptMessageLine)
            {
                turn = 0f; // 1) 차례 글
            }

            if (withButton && Message() < PromptMessageLine)
            {
                button = Math.Max(PromptButtonMin, innerHeight - buttonGap - PromptMessageLine); // 2) 버튼 64 → 48
                button = Math.Min(button, UiSizes.TouchHeight);
            }

            var message = Math.Max(0f, Message()); // 3) 그래도 모자라면 문구
            if (withButton && message <= 0f)
            {
                button = Math.Max(0f, Math.Min(button, innerHeight));
            }

            return (turn, message, button);
        }

        /// <summary>가로 단어 줄: 왼쪽 55% [차례 / 단어], 오른쪽 45% 첫 글자.</summary>
        private void SplitWordRow(Measures m)
        {
            var leftW = WordPanel.Width * 0.55f;
            var left = new LayoutBox(WordPanel.X + 12f, WordPanel.Y + WordCardPadding, leftW - 16f, WordPanel.Height - 2 * WordCardPadding);
            var turnH = Math.Min(left.Height, m.TurnLines(left.Width) * TurnStrip);
            Turn = new LayoutBox(left.X, left.Top - turnH, left.Width, turnH);
            Word = new LayoutBox(left.X, left.Y, left.Width, left.Height - turnH);
            NextChars = new LayoutBox(WordPanel.X + leftW + 4f, WordPanel.Y, WordPanel.Width - leftW - 12f, WordPanel.Height);
        }

        private void PlaceTopBar(float forfeitW, float timerW)
        {
            var bar = TopBar;
            var buttonH = Math.Min(bar.Height, UiSizes.TouchHeight);
            Forfeit = new LayoutBox(bar.X, bar.Y + (bar.Height - buttonH) / 2f, forfeitW, buttonH);
            var badgesX = Forfeit.Right + UiSizes.Gap;
            var badgesRight = timerW > 0f ? bar.Right - timerW - UiSizes.Gap : bar.Right;
            var badgeW = (badgesRight - badgesX - Gap) / 2f;
            BadgesVisible = true;
            BadgesCompact = false;
            Badge0 = new LayoutBox(badgesX, bar.Y, badgeW, bar.Height);
            Badge1 = new LayoutBox(badgesX + badgeW + Gap, bar.Y, badgeW, bar.Height);
        }

        /// <summary>점수 한 줄: 위 줄이 들어가지 않을 때 배지만 낮게(그만하기는 키보드를 내리면 보인다).</summary>
        private void PlaceScoreLine(LayoutBox line)
        {
            TopBarVisible = false;
            TopBar = LayoutBox.Empty;
            Forfeit = LayoutBox.Empty;
            BadgesVisible = true;
            BadgesCompact = true;
            var badgeW = (line.Width - Gap) / 2f;
            Badge0 = new LayoutBox(line.X, line.Y, badgeW, line.Height);
            Badge1 = new LayoutBox(line.X + badgeW + Gap, line.Y, badgeW, line.Height);
        }

        private void Reset()
        {
            TopBarVisible = false;
            TopBar = LayoutBox.Empty;
            Forfeit = LayoutBox.Empty;
            BadgesVisible = false;
            BadgesCompact = false;
            Badge0 = LayoutBox.Empty;
            Badge1 = LayoutBox.Empty;
            StageVisible = false;
            StageExpanded = false;
            Stage = LayoutBox.Empty;
            WordVisible = false;
            WordPanel = LayoutBox.Empty;
            Word = LayoutBox.Empty;
            Turn = LayoutBox.Empty;
            NextChars = LayoutBox.Empty;
            NextPanel = LayoutBox.Empty;
            NextCaptionLines = 1;
            Timer = LayoutBox.Empty;
            NoticeVisible = false;
            Notice = LayoutBox.Empty;
            NoticeShowsWord = false;
            NoticeCompact = false;
            NoticePaddingTrimmed = 0f;
            InputCovered = false;
            PromptVisible = false;
            Prompt = LayoutBox.Empty;
            PromptTurn = LayoutBox.Empty;
            PromptMessage = LayoutBox.Empty;
            PromptButton = LayoutBox.Empty;
            GiveUpInInputRow = true;
            GiveUp = LayoutBox.Empty;
            TimerCaptionVisible = true;
            NoticeChipsInside = true;
            NextChipsPerRow = 3;
        }

        /// <summary>요청의 잰 값(함수가 없으면 상수).</summary>
        private readonly struct Measures
        {
            private readonly BattleLayoutRequest _r;

            public Measures(BattleLayoutRequest r)
            {
                _r = r;
            }

            public bool HasNotice => _r.NoticeFullAt != null || _r.NoticeHeight > 0f;

            public int NextCharCount => _r.NextCharCount > 0 ? _r.NextCharCount : 2;

            public float GiveUpWidth => _r.GiveUpWidth > 0f ? _r.GiveUpWidth : DefaultGiveUpWidth;

            public float SubmitWidth => _r.SubmitWidth > 0f ? _r.SubmitWidth : DefaultSubmitWidth;

            public float NoticeFull(float width)
            {
                if (_r.NoticeFullAt != null)
                {
                    return _r.NoticeFullAt(width);
                }

                return _r.NoticeHeight;
            }

            public float NoticeEssential(float width)
            {
                if (_r.NoticeEssentialAt != null)
                {
                    return Math.Min(_r.NoticeEssentialAt(width), NoticeFull(width));
                }

                return NoticeFull(width);
            }

            public int WordLines(float width)
            {
                var lines = _r.WordLinesAt != null ? _r.WordLinesAt(width) : _r.WordLines;
                return Math.Max(1, Math.Min(2, lines));
            }

            public int TurnLines(float width)
            {
                if (_r.TurnLinesAt != null)
                {
                    return Math.Max(1, Math.Min(3, _r.TurnLinesAt(width)));
                }

                if (_r.TurnWidth <= 0f || width <= 0f)
                {
                    return 1;
                }

                return Math.Max(1, Math.Min(3, (int)Math.Ceiling(_r.TurnWidth / width)));
            }
        }
    }

    /// <summary>
    /// 남은 시간 칸의 모양(kid-safety 3차 #1): 시간이 얼마 안 남았을 때(엔진의 TimerWarning — 판정은 엔진)는 색만이 아니라 모양도 바뀐다.
    /// 숫자: 보통 굵기 → 굵게 + 한 단계(8dp) 크게. 막대: 테두리를 두른다. 깜빡이지 않는다(값이 시간에 따라 오가지 않는다). 시계 그림은 없다.
    /// </summary>
    public readonly struct TimerLook
    {
        /// <summary>글자 크기 한 단계(40 → 48 → 56dp).</summary>
        public const float DigitsStep = 8f;

        /// <summary>경고 때 막대 테두리 두께(dp).</summary>
        public const float BarOutlineWidth = 3f;

        private TimerLook(bool warning, bool bold, float digitsSize, bool barOutline)
        {
            Warning = warning;
            DigitsBold = bold;
            DigitsSize = digitsSize;
            BarOutline = barOutline;
        }

        public bool Warning { get; }

        public bool DigitsBold { get; }

        /// <summary>숫자 글자 크기(보통은 칸이 정한 크기, 경고는 한 단계 크게 — 40dp 아래로는 내려가지 않는다).</summary>
        public float DigitsSize { get; }

        public bool BarOutline { get; }

        /// <param name="warning">엔진이 알린 경고 상태(BattleViewState.TimeRunningLow).</param>
        /// <param name="baseDigitsSize">칸 배치가 정한 숫자 크기(<see cref="TimerLayout.DigitsSize"/>).</param>
        public static TimerLook For(bool warning, float baseDigitsSize)
        {
            var size = Math.Max(UiSizes.MinTimerDigits, baseDigitsSize);
            return warning ? new TimerLook(true, true, size + DigitsStep, true) : new TimerLook(false, false, size, false);
        }

        /// <summary>막대 테두리 사각형(막대 칸 상대 좌표 기준, 막대보다 사방 <see cref="BarOutlineWidth"/> 큼).</summary>
        public static LayoutBox OutlineAround(LayoutBox bar)
        {
            return new LayoutBox(bar.X - BarOutlineWidth, bar.Y - BarOutlineWidth, bar.Width + 2 * BarOutlineWidth, bar.Height + 2 * BarOutlineWidth);
        }
    }

    /// <summary>남은 시간 칸 안의 배치(칸 안의 상대 좌표).</summary>
    public readonly struct TimerLayout
    {
        public TimerLayout(bool wide, LayoutBox caption, LayoutBox digits, LayoutBox bar, float digitsSize)
        {
            Wide = wide;
            Caption = caption;
            Digits = digits;
            Bar = bar;
            DigitsSize = digitsSize;
        }

        /// <summary>넓은 칸: [문구 / 막대 | 숫자]. 좁은 칸: [문구] / [막대 | 숫자].</summary>
        public bool Wide { get; }

        public LayoutBox Caption { get; }

        public LayoutBox Digits { get; }

        public LayoutBox Bar { get; }

        /// <summary>숫자 글자 크기(40dp 이상 — architecture.md §9.1).</summary>
        public float DigitsSize { get; }

        public static TimerLayout Compute(float width, float height)
        {
            return Compute(width, height, true);
        }

        /// <param name="caption">거짓이면 문구 없이 숫자·막대만(세로 좁은 폭 — ADR-0036 §3). <see cref="Caption"/>은 비어 있다.</param>
        public static TimerLayout Compute(float width, float height, bool caption)
        {
            if (!caption)
            {
                // 넓으면 [막대 | 숫자] 한 줄, 좁으면 숫자 위·막대 아래. 숫자는 40dp(한 줄 60dp)를 세로 가운데에.
                const float compactDigitsW = 92f;
                var line = Math.Min(height, BattleLayout.CompactTimerHeight);
                if (width >= compactDigitsW + 16f + 36f)
                {
                    var dy = (height - line) / 2f;
                    var d = new LayoutBox(width - 6f - compactDigitsW, dy, compactDigitsW, line);
                    return new TimerLayout(false, LayoutBox.Empty, d,
                        new LayoutBox(8f, dy + line / 2f - 6f, Math.Max(0f, width - 16f - compactDigitsW - 4f), 12f), UiSizes.MinTimerDigits);
                }

                var barH = 8f;
                line = Math.Max(0f, Math.Min(line, height - barH - 4f));
                var stack = line + 4f + barH;
                var y0 = Math.Max(0f, (height - stack) / 2f);
                return new TimerLayout(false, LayoutBox.Empty,
                    new LayoutBox(4f, y0 + barH + 4f, Math.Max(0f, width - 8f), line),
                    new LayoutBox(8f, y0, Math.Max(0f, width - 16f), barH),
                    UiSizes.MinTimerDigits);
            }

            const float digitsW = 104f;
            if (width >= 300f)
            {
                return new TimerLayout(true,
                    new LayoutBox(12f, height - 6f - 28f, width - digitsW - 24f, 28f),
                    new LayoutBox(width - 10f - digitsW, 0f, digitsW, height),
                    new LayoutBox(12f, 14f, width - digitsW - 32f, 16f),
                    UiSizes.TimerDigits);
            }

            // 좁은 칸: 문구(18dp) 한 줄을 위에, 그 아래 [막대 | 숫자(40dp)]. 칸 폭은 문구가 한 줄에 들어가게 잡는다(BattleLayout.NarrowTimerWidthFor).
            const float captionH = 27f;
            const float narrowDigitsW = 92f;
            var digits = new LayoutBox(width - 6f - narrowDigitsW, 2f, narrowDigitsW, Math.Max(0f, height - captionH - 6f));
            var barY = digits.Y + digits.Height / 2f - 6f;
            return new TimerLayout(false,
                new LayoutBox(8f, height - 3f - captionH, width - 16f, captionH),
                digits,
                new LayoutBox(8f, barY, Math.Max(0f, width - 16f - narrowDigitsW - 4f), 12f),
                UiSizes.MinTimerDigits);
        }
    }
}
