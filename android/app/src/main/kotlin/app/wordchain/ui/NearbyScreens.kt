package app.wordchain.ui

import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.wordchain.game.AiLevel
import app.wordchain.game.GameText
import app.wordchain.game.NearbyRadio
import app.wordchain.game.NearbyRoomCode
import app.wordchain.game.NearbyStage
import kotlinx.coroutines.delay

// 친구 폰과 대결(BLE)의 합류 화면들(단위 B3). 대결·결과 단계는 BattleScreen·ResultScreen이 그린다.
// - 글은 모두 문구 표(GameText)에서. 라이브러리의 안내 글·기기 이름·주소·신호 세기는 그리지 않는다.
// - 한 화면에 한 가지 행동: 주 버튼 하나 + 필요하면 보조 버튼 하나.
// - 움직임은 부딪히기 그림의 작은 흔들림뿐이고 움직임 줄이기면 멈춘다. 번쩍임 없음.

/** 합류 화면이 부르는 동작. */
class NearbyLobbyActions(
    /** 권한 안내의 "허락하러 가기" — 시스템 권한 창. */
    val onAllow: () -> Unit,
    /** 거절 화면의 "다시 허락하러 가기" — 안내 화면으로. */
    val onAskAgain: () -> Unit,
    val onUseAi: () -> Unit,
    /** 기기의 이 앱 설정 화면(웹 주소가 아니다 — ADR-0054 §3). */
    val onOpenSettings: () -> Unit,
    /** 시스템의 "블루투스 켜기" 창. */
    val onBluetoothOn: () -> Unit,
    val onCreateRoom: () -> Unit,
    /** 찾는 중 그만두기. */
    val onCancel: () -> Unit,
    val onAccept: () -> Unit,
    val onDecline: () -> Unit,
    /** 방에서 친구를 기다리다 그만두기. */
    val onLeaveRoom: () -> Unit,
    val onRetry: () -> Unit,
    /** 처음 화면으로(이 기능을 닫는다). */
    val onHome: () -> Unit,
    /** "번호로 들어가기"·"다시 넣기" — 번호 화면으로(ADR-0065). */
    val onOpenCodeEntry: () -> Unit = {},
    /** "부딪히기로 하기" — 번호 화면에서 나간다. */
    val onCloseCodeEntry: () -> Unit = {},
    /** "들어가기" — 숫자 6자리. */
    val onJoinWithCode: (String) -> Unit = {},
    /** 방장: "들어와요"(true) / "아니에요"(false). */
    val onAnswerCodeJoin: (Boolean) -> Unit = {},
)

/** 확인 숫자 화면에서 "같아요"가 눌리기까지 기다리는 시간(ADR-0052 §5 — 대충 누르지 않게). */
const val NEARBY_ACCEPT_DELAY_MS = 1_000L

