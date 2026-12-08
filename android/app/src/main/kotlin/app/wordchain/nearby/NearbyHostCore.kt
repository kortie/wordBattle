package app.wordchain.nearby

import app.wordchain.game.EndReason
import app.wordchain.game.EngineReply
import app.wordchain.game.GameEngine
import app.wordchain.game.GameEvent
import app.wordchain.game.GameText
import app.wordchain.game.IgnoredReason
import app.wordchain.game.MatchRules
import app.wordchain.game.MatchSnapshot
import app.wordchain.game.SnapshotFolder
import app.wordchain.game.toStartConfig

// 호스트 기기의 대결 진행(ADR-0052, ffi-contract §14.7). 엔진은 이 기기에서만 돈다.
//
// - 이 파일에는 BLE 라이브러리의 형이 없다. 라이브러리의 GameModule 콜백은 WordChainGameModule이 받아 여기로 넘긴다.
//   참가자는 라이브러리가 준 번호(Int)로만 안다.
// - 자리: 먼저 들어온 참가자(호스트 자신) = 0, 다음 = 1. 행동에 자리가 없다 — 보낸 참가자로 정한다(자리 속이기 방지).
// - 판정·점수·차례·다음 글자는 엔진 응답 그대로. 화면 상태는 한 기기 대결과 같은 SnapshotFolder로 접는다.
// - 거절·차례 안내는 낸 사람의 view에만 싣는다. 숨김 사유 단어는 엔진이 null로 주고, 문구 표가 다시 보이지 않는 사유면
//   엔진이 실어 와도 싣지 않는다(한 기기 대결과 같은 방어).
// - 금지어 목록·설정·seed는 엔진에만 가고 어떤 메시지에도 싣지 않는다.
// - 단어·명령·메시지를 기록(logcat)하지 않는다.

/** 호스트 코어가 라이브러리에 부탁하는 일(WordChainGameModule이 GameHostContext로 옮긴다). */
internal interface HostOutput {
    /** 상태가 바뀌었다 — 참가자마다 view를 보낸다. */
    fun publishViews()

    /** 연출용 event를 두 기기에 보낸다. */
    fun sendCue(bytes: ByteArray)

    fun schedule(delayMs: Long, token: String)

    fun cancel(token: String)

    /** 대결을 이어 갈 수 없다(엔진 오류) — 세션을 끝낸다. 상대 기기에는 연결이 끊긴 것과 같게 보인다. */
    fun endSession()
}

