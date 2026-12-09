package app.wordchain.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.wordchain.game.GameText
import app.wordchain.game.MatchRules
import app.wordchain.game.OptionalCategory

// 설정 화면(ADR-0056). 모든 대결의 start_match에 쓴다.
// - 규칙: 두음법칙 역방향, 단어 종류 4개. 바꿀 수 없는 규칙(30초, 첫 단어 한방단어 금지 — ADR-0057)은 안내만.
//   두음법칙 정방향은 늘 켜져 있어 항목이 없다.
// - 어른과 함께 정해요 끝의 "처음으로 되돌리기": 이름과 레벨 진행(xp_total)을 지운다 — 확인 창 뒤(ADR-0062·0064).
// - 어른과 함께 정해요: 금지어(이 화면에서만 보인다 — 대결·결과 화면 비표시, ADR-0014), 더 막을 카테고리 4종
//   (금속만 기본 켜짐 — ADR-0058),
//   기본 안전 프리셋 5종(잠김, 늘 켜짐 — CLAUDE.md §6).

@Composable
fun SettingsScreen(
    rules: MatchRules,
    onChange: ((MatchRules) -> MatchRules) -> Unit,
    onBack: () -> Unit,
    onResetProfile: () -> Unit = {},
) {
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.Gap)) {
        BodyText(GameText.SETTINGS_TITLE, TextSize.SCREEN_TITLE, bold = true)

        SectionHeader(GameText.SETTINGS_RULES_HEADER)
        ToggleRow(GameText.RULE_DUEUM_REVERSE, GameText.RULE_DUEUM_REVERSE_NOTE, rules.dueumReverse, { v ->
            onChange { it.copy(dueumReverse = v) }
        })
        ToggleRow(GameText.KIND_DIALECT, GameText.KIND_DIALECT_NOTE, rules.allowDialect, { v ->
            onChange { it.copy(allowDialect = v) }
        })
        ToggleRow(GameText.KIND_NORTH_KOREAN, GameText.KIND_NORTH_KOREAN_NOTE, rules.allowNorthKorean, { v ->
            onChange { it.copy(allowNorthKorean = v) }
        })
        ToggleRow(GameText.KIND_ARCHAIC, GameText.KIND_ARCHAIC_NOTE, rules.allowArchaic, { v ->
            onChange { it.copy(allowArchaic = v) }
        })
        ToggleRow(GameText.KIND_OPENDICT_ONLY, GameText.KIND_OPENDICT_ONLY_NOTE, rules.allowOpendictOnly, { v ->
            onChange { it.copy(allowOpendictOnly = v) }
        })
        FixedRules()

        Box(Modifier.padding(top = Dims.Gap)) { SectionHeader(GameText.SETTINGS_ADULT_HEADER) }
        BannedWordsCard(rules, onChange)

        BodyText(GameText.CATEGORIES_LABEL, TextSize.BODY, bold = true, modifier = Modifier.fillMaxWidth())
        for (category in OptionalCategory.entries) {
            ToggleRow(GameText.categoryName(category), GameText.categoryNote(category), category in rules.extraBannedCategories, { v ->
                onChange { it.withCategory(category, v) }
            })
        }

        SafetyPresetCard()

        // 처음으로 되돌리기(ADR-0062·0064): 이름을 새로, 누적 경험치 0(레벨 1). 확인 창 한 번 — 계속하는 쪽("그만두기")이 주 버튼.
        var confirmReset by rememberSaveable { mutableStateOf(false) }
        BodyText(GameText.SETTINGS_RESET_NOTE, TextSize.SMALL, color = Palette.Slate, modifier = Modifier.fillMaxWidth())
        StickerButton(GameText.SETTINGS_RESET_BUTTON, { confirmReset = true }, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
        if (confirmReset) {
            ConfirmDialog(
                GameText.RESET_CONFIRM_TITLE,
                GameText.RESET_CONFIRM_NOTE,
                GameText.RESET_CONFIRM_YES,
                GameText.RESET_CONFIRM_NO,
                onYes = {
                    confirmReset = false
                    onResetProfile()
                },
                onNo = { confirmReset = false },
            )
        }

        Box(Modifier.padding(top = Dims.Gap)) {
            StickerButton(GameText.BACK_BUTTON, onBack, Modifier.fillMaxWidth())
        }
    }
}

