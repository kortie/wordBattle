package app.wordchain.ui

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.scale
import androidx.compose.ui.graphics.drawscope.drawIntoCanvas
import androidx.compose.ui.graphics.nativeCanvas
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.wordchain.R
import app.wordchain.game.GameText

// 스플래시(ADR-0059): 흰 바탕 가운데 앱 아이콘 + 앱 이름, 아래 "JuanStudio". 약 2초 뒤 제목 화면(AppViewModel이 넘긴다).
// API 31 이상은 시스템 스플래시(values-v31 테마, 같은 아이콘)가 먼저 잠깐 보이고 이 화면으로 이어진다.
// 움직임은 아이콘이 살짝 커지며 나타나는 것뿐. reduced motion이면 움직임 없이 그대로 보인다.

@Composable
fun SplashScreen() {
    val reduced = LocalReducedMotion.current
    val appear = remember { Animatable(if (reduced) 1f else 0f) }
    LaunchedEffect(reduced) {
        if (!reduced) appear.animateTo(1f, tween(durationMillis = 600, easing = FastOutSlowInEasing))
    }
    Box(Modifier.fillMaxSize().background(Palette.White), contentAlignment = Alignment.Center) {
        Column(
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            DrawableIcon(
                R.drawable.splash_logo,
                SplashIconSize,
                Modifier
                    .alpha(appear.value)
                    .scale(0.85f + 0.15f * appear.value),
            )
            // 벡터 가장자리의 빈 칸(적응형 아이콘 안전 여백)이 있어 이름을 조금 당긴다.
            BodyText(
                GameText.APP_NAME,
                TextSize.SCREEN_TITLE,
                bold = true,
                textAlign = TextAlign.Center,
                modifier = Modifier.offset(y = (-28).dp),
            )
        }
        BodyText(
            GameText.SPLASH_MAKER,
            TextSize.BODY,
            bold = true,
            color = Palette.Slate,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .align(Alignment.BottomCenter)
                .padding(bottom = 40.dp),
        )
    }
}

/** 시스템 스플래시의 아이콘 칸(아이콘 배경 없음일 때 240dp)과 같게 — 이어질 때 크기가 튀지 않게. */
private val SplashIconSize = 240.dp

/** 어떤 drawable(벡터·layer-list·비트맵 등)이든 그대로 그린다. */
@Composable
private fun DrawableIcon(resId: Int, size: Dp, modifier: Modifier = Modifier) {
    val context = LocalContext.current
    val drawable = remember(resId) { context.getDrawable(resId) }
    Canvas(modifier.size(size)) {
        val d = drawable ?: return@Canvas
        d.setBounds(0, 0, this.size.width.toInt(), this.size.height.toInt())
        drawIntoCanvas { d.draw(it.nativeCanvas) }
    }
}
