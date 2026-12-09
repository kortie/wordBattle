package app.wordchain.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.wordchain.game.AiLevel
import app.wordchain.game.BattleState
import app.wordchain.game.EndReason
import app.wordchain.game.GameText
import app.wordchain.game.RecordedMatch

// 결과 화면. 승자 표시는 hits_reached일 때만(ADR-0027). 기권·시작 단어 없음은 두 쪽 모두 중립색 풍선.
// 시안의 "승자 없음 화면 아래 빈 공간" 결함을 고쳤다 — 카드가 남은 높이를 채우고 버튼은 아래에 붙는다.

/** 결과 화면이 보일 내용(시험하기 쉽게 따로 계산). */
data class ResultView(val title: String, val note: String?, val iWon: Boolean?, val neutral: Boolean)

fun resultViewOf(st: BattleState): ResultView {
    val end = st.snapshot.end
    val winner = end?.shownWinner
    return when {
        end == null -> ResultView(GameText.RESULT_NO_WINNER_TITLE, null, null, neutral = true)
        winner != null && winner == st.snapshot.you -> ResultView(GameText.RESULT_I_WON, null, iWon = true, neutral = false)
        winner != null && st.aiSeat != null -> ResultView(GameText.RESULT_AI_WON, GameText.RESULT_AI_WON_NOTE, iWon = false, neutral = false)
        // BLE 대결(AI 자리 없음): 상대 이름을 끼워 넣지 않는다.
        winner != null -> ResultView(GameText.RESULT_FRIEND_WON, GameText.RESULT_FRIEND_WON_NOTE, iWon = false, neutral = false)
        else -> ResultView(
            GameText.RESULT_NO_WINNER_TITLE,
            when (end.reason) {
                EndReason.Forfeit -> GameText.RESULT_BY_FORFEIT
                EndReason.NoStartWord -> GameText.RESULT_NO_START_WORD
                EndReason.Disconnected -> GameText.RESULT_DISCONNECTED
                EndReason.HitsReached -> null
            },
            iWon = null,
            neutral = true,
        )
    }
}

/**
 * 결과 화면. AI 대결과 BLE 대결이 같이 쓴다.
 * @param showAgain "한 번 더!"를 보일지(BLE 대결에서 상대가 나갔거나 세션이 끝나면 숨긴다).
 * @param againEnabled 이미 "한 번 더!"를 눌러 친구를 기다리는 중이면 거짓.
 * @param againNote "한 번 더!" 위의 짧은 안내(BLE — 친구를 기다림 등).
 * @param xp 이 대결의 경험치 기록(ADR-0064). hits_reached가 아니거나 없으면 경험치 구역이 없다. 내 것만 보인다.
 * @param onCelebrated 레벨업 색종이를 한 번 보였다.
 */
@Composable
fun ResultScreen(
    st: BattleState,
    level: AiLevel,
    onAgain: () -> Unit,
    onHome: () -> Unit,
    showAgain: Boolean = true,
    againEnabled: Boolean = true,
    againNote: String? = null,
    xp: RecordedMatch? = null,
    onCelebrated: () -> Unit = {},
) {
    val view = resultViewOf(st)
    val xpView = resultXpOf(st, xp)
    val snap = st.snapshot
    Box(Modifier.fillMaxSize().background(Palette.White), contentAlignment = Alignment.TopCenter) {
        Column(
            Modifier
                .widthIn(max = 560.dp)
                .fillMaxSize()
                .padding(Dims.ScreenPadding),
            verticalArrangement = Arrangement.spacedBy(Dims.GapL),
        ) {
            Column(
                Modifier
                    .weight(1f)
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(Dims.RadiusCard))
                    .background(if (view.iWon == true) Palette.YellowTint else Palette.MintTint)
                    .border(Dims.Outline, Palette.Line, RoundedCornerShape(Dims.RadiusCard))
                    .verticalScroll(rememberScrollState())
                    .padding(16.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(Dims.GapXL, Alignment.CenterVertically),
            ) {
                BodyText(view.title, TextSize.RESULT_TITLE, bold = true, textAlign = TextAlign.Center)
                if (view.note != null) BodyText(view.note, TextSize.BODY, textAlign = TextAlign.Center)
                if (xpView != null) ResultXpSection(xpView, celebrate = xp?.celebrationPending == true, onCelebrated = onCelebrated)
                Row(
                    Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceEvenly,
                    verticalAlignment = Alignment.Bottom,
                ) {
                    for (player in 0..1) {
                        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                            if (player == snap.you) {
                                BodyText(st.myName, TextSize.LABEL, bold = true)
                            } else {
                                if (st.aiSeat != null) AiFace(level, Dims.ResultAiFace)
                                BodyText(st.opponentName, TextSize.LABEL, bold = true)
                            }
                            BalloonRow(
                                total = snap.hitsToWin,
                                left = snap.balloonsLeft(player),
                                color = if (view.neutral) Palette.Neutral else Palette.seat(player),
                                width = Dims.ResultBalloon,
                                bob = view.iWon != false || player != snap.you,
                            )
                        }
                    }
                }
            }
            if (againNote != null) {
                BodyText(againNote, TextSize.BODY, color = Palette.Slate, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth())
            }
            if (showAgain) StickerButton(GameText.PLAY_AGAIN, onAgain, Modifier.fillMaxWidth(), enabled = againEnabled)
            if (showAgain) {
                StickerButton(GameText.GO_HOME, onHome, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
            } else {
                StickerButton(GameText.GO_HOME, onHome, Modifier.fillMaxWidth())
            }
        }
    }
}