@Composable
fun NearbyLobbyScreen(stage: NearbyStage, actions: NearbyLobbyActions) {
    val copy = GameText.nearbyStage(stage) ?: return
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.GapL, Alignment.CenterVertically)) {
        when (stage) {
            is NearbyStage.WaitingForBump, NearbyStage.Searching, is NearbyStage.WaitingForFriend -> PhonesPicture(moving = true)
            NearbyStage.PermissionIntro, NearbyStage.BluetoothOff, NearbyStage.Joining, NearbyStage.RoomClosedIdle -> PhonesPicture(moving = false)
            // 번호 화면은 키패드·숫자가 크므로 그림을 두지 않는다.
            is NearbyStage.Confirm, is NearbyStage.EnteringCode, is NearbyStage.CodeWaiting, is NearbyStage.ApproveCodeJoin -> Unit
            else -> AiFace(AiLevel.Easy, Dims.MessageAiFace)
        }
        BodyText(copy.title, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)

        when (stage) {
            is NearbyStage.Confirm -> ConfirmCode(stage.code, stage.peerName)
            is NearbyStage.ApproveCodeJoin -> ConfirmCode(stage.confirmCode, stage.peerName)
            is NearbyStage.CodeWaiting -> stage.confirmCode?.let { ConfirmCode(it, peerName = null) }
            else -> Unit
        }

        if (copy.note != null) BodyText(copy.note, TextSize.BODY, textAlign = TextAlign.Center)

        when (stage) {
            NearbyStage.PermissionIntro -> {
                FactCard(listOf(GameText.NEARBY_PERMISSION_FACT_INTERNET, GameText.NEARBY_PERMISSION_FACT_LOCATION))
                Primary(GameText.NEARBY_PERMISSION_ALLOW, actions.onAllow)
                Secondary(GameText.NEARBY_PERMISSION_LATER, actions.onHome)
            }
            NearbyStage.PermissionDeclined -> {
                Primary(GameText.PLAY_AI_BUTTON, actions.onUseAi)
                Secondary(GameText.NEARBY_DECLINED_ASK_AGAIN, actions.onAskAgain)
            }
            NearbyStage.PermissionBlocked -> {
                Primary(GameText.NEARBY_OPEN_SETTINGS, actions.onOpenSettings)
                Secondary(GameText.GO_HOME, actions.onHome)
            }
            NearbyStage.BluetoothOff -> {
                Primary(GameText.NEARBY_BLUETOOTH_ON, actions.onBluetoothOn)
                Secondary(GameText.GO_HOME, actions.onHome)
            }
            is NearbyStage.RadioUnavailable -> {
                if (stage.radio == NearbyRadio.Unsupported) {
                    Primary(GameText.PLAY_AI_BUTTON, actions.onUseAi)
                    Secondary(GameText.GO_HOME, actions.onHome)
                } else {
                    Primary(GameText.GO_HOME, actions.onHome)
                }
            }
            is NearbyStage.WaitingForBump -> {
                Primary(GameText.NEARBY_CREATE_ROOM, actions.onCreateRoom, kind = ButtonKind.Blue)
                // 부딪히기가 기본, 번호는 막힐 때 쓰는 보조 길(ADR-0065 대안 A).
                Secondary(GameText.NEARBY_CODE_ENTRY_BUTTON, actions.onOpenCodeEntry)
                Secondary(GameText.GO_HOME, actions.onHome)
            }
            NearbyStage.Searching -> {
                StatusPill(GameText.NEARBY_SEARCHING)
                Secondary(GameText.CANCEL_BUTTON, actions.onCancel)
            }
            is NearbyStage.Confirm -> ConfirmButtons(stage, actions)
            NearbyStage.Joining -> Secondary(GameText.GO_HOME, actions.onHome)
            is NearbyStage.WaitingForFriend -> {
                stage.roomCode?.let { RoomCodeCard(it, stage.codeChanged) }
                Secondary(GameText.CANCEL_BUTTON, actions.onLeaveRoom)
            }
            is NearbyStage.EnteringCode -> CodeEntry(stage, actions)
            is NearbyStage.CodeWaiting -> {
                if (stage.confirmCode == null) StatusPill(GameText.NEARBY_SEARCHING)
                Secondary(GameText.CANCEL_BUTTON, actions.onCancel)
            }
            is NearbyStage.CodeJoinFailed -> {
                Primary(GameText.NEARBY_CODE_TRY_AGAIN, actions.onOpenCodeEntry)
                Secondary(GameText.NEARBY_CODE_BUMP_INSTEAD, actions.onCloseCodeEntry)
            }
            is NearbyStage.ApproveCodeJoin -> ApproveButtons(stage, actions)
            NearbyStage.RoomClosedIdle -> {
                Primary(GameText.NEARBY_ROOM_REOPEN, actions.onCreateRoom, kind = ButtonKind.Blue)
                Secondary(GameText.GO_HOME, actions.onHome)
            }
            is NearbyStage.Failed -> {
                Primary(GameText.RETRY_BUTTON, actions.onRetry)
                Secondary(GameText.GO_HOME, actions.onHome)
            }
            NearbyStage.Preparing -> Secondary(GameText.GO_HOME, actions.onHome)
            is NearbyStage.Battle, is NearbyStage.Result -> Unit
        }
    }
}

@Composable
private fun Primary(text: String, onClick: () -> Unit, kind: ButtonKind = ButtonKind.Primary, enabled: Boolean = true) {
    StickerButton(text, onClick, Modifier.fillMaxWidth(), kind = kind, enabled = enabled)
}

@Composable
private fun Secondary(text: String, onClick: () -> Unit, enabled: Boolean = true) {
    StickerButton(text, onClick, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight, enabled = enabled)
}

/** 사실만 적은 짧은 줄들(권한 안내). */
@Composable
private fun FactCard(lines: List<String>) {
    Column(
        Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(Dims.RadiusButton))
            .background(Palette.MintTint)
            .border(Dims.Outline, Palette.Line, RoundedCornerShape(Dims.RadiusButton))
            .padding(horizontal = 14.dp, vertical = 10.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        for (line in lines) BodyText(line, TextSize.BODY)
    }
}

