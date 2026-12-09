package app.wordchain.game

import kotlin.random.Random
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 이름 저장(ADR-0062 시험 P1~P4, N3)과 누적 경험치 xp_total(ADR-0064 §6). */
class ProfileStoreTest {

    private fun store(b: MapBackend, seed: Int = 1) = ProfileStore(b, Random(seed))

    @Test fun `없으면 새로 만들어 저장한다`() {
        val b = MapBackend()
        val n = store(b).loadOrCreate()
        assertEquals(setOf("name_animal", "name_number"), b.map.keys)
        assertEquals(n, store(b, seed = 99).loadOrCreate())
    }

    @Test fun `만든 이름과 고친 이름을 다시 읽으면 같다`() {
        val b = MapBackend()
        val s = store(b)
        val n = s.loadOrCreate().rename("별님")
        s.save(n)
        val again = store(b, seed = 7).loadOrCreate()
        assertEquals(n, again)
        assertEquals("별님", again.display)
    }

    @Test fun `깨진 번호는 새로 만든다`() {
        val b = MapBackend(mutableMapOf("name_animal" to 99, "name_number" to 5))
        val n = store(b).loadOrCreate()
        assertTrue(n.animal in Animals.NAMES.indices)
        assertEquals(n.animal, b.map["name_animal"])
        val c = MapBackend(mutableMapOf("name_animal" to 1, "name_number" to 10_000))
        assertTrue(store(c).loadOrCreate().number in 0..9999)
    }

    @Test fun `깨진 고친 이름은 그것만 버린다`() {
        for (bad in listOf("가나다라마바사아자", "a b", "@@", "")) {
            val b = MapBackend(mutableMapOf("name_animal" to 2, "name_number" to 42, "name_custom" to bad))
            val n = store(b).loadOrCreate()
            assertEquals(PlayerName(2, 42), n)
            assertFalse("name_custom" in b.map)
        }
    }

    @Test fun `형이 틀린 값은 새로 만든다`() {
        val b = MapBackend(mutableMapOf("name_animal" to "x", "name_number" to 1))
        assertTrue(store(b).loadOrCreate().animal in Animals.NAMES.indices)
    }

    @Test fun `새 이름 받기는 고친 이름을 지우고 새 번호를 저장한다`() {
        val b = MapBackend()
        val s = store(b)
        s.save(PlayerName(0, 1234).rename("별님"))
        val n = s.createNew()
        assertNull(n.custom)
        assertFalse("name_custom" in b.map)
        assertNotEquals(PlayerName(0, 1234), n)
        assertEquals(n, store(b, 5).loadOrCreate())
    }

    @Test fun `비워서 저장하면 고친 이름 키가 없다`() {
        val b = MapBackend()
        val s = store(b)
        s.save(PlayerName(0, 1).rename("별님"))
        assertTrue("name_custom" in b.map)
        s.save(PlayerName(0, 1).rename("별님").rename(""))
        assertFalse("name_custom" in b.map)
    }

    @Test fun `규칙 저장소의 아는 키 정리는 profile 값을 건드리지 않는다`() {
        // 파일이 다르다: RulesStore는 자기 저장소만 본다.
        val profile = MapBackend()
        store(profile).loadOrCreate()
        val rulesMap = mutableMapOf<String, Any>(RulesStore.KEY_DUEUM_REVERSE to true)
        assertFalse(rulesMap.keys.any { it.startsWith("name_") })
        assertEquals(setOf("name_animal", "name_number"), profile.map.keys)
    }

    @Test fun `고친 이름을 저장한 뒤에도 BLE로는 번호만 나간다`() {
        val b = MapBackend()
        val s = store(b)
        s.save(PlayerName(3, 77).rename("내이름"))
        val wire = store(b, 4).loadOrCreate().toNearby().encode()
        assertEquals("a3-0077", wire)
        assertFalse(wire.contains("내이름"))
    }

    // ───────── 누적 경험치(ADR-0064) ─────────

    @Test fun `경험치 없으면 0, 저장하면 다시 읽힌다`() {
        val b = MapBackend()
        val s = store(b)
        assertEquals(0L, s.loadXp())
        s.saveXp(167L)
        assertEquals(167L, store(b, 3).loadXp())
        assertEquals(167L, b.map["xp_total"])
    }

    @Test fun `깨진 경험치 값은 0`() {
        for (bad in listOf<Any>("abc", 12, true, -5L)) {
            val b = MapBackend(mutableMapOf("xp_total" to bad))
            assertEquals("값 $bad", 0L, store(b).loadXp())
        }
    }

    @Test fun `상한을 넘은 값은 고치지 않고 그대로 읽는다 — 자르는 것은 Rust`() {
        val b = MapBackend(mutableMapOf("xp_total" to 5_000_000L))
        assertEquals(5_000_000L, store(b).loadXp())
    }

    @Test fun `저장소에는 이름 키와 xp_total 밖의 진행 값이 없다`() {
        val b = MapBackend()
        val s = store(b)
        s.loadOrCreate()
        s.saveXp(40L)
        assertEquals(setOf("name_animal", "name_number", "xp_total"), b.map.keys)
    }

    @Test fun `경험치 지우기는 xp_total만 지운다`() {
        val b = MapBackend()
        val s = store(b)
        s.loadOrCreate()
        s.saveXp(99L)
        s.clearXp()
        assertFalse("xp_total" in b.map)
        assertEquals(0L, s.loadXp())
        assertEquals(setOf("name_animal", "name_number"), b.map.keys)
    }
}