/** 기본 안전 프리셋 5종: 잠긴 채 "늘 켜짐"으로만 보인다(누르는 것 없음 — 끌 수 없다). */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SafetyPresetCard() {
    val shape = RoundedCornerShape(Dims.RadiusButton)
    Column(
        Modifier
            .fillMaxWidth()
            .clip(shape)
            .background(Palette.MintTint)
            .padding(horizontal = 14.dp, vertical = 10.dp),
        verticalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            BodyText(GameText.ALWAYS_BLOCKED_LABEL, TextSize.BODY, bold = true, modifier = Modifier.weight(1f))
            BodyText(GameText.ALWAYS_ON, TextSize.SMALL, bold = true, color = Palette.Mint)
        }
        FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            for (name in GameText.SAFETY_PRESET_NAMES) {
                BodyText(
                    name,
                    TextSize.SMALL,
                    modifier = Modifier
                        .clip(RoundedCornerShape(999.dp))
                        .background(Palette.White)
                        .padding(horizontal = 10.dp, vertical = 4.dp),
                )
            }
        }
    }
}

/** 바꿀 수 없는 규칙 두 줄(누르는 것 없음). */
@Composable
private fun FixedRules() {
    Column(
        Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(Dims.RadiusButton))
            .background(Palette.MintTint)
            .padding(horizontal = 14.dp, vertical = 10.dp),
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        BodyText("· " + GameText.FIXED_RULE_TIME, TextSize.BODY)
        BodyText("· " + GameText.FIXED_RULE_DEAD_END, TextSize.BODY)
    }
}

/** 금지어: 입력해서 넣기, 항목마다 지우기. 이 목록은 이 화면에서만 보인다. */
@Composable
private fun BannedWordsCard(rules: MatchRules, onChange: ((MatchRules) -> MatchRules) -> Unit) {
    var draft by rememberSaveable { mutableStateOf("") }
    val add = {
        val word = draft
        onChange { it.withBannedWord(word) }
        draft = ""
    }
    val shape = RoundedCornerShape(Dims.RadiusButton)
    Column(
        Modifier
            .fillMaxWidth()
            .clip(shape)
            .border(Dims.Outline, Palette.Line, shape)
            .padding(12.dp),
        verticalArrangement = Arrangement.spacedBy(Dims.Gap),
    ) {
        BodyText(GameText.BANNED_WORDS_LABEL, TextSize.BODY, bold = true)
        BodyText(GameText.BANNED_WORDS_NOTE, TextSize.SMALL, color = Palette.Slate)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Dims.Gap), verticalAlignment = Alignment.CenterVertically) {
            BasicTextField(
                value = draft,
                onValueChange = { if (it.length <= MatchRules.MAX_BANNED_WORD_LENGTH) draft = it },
                singleLine = true,
                textStyle = TextStyle(fontFamily = AppFonts.Noto, fontWeight = FontWeight.Normal, fontSize = TextSize.BODY.sp, color = Palette.Ink),
                cursorBrush = SolidColor(Palette.Blue),
                keyboardOptions = KeyboardOptions(
                    capitalization = KeyboardCapitalization.None,
                    autoCorrectEnabled = false,
                    imeAction = ImeAction.Done,
                ),
                keyboardActions = KeyboardActions(onDone = { add() }),
                modifier = Modifier
                    .weight(1f)
                    .heightIn(min = Dims.Touch)
                    .clip(shape)
                    .background(Palette.White)
                    .border(Dims.Outline, Palette.Line, shape)
                    .padding(horizontal = 12.dp, vertical = 6.dp),
                decorationBox = { inner ->
                    Box(contentAlignment = Alignment.CenterStart) {
                        if (draft.isEmpty()) BodyText(GameText.BANNED_WORD_PLACEHOLDER, TextSize.BODY, color = Palette.Slate)
                        inner()
                    }
                },
            )
            StickerButton(
                GameText.BANNED_WORD_ADD,
                add,
                Modifier.width(88.dp),
                kind = ButtonKind.Blue,
                height = Dims.SecondaryButtonHeight,
                enabled = MatchRules.cleanBannedWord(draft) != null,
            )
        }
        if (rules.bannedWords.isEmpty()) {
            BodyText(GameText.BANNED_WORDS_EMPTY, TextSize.SMALL, color = Palette.Slate)
        }
        for (word in rules.bannedWords) {
            Row(
                Modifier
                    .fillMaxWidth()
                    .clip(shape)
                    .background(Palette.YellowTint)
                    .padding(start = 12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                BodyText(word, TextSize.BODY, modifier = Modifier.weight(1f), maxLines = 1)
                BodyText(
                    GameText.BANNED_WORD_REMOVE,
                    TextSize.SMALL,
                    bold = true,
                    color = Palette.Ink,
                    modifier = Modifier
                        .heightIn(min = Dims.Touch)
                        .clickable(role = Role.Button) { onChange { it.withoutBannedWord(word) } }
                        .padding(horizontal = 14.dp, vertical = 13.dp),
                )
            }
        }
    }
}
