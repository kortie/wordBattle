package app.wordchain.ui

import android.annotation.SuppressLint
import android.content.Context
import androidx.compose.foundation.text.BasicText
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.sp
import app.wordchain.R
import app.wordchain.game.DisplayCharset

// 글꼴(ADR-0046).
// - 본문 글꼴: 번들한 Noto Sans KR(Regular·Bold). 단어·입력·안내·닉네임·숫자·버튼.
// - 꾸밈 글꼴: 원주체 — 앱 제목(36dp)에만(ADR-0056). 버튼·머리말·결과 제목은 Noto Sans KR Bold. 고르는 곳은 DisplayFonts.familyFor 하나뿐이다.
//   원주체 파일(res/font/wonju_regular.ttf)은 커밋하지 않으므로 이름으로 찾는다. 없으면 Noto Sans KR Bold.

object AppFonts {
    val Noto = FontFamily(
        Font(R.font.noto_sans_kr_regular, FontWeight.Normal),
        Font(R.font.noto_sans_kr_bold, FontWeight.Bold),
    )
    val NotoBold = FontFamily(Font(R.font.noto_sans_kr_bold, FontWeight.Bold))
}

/** 꾸밈 글꼴과 그 외곽선 글자 집합. */
class DisplayFonts(private val wonju: FontFamily?, private val outlined: Set<Int>) {
    val hasWonju: Boolean get() = wonju != null

    /** 문자열의 모든 글자가 원주체 외곽선 범위 안이면 원주체, 아니면 문구 전체를 Noto Sans KR Bold로(ADR-0046 §2의 4). */
    fun familyFor(text: String): FontFamily =
        if (wonju != null && DisplayCharset.canRender(text, outlined)) wonju else AppFonts.NotoBold

    /** 원주체에는 굵기가 하나뿐이다 — 가짜 굵게를 주지 않는다(§2의 5). */
    fun weightFor(family: FontFamily): FontWeight = if (family == wonju) FontWeight.Normal else FontWeight.Bold

    companion object {
        val None = DisplayFonts(null, emptySet())

        /** 앱이 켜질 때 한 번 부른다. 원주체 리소스가 없으면 [None]. */
        @SuppressLint("DiscouragedApi") // 파일이 없어도 컴파일되게 이름으로 찾는다(ADR-0046 §3).
        fun load(context: Context): DisplayFonts {
            val id = context.resources.getIdentifier("wonju_regular", "font", context.packageName)
            if (id == 0) return None
            val text = context.resources.openRawResource(R.raw.wonju_outlined_chars).use {
                it.readBytes().toString(Charsets.UTF_8)
            }
            return DisplayFonts(FontFamily(Font(id)), DisplayCharset.parse(text))
        }
    }
}

val LocalDisplayFonts = staticCompositionLocalOf { DisplayFonts.None }

/** 여러 색으로 칠한 꾸밈 문구(제목). 글꼴은 전체 문자열로 고른다. */
@Composable
fun DisplayAnnotatedText(text: AnnotatedString, sizeDp: Int, modifier: Modifier = Modifier) {
    val fonts = LocalDisplayFonts.current
    val family = fonts.familyFor(text.text)
    BasicText(
        text = text,
        modifier = modifier,
        style = TextStyle(
            color = Palette.Ink,
            fontFamily = family,
            fontWeight = fonts.weightFor(family),
            fontSize = sizeDp.sp,
            lineHeight = (sizeDp * 1.15f).sp,
            textAlign = TextAlign.Center,
        ),
    )
}

/** 본문 글(Noto Sans KR). */
@Composable
fun BodyText(
    text: String,
    sizeDp: Int,
    modifier: Modifier = Modifier,
    color: Color = Palette.Ink,
    bold: Boolean = false,
    textAlign: TextAlign? = null,
    maxLines: Int = Int.MAX_VALUE,
) {
    Text(
        text = text,
        modifier = modifier,
        color = color,
        fontFamily = AppFonts.Noto,
        fontWeight = if (bold) FontWeight.Bold else FontWeight.Normal,
        fontSize = sizeDp.sp,
        lineHeight = (sizeDp * 1.35f).sp,
        textAlign = textAlign,
        maxLines = maxLines,
    )
}
