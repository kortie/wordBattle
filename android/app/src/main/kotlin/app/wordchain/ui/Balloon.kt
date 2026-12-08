package app.wordchain.ui

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.StartOffset
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.rotate
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.wordchain.game.GameText
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

// 풍선 그리기(코드로 — ADR-0042 §2). 시안의 SVG(viewBox 40×60)를 그대로 옮겼다.
// - 살랑살랑 떠다님(3초, 위아래 몇 dp) / 터짐 900ms: 부풀기 → 사라짐 → 파스텔 색종이 + "뿅".
// - 불·연기·파편·번쩍임·흔들림 없음(ADR-0044 §4). 터진 자리는 점선 윤곽(유령)으로 남는다 — ×·우는 얼굴 없음.
// - 기기에서 움직임을 줄였으면(애니메이션 배율 0) 떠다님·터짐 없이 바로 유령 윤곽.

/** 기기의 "애니메이션 줄이기"(애니메이션 배율 0). MainActivity가 넣는다. */
val LocalReducedMotion = staticCompositionLocalOf { false }

/**
 * 풍선 얼굴을 그릴지. 시안(v3)과 오케스트레이터 지시는 "작은 얼굴"이지만 ADR-0044 §4의 1과
 * architecture.md §12.5는 "얼굴 없음"이다 — 충돌을 보고했다. 이 상수 하나로 끈다.
 */
const val BALLOON_FACES = true

private const val VIEW_W = 40f
private const val VIEW_H = 60f
private const val POP_MS = 900

/**
 * 풍선 하나.
 * @param alive 남아 있는가. 참 → 거짓으로 바뀌면 터지는 연출을 한 번 한다(회전 뒤 처음 그릴 때는 연출 없이 유령).
 * @param bobOffsetMs 떠다님의 시작 위치(풍선마다 달라 보이게).
 */
@Composable
fun Balloon(
    color: Color,
    alive: Boolean,
    modifier: Modifier = Modifier,
    width: Dp = 34.dp,
    bobOffsetMs: Int = 0,
    bob: Boolean = true,
) {
    val reduced = LocalReducedMotion.current
    val pop = remember { Animatable(if (alive) 0f else 1f) }
    LaunchedEffect(alive) {
        if (alive) {
            pop.snapTo(0f)
        } else if (pop.value < 1f) {
            if (reduced) pop.snapTo(1f) else pop.animateTo(1f, tween(POP_MS, easing = LinearEasing))
        }
    }

    val doBob = bob && !reduced && alive
    val transition = rememberInfiniteTransition(label = "bob")
    val bobT by transition.animateFloat(
        initialValue = 0f,
        targetValue = 1f,
        animationSpec = infiniteRepeatable(
            animation = tween(3000, easing = FastOutSlowInEasing),
            repeatMode = RepeatMode.Reverse,
            initialStartOffset = StartOffset(bobOffsetMs),
        ),
        label = "bobT",
    )

    val measurer = rememberTextMeasurer()
    val popStyle = TextStyle(fontFamily = AppFonts.NotoBold, fontWeight = FontWeight.Bold, fontSize = TextSize.POP.sp, color = Palette.Ink)
    val height = width * (VIEW_H / VIEW_W)

    Canvas(
        modifier = modifier
            .size(width, height)
            .semantics { contentDescription = if (alive) "풍선" else "터진 풍선" },
    ) {
        val unit = size.width / VIEW_W
        val p = pop.value
        val tMs = p * POP_MS
        val bobY = if (doBob) (2f - 5f * bobT) * unit else 0f
        val bobRot = if (doBob) (-2f + 4f * bobT) else 0f

        if (p >= 1f || (!alive && reduced)) {
            drawGhost(unit)
            return@Canvas
        }
        if (p > 0f) {
            // 터지는 중: 몸통이 320ms 동안 부풀었다(45%까지) 사라진다.
            val bodyScale = when {
                tMs < 144f -> 1f + 0.25f * (tMs / 144f)
                tMs < 320f -> 1.25f * (1f - (tMs - 144f) / 176f)
                else -> 0f
            }
            val stringAlpha = (1f - tMs / 200f).coerceIn(0f, 1f)
            if (tMs > 320f) drawGhost(unit, alpha = ((tMs - 320f) / 300f).coerceIn(0f, 1f))
            if (stringAlpha > 0f) drawString(unit, color, stringAlpha)
            if (bodyScale > 0f) {
                scale(bodyScale, Offset(20f * unit, 19f * unit)) { drawBody(unit, color) }
            }
            // 색종이: 160ms부터 700ms 동안 둥글게 흩어진다.
            val q = ((tMs - 160f) / 700f).coerceIn(0f, 1f)
            if (tMs >= 160f && q < 1f) {
                for (n in 0 until 12) {
                    val a = n / 12f * 2f * PI.toFloat()
                    val r = 28.dp.toPx() * q
                    val c = Offset(20f * unit + cos(a) * r, 19f * unit + sin(a) * r - 6.dp.toPx() * q)
                    drawCircle(Palette.Confetti[n % Palette.Confetti.size], radius = 3.dp.toPx(), center = c, alpha = 1f - q)
                }
            }
            // "뿅": 0→225ms 나타남, 720ms까지 머무름, 900ms에 사라짐.
            val sayAlpha = when {
                tMs < 225f -> tMs / 225f
                tMs < 720f -> 1f
                else -> (1f - (tMs - 720f) / 180f).coerceIn(0f, 1f)
            }
            if (sayAlpha > 0f) {
                val layout = measurer.measure(GameText.POP_SOUND, popStyle)
                drawText(
                    layout,
                    topLeft = Offset(
                        (size.width - layout.size.width) / 2f,
                        -layout.size.height - 4.dp.toPx() - 8.dp.toPx() * (tMs / POP_MS),
                    ),
                    alpha = sayAlpha,
                )
            }
            return@Canvas
        }
        translate(top = bobY) {
            rotate(bobRot, Offset(20f * unit, 30f * unit)) {
                drawString(unit, color, 1f)
                drawBody(unit, color)
            }
        }
    }
}