internal class NearbyHostCore(
    private val engine: GameEngine,
    /** 호스트 기기의 규칙(대결을 시작할 때마다 읽는다). 금지어는 엔진으로만 간다. */
    private val rules: () -> MatchRules,
    /** 대결마다 새 seed. 어디에도 보내지 않는다. */
    private val newSeed: () -> ULong,
    private val out: HostOutput,
) {
    private val seats = arrayOfNulls<Int>(2)
    private var master = MatchSnapshot(you = NO_SEAT)
    private var phase = WirePhase.Waiting
    private val notices = arrayOfNulls<WireNotice>(2)
    private var noticeId = 0
    private var end: WireEnd? = null
    private val rematch = booleanArrayOf(false, false)

    /** view 번호. view를 보낼 때(publish)만 는다 — viewFor는 같은 상태에서 늘 같은 바이트를 낸다(라이브러리 계약). */
    private var seq = 0L
    private var published: Frozen = Frozen(0, WirePhase.Waiting, master, arrayOfNulls(2), null, listOf(false, false))
    private var lastTickAt: Long? = null
    private var lastPublishAt = 0L
    private var fatal = false

    // 연결이 잠깐 끊긴 동안 시간을 멈추는 부분(ADR-0052 §4). 라이브러리 0.1.0은 호스트의 GameModule에 "상대 링크가 잠깐
    // 끊김/다시 이어짐"을 알려 주지 않는다(유예가 지난 뒤의 onLeave만 온다) — 그래서 지금은 부르는 곳이 없다. 보고서 참고.
    private val linkDown = booleanArrayOf(false, false)
    private var pausedSince: Long? = null
    private var pausedTotalMs = 0L

    /** 시험용: 지금 대결의 화면 상태(호스트 쪽 원본). */
    internal val snapshot: MatchSnapshot get() = master
    internal val currentPhase: WirePhase get() = phase

    fun seatOf(participant: Int): Int? = seats.indexOf(participant).takeIf { it >= 0 }

    /** 새 참가자를 받을 자리가 있는가(두 자리가 차면 합류 요청을 거절한다 — 관전자 없음). */
    fun hasFreeSeat(): Boolean = seats.any { it == null }

    // ───────────────────────── 라이브러리 콜백 ─────────────────────────

    fun onJoin(participant: Int, now: Long) {
        if (fatal || seatOf(participant) != null) return
        val seat = seats.indexOfFirst { it == null }
        if (seat < 0) return // 자리가 없다(합류 검사에서 이미 막힌다) — 자리 없이 둔다
        seats[seat] = participant
        if (seats.all { it != null } && phase == WirePhase.Waiting) {
            startMatch(now)
        } else {
            publish(now)
        }
    }

    fun onAction(participant: Int, bytes: ByteArray, now: Long) {
        if (fatal) return
        val seat = seatOf(participant) ?: return
        val action = NearbyWire.decodeAction(bytes) ?: return
        when (action) {
            is NearbyAction.SubmitWord -> {
                if (!acceptsTurnAction(action.turn)) return
                handle(engine.submitWord(seat, action.word), now)
            }
            is NearbyAction.GiveUpTurn -> {
                if (!acceptsTurnAction(action.turn)) return
                handle(engine.giveUpTurn(seat), now)
            }
            NearbyAction.Forfeit -> {
                if (end != null || phase == WirePhase.Waiting || phase == WirePhase.Ended) return
                handle(engine.forfeit(seat), now)
            }
            NearbyAction.RematchReady -> {
                if (phase != WirePhase.Ended || seats.any { it == null }) return
                rematch[seat] = true
                if (rematch.all { it }) startMatch(now) else publish(now)
            }
        }
    }

    fun onLeave(participant: Int, now: Long) {
        val seat = seatOf(participant) ?: return
        seats[seat] = null
        linkDown[seat] = false
        rematch.fill(false)
        if (fatal) return
        if (matchInProgress()) {
            endByDisconnect(seat, now)
        } else {
            publish(now)
        }
    }

    fun onTimer(token: String, now: Long) {
        if (fatal) return
        when (token) {
            TOKEN_TICK -> tick(now)
            TOKEN_PRESENT -> finishPresentation(now)
            TOKEN_PAUSE_LIMIT -> pauseLimitReached(now)
        }
    }

    /** 세션이 끝났다 — 다음 세션을 위해 비운다(엔진은 앱의 것이라 닫지 않는다). */
    fun onSessionEnd() {
        seats.fill(null)
        master = MatchSnapshot(you = NO_SEAT)
        phase = WirePhase.Waiting
        notices.fill(null)
        end = null
        rematch.fill(false)
        lastTickAt = null
        linkDown.fill(false)
        pausedSince = null
        pausedTotalMs = 0
    }

    /**
     * 상대 링크가 잠깐 끊겼다/다시 이어졌다(ADR-0052 §4의 1·2행). 끊긴 동안 tick을 보내지 않는다. 한 대결에서 멈춘 시간의 합이
     * [MAX_PAUSED_TOTAL_MS]를 넘으면 그 자리의 연결 끊김으로 끝낸다.
     * 라이브러리 0.1.0에는 이 신호가 없어 지금은 시험에서만 부른다(보고서의 "어긋나는 점").
     */
    fun onLinkChanged(participant: Int, linked: Boolean, now: Long) {
        val seat = seatOf(participant) ?: return
        if (linkDown[seat] == !linked) return
        linkDown[seat] = !linked
        val anyDown = linkDown.any { it }
        if (anyDown && pausedSince == null) {
            pausedSince = now
            out.cancel(TOKEN_TICK)
            if (matchInProgress()) out.schedule((MAX_PAUSED_TOTAL_MS - pausedTotalMs).coerceAtLeast(0) + 1, TOKEN_PAUSE_LIMIT)
        } else if (!anyDown && pausedSince != null) {
            pausedTotalMs += now - (pausedSince ?: now)
            pausedSince = null
            out.cancel(TOKEN_PAUSE_LIMIT)
            if (pausedTotalMs > MAX_PAUSED_TOTAL_MS && matchInProgress()) {
                endByDisconnect(seat, now)
                return
            }
            if (phase == WirePhase.Playing) {
                lastTickAt = now
                out.schedule(TICK_MS, TOKEN_TICK)
            }
        }
    }

    /** 이 참가자에게 보낼 view. 마지막으로 보낸(publish) 상태로만 만든다 — 같은 상태면 같은 바이트. */
    fun viewFor(participant: Int): ByteArray {
        val seat = seatOf(participant)
        val f = published
        val s = f.snapshot
        val base = NearbyView(
            seq = f.seq,
            phase = f.phase,
            you = seat ?: NO_SEAT,
            hits = s.hits,
            hitsToWin = s.hitsToWin,
            round = s.round,
            turn = s.turn,
            turnPlayer = if (f.phase == WirePhase.Ended) null else s.turnPlayer,
            nextChars = s.nextChars,
            timer = if (f.phase == WirePhase.Playing) s.timer?.let { WireTimer(it.remainingMs, it.limitMs, it.warning) } else null,
            logFrom = 0,
            log = emptyList(),
            notice = seat?.let { f.notices[it] },
            end = f.end,
            rematch = f.rematch,
        )
        return NearbyWire.encodeViewWithTail(base, s.log).second
    }

    // ───────────────────────── 진행 ─────────────────────────

    private fun matchInProgress(): Boolean = end == null && (phase == WirePhase.Playing || phase == WirePhase.Presenting)

    /** 차례가 걸린 행동(제출·포기)을 엔진에 넣을까: 입력을 받는 구간이고, 보낸 기기가 본 차례 번호가 지금과 같을 때만. */
    private fun acceptsTurnAction(turn: Int): Boolean =
        phase == WirePhase.Playing && end == null && pausedSince == null && turn == master.turn

    private fun startMatch(now: Long) {
        rematch.fill(false)
        notices.fill(null)
        end = null
        val reply = engine.startMatch(rules().toStartConfig(newSeed(), aiPlayers = emptyList()))
        if (reply is EngineReply.Failed) {
            if (reply.code == EngineReply.CODE_NO_START_WORD) {
                // 시작 단어가 없다 — 승자 없이 끝(ADR-0027). 호스트의 설정 문제라 다시 하기를 해도 같다.
                end = WireEnd(EndReason.NoStartWord, null)
                phase = WirePhase.Ended
                publish(now)
            } else {
                fail()
            }
            return
        }
        master = MatchSnapshot(you = NO_SEAT, turn = master.turn)
        pausedTotalMs = 0
        handle(reply, now)
    }

    private fun handle(reply: EngineReply, now: Long) {
        when (reply) {
            is EngineReply.Failed -> fail()
            is EngineReply.Ok -> {
                apply(reply, now)
                publish(now)
            }
        }
    }

    /** 응답 하나를 접는다. 연출 event를 보내고 안내를 자리별로 나눈다. publish는 부르는 쪽이 한다. */
    private fun apply(reply: EngineReply.Ok, now: Long, disconnected: Boolean = false) {
        val nextSeq = seq + 1
        for (event in reply.events) {
            when (event) {
                is GameEvent.WordRejected -> {
                    val shown = event.word?.takeIf { GameText.reject(event.reason).mayRedisplayWord }
                    notices[event.player] = WireNotice.Rejected(++noticeId, event.reason, shown)
                }
                is GameEvent.CommandIgnored ->
                    if (event.reason == IgnoredReason.NotYourTurn) notices[event.player] = WireNotice.NotYourTurn(++noticeId)
                is GameEvent.WordAccepted, is GameEvent.AttackHit, is GameEvent.RoundReset,
                is GameEvent.MatchEnded, is GameEvent.MatchStarted,
                -> notices.fill(null)
                is GameEvent.TimerWarning -> Unit
            }
            // 연결 끊김으로 끝낼 때는 연출 event도 "disconnected"·승자 없음으로 보낸다(엔진에는 forfeit으로 넣었다).
            val cue = if (disconnected && event is GameEvent.MatchEnded) event.copy(winner = null, reason = EndReason.Disconnected) else event
            NearbyWire.encodeCue(nextSeq, cue)?.let(out::sendCue)
        }
        val result = SnapshotFolder.fold(master, reply)
        master = result.snapshot
        master.end?.let { e -> if (end == null) end = WireEnd(e.reason, e.shownWinner) }
        when {
            result.presentationMs > 0 -> {
                phase = WirePhase.Presenting
                out.cancel(TOKEN_TICK)
                out.schedule(result.presentationMs, TOKEN_PRESENT)
            }
            end != null -> {
                phase = WirePhase.Ended
                out.cancel(TOKEN_TICK)
            }
        }
        if (phase == WirePhase.Waiting) phase = WirePhase.Playing
        lastTickAt = lastTickAt ?: now
    }

    private fun finishPresentation(now: Long) {
        if (phase != WirePhase.Presenting) return
        phase = if (end != null) WirePhase.Ended else WirePhase.Playing
        if (phase == WirePhase.Playing) {
            lastTickAt = now
            if (pausedSince == null) out.schedule(TICK_MS, TOKEN_TICK)
        }
        publish(now)
    }

    /**
     * 시간 한 번(호스트 기기의 단조 시계 — 라이브러리 타이머로 TICK_MS마다). 지난번 뒤로 흐른 시간을 엔진에 보낸다.
     * 한 번에 [MAX_TICK_MS] 상한(넘는 시간은 버린다 — 한 기기 대결과 같다). 상태가 바뀌면 view를 보내고,
     * 차례 중에는 [VIEW_REFRESH_MS]마다 보낸다.
     */
    private fun tick(now: Long) {
        if (phase != WirePhase.Playing || pausedSince != null) return
        val last = lastTickAt ?: now
        lastTickAt = now
        val elapsed = (now - last).coerceIn(0, MAX_TICK_MS)
        if (elapsed > 0) {
            when (val reply = engine.tick(elapsed)) {
                is EngineReply.Failed -> return fail()
                is EngineReply.Ok -> {
                    if (reply.events.isEmpty()) {
                        master = SnapshotFolder.fold(master, reply).snapshot
                    } else {
                        apply(reply, now)
                        publish(now)
                    }
                }
            }
        }
        if (phase == WirePhase.Playing) {
            if (now - lastPublishAt >= VIEW_REFRESH_MS) publish(now)
            out.schedule(TICK_MS, TOKEN_TICK)
        }
    }

    private fun pauseLimitReached(now: Long) {
        val since = pausedSince ?: return
        if (pausedTotalMs + (now - since) <= MAX_PAUSED_TOTAL_MS) return
        val seat = linkDown.indexOfFirst { it }.takeIf { it >= 0 } ?: return
        endByDisconnect(seat, now)
    }

    /** 연결이 끊겨 끝낸다: 떠난 자리의 forfeit을 엔진에 넣고, 화면에는 승자 없이 "disconnected"(ADR-0052 §4, 표 N5). */
    private fun endByDisconnect(seat: Int, now: Long) {
        val reply = engine.forfeit(seat)
        if (reply is EngineReply.Ok) apply(reply, now, disconnected = true) else return fail()
        end = WireEnd(EndReason.Disconnected, null)
        phase = WirePhase.Ended
        out.cancel(TOKEN_PRESENT)
        out.cancel(TOKEN_TICK)
        out.cancel(TOKEN_PAUSE_LIMIT)
        pausedSince = null
        publish(now)
    }

    private fun fail() {
        fatal = true
        out.cancel(TOKEN_TICK)
        out.cancel(TOKEN_PRESENT)
        out.endSession()
    }

    private fun publish(now: Long) {
        seq += 1
        lastPublishAt = now
        published = Frozen(seq, phase, master, notices.copyOf(), end, rematch.toList())
        out.publishViews()
    }

    /** 보낸 순간의 상태(viewFor가 읽는다). */
    private class Frozen(
        val seq: Long,
        val phase: WirePhase,
        val snapshot: MatchSnapshot,
        val notices: Array<WireNotice?>,
        val end: WireEnd?,
        val rematch: List<Boolean>,
    )

    companion object {
        /** 자리가 없는 참가자(일어나지 않아야 한다 — 합류 검사가 막는다). */
        const val NO_SEAT = -1

        /** tick 주기(100ms 이하 — architecture.md §12.3). */
        const val TICK_MS = 100L

        /** 한 번에 보내는 경과 시간의 상한(ffi-contract §4.4의 3). */
        const val MAX_TICK_MS = 250L

        /** 차례 중 view 재전송 주기(ADR-0052 §3). */
        const val VIEW_REFRESH_MS = 2_000L

        /** 한 대결에서 끊김으로 멈춘 시간의 합 상한(ADR-0052 §4). */
        const val MAX_PAUSED_TOTAL_MS = 30_000L

        const val TOKEN_TICK = "tick"
        const val TOKEN_PRESENT = "present"
        const val TOKEN_PAUSE_LIMIT = "pause_limit"
    }
}
