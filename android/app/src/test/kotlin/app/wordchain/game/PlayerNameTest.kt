package app.wordchain.game

import kotlin.random.Random
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 무작위 이름과 이름 고치기(ADR-0056). */
class PlayerNameTest {
    private val pattern = Regex("^(${Animals.NAMES.joinToString("|")})[0-9]{4}$")

    @Test
    fun animalList_isCuteAndSized() {
        assertTrue(Animals.NAMES.size in 10..16)
        assertEquals(Animals.NAMES.size, Animals.NAMES.toSet().size)
        assertEquals("펭귄", Animals.NAMES[0])
    }

    @Test
    fun random_isAnimalPlusFourDigits() {
        val rnd = Random(1)
        repeat(500) {
            val n = PlayerName.random(rnd)
            assertTrue(n.display, pattern.matches(n.display))
            assertTrue(n.display.length <= PlayerName.MAX_LENGTH)
            assertNull(n.custom)
        }
    }

    @Test
    fun number_isZeroPadded() {
        assertEquals("펭귄0042", PlayerName(0, 42).display)
        assertEquals("토끼1234", PlayerName(1, 1234).display)
    }

    @Test
    fun rename_acceptsHangulLatinDigits_upTo8() {
        val n = PlayerName(0, 1234)
        assertEquals("하늘Kim7", n.rename("하늘Kim7").display)
        assertEquals("가나다라마바사아", n.rename("가나다라마바사아").display)
    }

    @Test
    fun n2_emptyInput_returnsToGeneratedName() {
        val n = PlayerName(0, 1234).rename("별님")
        assertEquals("펭귄1234", n.rename("").display)
        assertEquals("펭귄1234", n.rename("   ").display)
        assertEquals("펭귄1234", n.rename("ㅋㅋ").display)
        assertNull(n.rename("").custom)
    }

    @Test
    fun n2_rename_rejectsBadInput_keepsPrevious() {
        val n = PlayerName(0, 1234).rename("별님")
        assertEquals("별님", n.rename("가나다라마바사아자").display) // 9자
        assertEquals("별님", n.rename("별 님").display)
        assertEquals("별님", n.rename("별님!").display)
        assertEquals("별님", n.rename("😀").display)
    }

    @Test
    fun rename_dropsLooseJamo() {
        assertEquals("하늘", PlayerName(0, 1).rename("하늘ㅋ").display)
    }

    @Test
    fun typing_filter() {
        assertTrue(PlayerName.acceptsWhileTyping("펭ㄱ"))
        assertTrue(PlayerName.acceptsWhileTyping(""))
        assertFalse(PlayerName.acceptsWhileTyping("가나다라마바사아자"))
        assertFalse(PlayerName.acceptsWhileTyping("a b"))
        assertFalse(PlayerName.acceptsWhileTyping("@"))
    }

    @Test
    fun n3_nearby_sendsOnlyAnimalAndNumber_notCustomText() {
        val n = PlayerName(3, 77).rename("내이름")
        assertEquals("내이름", n.display)
        val wire = n.toNearby().encode()
        assertEquals("a3-0077", wire)
        assertTrue(NearbyName.WIRE_FORMAT.matches(wire))
        assertFalse(wire.contains("내이름"))
        assertEquals("고양이0077", NearbyName.displayForReceived(wire))
        // 모든 동물·숫자 끝값이 형식에 맞는다
        for (a in Animals.NAMES.indices) for (num in listOf(0, 9999)) {
            assertTrue(NearbyName.WIRE_FORMAT.matches(PlayerName(a, num, custom = "아무글").toNearby().encode()))
        }
    }

    @Test
    fun n4_receivedName_badFormat_isFriend() {
        val friend = GameText.NEARBY_UNKNOWN_NAME
        assertEquals("친구", friend)
        for (bad in listOf("", "a", "a01-1234", "a1-123", "a1-12345", "b1-1234", "a100-1234", "a-1-1234",
            "a99-1234", "a20-0001", "안녕하세요 저는 철수예요", "a1-1234 ", " a1-1234", "a1-1234\n", "x".repeat(500))) {
            assertEquals(bad, friend, NearbyName.displayForReceived(bad))
        }
        assertEquals("펭귄0000", NearbyName.displayForReceived("a0-0000"))
        assertEquals("토끼9999", NearbyName.displayForReceived("a1-9999"))
    }

    @Test
    fun n1_animalNames_atMostFourChars() {
        for (name in Animals.NAMES) assertTrue(name, name.length <= 4)
    }

    @Test
    fun renameBackToGenerated_clearsCustom() {
        val n = PlayerName(0, 1234).rename("별님").rename("펭귄1234")
        assertNull(n.custom)
    }
}
