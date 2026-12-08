package app.wordchain.nearby

import app.wordchain.game.BattleDialog
import app.wordchain.game.BattleSession
import app.wordchain.game.BattleState
import app.wordchain.game.EndReason
import app.wordchain.game.GameText
import app.wordchain.game.LogEntry
import app.wordchain.game.MatchEnd
import app.wordchain.game.MatchSnapshot
import app.wordchain.game.MonotonicClock
import app.wordchain.game.NearbyBattleState
import app.wordchain.game.NearbyName
import app.wordchain.game.Notice
import app.wordchain.game.Phase
import app.wordchain.game.TimerView
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

// 대결 화면 쪽(두 기기 모두 — 호스트 기기의 화면도 라이브러리의 GameClient로 view를 받는다).
//
// - 화면 상태는 호스트가 보낸 view를 옮긴 것뿐이다. 판정·점수·차례·다음 글자를 이 기기에서 만들지 않는다.
// - 남은 시간은 마지막 view 값에서 이 기기의 단조 시계로 줄여 보이기만 한다(ADR-0052 §3). 시간 초과는 호스트 엔진이 정한다.
// - 행동에는 자리를 싣지 않는다. 차례 번호(turn)만 싣는다 — 호스트가 늦게 닿은 행동을 버린다.
// - 이 파일에는 BLE 라이브러리의 형이 없다. ProximityNearbyGateway가 라이브러리 흐름을 여기로 넘긴다.
// - 단어·메시지를 기록(logcat)하지 않는다.

