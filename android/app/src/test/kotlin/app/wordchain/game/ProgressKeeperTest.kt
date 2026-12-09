package app.wordchain.game

import app.wordchain.bridge.FakeProgressCalculator
import app.wordchain.bridge.ProgressEndKind
import app.wordchain.bridge.ProgressOpponent
import app.wordchain.bridge.ProgressResponse
import app.wordchain.bridge.WordChainJson
import kotlin.random.Random
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * 경험치 요청 만들기·저장(ADR-0064 §4, 시험 표 "Kotlin(JVM)"). 계산은 가짜 계산기가 대본대로 답한다 —
 * 여기서 확인하는 것은 Kotlin이 보내는 값과 저장하는 값뿐이다.
 */
class ProgressKeeperTest {
    private val backend = MapBackend()
    private val store = ProfileStore(backend, Random(1))
    private val keeper = ProgressKeeper(store)
    private val fake = FakeProgressCalculator()
    private val port = BridgeProgressPort(fake)

    private fun response(total: Long, gained: Int = 0, level: Int = 3, levelUp: Boolean = false) =
        ProgressResponse(gained, levelUp, total, level, 10, 80, false)

    /** 끝난 대결: 기록에 내 단어 [mine]개, 상대 단어 [theirs]개. */
    private fun ended(
        you: Int,
        reason: EndReason,
        winner: Int?,
        mine: Int,
        theirs: Int,
        turn: Int = 9,
    ): MatchSnapshot {
        val log = buildList<LogEntry> {
            add(LogEntry.Start("기차"))
            repeat(mine) { add(LogEntry.Word(you, "내$it")) }
            repeat(theirs) { add(LogEntry.Word(1 - you, "상$it")) }
            add(LogEntry.Hit(you, 1 - you, HitCause.Timeout))
        }
        return MatchSnapshot(phase = Phase.Ended, you = you, log = log, turn = turn, end = MatchEnd(reason, winner))
    }

    @Test
    fun aiWin_sendsOpponentEndWonAndMyWordsOnly_thenSavesTotal() {
        store.saveXp(120)
        fake.enqueueJson("""{"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false}""")
        val r = keeper.record("m1", ended(0, EndReason.HitsReached, 0, mine = 6, theirs = 5), MatchOpponent.AiHard, port)
        val req = fake.received.single()
        assertEquals(120L, req.totalXp)
        val result = req.result!!
        assertEquals(ProgressOpponent.AI_HARD, result.opponent)
        assertEquals(ProgressEndKind.HITS_REACHED, result.end)
        assertTrue(result.won)
        assertEquals(6, result.acceptedWords)
        // 계약 §15.3의 요청 예시와 글자 그대로 같다.
        assertEquals(
            """{"total_xp":120,"result":{"opponent":"ai_hard","end":"hits_reached","won":true,"accepted_words":6}}""",
            WordChainJson.encodeProgressRequest(req),
        )
        assertEquals(167L, store.loadXp())
        assertEquals(47, r!!.progress!!.gained)
        assertEquals(3, keeper.state.value.current!!.level)
    }

    @Test
    fun everyEndKind_andWinOrLoss_andOpponent_areMapped() {
        val ends = mapOf(
            EndReason.HitsReached to ProgressEndKind.HITS_REACHED,
            EndReason.Forfeit to ProgressEndKind.FORFEIT,
            EndReason.NoStartWord to ProgressEndKind.NO_START_WORD,
            EndReason.Disconnected to ProgressEndKind.DISCONNECTED,
        )
        val opponents = mapOf(
            MatchOpponent.AiEasy to ProgressOpponent.AI_EASY,
            MatchOpponent.AiNormal to ProgressOpponent.AI_NORMAL,
            MatchOpponent.AiHard to ProgressOpponent.AI_HARD,
            MatchOpponent.AiExpert to ProgressOpponent.AI_EXPERT,
            MatchOpponent.Nearby to ProgressOpponent.NEARBY,
        )
        var n = 0
        for ((reason, wireEnd) in ends) for ((opp, wireOpp) in opponents) for (you in 0..1) for (iWin in listOf(true, false)) {
            val winner = if (reason == EndReason.HitsReached) (if (iWin) you else 1 - you) else null
            fake.enqueue(response(0))
            keeper.record("k$n", ended(you, reason, winner, mine = 2, theirs = 3), opp, port)
            val res = fake.received.last().result!!
            assertEquals(wireEnd, res.end)
            assertEquals(wireOpp, res.opponent)
            assertEquals(reason == EndReason.HitsReached && iWin, res.won)
            assertEquals(2, res.acceptedWords)
            n++
        }
        assertEquals(n, fake.received.size)
    }

