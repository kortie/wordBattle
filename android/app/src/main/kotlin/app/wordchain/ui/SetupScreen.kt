package app.wordchain.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.wordchain.game.AiLevel
import app.wordchain.game.AiMatchSettings
import app.wordchain.game.GameText
import app.wordchain.game.PlayerName

// AI 대결 설정: 난이도, 내 이름(눌러서 고치기), 대결 시작(ADR-0056).
// 규칙·금지 설정은 "설정" 화면에서 정한다. 한방단어 스위치·종목 고르기 없음(ADR-0049·0045).

@Composable
fun SetupScreen(
    settings: AiMatchSettings,
    notice: String?,
    onLevel: (AiLevel) -> Unit,
    onRename: (String) -> Unit,
    onStart: () -> Unit,
    onBack: () -> Unit,
) {
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.GapL)) {
        BodyText(GameText.PLAY_AI_BUTTON, TextSize.SCREEN_TITLE, bold = true)

        SectionHeader(GameText.SETUP_LEVEL_HEADER)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Dims.Gap)) {
            for (level in AiLevel.entries) {
                LevelCard(level, selected = settings.level == level, Modifier.weight(1f)) { onLevel(level) }
            }
        }

        SectionHeader(GameText.SETUP_NAME_HEADER)
        NameEditor(settings.name, onRename)

        if (notice != null) {
            BodyText(
                notice,
                TextSize.NOTICE,
                textAlign = TextAlign.Center,
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(Dims.RadiusButton))
                    .background(Palette.YellowTint)
                    .padding(12.dp),
            )
        }
        StickerButton(GameText.START_BATTLE_BUTTON, onStart, Modifier.fillMaxWidth())
        StickerButton(
            GameText.BACK_BUTTON,
            onBack,
            Modifier.fillMaxWidth(),
            kind = ButtonKind.Ghost,
            height = Dims.SecondaryButtonHeight,
        )
    }
}

@Composable
fun SectionHeader(text: String) {
    BodyText(text, TextSize.LABEL, bold = true, color = Palette.Slate, modifier = Modifier.fillMaxWidth())
}

/** 난이도 카드: AI 얼굴 + 이름. 고른 것은 굵은 민트 테두리와 "골랐어요" 글로(색만으로 알리지 않는다). */
@Composable
private fun LevelCard(level: AiLevel, selected: Boolean, modifier: Modifier, onClick: () -> Unit) {
    val shape = RoundedCornerShape(Dims.RadiusButton)
    Column(
        modifier = modifier
            .clip(shape)
            .background(if (selected) Palette.MintTint else Palette.White)
            .border(if (selected) 3.dp else Dims.Outline, if (selected) Palette.Mint else Palette.Line, shape)
            .selectable(selected = selected, role = Role.RadioButton, onClick = onClick)
            .padding(vertical = 8.dp, horizontal = 4.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        AiFace(level, Dims.LevelAiFace)
        BodyText(GameText.levelName(level), TextSize.BODY, bold = true)
        BodyText(if (selected) GameText.SELECTED else " ", TextSize.SMALL, color = Palette.Mint, bold = true)
    }
}

/**
 * 내 이름. 누르면 입력창이 되고, "확인"·자판의 완료로 마친다.
 * 한글·영문·숫자 8자까지(입력 중에는 조합 중인 낱자도 받는다). 비우거나 규칙에 안 맞으면 이전 이름 그대로.
 */
@Composable
private fun NameEditor(name: PlayerName, onRename: (String) -> Unit) {
    var editing by rememberSaveable { mutableStateOf(false) }
    // 커서는 글 끝에 둔다(지우고 다시 쓰기 쉽게).
    var draft by rememberSaveable(stateSaver = TextFieldValue.Saver) { mutableStateOf(TextFieldValue("")) }
    val shape = RoundedCornerShape(Dims.RadiusButton)
    if (!editing) {
        Row(
            Modifier
                .fillMaxWidth()
                .heightIn(min = Dims.Touch + 4.dp)
                .clip(shape)
                .background(Palette.BlueTint)
                .clickable(role = Role.Button) {
                    draft = TextFieldValue(name.display, selection = TextRange(name.display.length))
                    editing = true
                }
                .padding(horizontal = 14.dp, vertical = 6.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            BodyText(name.display, TextSize.WORD, bold = true, color = Palette.Blue, modifier = Modifier.weight(1f), maxLines = 1)
            BodyText(GameText.NAME_EDIT_HINT, TextSize.SMALL, color = Palette.Slate)
        }
        return
    }
    val focus = remember { FocusRequester() }
    LaunchedEffect(Unit) { focus.requestFocus() }
    val finish = {
        onRename(draft.text)
        editing = false
    }
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Dims.Gap), verticalAlignment = Alignment.CenterVertically) {
            BasicTextField(
                value = draft,
                onValueChange = { if (PlayerName.acceptsWhileTyping(it.text)) draft = it },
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
                    imeAction = ImeAction.Done,
                ),
                keyboardActions = KeyboardActions(onDone = { finish() }),
                modifier = Modifier
                    .weight(1f)
                    .heightIn(min = Dims.InputHeight)
                    .focusRequester(focus)
                    .clip(shape)
                    .background(Palette.White)
                    .border(Dims.Outline, Palette.Blue, shape)
                    .padding(horizontal = 14.dp, vertical = 6.dp),
                decorationBox = { inner -> Box(contentAlignment = Alignment.CenterStart) { inner() } },
            )
            StickerButton(GameText.NAME_EDIT_DONE, finish, Modifier.width(88.dp), kind = ButtonKind.Blue)
        }
        BodyText(GameText.NAME_EDIT_RULE, TextSize.SMALL, color = Palette.Slate)
    }
}