@Composable
private fun StatusPill(text: String) {
    Pill(Palette.YellowTint, Modifier.border(Dims.Outline, Palette.Yellow, RoundedCornerShape(999.dp))) {
        BodyText(text, TextSize.BODY, bold = true)
    }
}

/** 확인 숫자(크게)와 상대 이름(동물 이름 또는 "친구" — 따로 띄운다). [peerName]이 없으면 숫자만. */
@Composable
private fun ConfirmCode(code: String, peerName: String?) {
    Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
        BodyText(
            code,
            TextSize.CODE,
            bold = true,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .clip(RoundedCornerShape(Dims.RadiusCard))
                .background(Palette.YellowTint)
                .border(Dims.Outline, Palette.Yellow, RoundedCornerShape(Dims.RadiusCard))
                .padding(horizontal = 28.dp, vertical = 6.dp),
        )
        if (peerName != null) BodyText(peerName, TextSize.LABEL, bold = true, color = Palette.Orange, maxLines = 1)
    }
}

/** 방장 승인: 새 요청이 뜨면 1초 뒤에 "들어와요"가 눌린다(부딪히기 확인과 같다 — 대충 누르지 않게). */
@Composable
private fun ApproveButtons(stage: NearbyStage.ApproveCodeJoin, actions: NearbyLobbyActions) {
    var ready by remember(stage.confirmCode, stage.peerName) { mutableStateOf(false) }
    LaunchedEffect(stage.confirmCode, stage.peerName) {
        delay(NEARBY_ACCEPT_DELAY_MS)
        ready = true
    }
    Primary(GameText.NEARBY_APPROVE_YES, { actions.onAnswerCodeJoin(true) }, enabled = ready)
    Secondary(GameText.NEARBY_APPROVE_NO, { actions.onAnswerCodeJoin(false) })
}

/** 방장 대기 화면의 방 번호(`382 517`, 크게)와 안내. 번호가 바뀌었으면 탓하지 않고 알린다. */
@Composable
private fun RoomCodeCard(code: String, changed: Boolean) {
    val shown = NearbyRoomCode.format(code) ?: return
    Column(
        Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(Dims.RadiusCard))
            .background(Palette.YellowTint)
            .border(Dims.Outline, Palette.Yellow, RoundedCornerShape(Dims.RadiusCard))
            .padding(horizontal = 14.dp, vertical = 10.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        BodyText(GameText.NEARBY_ROOM_CODE_LABEL, TextSize.LABEL, bold = true, color = Palette.Slate)
        BodyText(shown, TextSize.CODE, bold = true, textAlign = TextAlign.Center, maxLines = 1)
        if (changed) BodyText(GameText.NEARBY_ROOM_CODE_CHANGED, TextSize.BODY, bold = true, color = Palette.Orange, textAlign = TextAlign.Center)
        BodyText(GameText.NEARBY_ROOM_CODE_NOTE, TextSize.BODY, textAlign = TextAlign.Center)
        BodyText(GameText.NEARBY_ROOM_CODE_ONLY_FRIEND, TextSize.SMALL, color = Palette.Slate, textAlign = TextAlign.Center)
    }
}

/**
 * 번호 넣기: 칸 6개 + 앱이 그린 숫자 키패드(시스템 글자판을 띄우지 않는다 — 자유 글 입력 길이 없다, 붙여넣기 없음).
 * 넣은 숫자는 이 화면의 메모리에만 있다(저장·기록하지 않는다 — 화면 상태 저장 묶음에도 넣지 않는다).
 */
@Composable
private fun CodeEntry(stage: NearbyStage.EnteringCode, actions: NearbyLobbyActions) {
    var digits by remember { mutableStateOf("") }
    val resting = stage.restMs != null
    CodeSlots(digits)
    if (stage.restMs != null) StatusPill(GameText.nearbyRestSeconds(stage.restMs))
    Keypad(
        enabled = !resting,
        full = digits.length >= NearbyRoomCode.LENGTH,
        onDigit = { digits = NearbyRoomCode.append(digits, it) },
        onDelete = { digits = NearbyRoomCode.deleteLast(digits) },
    )
    Primary(
        GameText.NEARBY_CODE_JOIN,
        { NearbyRoomCode.normalize(digits)?.let(actions.onJoinWithCode) },
        enabled = !resting && NearbyRoomCode.normalize(digits) != null,
    )
    Secondary(GameText.NEARBY_CODE_BUMP_INSTEAD, actions.onCloseCodeEntry)
}