private fun stringPath(unit: Float): Path = Path().apply {
    moveTo(20f * unit, 40f * unit)
    cubicTo(20f * unit, 46f * unit, 12f * unit, 46f * unit, 14f * unit, 50f * unit)
    cubicTo(16f * unit, 54f * unit, 24f * unit, 52f * unit, 20f * unit, 58f * unit)
}

private fun DrawScope.drawString(unit: Float, color: Color, alpha: Float) {
    drawPath(stringPath(unit), color, alpha = alpha, style = Stroke(width = 2f * unit, cap = StrokeCap.Round))
}

private fun DrawScope.drawBody(unit: Float, color: Color) {
    drawOval(color, topLeft = Offset(4f * unit, 1f * unit), size = Size(32f * unit, 36f * unit))
    val knot = Path().apply {
        moveTo(16.5f * unit, 38f * unit)
        lineTo(23.5f * unit, 38f * unit)
        lineTo(20f * unit, 42f * unit)
        close()
    }
    drawPath(knot, color)
    if (!BALLOON_FACES) return
    val dark = color == Palette.Neutral || color == Palette.Yellow
    val eye = if (dark) Palette.Ink else Palette.White
    drawCircle(eye, 2.4f * unit, Offset(14f * unit, 19f * unit))
    drawCircle(eye, 2.4f * unit, Offset(26f * unit, 19f * unit))
    val smile = Path().apply {
        moveTo(15.5f * unit, 25f * unit)
        quadraticTo(20f * unit, 30f * unit, 24.5f * unit, 25f * unit)
    }
    drawPath(smile, eye, style = Stroke(width = 2f * unit, cap = StrokeCap.Round))
    drawOval(Palette.Cheek, Offset(7f * unit, 22f * unit), Size(6f * unit, 4f * unit), alpha = 0.85f)
    drawOval(Palette.Cheek, Offset(27f * unit, 22f * unit), Size(6f * unit, 4f * unit), alpha = 0.85f)
}

private fun DrawScope.drawGhost(unit: Float, alpha: Float = 1f) {
    drawOval(
        Palette.Ghost,
        topLeft = Offset(4f * unit, 1f * unit),
        size = Size(32f * unit, 36f * unit),
        alpha = alpha,
        style = Stroke(width = 2.5f * unit, pathEffect = PathEffect.dashPathEffect(floatArrayOf(4f * unit, 4f * unit))),
    )
    drawPath(
        stringPath(unit),
        Palette.Line,
        alpha = alpha,
        style = Stroke(
            width = 2f * unit,
            cap = StrokeCap.Round,
            pathEffect = PathEffect.dashPathEffect(floatArrayOf(3f * unit, 3f * unit)),
        ),
    )
}

/** 선수 한 명의 풍선 줄. 남은 수 = left(엔진 값에서 나온 표시용 산수). 앞에서부터 남고 뒤에서부터 터진다. */
@Composable
fun BalloonRow(
    total: Int,
    left: Int,
    color: Color,
    modifier: Modifier = Modifier,
    width: Dp = 34.dp,
    gap: Dp = 6.dp,
    reverse: Boolean = false,
    bob: Boolean = true,
) {
    Row(
        modifier = modifier.semantics { contentDescription = "풍선 ${left}개 남음" },
        horizontalArrangement = Arrangement.spacedBy(gap),
    ) {
        val indices = if (reverse) (total - 1 downTo 0) else (0 until total)
        for (i in indices) {
            Balloon(color = color, alive = i < left, width = width, bobOffsetMs = (i * 800) % 3000, bob = bob)
        }
    }
}
