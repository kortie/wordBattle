package app.wordchain.ui

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp

// 색·모양·크기 토큰 — docs/design/android-mockup.html 맨 위 주석(v3 화이트·파스텔)을 옮겼다.
// 동적 색(배경 화면에서 뽑는 색)은 쓰지 않는다(ADR-0042 §2).
// 크기 값은 ADR-0056(2026-12-07 사용자 피드백 "글씨·버튼이 너무 크다")을 따른다 — 이 파일 한 곳에서만 정한다.

object Palette {
    val White = Color(0xFFFFFFFF)
    val Ink = Color(0xFF2E3140)
    val Slate = Color(0xFF6B7389)

    /** 나(자리 0) · 주 강조. 흰 글자 대비 4.93:1. */
    val Blue = Color(0xFF2F6FCB)
    val BlueShadow = Color(0xFF1F4E96)

    /** 상대(AI). 흰 글자 대비 4.80:1. */
    val Orange = Color(0xFFBD520A)
    val OrangeShadow = Color(0xFF8A3A05)

    /** 주 버튼. 흰 글자 대비 5.09:1. */
    val Mint = Color(0xFF1C7C66)
    val MintShadow = Color(0xFF135A49)

    // 옅은 면 — 글자는 늘 Ink(대비 10.8:1 이상).
    val BlueTint = Color(0xFFE4EEFF)
    val OrangeTint = Color(0xFFFFEBDB)
    val MintTint = Color(0xFFDDF5EC)
    val LilacTint = Color(0xFFEEE8FF)
    val YellowTint = Color(0xFFFFF3C4)

    /** 결과 화면의 중립 풍선(두 선수 같은 색 — ADR-0027). */
    val Neutral = Color(0xFF9ADBC2)
    val Yellow = Color(0xFFFFD966)
    val AiFace = Color(0xFFCDBFFA)
    val AiEar = Color(0xFFB9A6F5)
    val Cheek = Color(0xFFFFB3C7)

    /** 터진 풍선 자리의 점선 윤곽(장식 — 글자 아님). */
    val Ghost = Color(0xFF8E98AE)
    val Line = Color(0xFFD5DAE5)

    /** 색종이 색. */
    val Confetti = listOf(
        Color(0xFFFFB3C7),
        Color(0xFFFFD966),
        Color(0xFF9ADBC2),
        Color(0xFFB9A6F5),
        Color(0xFF8DB8FF),
        Color(0xFFFFB98A),
    )

    /** 자리 색: 0 = 파랑(나), 1 = 주황(상대). 색만으로 구분하지 않는다(쪽·이름도 함께). */
    fun seat(player: Int): Color = if (player == 0) Blue else Orange
    fun seatTint(player: Int): Color = if (player == 0) BlueTint else OrangeTint
    fun seatShadow(player: Int): Color = if (player == 0) BlueShadow else OrangeShadow
}

object Dims {
    val ScreenPadding = 16.dp
    val Gap = 8.dp
    val GapL = 12.dp
    val GapXL = 16.dp
    val Outline = 2.dp
    val PressDepth = 4.dp

    val RadiusButton = 18.dp
    val RadiusBubble = 16.dp
    val RadiusBubbleTail = 6.dp
    val RadiusCard = 24.dp

    /** 주 버튼 높이(ADR-0056: 52dp). */
    val ButtonHeight = 52.dp

    /** 보조 버튼 높이(44dp + 아래 그림자 4dp = 누르는 영역 48dp). */
    val SecondaryButtonHeight = 44.dp

    /** 입력창 높이. */
    val InputHeight = 52.dp

    /** 말풍선 안쪽 여백(가로·세로)과 말풍선 사이 간격. */
    val BubblePadH = 10.dp
    val BubblePadV = 6.dp
    val BubbleGap = 8.dp

    /** 누를 것의 최소 크기. */
    val Touch = 48.dp

    /** 방 번호 키패드의 키 높이(52dp + 아래 그림자 4dp = 누르는 영역 56dp, ADR-0065 §2). */
    val KeypadKeyHeight = 52.dp

    /** 방 번호 칸 하나(숫자 6칸). */
    val CodeSlotWidth = 40.dp
    val CodeSlotHeight = 52.dp

    // 그림 크기 — 360dp 폭 세로 화면에서 대결 화면 위쪽(이름·풍선)이 화면 높이의 1/4을 넘지 않게.
    val HeaderBalloon = 20.dp
    val HeaderAiFace = 26.dp
    val ChatAiFace = 26.dp
    val TitleBalloon = 36.dp
    val TitleBalloonBig = 42.dp
    val TitleAiFace = 56.dp
    val LevelAiFace = 40.dp
    val MessageAiFace = 64.dp
    val ResultBalloon = 24.dp
    val ResultAiFace = 44.dp
}

/** 글자 크기(dp 고정 — ADR-0046 §4, 값은 ADR-0056). 루트에서 글자 배율을 1로 고정해 sp = dp가 된다. 최소 14. */
object TextSize {
    /** 앱 제목(원주체는 이 크기에만). */
    const val TITLE = 36

    /** 결과 제목·연출 글(준비, 시작! 등) — Noto Sans KR Bold. */
    const val RESULT_TITLE = 28

    /** 화면 머리말. */
    const val SCREEN_TITLE = 22

    /** 다음 시작 글자 강조. */
    const val CHIP = 28
    const val TIMER_NUMBER = 22
    const val INPUT = 20

    /** 말풍선 단어(시작 단어·다시 보인 단어도). */
    const val WORD = 20
    const val BUTTON = 18
    const val NOTICE = 15
    const val BODY = 16
    const val LABEL = 16
    const val SMALL = 14

    /** BLE 합류의 확인 숫자(2자리, Noto Sans KR Bold — 두 화면을 견주기 쉽게 크게, ADR-0052 §5). */
    const val CODE = 44

    /** 방 번호 키패드의 숫자(버튼 글자 18보다 크게, ADR-0065 §2). */
    const val KEYPAD = 24

    /** 풍선이 터질 때의 "뿅". */
    const val POP = 16
}
