package app.wordchain.nearby

import app.wordchain.game.EndReason
import app.wordchain.game.EngineReply
import app.wordchain.game.GameEvent
import app.wordchain.game.LogEntry
import app.wordchain.game.MatchRules
import app.wordchain.game.RejectReason
import app.wordchain.game.SnapshotFolder
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 호스트 기기의 대결 진행(ffi-contract §14.7, ADR-0052, architecture.md §12.11.7의 B2 시험). */
class NearbyHostCoreTest {
    private val engine = ToyEngine()
    private val out = RecordingOutput()
    private var rules = MatchRules(bannedWords = listOf(BANNED))
    private var seed = 100uL
    private val core = NearbyHostCore(engine, { rules }, { seed++ }, out)
    private var now = 1_000L

    /** 모든 view(두 참가자 + 낯선 번호)와 연출 event를 모은다 — 금지어·숨김 단어가 어디에도 없는지 볼 때. */
    private val everything = mutableListOf<ByteArray>()

    private fun view(participant: Int): NearbyView {
        val bytes = core.viewFor(participant)
        everything += bytes
        assertTrue("view ${bytes.size}B", bytes.size <= NearbyLimits.MAX_VIEW_BYTES)
        return requireNotNull(NearbyWire.decodeView(bytes))
    }

    private fun act(participant: Int, action: NearbyAction) = core.onAction(participant, NearbyWire.encodeAction(action), now)

    private fun submit(participant: Int, word: String, turn: Int = core.snapshot.turn) = act(participant, NearbyAction.SubmitWord(turn, word))

    /** 호스트(1번) + 손님(2번)이 들어오고 시작 연출이 끝난다. */
    private fun startPlaying() {
        core.onJoin(HOST, now)
        core.onJoin(GUEST, now)
        finishPresentation()
    }

    private fun finishPresentation() {
        now += 2_000
        core.onTimer(NearbyHostCore.TOKEN_PRESENT, now)
    }

    private fun tick(ms: Long) {
        now += ms
        core.onTimer(NearbyHostCore.TOKEN_TICK, now)
    }

    @Test
    fun `두 사람이 들어오면 호스트 규칙으로 AI 없이 시작한다`() {
        core.onJoin(HOST, now)
        assertEquals(WirePhase.Waiting, view(HOST).phase)
        assertTrue(engine.calls.isEmpty())

        core.onJoin(GUEST, now)
        assertEquals(listOf("start"), engine.calls)
        val config = engine.configs.single()
        assertTrue(config.aiPlayers.isEmpty())
        assertEquals(listOf(BANNED), config.bannedWords)
        assertEquals(0, view(HOST).you)
        assertEquals(1, view(GUEST).you)
        assertEquals(WirePhase.Presenting, view(GUEST).phase)
        assertEquals(SnapshotFolder.PRESENT_START_MS, out.scheduled[NearbyHostCore.TOKEN_PRESENT])
    }

    @Test
    fun `관전자·세 번째 사람은 받지 않는다`() {
        val module = WordChainGameModule(engine, { rules }, { 1uL })
        assertFalse(module.descriptor().allowSpectators)
        assertEquals(2, module.descriptor().maxPlayers)
        assertEquals(
            dev.proximity.core.api.JoinDecision.Refuse(WordChainGameModule.REFUSE_NO_SPECTATORS),
            module.onJoinRequest(dev.proximity.core.api.Role.Spectator, "a1-0001"),
        )
        core.onJoin(HOST, now)
        core.onJoin(GUEST, now)
        assertFalse(core.hasFreeSeat())
        core.onJoin(STRANGER, now)
        assertNull(core.seatOf(STRANGER))
        assertEquals(NearbyHostCore.NO_SEAT, view(STRANGER).you)
    }

    @Test
    fun `자리는 보낸 참가자로 정한다 — 남의 자리로 낼 수 없다(N9)`() {
        startPlaying()
        // 손님(자리 1)이 차례(자리 0)에 "player":0을 끼워 넣어 보낸다 — 행동에는 자리가 없으니 무시되고 자리 1로 들어간다.
        val forged = """{"type":"submit_word","turn":${core.snapshot.turn},"word":"차표","player":0}""".toByteArray()
        core.onAction(GUEST, forged, now)
        assertEquals("submit:1", engine.calls.last())
        assertFalse(engine.calls.contains("submit:0"))
        // 엔진은 차례가 아니라고 무시했고, 그 안내는 손님에게만 간다.
        assertTrue(view(GUEST).notice is WireNotice.NotYourTurn)
        assertNull(view(HOST).notice)
        assertEquals(0, view(HOST).hits.sum())
    }

