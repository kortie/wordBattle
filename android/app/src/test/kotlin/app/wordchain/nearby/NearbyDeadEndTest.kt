package app.wordchain.nearby

import app.wordchain.game.FakeClock
import app.wordchain.game.GameText
import app.wordchain.game.LogEntry
import app.wordchain.game.MatchRules
import app.wordchain.ui.noticeTextOf
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * BLE view의 한방단어 표시 "d":true(ffi-contract §14.7 (2)·§15.2, ADR-0063)와
 * "어떤 BLE 메시지에도 레벨·경험치가 없다"(ADR-0064 §7).
 */
class NearbyDeadEndTest {
    private val engine = ToyEngine()
    private val out = RecordingOutput()
    private val core = NearbyHostCore(engine, { MatchRules() }, { 7uL }, out)
    private var now = 1_000L
    private val everything = mutableListOf<ByteArray>()

    private fun viewBytes(participant: Int): ByteArray = core.viewFor(participant).also { everything += it }

    private fun startPlaying() {
        core.onJoin(HOST, now)
        core.onJoin(GUEST, now)
        now += 2_000
        core.onTimer(NearbyHostCore.TOKEN_PRESENT, now)
    }

    @Test
    fun `한방단어일 때만 d가 실린다`() {
        val v = NearbyView(1, WirePhase.Playing, 0, listOf(0, 0), 3, 1, 2, 1, listOf("늄"), null, 0,
            listOf(LogEntry.Start("참새"), LogEntry.Word(0, "새알"), LogEntry.Word(1, "알루미늄", deadEnd = true)), null, null, listOf(false, false))
        val text = NearbyWire.encodeView(v).decodeToString()
        assertTrue(text.contains("""{"k":"word","p":1,"w":"알루미늄","d":true}"""))
        assertTrue(text.contains("""{"k":"word","p":0,"w":"새알"}"""))
        assertEquals(v, NearbyWire.decodeView(text.toByteArray()))
    }

    @Test
    fun `d가 없거나 bool이 아니면 false로 읽는다`() {
        val base = """{"v":1,"seq":1,"phase":"playing","you":0,"hits":[0,0],"hits_to_win":3,"round":1,"turn":1,"turn_player":0,""" +
            """"next_chars":["표"],"timer":null,"log_from":0,"log":[{"k":"word","p":1,"w":"차표"},{"k":"word","p":1,"w":"표지","d":"yes"}],""" +
            """"notice":null,"end":null,"rematch":[false,false]}"""
        val view = NearbyWire.decodeView(base.toByteArray())!!
        assertEquals(listOf(LogEntry.Word(1, "차표"), LogEntry.Word(1, "표지")), view.log)
    }

    @Test
    fun `호스트가 낸 한방단어를 게스트도 같은 안내로 본다`() {
        startPlaying()
        engine.deadEnds += "알루미늄"
        core.onAction(HOST, NearbyWire.encodeAction(NearbyAction.SubmitWord(core.snapshot.turn, "알루미늄")), now)

        val guest = NearbyClientCore(FakeClock(), "토끼0001") {}
        guest.onView(viewBytes(GUEST))
        val gs = guest.state.value.battle
        assertEquals(LogEntry.Word(0, "알루미늄", deadEnd = true), gs.snapshot.log.last())
        assertTrue(gs.snapshot.deadEndHint)
        assertEquals(GameText.DEAD_END_HINT, noticeTextOf(gs)?.first)

        // 낸 쪽(호스트 화면)에는 안내가 없다 — 상대가 낸 단어일 때만.
        val host = NearbyClientCore(FakeClock(), "곰0002") {}
        host.onView(viewBytes(HOST))
        assertFalse(host.state.value.battle.snapshot.deadEndHint)
    }

    @Test
    fun `어떤 BLE 메시지에도 레벨·경험치가 없다`() {
        startPlaying()
        engine.deadEnds += "차표"
        val actions = listOf(
            NearbyAction.SubmitWord(core.snapshot.turn, "차표"),
            NearbyAction.GiveUpTurn(core.snapshot.turn),
            NearbyAction.Forfeit,
            NearbyAction.RematchReady,
        ).map { NearbyWire.encodeAction(it) }
        core.onAction(HOST, actions[0], now)
        viewBytes(HOST)
        viewBytes(GUEST)
        core.onAction(GUEST, actions[2], now)
        viewBytes(HOST)
        viewBytes(GUEST)
        val all = everything + out.cues + actions
        for (bytes in all) {
            val text = bytes.decodeToString()
            for (key in listOf("xp", "level", "레벨", "경험치", "gained")) assertFalse("$key in $text", text.contains(key))
        }
    }

    private companion object {
        const val HOST = 1
        const val GUEST = 2
    }
}