    @Test
    fun aiLevel_toOpponent_coversAllFour() {
        assertEquals(
            listOf(MatchOpponent.AiEasy, MatchOpponent.AiNormal, MatchOpponent.AiHard, MatchOpponent.AiExpert),
            AiLevel.entries.map { MatchOpponent.of(it) },
        )
    }

    @Test
    fun sameMatch_isRecordedOnce() {
        fake.enqueue(response(20, gained = 20))
        val snap = ended(0, EndReason.HitsReached, 0, 5, 4)
        val first = keeper.record("same", snap, MatchOpponent.AiEasy, port)
        val again = keeper.record("same", snap, MatchOpponent.AiEasy, port)
        assertSame(first, again)
        assertEquals(1, fake.received.size)
        assertEquals(20L, store.loadXp())
    }

    @Test
    fun notEnded_orNotStarted_isIgnored() {
        assertNull(keeper.record("a", MatchSnapshot(phase = Phase.Playing, log = listOf(LogEntry.Start("기차"))), MatchOpponent.AiEasy, port))
        assertNull(keeper.record("b", MatchSnapshot(phase = Phase.Ended, end = MatchEnd(EndReason.Disconnected, null)), MatchOpponent.Nearby, port))
        assertTrue(fake.received.isEmpty())
    }

    @Test
    fun bridgeError_doesNotSave_andHidesSection_butDoesNotThrow() {
        store.saveXp(100)
        fake.enqueueError("internal_error")
        val r = keeper.record("e", ended(0, EndReason.HitsReached, 0, 3, 3), MatchOpponent.AiNormal, port)
        assertNotNull(r)
        assertNull(r!!.progress)
        assertEquals(100L, store.loadXp())
    }

    @Test
    fun noCalculator_doesNotSave() {
        store.saveXp(100)
        val r = keeper.record("n", ended(0, EndReason.HitsReached, 0, 3, 3), MatchOpponent.AiNormal, null)
        assertNull(r!!.progress)
        assertEquals(100L, store.loadXp())
        keeper.refresh(null)
        assertNull(keeper.state.value.current)
    }

    @Test
    fun bleGuest_countsOwnSeat() {
        fake.enqueue(response(6, gained = 6))
        keeper.record("g", ended(1, EndReason.HitsReached, 0, mine = 3, theirs = 7), MatchOpponent.Nearby, port)
        val res = fake.received.single().result!!
        assertEquals(3, res.acceptedWords)
        assertFalse(res.won)
        assertEquals(ProgressOpponent.NEARBY, res.opponent)
    }

    @Test
    fun refresh_asksWithNullResult() {
        store.saveXp(167)
        fake.enqueue(response(167))
        keeper.refresh(port)
        assertNull(fake.received.single().result)
        assertEquals(167L, fake.received.single().totalXp)
        assertEquals(
            """{"total_xp":167,"result":null}""",
            WordChainJson.encodeProgressRequest(fake.received.single()),
        )
    }

    @Test
    fun levelUp_celebratesOnce() {
        fake.enqueue(response(40, gained = 20, level = 2, levelUp = true))
        keeper.record("u", ended(0, EndReason.HitsReached, 0, 5, 4), MatchOpponent.AiEasy, port)
        assertTrue(keeper.recordFor("u")!!.celebrationPending)
        keeper.celebrationShown("u")
        assertFalse(keeper.recordFor("u")!!.celebrationPending)
        assertNull(keeper.recordFor("other"))
    }

    @Test
    fun reset_clearsXp_andAsksAgain() {
        store.saveXp(500)
        fake.enqueue(ProgressResponse(0, false, 0, 1, 0, 40, false))
        keeper.reset(port)
        assertEquals(0L, fake.received.single().totalXp)
        assertFalse("xp_total" in backend.map)
        assertEquals(1, keeper.state.value.current!!.level)
        assertNull(keeper.state.value.lastMatch)
    }

    @Test
    fun brokenStoredValue_isSentAsZero() {
        backend.map["xp_total"] = "깨짐"
        fake.enqueue(response(0))
        keeper.refresh(port)
        assertEquals(0L, fake.received.single().totalXp)
    }

    @Test
    fun levelProgress_toString_hidesNumbers() {
        val p = LevelProgress(47, false, 167, 3, 67, 80, false)
        assertFalse(p.toString().contains("167"))
        assertEquals(67f / 80f, p.fraction, 0.0001f)
        assertEquals(1f, LevelProgress(0, false, 1_000_000, 99, 0, 0, true).fraction, 0f)
    }
}