    @Test
    fun `모르는 참가자·형식이 틀린 행동은 엔진에 가지 않는다`() {
        startPlaying()
        val before = engine.calls.size
        core.onAction(STRANGER, NearbyWire.encodeAction(NearbyAction.SubmitWord(core.snapshot.turn, "차표")), now)
        core.onAction(HOST, "not json".toByteArray(), now)
        core.onAction(HOST, """{"type":"hack","turn":1}""".toByteArray(), now)
        core.onAction(HOST, ByteArray(NearbyLimits.MAX_ACTION_BYTES + 1) { 'a'.code.toByte() }, now)
        core.onAction(HOST, """{"type":"submit_word","turn":${core.snapshot.turn},"word":"${"가".repeat(41)}"}""".toByteArray(), now)
        core.onAction(HOST, """{"type":"submit_word","word":"차표"}""".toByteArray(), now)
        assertEquals(before, engine.calls.size)
    }

    @Test
    fun `차례 번호가 다르거나 연출 중에 온 행동은 버린다(N8)`() {
        core.onJoin(HOST, now)
        core.onJoin(GUEST, now)
        // 시작 연출 중
        submit(HOST, "차표")
        assertFalse(engine.calls.any { it.startsWith("submit") })
        finishPresentation()
        val oldTurn = core.snapshot.turn
        submit(HOST, "차표")
        assertEquals("submit:0", engine.calls.last())
        // 차례가 넘어간 뒤 늦게 닿은 옛 차례의 행동
        val count = engine.calls.size
        act(GUEST, NearbyAction.GiveUpTurn(oldTurn))
        submit(GUEST, "표지", turn = oldTurn)
        assertEquals(count, engine.calls.size)
        submit(GUEST, "표지")
        assertEquals("submit:1", engine.calls.last())
    }

    @Test
    fun `거절 안내는 낸 사람에게만, 숨김 사유의 단어는 싣지 않는다`() {
        startPlaying()
        engine.rejects["차례"] = RejectReason.AlreadyUsed
        submit(HOST, "차례")
        val hostNotice = view(HOST).notice as WireNotice.Rejected
        assertEquals(RejectReason.AlreadyUsed, hostNotice.reason)
        assertEquals("차례", hostNotice.word)
        assertNull(view(GUEST).notice)

        // 엔진이 숨김 사유에 단어를 실어 와도(실제로는 null) 내보내지 않는다.
        engine.leakHiddenWords = true
        for ((word, reason) in listOf(SECRET_A to RejectReason.NotInDictionary, SECRET_B to RejectReason.BannedCategory, SECRET_C to RejectReason.ExcludedWordKind)) {
            engine.rejects[word] = reason
            submit(HOST, word)
            val n = view(HOST).notice as WireNotice.Rejected
            assertEquals(reason, n.reason)
            assertNull(n.word)
            view(GUEST)
        }
        // 거절은 연출 event로 보내지 않는다.
        assertTrue(out.cues.mapNotNull { NearbyWire.decodeCue(it) }.none { it.event is GameEvent.WordRejected })
        for (bytes in everything + out.cues) {
            val text = bytes.decodeToString()
            for (secret in listOf(SECRET_A, SECRET_B, SECRET_C, BANNED)) assertFalse(text, text.contains(secret))
        }
    }

    @Test
    fun `안내는 받아들여진 수에서 지워지고, 새 안내는 번호가 바뀐다`() {
        startPlaying()
        engine.rejects["차례"] = RejectReason.AlreadyUsed
        submit(HOST, "차례")
        val first = view(HOST).notice!!.id
        submit(HOST, "차례")
        assertNotEquals(first, view(HOST).notice!!.id)
        submit(HOST, "차표")
        assertNull(view(HOST).notice)
        assertEquals(listOf("차표"), view(GUEST).log.filterIsInstance<LogEntry.Word>().map { it.word })
    }