@Composable
private fun CodeSlots(digits: String) {
    Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
        for (i in 0 until NearbyRoomCode.LENGTH) {
            val ch = digits.getOrNull(i)
            val shape = RoundedCornerShape(Dims.RadiusBubble)
            Box(
                Modifier
                    // 세 자리씩 사이를 조금 더 띄운다(방장 화면의 `382 517`과 같게).
                    .padding(start = if (i == 3) 8.dp else 0.dp)
                    .size(width = Dims.CodeSlotWidth, height = Dims.CodeSlotHeight)
                    .clip(shape)
                    .background(if (ch != null) Palette.YellowTint else Palette.White)
                    .border(Dims.Outline, if (ch != null) Palette.Yellow else Palette.Line, shape),
                contentAlignment = Alignment.Center,
            ) {
                if (ch != null) BodyText(ch.toString(), TextSize.CHIP, bold = true)
            }
        }
    }
}

/** 숫자 키패드 3 × 4: 1~9, 아래 줄은 빈칸·0·"지우기". 키는 누르는 영역 56dp(48dp 이상). */
@Composable
private fun Keypad(enabled: Boolean, full: Boolean, onDigit: (Int) -> Unit, onDelete: () -> Unit) {
    val rows = listOf(listOf(1, 2, 3), listOf(4, 5, 6), listOf(7, 8, 9))
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
        for (row in rows) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Dims.Gap)) {
                for (d in row) KeypadKey(d.toString(), { onDigit(d) }, enabled && !full, Modifier.weight(1f))
            }
        }
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Dims.Gap)) {
            Box(Modifier.weight(1f))
            KeypadKey("0", { onDigit(0) }, enabled && !full, Modifier.weight(1f))
            KeypadKey(GameText.NEARBY_CODE_DELETE, onDelete, enabled, Modifier.weight(1f), textSizeDp = TextSize.BUTTON)
        }
    }
}

@Composable
private fun KeypadKey(label: String, onClick: () -> Unit, enabled: Boolean, modifier: Modifier, textSizeDp: Int = TextSize.KEYPAD) {
    StickerButton(label, onClick, modifier, kind = ButtonKind.Ghost, enabled = enabled, height = Dims.KeypadKeyHeight, textSizeDp = textSizeDp)
}

@Composable
private fun ConfirmButtons(stage: NearbyStage.Confirm, actions: NearbyLobbyActions) {
    if (stage.waitingForPeer) {
        StatusPill(GameText.NEARBY_CONFIRM_WAITING)
        Secondary(GameText.CANCEL_BUTTON, actions.onDecline)
        return
    }
    // 새 숫자가 뜨면 잠깐 뒤에 눌린다.
    var ready by remember(stage.code) { mutableStateOf(false) }
    LaunchedEffect(stage.code) {
        delay(NEARBY_ACCEPT_DELAY_MS)
        ready = true
    }
    Primary(GameText.NEARBY_CONFIRM_YES, actions.onAccept, enabled = ready)
    Secondary(GameText.NEARBY_CONFIRM_NO, actions.onDecline)
}

/** 두 폰 그림(장식). [moving]이면 살짝 다가갔다 물러난다 — 움직임 줄이기면 멈춘다. */
@Composable
private fun PhonesPicture(moving: Boolean) {
    val reduced = LocalReducedMotion.current
    val animate = moving && !reduced
    val transition = rememberInfiniteTransition(label = "bump")
    val t by transition.animateFloat(0f, 1f, infiniteRepeatable(tween(900), RepeatMode.Reverse), label = "bumpT")
    val shift = if (animate) (6 * t).dp else 0.dp
    Row(
        horizontalArrangement = Arrangement.spacedBy(20.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Phone(Palette.Blue, Palette.BlueTint, Modifier.offset(x = shift))
        Phone(Palette.Orange, Palette.OrangeTint, Modifier.offset(x = -shift))
    }
}

@Composable
private fun Phone(color: Color, tint: Color, modifier: Modifier = Modifier) {
    val shape = RoundedCornerShape(12.dp)
    Box(
        modifier
            .size(width = 48.dp, height = 84.dp)
            .clip(shape)
            .background(tint)
            .border(3.dp, color, shape),
        contentAlignment = Alignment.BottomCenter,
    ) {
        Box(Modifier.padding(bottom = 6.dp).size(8.dp).clip(CircleShape).background(color))
    }
}
