package app.wordchain.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import app.wordchain.EngineStatus
import app.wordchain.R
import app.wordchain.game.AiLevel
import app.wordchain.game.GameText
import app.wordchain.game.LevelProgress

// 처음 화면, 안내 화면(곧 만나요·엔진 준비 중·엔진 오류). About은 AboutScreen.kt, 스플래시는 SplashScreen.kt.

/** 가운데 정렬·스크롤되는 화면 틀. 가로 화면에서도 너무 넓어지지 않게 폭을 줄인다. */
@Composable
fun ScreenColumn(
    modifier: Modifier = Modifier,
    verticalArrangement: Arrangement.Vertical = Arrangement.spacedBy(Dims.GapXL),
    content: @Composable () -> Unit,
) {
    Box(modifier.fillMaxSize().background(Palette.White), contentAlignment = Alignment.TopCenter) {
        Column(
            modifier = Modifier
                .widthIn(max = 560.dp)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(Dims.ScreenPadding),
            verticalArrangement = verticalArrangement,
            horizontalAlignment = Alignment.CenterHorizontally,
        ) { content() }
    }
}

@Composable
fun TitleScreen(
    engineStatus: EngineStatus,
    showNearby: Boolean,
    onPlayAi: () -> Unit,
    onNearby: () -> Unit,
    onSettings: () -> Unit,
    onAbout: () -> Unit,
    onRetry: () -> Unit,
    level: LevelProgress? = null,
) {
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.GapXL, Alignment.CenterVertically)) {
        // 떠다니는 풍선 셋(장식)
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Balloon(Palette.Blue, alive = true, width = Dims.TitleBalloon, bobOffsetMs = 0)
            Balloon(Palette.Yellow, alive = true, width = Dims.TitleBalloonBig, bobOffsetMs = 900)
            Balloon(Palette.Orange, alive = true, width = Dims.TitleBalloon, bobOffsetMs = 1800)
        }
        val title = buildAnnotatedString {
            withStyle(SpanStyle(color = Palette.Blue)) { append(GameText.APP_TITLE_LINE1) }
            append("\n")
            withStyle(SpanStyle(color = Palette.Orange)) { append(GameText.APP_TITLE_LINE2) }
        }
        // 두 줄을 이은 문자열도 원주체 범위 검사를 거친다(줄바꿈은 검사에서 빠진다).
        DisplayAnnotatedText(title, TextSize.TITLE)
        AiFace(AiLevel.Easy, Dims.TitleAiFace)
        // 레벨 칩(ADR-0064 §5) — 누를 수 없다. 계산기를 쓸 수 없으면 숨긴다.
        if (level != null) LevelChip(level)
        Spacer(Modifier.height(4.dp))
        StickerButton(GameText.PLAY_AI_BUTTON, onPlayAi, Modifier.fillMaxWidth())
        if (showNearby) {
            StickerButton(GameText.PLAY_NEARBY_BUTTON, onNearby, Modifier.fillMaxWidth(), kind = ButtonKind.Blue)
        }
        when (engineStatus) {
            EngineStatus.Preparing -> BodyText(GameText.LOADING, TextSize.BODY, color = Palette.Slate, textAlign = TextAlign.Center)
            EngineStatus.Failed -> {
                BodyText(GameText.STARTUP_DICTIONARY_FAILED, TextSize.BODY, textAlign = TextAlign.Center)
                BodyText(GameText.STARTUP_STORAGE_HINT, TextSize.SMALL, color = Palette.Slate, textAlign = TextAlign.Center)
                StickerButton(GameText.RETRY_BUTTON, onRetry, Modifier.fillMaxWidth(), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
            }
            EngineStatus.NotBundled, EngineStatus.Ready -> Unit
        }
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Dims.Gap)) {
            StickerButton(GameText.SETTINGS_BUTTON, onSettings, Modifier.weight(1f), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
            StickerButton(GameText.ABOUT_BUTTON, onAbout,Modifier.weight(1f), kind = ButtonKind.Ghost, height = Dims.SecondaryButtonHeight)
        }
    }
}

/** 큰 제목 + 설명 + 돌아가기(곧 만나요 · 엔진 준비 중 · 엔진 오류). */
@Composable
fun MessageScreen(title: String, note: String, onBack: () -> Unit, extraNote: String? = null) {
    ScreenColumn(verticalArrangement = Arrangement.spacedBy(Dims.GapXL, Alignment.CenterVertically)) {
        AiFace(AiLevel.Easy, Dims.MessageAiFace)
        BodyText(title, TextSize.SCREEN_TITLE, bold = true, textAlign = TextAlign.Center)
        BodyText(note, TextSize.BODY, textAlign = TextAlign.Center)
        if (extraNote != null) BodyText(extraNote, TextSize.SMALL, color = Palette.Slate, textAlign = TextAlign.Center)
        StickerButton(GameText.BACK_BUTTON, onBack, Modifier.fillMaxWidth())
    }
}