internal class NearbyClientCore(
    private val clock: MonotonicClock,
    myName: String,
    /** 호스트로 행동을 보낸다(라이브러리 GameClient.sendAction). 결과는 view로만 본다. */
    private val send: (ByteArray) -> Unit,
) {
    private val _state = MutableStateFlow(NearbyBattleState(battle = BattleState(myName = myName, opponentName = GameText.NEARBY_UNKNOWN_NAME)))
    val state: StateFlow<NearbyBattleState> = _state.asStateFlow()

    private var lastSeq = -1L
    private var log: List<LogEntry> = emptyList()
    private var timerAt: Long = 0
    private var viewTimer: WireTimer? = null
    private var lastNoticeId: Int? = null
    private var dismissedNoticeId: Int? = null
    private var seenView = false

    // ───────────────────────── 라이브러리에서 ─────────────────────────

    /** 호스트의 view. 형식이 틀렸거나 앞의 것보다 오래된 view는 버린다. */
    fun onView(bytes: ByteArray) {
        val view = NearbyWire.decodeView(bytes) ?: return
        if (view.seq <= lastSeq) return
        lastSeq = view.seq
        seenView = true
        log = mergeLog(log, view.logFrom, view.log)
        viewTimer = view.timer
        timerAt = clock.nowNanos()

        val before = _state.value
        val prevSnap = before.battle.snapshot
        val notice = view.notice?.toNotice()
        val newNotice = notice != null && notice.id != lastNoticeId
        lastNoticeId = notice?.id
        val snap = MatchSnapshot(
            phase = view.phase.toPhase(),
            you = view.you,
            hits = view.hits,
            hitsToWin = view.hitsToWin,
            round = view.round,
            turn = view.turn,
            turnPlayer = view.turnPlayer,
            nextChars = view.nextChars,
            timer = view.timer?.let { TimerView(it.remainingMs, it.limitMs, it.warning) },
            log = log,
            notice = notice?.takeIf { it.id != dismissedNoticeId },
            end = view.end?.let { MatchEnd(it.reason, it.winner) },
        )

        // 입력창 비우기(한 기기 대결과 같은 때): 새 대결, 내 단어가 받아들여짐, 입력을 지우는 거절 안내.
        val newMatch = snap.end == null && snap.phase != Phase.Waiting &&
            (prevSnap.end != null || prevSnap.phase == Phase.Waiting)
        val myWordAccepted = view.turn != prevSnap.turn && log.lastOrNull().let { it is LogEntry.Word && it.player == view.you }
        val rejectClears = newNotice && notice is Notice.Rejected && GameText.reject(notice.reason).clearInput
        val clearInput = newMatch || myWordAccepted || rejectClears || (snap.end != null && prevSnap.end == null)

        val dialog = when {
            snap.end != null -> null
            before.battle.dialog == BattleDialog.GiveUp && snap.turn != prevSnap.turn -> null
            else -> before.battle.dialog
        }
        _state.value = before.copy(
            battle = before.battle.copy(
                snapshot = snap,
                input = if (clearInput) "" else before.battle.input,
                inputResetCount = if (clearInput) before.battle.inputResetCount + 1 else before.battle.inputResetCount,
                dialog = dialog,
            ),
            rematch = view.rematch,
        )
    }

    /** 연출용 event. 화면 상태는 view가 정하므로 형식만 확인하고 버린다(풍선·말풍선은 view의 기록에서 그린다). */
    fun onCue(bytes: ByteArray) {
        NearbyWire.decodeCue(bytes)
    }

    /** 참가자 목록이 바뀌었다. 상대의 이름은 받은 글을 그대로 쓰지 않는다(동물 번호로 찾거나 "친구" — ADR-0056 §3). */
    fun onParticipants(opponentRawName: String?) {
        _state.value = _state.value.let { st ->
            st.copy(
                opponentPresent = opponentRawName != null,
                battle = if (opponentRawName != null) {
                    st.battle.copy(opponentName = NearbyName.displayForReceived(opponentRawName))
                } else {
                    st.battle
                },
            )
        }
    }

    /** 호스트와의 연결이 잠깐 끊겼다/다시 이어졌다. 끊긴 동안 행동을 보내지 않고 남은 시간도 줄이지 않는다. */
    fun onPaused(paused: Boolean) {
        if (!paused) timerAt = clock.nowNanos()
        _state.value = _state.value.copy(reconnecting = paused)
    }

    /**
     * 세션이 끝났다(상대가 나감·연결이 끊김·호스트가 끝냄). 대결이 끝나기 전이면 승자 없이 "연결이 끊겨서" 끝으로 보인다
     * (ADR-0052 §4). 이미 끝난 대결의 결과는 그대로 둔다.
     */
    fun onSessionEnded() {
        val st = _state.value
        val snap = st.battle.snapshot
        val ended = if (snap.end == null) {
            snap.copy(phase = Phase.Ended, end = MatchEnd(EndReason.Disconnected, null), turnPlayer = null, timer = null, notice = null)
        } else {
            snap.copy(phase = Phase.Ended, timer = null)
        }
        _state.value = st.copy(
            battle = st.battle.copy(snapshot = ended, dialog = null),
            reconnecting = false,
            opponentPresent = false,
            sessionOver = true,
        )
    }

    /** 한 번이라도 view를 받았나(세션에 들어간 뒤 첫 화면). */
    val hasView: Boolean get() = seenView

    // ───────────────────────── 화면에서 (BattleSession과 같은 이름) ─────────────────────────

    fun onInputChange(text: String) {
        if (text.length > BattleSession.MAX_INPUT_UTF16) return
        val st = _state.value
        val notice = st.battle.snapshot.notice
        val clearNotice = text != st.battle.input && notice != null
        if (clearNotice) dismissedNoticeId = notice?.id
        _state.value = st.copy(
            battle = st.battle.copy(
                input = text,
                snapshot = if (clearNotice) st.battle.snapshot.copy(notice = null) else st.battle.snapshot,
            ),
        )
    }

    fun submit() {
        val st = _state.value
        if (!canAct(st) || st.battle.dialog != null || st.battle.input.isEmpty()) return
        send(NearbyWire.encodeAction(NearbyAction.SubmitWord(st.battle.snapshot.turn, st.battle.input)))
    }

    fun requestGiveUp() {
        if (!canAct(_state.value)) return
        updateBattle { it.copy(dialog = BattleDialog.GiveUp) }
    }

    fun confirmGiveUp() {
        val st = _state.value
        updateBattle { it.copy(dialog = null) }
        if (st.battle.dialog != BattleDialog.GiveUp || !canAct(st)) return
        send(NearbyWire.encodeAction(NearbyAction.GiveUpTurn(st.battle.snapshot.turn)))
    }

    fun requestForfeit() {
        val st = _state.value
        val phase = st.battle.snapshot.phase
        if (st.sessionOver || phase == Phase.Ended || phase == Phase.Waiting) return
        updateBattle { it.copy(dialog = BattleDialog.Forfeit) }
    }

    fun confirmForfeit() {
        val st = _state.value
        updateBattle { it.copy(dialog = null) }
        if (st.battle.dialog != BattleDialog.Forfeit || st.battle.snapshot.end != null || st.sessionOver) return
        send(NearbyWire.encodeAction(NearbyAction.Forfeit))
    }

    fun dismissDialog() {
        updateBattle { it.copy(dialog = null) }
    }

    fun rematch() {
        val st = _state.value
        if (st.sessionOver || st.reconnecting || !st.opponentPresent || st.battle.snapshot.phase != Phase.Ended) return
        if (st.rematch.getOrElse(st.battle.snapshot.you) { false }) return
        send(NearbyWire.encodeAction(NearbyAction.RematchReady))
    }

    /** 화면 시계. 남은 시간을 단조 시계로 줄여 보인다(표시만). */
    fun onFrame() {
        val st = _state.value
        val t = viewTimer ?: return
        if (st.reconnecting || st.sessionOver || st.battle.snapshot.phase != Phase.Playing) return
        val elapsedMs = ((clock.nowNanos() - timerAt) / NANOS_PER_MS).coerceAtLeast(0)
        val remaining = (t.remainingMs - elapsedMs).coerceAtLeast(0)
        val shown = st.battle.snapshot.timer ?: return
        if (shown.remainingMs == remaining) return
        updateBattle { it.copy(snapshot = it.snapshot.copy(timer = shown.copy(remainingMs = remaining))) }
    }

    private fun canAct(st: NearbyBattleState): Boolean = !st.reconnecting && !st.sessionOver && st.battle.canSubmit

    private inline fun updateBattle(f: (BattleState) -> BattleState) {
        _state.value = _state.value.let { it.copy(battle = f(it.battle)) }
    }

    private fun WireNotice.toNotice(): Notice = when (this) {
        // 숨김 사유의 단어는 호스트가 싣지 않는다. 실려 와도 문구 표가 다시 보이지 않는 사유면 버린다(ADR-0020·0024).
        is WireNotice.Rejected -> Notice.Rejected(id, reason, word?.takeIf { GameText.reject(reason).mayRedisplayWord })
        is WireNotice.NotYourTurn -> Notice.NotYourTurn(id)
    }

    companion object {
        private const val NANOS_PER_MS = 1_000_000L

        private fun WirePhase.toPhase(): Phase = when (this) {
            WirePhase.Waiting -> Phase.Waiting
            WirePhase.Playing -> Phase.Playing
            WirePhase.Presenting -> Phase.Presenting
            WirePhase.Ended -> Phase.Ended
        }

        /**
         * 기록 잇기: view에는 끝부분만 온다([NearbyView.logFrom]부터). 0부터면 통째로 바꾸고, 이어지면 그 자리부터 바꾸고,
         * 사이가 비면(오래 끊겼다) 받은 끝부분만 둔다.
         */
        internal fun mergeLog(current: List<LogEntry>, from: Int, tail: List<LogEntry>): List<LogEntry> = when {
            from <= 0 -> tail
            from <= current.size -> current.subList(0, from) + tail
            else -> tail
        }
    }
}
