package app.wordchain.ui

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.expandVertically
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.shrinkVertically
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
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
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import app.wordchain.AppVersion
import app.wordchain.R
import app.wordchain.billing.AdultGate
import app.wordchain.billing.CoffeeUi
import app.wordchain.game.GameText

// About(ADR-0059): 앱 이름·버전·제작자·문의 메일·라이선스, 맨 아래 커피 후원 버튼(ADR-0060).
// - 주소·메일은 눌리지 않는 글자다(외부 링크·메일 앱 열기 없음 — CLAUDE.md §6). 메일은 고르기·복사도 없다(ADR-0059 §3).
// - 후원은 어른 확인 창을 거쳐야만 결제 흐름에 들어간다. 다른 화면에는 후원 권유가 없다.

/** About 화면의 후원 동작(화면은 billing의 CoffeeSupport에만 기댄다 — MainActivity가 잇는다). */
data class CoffeeActions(
    val onRequest: () -> Unit,
    val onAnswer: (String) -> Unit,
    val onDismiss: () -> Unit,
)

@Composable
fun AboutScreen(coffee: CoffeeUi, coffeeActions: CoffeeActions, onClose: () -> Unit) {
    val context = LocalContext.current
    val ofl = remember {
        context.resources.openRawResource(R.raw.noto_sans_kr_ofl).use { it.readBytes().toString(Charsets.UTF_8) }
    }
    // Bouncy Castle 라이선스는 저작권 고지와 허락 문구를 함께 넣으라고 한다 — bcprov jar의 META-INF/LICENSE.md 그대로.
    val bouncyCastle = remember {
        context.resources.openRawResource(R.raw.bouncy_castle_license).use { it.readBytes().toString(Charsets.UTF_8) }
    }
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.GapL)) {
        BodyText(GameText.ABOUT_TITLE, TextSize.SCREEN_TITLE, bold = true)

        InfoCard {
            BodyText(GameText.APP_NAME, TextSize.LABEL, bold = true)
            InfoLine(GameText.VERSION_LABEL, AppVersion.current)
            InfoLine(GameText.MAKER_LABEL, GameText.MAKER)
            Row(verticalAlignment = Alignment.CenterVertically) {
                BodyText(GameText.CONTACT_LABEL, TextSize.BODY, color = Palette.Slate, modifier = Modifier.widthIn(min = 80.dp))
                // 누를 수 없는 글자. 링크·자동 링크 인식·길게 눌러 고르기·복사 없음(ADR-0059 §3).
                BodyText(GameText.CONTACT_EMAIL, TextSize.BODY)
            }
        }

        Box(Modifier.padding(top = Dims.Gap)) {
            StickerButton(GameText.COFFEE_BUTTON, coffeeActions.onRequest, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
        }

        BodyText(GameText.LICENSES_HEADER, TextSize.BODY, bold = true, modifier = Modifier.fillMaxWidth())
        // 항목마다 접힘이 기본이고 따로 열고 닫는다. 상태는 저장하지 않는다(remember만).
        LicenseCard(GameText.DICTIONARY_CREDITS.first()) { LicenseLines(GameText.DICTIONARY_CREDITS.drop(1)) }
        LicenseCard(GameText.FONT_CREDITS.first()) { LicenseLines(GameText.FONT_CREDITS.drop(1)) }
        LicenseCard(GameText.OPEN_SOURCE_HEADER) {
            for ((name, license) in GameText.OPEN_SOURCE_LIBRARIES) {
                Column(Modifier.padding(top = 4.dp)) {
                    BodyText(name, TextSize.SMALL)
                    BodyText(license, TextSize.SMALL, color = Palette.Slate)
                }
            }
        }
        LicenseCard(GameText.FONT_LICENSE_HEADER) { BodyText(ofl, TextSize.SMALL, modifier = Modifier.fillMaxWidth()) }
        LicenseCard(GameText.BOUNCY_CASTLE_LICENSE_HEADER) { BodyText(bouncyCastle, TextSize.SMALL, modifier = Modifier.fillMaxWidth()) }

        StickerButton(GameText.CLOSE_BUTTON, onClose, Modifier.fillMaxWidth())
    }

    CoffeeDialog(coffee, coffeeActions)
}

@Composable
private fun InfoLine(label: String, value: String) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        BodyText(label, TextSize.BODY, color = Palette.Slate, modifier = Modifier.widthIn(min = 80.dp))
        BodyText(value, TextSize.BODY)
    }
}

@Composable
private fun InfoCard(content: @Composable () -> Unit) {
    Column(
        Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(Dims.RadiusButton))
            .background(Palette.MintTint)
            .border(Dims.Outline, Palette.Line, RoundedCornerShape(Dims.RadiusButton))
            .padding(12.dp),
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) { content() }
}

@Composable
private fun LicenseLines(lines: List<String>) {
    for (line in lines) BodyText(line, TextSize.SMALL)
}

