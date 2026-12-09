package app.wordchain.ui

import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.wordchain.game.AiLevel
import app.wordchain.game.BattleDialog
import app.wordchain.game.BattleState
import app.wordchain.game.GameText
import app.wordchain.game.HitCause
import app.wordchain.game.LogEntry
import app.wordchain.game.Notice
import app.wordchain.game.Phase

// 대결 화면(채팅형 — ADR-0044). 보이는 값은 모두 BattleState(엔진 응답을 접은 것)에서 온다.
// - 기록에는 수락된 단어·시작 단어·타격 줄·판 구분선만. 거절은 기록 밖 안내 칸 하나에(§3).
// - 연출 구간에는 입력을 막고 남은 시간을 숨긴다(§5).
// - 세로가 기본, 가로도 된다(배치만 다르고 상태는 같다).

/** 대결 화면이 부르는 동작. */
class BattleActions(
    val onInput: (String) -> Unit,
    val onSubmit: () -> Unit,
    val onGiveUp: () -> Unit,
    val onConfirmGiveUp: () -> Unit,
    val onForfeit: () -> Unit,
    val onConfirmForfeit: () -> Unit,
    val onDismissDialog: () -> Unit,
    val onHome: () -> Unit,
)

/**
 * 대결 화면. AI 대결과 BLE 대결이 같이 쓴다(화면은 어느 방식인지 모른다 — 상태만 그린다).
 * @param reconnecting BLE 대결에서 호스트와의 연결이 잠깐 끊겼다 — "다시 연결하고 있어요"를 덮어 보인다.
 */
@Composable
fun BattleScreen(st: BattleState, level: AiLevel, actions: BattleActions, reconnecting: Boolean = false) {
    BoxWithConstraints(Modifier.fillMaxSize().background(Palette.White)) {
        val landscape = maxWidth > maxHeight && maxWidth >= 600.dp
        if (landscape) {
            Row(Modifier.fillMaxSize().padding(Dims.ScreenPadding), horizontalArrangement = Arrangement.spacedBy(Dims.GapXL)) {
                Column(Modifier.weight(1.1f).fillMaxHeight(), verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
                    Header(st, level, actions)
                    ChatArea(st, level, Modifier.weight(1f))
                }
                Column(Modifier.weight(1f).fillMaxHeight(), verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
                    TimerBar(st)
                    Spacer(Modifier.weight(1f))
                    Controls(st, actions)
                }
            }
        } else {
            Column(
                Modifier.fillMaxSize().padding(horizontal = Dims.ScreenPadding, vertical = Dims.Gap),
                verticalArrangement = Arrangement.spacedBy(Dims.Gap),
            ) {
                Header(st, level, actions)
                TimerBar(st)
                ChatArea(st, level, Modifier.weight(1f))
                Controls(st, actions)
            }
        }

        when (st.dialog) {
            BattleDialog.GiveUp -> ConfirmDialog(
                GameText.GIVE_UP_CONFIRM_TITLE,
                GameText.GIVE_UP_CONFIRM_NOTE,
                GameText.GIVE_UP_CONFIRM_YES,
                GameText.GIVE_UP_CONFIRM_NO,
                actions.onConfirmGiveUp,
                actions.onDismissDialog,
            )
            BattleDialog.Forfeit -> ConfirmDialog(
                GameText.FORFEIT_CONFIRM_TITLE,
                GameText.FORFEIT_CONFIRM_NOTE,
                GameText.FORFEIT_CONFIRM_YES,
                GameText.FORFEIT_CONFIRM_NO,
                actions.onConfirmForfeit,
                actions.onDismissDialog,
            )
            null -> Unit
        }

        if (reconnecting && !st.error) ReconnectingOverlay()
        if (st.error) ErrorOverlay(actions.onHome)
    }
}

