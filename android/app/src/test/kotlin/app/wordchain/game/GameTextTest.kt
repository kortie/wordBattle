package app.wordchain.game

import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test

/** 문구 표와 꾸밈 글꼴 범위(ADR-0046 시험 F1·F3). 시험은 모듈 폴더(android/app)에서 돈다. */
class GameTextTest {
    private val outlinedFile = File("src/main/res/raw/wonju_outlined_chars.txt")

    @Test
    fun everyRejectReason_hasMessage() {
        for (reason in RejectReason.entries) assertTrue(GameText.reject(reason).message.isNotBlank())
    }

    @Test
    fun rejectMessages_matchGameRulesDocVerbatim() {
        val doc = File("../../docs/game-rules.md")
        assumeTrue("docs/game-rules.md 없음", doc.exists())
        val text = doc.readText()
        for (entry in GameText.allRejectEntries) {
            assertTrue("문서에 없음: ${entry.message}", text.contains(entry.message))
        }
    }

    @Test
    fun displayFont_isOnlyForAppTitle() {
        // ADR-0056: 원주체는 앱 제목(36dp)에만.
        assertEquals(listOf(GameText.APP_TITLE_LINE1, GameText.APP_TITLE_LINE2), GameText.DISPLAY_STRINGS)
    }

    @Test
    fun safetyPreset_hasFiveLockedNames() {
        assertEquals(5, GameText.SAFETY_PRESET_NAMES.size)
    }

    @Test
    fun f3_outlinedSet_has2350HangulAnd94Ascii() {
        val set = DisplayCharset.parse(outlinedFile.readText())
        assertEquals(2350, set.count { it in 0xAC00..0xD7A3 })
        assertEquals(94, set.count { it in 0x21..0x7E })
    }

    @Test
    fun f1_allDisplayStrings_renderInWonju() {
        val set = DisplayCharset.parse(outlinedFile.readText())
        for (s in GameText.DISPLAY_STRINGS) assertTrue("원주체 밖 글자: $s", DisplayCharset.canRender(s, set))
        // 제목 두 줄을 이은 글도(줄바꿈은 검사에서 빠진다)
        assertTrue(DisplayCharset.canRender("${GameText.APP_TITLE_LINE1}\n${GameText.APP_TITLE_LINE2}", set))
    }

    @Test
    fun outsideChars_fallBack() {
        val set = DisplayCharset.parse(outlinedFile.readText())
        assertTrue(!DisplayCharset.canRender("뷁", set) || set.contains('뷁'.code))
        assertTrue(!DisplayCharset.canRender("가…", set))
        assertTrue(!DisplayCharset.canRender("가나", emptySet()))
    }

    @Test
    fun nearby_onlyFromApi31() {
        assertTrue(NearbyAvailability.isSupported(31, hasBluetoothLe = true))
        assertTrue(!NearbyAvailability.isSupported(30, hasBluetoothLe = true))
        assertTrue(!NearbyAvailability.isSupported(26, hasBluetoothLe = true))
        assertTrue(!NearbyAvailability.isSupported(33, hasBluetoothLe = false))
    }
}