/** 접었다 펴는 라이선스 카드: 제목 줄(48dp 이상, 버튼 역할·펼침 상태 설명)만 보이고 누르면 본문이 보인다. */
@Composable
private fun LicenseCard(title: String, body: @Composable () -> Unit) {
    var expanded by remember { mutableStateOf(LicenseFold.DEFAULT_EXPANDED) }
    val reduced = LocalReducedMotion.current
    val shape = RoundedCornerShape(Dims.RadiusButton)
    val state = if (expanded) GameText.LICENSE_EXPANDED else GameText.LICENSE_COLLAPSED
    Column(
        Modifier
            .fillMaxWidth()
            .clip(shape)
            .background(Palette.MintTint)
            .border(Dims.Outline, Palette.Line, shape),
    ) {
        Row(
            Modifier
                .fillMaxWidth()
                .heightIn(min = 48.dp)
                .semantics(mergeDescendants = true) { stateDescription = state }
                .clickable(role = Role.Button) { expanded = LicenseFold.toggle(expanded) }
                .padding(horizontal = 12.dp, vertical = 8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            BodyText(title, TextSize.BODY, bold = true, modifier = Modifier.weight(1f))
            BodyText(if (expanded) "▲" else "▼", TextSize.SMALL, color = Palette.Slate)
        }
        AnimatedVisibility(
            visible = expanded,
            enter = if (reduced) EnterTransition.None else expandVertically(tween(180)) + fadeIn(tween(180)),
            exit = if (reduced) ExitTransition.None else shrinkVertically(tween(180)) + fadeOut(tween(180)),
        ) {
            Column(Modifier.fillMaxWidth().padding(start = 12.dp, end = 12.dp, bottom = 12.dp), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                body()
            }
        }
    }
}

/** 라이선스 카드 접힘 규칙(화면 밖 상태 없음, 저장하지 않는다). */
object LicenseFold {
    const val DEFAULT_EXPANDED = false
    fun toggle(expanded: Boolean): Boolean = !expanded
}

/** 후원 창: 어른 확인 → (Play 결제 창) → 고마워요 / 기다려요 / 지금은 안 돼요. */
@Composable
private fun CoffeeDialog(state: CoffeeUi, actions: CoffeeActions) {
    if (state == CoffeeUi.Idle) return
    Dialog(
        onDismissRequest = actions.onDismiss,
        properties = DialogProperties(usePlatformDefaultWidth = false, dismissOnClickOutside = false),
    ) {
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
            when (state) {
                is CoffeeUi.AdultCheck -> AdultCheckContent(state, actions)
                CoffeeUi.Working -> BodyText(GameText.COFFEE_WORKING, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)
                CoffeeUi.Pending -> Message(GameText.COFFEE_PENDING, GameText.COFFEE_PENDING_NOTE, actions.onDismiss)
                CoffeeUi.Thanks -> Message(GameText.COFFEE_THANKS, GameText.COFFEE_THANKS_NOTE, actions.onDismiss)
                CoffeeUi.Unavailable -> Message(GameText.COFFEE_UNAVAILABLE, GameText.COFFEE_UNAVAILABLE_NOTE, actions.onDismiss)
                CoffeeUi.Idle -> Unit
            }
        }
    }
}

@Composable
private fun Message(title: String, note: String, onClose: () -> Unit) {
    BodyText(title, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)
    BodyText(note, TextSize.BODY, textAlign = TextAlign.Center)
    StickerButton(GameText.CLOSE_BUTTON, onClose, Modifier.fillMaxWidth())
}

@Composable
private fun AdultCheckContent(state: CoffeeUi.AdultCheck, actions: CoffeeActions) {
    // 문제가 바뀌면 입력을 비운다.
    var draft by rememberSaveable(state.question) { mutableStateOf("") }
    LaunchedEffect(state.question) { draft = "" }
    val submit = { if (draft.isNotEmpty()) actions.onAnswer(draft) }
    val shape = RoundedCornerShape(Dims.RadiusButton)

    BodyText(GameText.ADULT_CHECK_TITLE, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)
    BodyText(GameText.ADULT_CHECK_NOTE, TextSize.BODY, textAlign = TextAlign.Center)
    BodyText(state.question.text, TextSize.RESULT_TITLE, bold = true, textAlign = TextAlign.Center)
    if (state.wrongBefore) BodyText(GameText.ADULT_CHECK_WRONG, TextSize.SMALL, color = Palette.Slate, textAlign = TextAlign.Center)
    BasicTextField(
        value = draft,
        onValueChange = { v -> if (v.length <= AdultGate.MAX_ANSWER_LENGTH && v.all { it in '0'..'9' }) draft = v },
        singleLine = true,
        textStyle = TextStyle(
            fontFamily = AppFonts.Noto,
            fontWeight = FontWeight.Bold,
            fontSize = TextSize.INPUT.sp,
            color = Palette.Ink,
            textAlign = TextAlign.Center,
        ),
        cursorBrush = SolidColor(Palette.Blue),
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword, imeAction = ImeAction.Done, autoCorrectEnabled = false),
        keyboardActions = KeyboardActions(onDone = { submit() }),
        modifier = Modifier
            .fillMaxWidth()
            .heightIn(min = Dims.InputHeight)
            .clip(shape)
            .background(Palette.White)
            .border(Dims.Outline, Palette.Line, shape)
            .padding(horizontal = 12.dp, vertical = 10.dp),
        decorationBox = { inner ->
            Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
                if (draft.isEmpty()) BodyText(GameText.ADULT_CHECK_PLACEHOLDER, TextSize.INPUT, color = Palette.Slate)
                inner()
            }
        },
    )
    StickerButton(GameText.ADULT_CHECK_OK, submit, Modifier.fillMaxWidth(), enabled = draft.isNotEmpty())
    StickerButton(GameText.CANCEL_BUTTON, actions.onDismiss, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
}