/** 잠깐 끊김(BLE). 번쩍임·움직임 없이 가만히 뜬다. 그동안 입력은 보내지 않는다(게이트웨이가 막는다). */
@Composable
private fun ReconnectingOverlay() {
    Box(Modifier.fillMaxSize().background(Color.White.copy(alpha = 0.85f)), contentAlignment = Alignment.Center) {
        Column(
            Modifier
                .padding(24.dp)
                .widthIn(max = 420.dp)
                .clip(RoundedCornerShape(Dims.RadiusCard))
                .background(Palette.YellowTint)
                .border(Dims.Outline, Palette.Yellow, RoundedCornerShape(Dims.RadiusCard))
                .padding(horizontal = 24.dp, vertical = 16.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            BodyText(GameText.NEARBY_RECONNECTING, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)
            BodyText(GameText.NEARBY_RECONNECTING_NOTE, TextSize.BODY, textAlign = TextAlign.Center)
        }
    }
}

// ───────────────────────── 머리줄 ─────────────────────────

@Composable
private fun Header(st: BattleState, level: AiLevel, actions: BattleActions) {
    val snap = st.snapshot
    val me = snap.you
    val opp = 1 - me
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        // 나(파랑, 왼쪽)
        Column(Modifier.weight(1f), horizontalAlignment = Alignment.Start) {
            BodyText(st.myName, TextSize.LABEL, bold = true, color = Palette.Blue, maxLines = 1)
            BalloonRow(snap.hitsToWin, snap.balloonsLeft(me), Palette.Blue, width = Dims.HeaderBalloon, gap = 4.dp)
        }
        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(2.dp)) {
            if (snap.round > 0) BodyText(GameText.roundLabel(snap.round), TextSize.SMALL, color = Palette.Slate)
            SmallGhostButton(GameText.FORFEIT_BUTTON, enabled = snap.end == null && !st.error, onClick = actions.onForfeit)
        }
        // 상대(주황, 오른쪽)
        Column(Modifier.weight(1f), horizontalAlignment = Alignment.End) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                BodyText(st.opponentName, TextSize.LABEL, bold = true, color = Palette.Orange, maxLines = 1)
                if (st.aiSeat != null) AiFace(level, Dims.HeaderAiFace)
            }
            BalloonRow(snap.hitsToWin, snap.balloonsLeft(opp), Palette.Orange, width = Dims.HeaderBalloon, gap = 4.dp, reverse = true)
        }
    }
}

@Composable
private fun SmallGhostButton(text: String, enabled: Boolean, onClick: () -> Unit) {
    val shape = RoundedCornerShape(999.dp)
    BodyText(
        text,
        TextSize.SMALL,
        bold = true,
        color = Palette.Ink,
        modifier = Modifier
            .alpha(if (enabled) 1f else 0.45f)
            .heightIn(min = Dims.Touch)
            .padding(vertical = 6.dp)
            .clip(shape)
            .border(Dims.Outline, Palette.Line, shape)
            .clickable(enabled = enabled, onClick = onClick)
            .padding(horizontal = 12.dp, vertical = 6.dp),
    )
}

// ───────────────────────── 시간 막대 ─────────────────────────

@Composable
private fun TimerBar(st: BattleState) {
    val snap = st.snapshot
    val timer = snap.timer
    val visible = snap.phase == Phase.Playing && timer != null
    val fraction by animateFloatAsState(timer?.fraction ?: 1f, tween(90), label = "timer")
    val warning = timer?.warning == true
    val barColor = when {
        warning -> Palette.Orange
        snap.turnPlayer == snap.you -> Palette.Blue
        else -> Palette.Orange
    }
    Row(
        Modifier
            .fillMaxWidth()
            .alpha(if (visible) 1f else 0f)
            .semantics { contentDescription = "${GameText.REMAINING_TIME_LABEL} ${timer?.seconds ?: 0}" },
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Dims.GapL),
    ) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            BodyText(
                if (warning) GameText.TIME_RUNNING_LOW else GameText.REMAINING_TIME_LABEL,
                TextSize.SMALL,
                bold = warning,
                color = if (warning) Palette.Orange else Palette.Slate,
            )
            Box(
                Modifier
                    .fillMaxWidth()
                    .height(10.dp)
                    .clip(RoundedCornerShape(5.dp))
                    .background(Palette.Line),
            ) {
                Box(
                    Modifier
                        .fillMaxWidth(fraction)
                        .fillMaxHeight()
                        .clip(RoundedCornerShape(5.dp))
                        .background(barColor),
                )
            }
        }
        BodyText(timer?.seconds?.toString() ?: "", TextSize.TIMER_NUMBER, bold = true, color = barColor)
    }
}

// ───────────────────────── 채팅 기록 ─────────────────────────