    @Test
    fun `시간은 호스트 타이머로 흐르고 한 번에 250ms까지만 보낸다`() {
        startPlaying()
        assertEquals(NearbyHostCore.TICK_MS, out.scheduled[NearbyHostCore.TOKEN_TICK])
        tick(100)
        assertEquals("tick:100", engine.calls.last())
        tick(5_000) // 앱이 멈췄다 돌아온 것처럼
        assertEquals("tick:250", engine.calls.last())
        val remaining = view(HOST).timer!!.remainingMs
        assertEquals(20_000 - 350, remaining)
        // 차례 시간이 다 되면 엔진이 공격 성공을 낸다 — 연출 뒤 다음 라운드.
        repeat(200) { if (core.currentPhase == WirePhase.Playing) tick(250) }
        assertEquals(WirePhase.Presenting, core.currentPhase)
        assertEquals(listOf(0, 1), view(GUEST).hits)
        assertNull(out.scheduled[NearbyHostCore.TOKEN_TICK])
    }

    @Test
    fun `차례 중에는 2초마다 view를 다시 보낸다`() {
        startPlaying()
        val before = out.publishes
        repeat(19) { tick(100) }
        assertEquals(before, out.publishes)
        repeat(2) { tick(100) }
        assertEquals(before + 1, out.publishes)
    }

    @Test
    fun `공격 세 번이면 그 사람이 이긴다(hits_reached만 승자를 싣는다)`() {
        startPlaying()
        repeat(3) {
            val defender = core.snapshot.turnPlayer!!
            act(if (defender == 0) HOST else GUEST, NearbyAction.GiveUpTurn(core.snapshot.turn))
            finishPresentation()
        }
        val end = view(GUEST).end!!
        assertEquals(EndReason.HitsReached, end.reason)
        assertNotNull(end.winner)
        assertEquals(WirePhase.Ended, view(HOST).phase)
        val cueEnd = out.cues.mapNotNull { NearbyWire.decodeCue(it)?.event as? GameEvent.MatchEnded }.single()
        assertEquals(end.winner, cueEnd.winner)
    }

    @Test
    fun `그만하기는 승자 없이 끝난다`() {
        startPlaying()
        act(GUEST, NearbyAction.Forfeit)
        assertEquals("forfeit:1", engine.calls.last())
        finishPresentation()
        assertEquals(WireEnd(EndReason.Forfeit, null), view(HOST).end)
        val cueEnd = out.cues.mapNotNull { NearbyWire.decodeCue(it)?.event as? GameEvent.MatchEnded }.single()
        assertNull(cueEnd.winner)
    }

    @Test
    fun `시작 단어가 없으면 승자 없이 끝난다`() {
        engine.failStartWith = EngineReply.CODE_NO_START_WORD
        core.onJoin(HOST, now)
        core.onJoin(GUEST, now)
        assertEquals(WireEnd(EndReason.NoStartWord, null), view(GUEST).end)
        assertEquals(WirePhase.Ended, view(GUEST).phase)
        assertFalse(out.sessionEnded)
    }

    @Test
    fun `대결 중에 상대가 떠나면 연결 끊김으로 승자 없이 끝난다(N5)`() {
        startPlaying()
        tick(100)
        core.onLeave(GUEST, now)
        assertEquals("forfeit:1", engine.calls.last())
        val v = view(HOST)
        assertEquals(WireEnd(EndReason.Disconnected, null), v.end)
        assertEquals(WirePhase.Ended, v.phase)
        assertTrue(out.scheduled.isEmpty())
        val cueEnd = out.cues.mapNotNull { NearbyWire.decodeCue(it)?.event as? GameEvent.MatchEnded }.single()
        assertEquals(EndReason.Disconnected, cueEnd.reason)
        assertNull(cueEnd.winner)
        // 끝난 뒤에 닿은 행동은 엔진에 가지 않는다.
        val count = engine.calls.size
        submit(HOST, "차표")
        assertEquals(count, engine.calls.size)
    }

    @Test
    fun `연출 중에 떠나도 승자 없이 끝난다`() {
        core.onJoin(HOST, now)
        core.onJoin(GUEST, now)
        core.onLeave(HOST, now)
        assertEquals(WireEnd(EndReason.Disconnected, null), view(GUEST).end)
        assertNull(out.scheduled[NearbyHostCore.TOKEN_PRESENT])
    }

    @Test
    fun `대결이 끝난 뒤 떠나면 결과는 그대로다`() {
        startPlaying()
        act(HOST, NearbyAction.Forfeit)
        finishPresentation()
        core.onLeave(GUEST, now)
        assertEquals(EndReason.Forfeit, view(HOST).end!!.reason)
    }

