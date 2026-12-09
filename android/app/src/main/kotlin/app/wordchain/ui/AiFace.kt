package app.wordchain.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.wordchain.game.AiLevel
import app.wordchain.game.GameText
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

// AI 얼굴(연보라 로봇). 난이도가 오를수록 "똑똑해 보인다": 쉬움 = 작은 안테나 공, 보통 = 큰 공 + 눈썹,
// 어려움 = 별 안테나 + 동그란 안경, 전문가 = 어려움에 작은 모자 하나(ADR-0063 §7). 시안 SVG(viewBox 60×60)를 옮겼다.
// 화난 얼굴·무서운 표정·무기·불 없음.

@Composable
fun AiFace(level: AiLevel, size: Dp, modifier: Modifier = Modifier) {
    Canvas(
        modifier = modifier
            .size(size)
            .semantics { contentDescription = "${GameText.AI_NAME} ${GameText.levelName(level)}" },
    ) {
        val u = this.size.width / 60f
        drawAiFace(level, u)
    }
}

private fun DrawScope.drawAiFace(level: AiLevel, u: Float) {
    val ink = Palette.Ink
    val stroke = Stroke(width = 2.5f * u, cap = StrokeCap.Round)
    // 안테나
    when (level) {
        AiLevel.Easy -> {
            drawLine(ink, Offset(30f * u, 14f * u), Offset(30f * u, 9f * u), 2.5f * u, StrokeCap.Round)
            drawCircle(Palette.Yellow, 3.5f * u, Offset(30f * u, 6f * u))
        }
        AiLevel.Normal -> {
            drawLine(ink, Offset(30f * u, 14f * u), Offset(30f * u, 9f * u), 2.5f * u, StrokeCap.Round)
            drawCircle(Palette.Yellow, 4.5f * u, Offset(30f * u, 6f * u))
        }
        AiLevel.Hard -> {
            drawLine(ink, Offset(30f * u, 14f * u), Offset(30f * u, 8f * u), 2.5f * u, StrokeCap.Round)
            drawPath(starPath(Offset(30f * u, 5.5f * u), 5f * u, 2.2f * u), Palette.Yellow)
        }
        AiLevel.Expert -> {
            drawLine(ink, Offset(30f * u, 12f * u), Offset(30f * u, 7f * u), 2.5f * u, StrokeCap.Round)
            drawPath(starPath(Offset(30f * u, 4.5f * u), 4.5f * u, 2f * u), Palette.Yellow)
        }
    }
    // 귀와 머리
    drawCircle(Palette.AiEar, 4f * u, Offset(6f * u, 34f * u))
    drawCircle(Palette.AiEar, 4f * u, Offset(54f * u, 34f * u))
    drawRoundRect(Palette.AiFace, Offset(8f * u, 14f * u), Size(44f * u, 40f * u), CornerRadius(17f * u))
    if (level == AiLevel.Expert) {
        // 작은 모자(둥근 띠 + 챙) — 꾸밈 하나.
        drawRoundRect(Palette.Blue, Offset(19f * u, 10f * u), Size(22f * u, 8f * u), CornerRadius(4f * u))
        drawRoundRect(Palette.BlueShadow, Offset(15f * u, 16f * u), Size(30f * u, 3f * u), CornerRadius(1.5f * u))
    }
    // 눈
    when (level) {
        AiLevel.Hard, AiLevel.Expert -> {
            drawCircle(Palette.White, 8f * u, Offset(22f * u, 33f * u))
            drawCircle(Palette.White, 8f * u, Offset(38f * u, 33f * u))
            drawCircle(ink, 8f * u, Offset(22f * u, 33f * u), style = stroke)
            drawCircle(ink, 8f * u, Offset(38f * u, 33f * u), style = stroke)
            drawLine(ink, Offset(14f * u, 32f * u), Offset(9f * u, 30f * u), 2.5f * u, StrokeCap.Round)
            drawLine(ink, Offset(46f * u, 32f * u), Offset(51f * u, 30f * u), 2.5f * u, StrokeCap.Round)
            drawCircle(ink, 2.6f * u, Offset(22f * u, 33f * u))
            drawCircle(ink, 2.6f * u, Offset(38f * u, 33f * u))
        }
        else -> {
            if (level == AiLevel.Normal) {
                val brows = Path().apply {
                    moveTo(17f * u, 25f * u)
                    quadraticTo(22f * u, 22f * u, 27f * u, 25f * u)
                    moveTo(33f * u, 25f * u)
                    quadraticTo(38f * u, 22f * u, 43f * u, 25f * u)
                }
                drawPath(brows, ink, style = stroke)
            }
            drawCircle(ink, 3f * u, Offset(22f * u, 33f * u))
            drawCircle(ink, 3f * u, Offset(38f * u, 33f * u))
        }
    }
    // 웃는 입과 볼
    val mouth = Path().apply {
        moveTo(24f * u, 43f * u)
        quadraticTo(30f * u, 49f * u, 36f * u, 43f * u)
    }
    drawPath(mouth, ink, style = stroke)
    drawOval(Palette.Cheek, Offset(11.5f * u, 39.8f * u), Size(7f * u, 4.4f * u))
    drawOval(Palette.Cheek, Offset(41.5f * u, 39.8f * u), Size(7f * u, 4.4f * u))
}

private fun starPath(center: Offset, outer: Float, inner: Float): Path = Path().apply {
    for (i in 0 until 10) {
        val r = if (i % 2 == 0) outer else inner
        val a = -PI / 2 + i * PI / 5
        val x = center.x + (r * cos(a)).toFloat()
        val y = center.y + (r * sin(a)).toFloat()
        if (i == 0) moveTo(x, y) else lineTo(x, y)
    }
    close()
}