@Composable
private fun ChatArea(st: BattleState, level: AiLevel, modifier: Modifier) {
    val snap = st.snapshot
    val log = snap.log
    val listState = rememberLazyListState()
    val reduced = LocalReducedMotion.current
    val lastWordIndex = log.indexOfLast { it is LogEntry.Word }
    val itemCount = log.size + if (st.aiThinking) 1 else 0
    // 새 항목·점 말풍선→단어·키보드·크기 변화 모두에서 마지막 항목이 다 보이게(ChatFollow.kt).
    FollowChatEnd(listState, ChatContentKey(itemCount, st.aiThinking), reduced)
    Box(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(Dims.RadiusCard))
            .border(Dims.Outline, Palette.Line, RoundedCornerShape(Dims.RadiusCard)),
    ) {
        LazyColumn(
            state = listState,
            modifier = Modifier.fillMaxSize(),
            contentPadding = androidx.compose.foundation.layout.PaddingValues(10.dp),
            verticalArrangement = Arrangement.spacedBy(Dims.BubbleGap),
        ) {
            itemsIndexed(log) { index, entry ->
                when (entry) {
                    is LogEntry.Start -> StartWordLine(entry.word)
                    is LogEntry.Word -> WordBubble(st, level, entry, latest = index == lastWordIndex)
                    is LogEntry.Hit -> HitLine(st, entry)
                    is LogEntry.Round -> RoundDivider(entry.round)
                }
            }
            if (st.aiThinking) {
                item(key = "thinking") { ThinkingBubble(level) }
            }
        }
        if (snap.phase == Phase.Presenting) PresentationBanner(st)
    }
}

@Composable
private fun StartWordLine(word: String) {
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(2.dp)) {
        BodyText(GameText.START_WORD_LABEL, TextSize.SMALL, color = Palette.Slate)
        Pill(Palette.YellowTint, Modifier.border(Dims.Outline, Palette.Yellow, RoundedCornerShape(999.dp))) {
            BodyText(word, TextSize.WORD, bold = true)
        }
    }
}

@Composable
private fun WordBubble(st: BattleState, level: AiLevel, entry: LogEntry.Word, latest: Boolean) {
    val mine = entry.player == st.snapshot.you
    val color = Palette.seat(entry.player)
    val shape = if (mine) {
        RoundedCornerShape(topStart = Dims.RadiusBubbleTail, topEnd = Dims.RadiusBubble, bottomEnd = Dims.RadiusBubble, bottomStart = Dims.RadiusBubble)
    } else {
        RoundedCornerShape(topStart = Dims.RadiusBubble, topEnd = Dims.RadiusBubbleTail, bottomEnd = Dims.RadiusBubble, bottomStart = Dims.RadiusBubble)
    }
    Row(
        Modifier.fillMaxWidth(),
        horizontalArrangement = if (mine) Arrangement.Start else Arrangement.End,
        verticalAlignment = Alignment.Top,
    ) {
        Column(
            horizontalAlignment = if (mine) Alignment.Start else Alignment.End,
            verticalArrangement = Arrangement.spacedBy(2.dp),
            modifier = Modifier.widthIn(max = 260.dp),
        ) {
            BodyText(st.nameOf(entry.player), TextSize.SMALL, bold = true, color = color)
            BodyText(
                entry.word,
                TextSize.WORD,
                bold = true,
                modifier = Modifier
                    .clip(shape)
                    .background(if (latest) color else Palette.seatTint(entry.player))
                    .border(Dims.Outline, color, shape)
                    .padding(horizontal = Dims.BubblePadH, vertical = Dims.BubblePadV),
                color = if (latest) Palette.White else Palette.Ink,
            )
        }
        if (!mine && st.aiSeat == entry.player) {
            Spacer(Modifier.size(4.dp))
            AiFace(level, Dims.ChatAiFace, Modifier.padding(top = 20.dp))
        }
    }
}

@Composable
private fun HitLine(st: BattleState, entry: LogEntry.Hit) {
    val cause = when (entry.cause) {
        HitCause.Timeout -> GameText.HIT_BY_TIMEOUT
        HitCause.GaveUp -> GameText.HIT_BY_GIVE_UP
    }
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
        Pill(Palette.seatTint(entry.attacker)) {
            BodyText("${st.nameOf(entry.attacker)} ${GameText.HIT_TITLE}", TextSize.BODY, bold = true, color = Palette.Ink)
        }
        BodyText(cause, TextSize.SMALL, color = Palette.Slate)
    }
}

@Composable
private fun RoundDivider(round: Int) {
    Row(Modifier.fillMaxWidth().padding(vertical = 2.dp), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.weight(1f).height(2.dp).clip(CircleShape).background(Palette.Line))
        BodyText(GameText.roundLabel(round), TextSize.SMALL, bold = true, color = Palette.Slate, modifier = Modifier.padding(horizontal = 10.dp))
        Box(Modifier.weight(1f).height(2.dp).clip(CircleShape).background(Palette.Line))
    }
}

