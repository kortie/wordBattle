package app.wordchain.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.selection.toggleable
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import app.wordchain.game.GameText

// 공통 부품: 납작한 아래쪽 오프셋(0 4dp 0)이 있는 스티커 버튼, 스위치, 확인 창.
// 광택·그라데이션·번짐 그림자 없음(시안 토큰).

enum class ButtonKind { Primary, Blue, Ghost }

/** 버튼. 글자는 Noto Sans KR Bold(원주체는 앱 제목에만 — ADR-0056). 보조 버튼은 height = Dims.SecondaryButtonHeight. */
@Composable
fun StickerButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    kind: ButtonKind = ButtonKind.Primary,
    enabled: Boolean = true,
    height: Dp = Dims.ButtonHeight,
    textSizeDp: Int = TextSize.BUTTON,
) {
    val interaction = remember { MutableInteractionSource() }
    val pressed by interaction.collectIsPressedAsState()
    val (face, shadow, textColor) = when (kind) {
        ButtonKind.Primary -> Triple(Palette.Mint, Palette.MintShadow, Palette.White)
        ButtonKind.Blue -> Triple(Palette.Blue, Palette.BlueShadow, Palette.White)
        ButtonKind.Ghost -> Triple(Palette.White, Palette.Line, Palette.Ink)
    }
    val shape = RoundedCornerShape(Dims.RadiusButton)
    val drop = if (pressed && enabled) 1.dp else Dims.PressDepth
    Box(
        modifier = modifier
            .heightIn(min = height + Dims.PressDepth)
            .alpha(if (enabled) 1f else 0.45f),
    ) {
        // 아래쪽 납작한 그림자
        Box(
            Modifier
                .matchParentSize()
                .padding(top = Dims.PressDepth)
                .clip(shape)
                .background(shadow),
        )
        Box(
            modifier = Modifier
                .fillMaxWidth()
                .heightIn(min = height)
                .offset(y = Dims.PressDepth - drop)
                .clip(shape)
                .background(face)
                .then(if (kind == ButtonKind.Ghost) Modifier.border(Dims.Outline, Palette.Line, shape) else Modifier)
                .clickable(
                    interactionSource = interaction,
                    indication = null,
                    enabled = enabled,
                    role = Role.Button,
                    onClick = onClick,
                )
                .padding(horizontal = 16.dp, vertical = 4.dp),
            contentAlignment = Alignment.Center,
        ) {
            BodyText(text, textSizeDp, color = textColor, bold = true, textAlign = TextAlign.Center)
        }
    }
}

/**
 * 켜고 끄는 줄(연보라 면 + 스위치). 상태는 스위치 위치·색과 "켜짐/꺼짐" 글로 함께 알린다(색만으로 알리지 않는다).
 * [locked]이면 누를 수 없고 "늘 켜짐"으로 보인다(기본 안전 프리셋 — 끌 수 없다).
 */
@Composable
fun ToggleRow(
    label: String,
    example: String?,
    checked: Boolean,
    onChange: (Boolean) -> Unit,
    modifier: Modifier = Modifier,
    locked: Boolean = false,
) {
    Row(
        modifier = modifier
            .fillMaxWidth()
            .heightIn(min = Dims.Touch + 8.dp)
            .clip(RoundedCornerShape(Dims.RadiusButton))
            .background(Palette.LilacTint)
            .then(
                if (locked) Modifier else Modifier.toggleable(value = checked, role = Role.Switch, onValueChange = onChange),
            )
            .padding(horizontal = 14.dp, vertical = 6.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Column(Modifier.weight(1f)) {
            BodyText(label, TextSize.LABEL, bold = true)
            if (example != null) BodyText(example, TextSize.SMALL, color = Palette.Slate)
        }
        val state = when {
            locked -> GameText.ALWAYS_ON
            checked -> GameText.ON
            else -> GameText.OFF
        }
        BodyText(state, TextSize.SMALL, color = Palette.Slate)
        SwitchKnob(checked, Modifier.alpha(if (locked) 0.6f else 1f))
    }
}

@Composable
private fun SwitchKnob(checked: Boolean, modifier: Modifier = Modifier) {
    val track = if (checked) Palette.Mint else Palette.White
    val border = if (checked) Palette.Mint else Palette.Ghost
    Box(
        modifier
            .size(width = 46.dp, height = 28.dp)
            .clip(RoundedCornerShape(14.dp))
            .background(track)
            .border(2.dp, border, RoundedCornerShape(14.dp)),
    ) {
        Box(
            Modifier
                .padding(start = if (checked) 22.dp else 5.dp, top = 5.dp)
                .size(18.dp)
                .clip(CircleShape)
                .background(if (checked) Palette.White else Palette.Ghost),
        )
    }
}

/** 한 번 더 묻는 창. 계속하는 쪽을 주 버튼으로 둔다. */
@Composable
fun ConfirmDialog(
    title: String,
    note: String,
    yes: String,
    no: String,
    onYes: () -> Unit,
    onNo: () -> Unit,
) {
    Dialog(onDismissRequest = onNo, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Column(
            modifier = Modifier
                .padding(24.dp)
                .widthIn(max = 420.dp)
                .clip(RoundedCornerShape(Dims.RadiusCard))
                .background(Palette.White)
                .border(Dims.Outline, Palette.Line, RoundedCornerShape(Dims.RadiusCard))
                .padding(20.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            BodyText(title, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)
            BodyText(note, TextSize.BODY, color = Palette.Ink, textAlign = TextAlign.Center)
            StickerButton(no, onNo, Modifier.fillMaxWidth(), kind = ButtonKind.Primary)
            StickerButton(yes, onYes, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
        }
    }
}

/** 알약 모양 표시(시작 단어, 힌트 등). */
@Composable
fun Pill(color: Color, modifier: Modifier = Modifier, content: @Composable () -> Unit) {
    Box(
        modifier
            .clip(RoundedCornerShape(999.dp))
            .background(color)
            .padding(horizontal = 14.dp, vertical = 4.dp),
        contentAlignment = Alignment.Center,
    ) { content() }
}
