package app.wordchain.ui

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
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
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.wordchain.game.BattleState
import app.wordchain.game.EndReason
import app.wordchain.game.GameText
import app.wordchain.game.LevelProgress
import app.wordchain.game.RecordedMatch
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

// 경험치·레벨 표시(ADR-0064 §5). 값은 모두 Rust 응답이다 — 여기서 레벨·필요량을 계산하지 않는다.
// - 제목 화면: 작은 칩("레벨 3" + 얇은 막대). 누를 수 없다(표시만).
// - 결과 화면(hits_reached만): "경험치 +N"(0이면 숨김), 막대 한 번 차오름(1초 이하), 레벨업이면 한 줄 + 색종이 한 번.
//   이긴 쪽·진 쪽의 연출이 같다. 번쩍임·흔들림·소리 없음. 움직임 줄이기 설정이면 움직임 없이.
// - 대결 화면에는 아무것도 보이지 않는다(R1).

/** 결과 화면의 경험치 구역 내용(순수 함수 — 시험 대상). 보이지 않을 때 null. */
data class ResultXpView(val gainedLine: String?, val levelLine: String, val fraction: Float, val levelUpLine: String?)

/**
 * 경험치 구역을 보일지와 그 글. hits_reached로 끝났고 이 대결의 응답이 있을 때만.
 * 그만하기·시작 단어 없음·연결 끊김은 구역 자체가 없다(승자 없는 종료 화면 그대로).
 */
fun resultXpOf(st: BattleState, recorded: RecordedMatch?): ResultXpView? {
    val end = st.snapshot.end ?: return null
    if (end.reason != EndReason.HitsReached || recorded == null || recorded.end != EndReason.HitsReached) return null
    val p = recorded.progress ?: return null
    return ResultXpView(
        gainedLine = if (p.gained > 0) GameText.xpGained(p.gained) else null,
        levelLine = GameText.levelLabel(p.level),
        fraction = p.fraction,
        levelUpLine = if (p.leveledUp) GameText.levelUp(p.level) else null,
    )
}

/** 제목 화면의 레벨 칩. 누를 수 없다. */
@Composable
fun LevelChip(progress: LevelProgress, modifier: Modifier = Modifier) {
    val label = GameText.levelLabel(progress.level)
    Row(
        modifier
            .clip(RoundedCornerShape(999.dp))
            .background(Palette.LilacTint)
            .padding(horizontal = 14.dp, vertical = 6.dp)
            .clearAndSetSemantics { contentDescription = label },
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Dims.Gap),
    ) {
        BodyText(label, TextSize.BODY, bold = true)
        ProgressBar(progress.fraction, Modifier.width(72.dp))
    }
}

/** 얇은 막대(장식 + 숫자 없는 진행 표시). */
@Composable
fun ProgressBar(fraction: Float, modifier: Modifier = Modifier) {
    val shape = RoundedCornerShape(999.dp)
    Box(
        modifier
            .height(8.dp)
            .clip(shape)
            .background(Palette.White)
            .border(1.dp, Palette.Line, shape),
    ) {
        Box(
            Modifier
                .fillMaxWidth(fraction.coerceIn(0f, 1f))
                .height(8.dp)
                .clip(shape)
                .background(Palette.Mint),
        )
    }
}

/**
 * 결과 화면의 경험치 구역. [celebrate]이면 색종이를 한 번 흩고 [onCelebrated]를 부른다(회전해도 다시 하지 않게 —
 * 보관자가 기억한다).
 */
@Composable
fun ResultXpSection(view: ResultXpView, celebrate: Boolean, onCelebrated: () -> Unit) {
    val reduced = LocalReducedMotion.current
    // 막대는 한 번만 차오른다(회전 뒤에는 바로 채운 모습).
    var filledOnce by rememberSaveable { mutableStateOf(false) }
    val fill = remember { Animatable(if (filledOnce || reduced) view.fraction else 0f) }
    LaunchedEffect(view.fraction) {
        if (!filledOnce && !reduced) fill.animateTo(view.fraction, tween(BAR_FILL_MS, easing = FastOutSlowInEasing))
        else fill.snapTo(view.fraction)
        filledOnce = true
    }
    val burst = remember { Animatable(0f) }
    // 처음 그릴 때의 값만 본다 — 보였다고 알린 뒤(celebrate가 거짓이 돼도) 이번 한 번은 끝까지 흩는다.
    val playBurst = remember { celebrate }
    LaunchedEffect(Unit) {
        if (!playBurst) return@LaunchedEffect
        onCelebrated()
        if (!reduced) burst.animateTo(1f, tween(CONFETTI_MS, easing = LinearEasing))
    }
    Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
        Column(
            Modifier
                .fillMaxWidth()
                .clip(RoundedCornerShape(Dims.RadiusButton))
                .background(Palette.White)
                .padding(horizontal = 14.dp, vertical = 10.dp)
                .semantics(mergeDescendants = true) {},
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            if (view.gainedLine != null) BodyText(view.gainedLine, TextSize.BODY, bold = true, textAlign = TextAlign.Center)
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Dims.Gap)) {
                BodyText(view.levelLine, TextSize.BODY, bold = true)
                ProgressBar(fill.value, Modifier.width(140.dp))
            }
            if (view.levelUpLine != null) BodyText(view.levelUpLine, TextSize.BODY, bold = true, textAlign = TextAlign.Center)
        }
        // 색종이: 풍선 터짐과 같은 색 토큰의 동그라미 조각이 한 번 퍼지고 사라진다(2초 이하, 번쩍임 없음).
        if (playBurst && !reduced && burst.value in 0.001f..0.999f) {
            Canvas(Modifier.matchParentSize()) {
                val q = burst.value
                val center = Offset(size.width / 2f, size.height / 2f)
                for (n in 0 until CONFETTI_PIECES) {
                    val a = n / CONFETTI_PIECES.toFloat() * 2f * PI.toFloat()
                    val r = (size.width / 2f) * q
                    val c = Offset(center.x + cos(a) * r, center.y + sin(a) * r * 0.5f - 10.dp.toPx() * q)
                    drawCircle(Palette.Confetti[n % Palette.Confetti.size], radius = 4.dp.toPx(), center = c, alpha = 1f - q)
                }
            }
        }
    }
}

private const val BAR_FILL_MS = 800
private const val CONFETTI_MS = 1_400
private const val CONFETTI_PIECES = 16