/** AI 차례의 "…" 말풍선. 움직임 줄이기면 점이 깜빡이지 않는다. */
@Composable
private fun ThinkingBubble(level: AiLevel) {
    val reduced = LocalReducedMotion.current
    val transition = rememberInfiniteTransition(label = "dots")
    val t by transition.animateFloat(0f, 3f, infiniteRepeatable(tween(1200), RepeatMode.Restart), label = "dotsT")
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End, verticalAlignment = Alignment.CenterVertically) {
        Row(
            Modifier
                .clip(RoundedCornerShape(Dims.RadiusBubble))
                .background(Palette.OrangeTint)
                .border(Dims.Outline, Palette.Orange, RoundedCornerShape(Dims.RadiusBubble))
                .padding(horizontal = 12.dp, vertical = 10.dp)
                .semantics { contentDescription = GameText.AI_THINKING },
            horizontalArrangement = Arrangement.spacedBy(5.dp),
        ) {
            for (i in 0..2) {
                val on = reduced || t.toInt() == i
                Box(Modifier.size(8.dp).clip(CircleShape).background(Palette.Orange.copy(alpha = if (on) 1f else 0.35f)))
            }
        }
        Spacer(Modifier.size(4.dp))
        AiFace(level, Dims.ChatAiFace)
    }
}

/** 연출 구간의 큰 글(준비, 시작! / 공격 성공! / 대결 끝!). 번쩍임·흔들림 없이 가만히 뜬다. */
@Composable
private fun PresentationBanner(st: BattleState) {
    val snap = st.snapshot
    val text = when {
        snap.end != null -> GameText.MATCH_OVER_BANNER
        snap.log.size == 1 && snap.log.first() is LogEntry.Start -> GameText.MATCH_START_BANNER
        else -> GameText.HIT_TITLE
    }
    Box(Modifier.fillMaxSize().background(Color.White.copy(alpha = 0.6f)), contentAlignment = Alignment.Center) {
        Box(
            Modifier
                .clip(RoundedCornerShape(Dims.RadiusCard))
                .background(Palette.YellowTint)
                .border(Dims.Outline, Palette.Yellow, RoundedCornerShape(Dims.RadiusCard))
                .padding(horizontal = 24.dp, vertical = 12.dp),
        ) {
            BodyText(text, TextSize.RESULT_TITLE, bold = true, textAlign = TextAlign.Center)
        }
    }
}

// ───────────────────────── 안내·힌트·입력 ─────────────────────────

@Composable
private fun ColumnScope.Controls(st: BattleState, actions: BattleActions) {
    NoticeSlot(st)
    HintRow(st)
    InputBar(st, actions)
}

/** 안내 칸에 보일 글(순수 함수 — 시험 대상). 거절·차례 안내가 먼저이고, 없을 때만 한방단어 안내(ADR-0063). */
fun noticeTextOf(st: BattleState): Pair<String, String?>? {
    val snap = st.snapshot
    return when (val notice = snap.notice) {
        is Notice.Rejected -> GameText.reject(notice.reason).message to notice.word
        is Notice.NotYourTurn -> GameText.NOT_YOUR_TURN to null
        null -> if (snap.deadEndHint) GameText.DEAD_END_HINT to null else null
    }
}

/**
 * 안내 칸 하나(ADR-0044 §3 — 기록 밖). 단어는 문구 표와 엔진이 모두 허락할 때만 따로 크게 보인다(ADR-0020·0021·0024).
 * 상대가 낸 단어가 한방단어이면(엔진의 dead_end) 같은 칸에 "이 글자로 시작하는 낱말이 없어요…"를 보인다 — 기록은 그대로.
 */
@Composable
private fun NoticeSlot(st: BattleState) {
    val (message, word) = noticeTextOf(st) ?: return
    Column(
        Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(Dims.RadiusButton))
            .background(Palette.YellowTint)
            .border(Dims.Outline, Palette.Yellow, RoundedCornerShape(Dims.RadiusButton))
            .padding(horizontal = 12.dp, vertical = 8.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        if (word != null) BodyText(word, TextSize.WORD, bold = true, textAlign = TextAlign.Center)
        BodyText(message, TextSize.NOTICE, textAlign = TextAlign.Center)
    }
}

