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
)

/** 확인 숫자 화면에서 "같아요"가 눌리기까지 기다리는 시간(ADR-0052 §5 — 대충 누르지 않게). */
const val NEARBY_ACCEPT_DELAY_MS = 1_000L

@Composable
fun NearbyLobbyScreen(stage: NearbyStage, actions: NearbyLobbyActions) {
    val copy = GameText.nearbyStage(stage) ?: return
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.GapL, Alignment.CenterVertically)) {
        when (stage) {
            is NearbyStage.WaitingForBump, NearbyStage.Searching, NearbyStage.WaitingForFriend -> PhonesPicture(moving = true)
            NearbyStage.PermissionIntro, NearbyStage.BluetoothOff, NearbyStage.Joining -> PhonesPicture(moving = false)
            is NearbyStage.Confirm -> Unit
            else -> AiFace(AiLevel.Easy, Dims.MessageAiFace)
        }
        BodyText(copy.title, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)

        if (stage is NearbyStage.Confirm) ConfirmCode(stage)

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
                Secondary(GameText.GO_HOME, actions.onHome)
            }
            NearbyStage.Searching -> {
                StatusPill(GameText.NEARBY_SEARCHING)
                Secondary(GameText.CANCEL_BUTTON, actions.onCancel)
            }
            is NearbyStage.Confirm -> ConfirmButtons(stage, actions)
            NearbyStage.Joining -> Secondary(GameText.GO_HOME, actions.onHome)
            NearbyStage.WaitingForFriend -> Secondary(GameText.CANCEL_BUTTON, actions.onLeaveRoom)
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

/** 확인 숫자(크게)와 상대 이름(동물 이름 또는 "친구" — 따로 띄운다). */
@Composable
private fun ConfirmCode(stage: NearbyStage.Confirm) {
    Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
        BodyText(
            stage.code,
            TextSize.CODE,
            bold = true,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .clip(RoundedCornerShape(Dims.RadiusCard))
                .background(Palette.YellowTint)
                .border(Dims.Outline, Palette.Yellow, RoundedCornerShape(Dims.RadiusCard))
                .padding(horizontal = 28.dp, vertical = 6.dp),
        )
        BodyText(stage.peerName, TextSize.LABEL, bold = true, color = Palette.Orange, maxLines = 1)
    }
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