    @Test
    fun `잠깐 끊긴 동안 시간이 멈추고 합이 30초를 넘으면 끊김으로 끝난다(N4 — 라이브러리 신호 없음)`() {
        startPlaying()
        core.onLinkChanged(GUEST, linked = false, now = now)
        assertNull(out.scheduled[NearbyHostCore.TOKEN_TICK])
        val ticks = engine.calls.count { it.startsWith("tick") }
        tick(100)
        assertEquals(ticks, engine.calls.count { it.startsWith("tick") })
        submit(HOST, "차표")
        assertFalse(engine.calls.any { it.startsWith("submit") })
        now += 10_000
        core.onLinkChanged(GUEST, linked = true, now = now)
        assertEquals(NearbyHostCore.TICK_MS, out.scheduled[NearbyHostCore.TOKEN_TICK])
        tick(100)
        assertEquals("tick:100", engine.calls.last())

        core.onLinkChanged(GUEST, linked = false, now = now)
        now += 20_001
        core.onTimer(NearbyHostCore.TOKEN_PAUSE_LIMIT, now)
        assertEquals(WireEnd(EndReason.Disconnected, null), view(HOST).end)
    }

    @Test
    fun `두 사람이 모두 한 번 더를 누르면 새 seed로 다시 시작한다(N10)`() {
        startPlaying()
        act(HOST, NearbyAction.Forfeit)
        finishPresentation()
        act(GUEST, NearbyAction.RematchReady)
        assertEquals(listOf(false, true), view(HOST).rematch)
        assertEquals(1, engine.configs.size)
        act(GUEST, NearbyAction.RematchReady) // 두 번 눌러도 한 사람
        assertEquals(1, engine.configs.size)
        val endedTurn = core.snapshot.turn
        act(HOST, NearbyAction.RematchReady)
        assertEquals(2, engine.configs.size)
        assertNotEquals(engine.configs[0].seed, engine.configs[1].seed)
        val v = view(HOST)
        assertNull(v.end)
        assertEquals(listOf(false, false), v.rematch)
        assertTrue(v.turn > endedTurn) // 앞 대결의 차례 번호로 온 행동은 버려진다
        assertEquals(1, v.log.size)
    }

    @Test
    fun `상대가 떠났으면 한 번 더를 받지 않는다`() {
        startPlaying()
        act(HOST, NearbyAction.Forfeit)
        finishPresentation()
        core.onLeave(GUEST, now)
        act(HOST, NearbyAction.RematchReady)
        assertEquals(1, engine.configs.size)
        assertEquals(listOf(false, false), view(HOST).rematch)
    }

    @Test
    fun `엔진 오류면 세션을 끝낸다`() {
        startPlaying()
        engine.failNext = true
        submit(HOST, "차표")
        assertTrue(out.sessionEnded)
        val count = engine.calls.size
        submit(HOST, "차표")
        assertEquals(count, engine.calls.size)
    }

    @Test
    fun `viewFor는 보낸 상태로만 만든다 — 두 번 불러도 같다`() {
        startPlaying()
        val a = core.viewFor(HOST)
        tick(100) // 상태(남은 시간)는 바뀌었지만 보내지 않았다
        assertTrue(a.contentEquals(core.viewFor(HOST)))
        val publishes = out.publishes
        submit(HOST, "차표")
        assertEquals(publishes + 1, out.publishes)
        assertFalse(a.contentEquals(core.viewFor(HOST)))
    }

    @Test
    fun `긴 대결의 view도 4KB 안이다`() {
        startPlaying()
        val word = "가나다라마바사아자차카타파하".repeat(3) // 42자 → 40자로
        repeat(60) { i ->
            val w = word.take(38) + (i % 10) + (i / 10)
            val seat = core.snapshot.turnPlayer!!
            submit(if (seat == 0) HOST else GUEST, w)
        }
        val v = view(GUEST)
        assertTrue(v.logFrom > 0)
        assertTrue(v.log.size <= NearbyLimits.LOG_TAIL_MAX_ENTRIES)
        for (cue in out.cues) assertTrue(cue.size <= NearbyLimits.MAX_EVENT_BYTES)
    }

    private companion object {
        const val HOST = 1
        const val GUEST = 2
        const val STRANGER = 3
        const val BANNED = "비밀금지어"
        const val SECRET_A = "없는말쿵쿵"
        const val SECRET_B = "가림말쿵쿵"
        const val SECRET_C = "끈종류쿵쿵"
    }
}