/** 다음 글자(엔진의 next_chars) 또는 "AI가 생각 중이에요…". */
@Composable
private fun HintRow(st: BattleState) {
    val snap = st.snapshot
    val highlight = (snap.notice as? Notice.Rejected)?.let { GameText.reject(it.reason).highlightNextChars } == true
    Row(
        Modifier.fillMaxWidth().heightIn(min = 44.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Dims.Gap, Alignment.CenterHorizontally),
    ) {
        when {
            snap.phase != Phase.Playing -> Unit
            st.aiThinking -> BodyText(GameText.AI_THINKING, TextSize.BODY, bold = true, color = Palette.Orange)
            // BLE 대결의 상대 차례(AI 자리가 없다). 상대가 낼 글자는 보이지 않고 차례만 알린다.
            snap.turnPlayer != null && snap.turnPlayer != snap.you -> BodyText(GameText.OPPONENT_TURN, TextSize.BODY, bold = true, color = Palette.Orange)
            else -> {
                BodyText(GameText.NEXT_CHARS_LABEL, TextSize.BODY, color = Palette.Slate)
                for (ch in snap.nextChars) {
                    val shape = RoundedCornerShape(12.dp)
                    BodyText(
                        ch,
                        TextSize.CHIP,
                        bold = true,
                        color = Palette.Ink,
                        modifier = Modifier
                            .clip(shape)
                            .background(if (highlight) Palette.Yellow else Palette.BlueTint)
                            .border(if (highlight) 3.dp else Dims.Outline, if (highlight) Palette.Orange else Palette.Blue, shape)
                            .padding(horizontal = 10.dp),
                    )
                }
            }
        }
    }
}

@Composable
private fun InputBar(st: BattleState, actions: BattleActions) {
    val canType = st.snapshot.phase == Phase.Playing && st.snapshot.end == null && !st.error
    val canSend = st.canSubmit && st.input.isNotEmpty() && st.dialog == null
    Column(verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
        val shape = RoundedCornerShape(Dims.RadiusButton)
        key(st.inputResetCount) {
            BasicTextField(
                value = st.input,
                onValueChange = actions.onInput,
                enabled = canType,
                singleLine = true,
                textStyle = TextStyle(
                    fontFamily = AppFonts.Noto,
                    fontWeight = FontWeight.Bold,
                    fontSize = TextSize.INPUT.sp,
                    color = Palette.Ink,
                ),
                cursorBrush = SolidColor(Palette.Blue),
                keyboardOptions = KeyboardOptions(
                    capitalization = KeyboardCapitalization.None,
                    autoCorrectEnabled = false,
                    keyboardType = KeyboardType.Text,
                    imeAction = ImeAction.Send,
                ),
                keyboardActions = KeyboardActions(onSend = { if (canSend) actions.onSubmit() }),
                modifier = Modifier
                    .fillMaxWidth()
                    .heightIn(min = Dims.InputHeight)
                    .clip(shape)
                    .background(Palette.White)
                    .border(Dims.Outline, if (st.snapshot.isMyTurn) Palette.Blue else Palette.Line, shape)
                    .padding(horizontal = 14.dp, vertical = 6.dp),
                decorationBox = { inner ->
                    Box(contentAlignment = Alignment.CenterStart) {
                        if (st.input.isEmpty()) {
                            BodyText(GameText.INPUT_PLACEHOLDER, TextSize.INPUT, color = Palette.Slate)
                        }
                        inner()
                    }
                },
            )
        }
        Row(horizontalArrangement = Arrangement.spacedBy(Dims.Gap)) {
            StickerButton(
                GameText.SUBMIT_BUTTON,
                actions.onSubmit,
                Modifier.weight(1f),
                kind = ButtonKind.Blue,
                enabled = canSend,
            )
            StickerButton(
                GameText.GIVE_UP_BUTTON,
                actions.onGiveUp,
                Modifier.weight(1f),
                kind = ButtonKind.Ghost,
                enabled = st.canSubmit && st.dialog == null,
            )
        }
    }
}

@Composable
private fun ErrorOverlay(onHome: () -> Unit) {
    Box(Modifier.fillMaxSize().background(Color.White.copy(alpha = 0.92f)), contentAlignment = Alignment.Center) {
        Column(
            Modifier.padding(24.dp).widthIn(max = 480.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(Dims.GapXL),
        ) {
            BodyText(GameText.BATTLE_ERROR, TextSize.NOTICE, textAlign = TextAlign.Center)
            StickerButton(GameText.GO_HOME, onHome, Modifier.fillMaxWidth())
        }
    }
}
