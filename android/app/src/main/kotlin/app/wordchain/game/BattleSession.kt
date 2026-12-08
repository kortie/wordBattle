package app.wordchain.game

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

/** 단조 시계(벽시계가 아니다 — architecture.md §12.3 "Tick"). 시험에서는 가짜 시계를 넣는다. */
fun interface MonotonicClock {
    fun nowNanos(): Long
}

/** 대결 중 한 번 더 묻는 창. 떠 있는 동안에도 시간은 흐른다(ADR-0008). */
enum class BattleDialog { GiveUp, Forfeit }

data class BattleState(
    val snapshot: MatchSnapshot = MatchSnapshot(),
    /** 입력 중인 글자. 화면 밖에 두어 회전해도 남는다. */
    val input: String = "",
    /** 프로그램이 입력창을 비울 때마다 는다(조합 상태도 함께 끝내도록 — ADR-0042 §1의 3). */
    val inputResetCount: Int = 0,
    val dialog: BattleDialog? = null,
    val myName: String = "",
    val opponentName: String = GameText.AI_NAME,
    /** AI가 앉은 자리(AI 대결이 아니면 null). */
    val aiSeat: Int? = null,
    /** 엔진 오류로 대결을 이어 갈 수 없다. */
    val error: Boolean = false,
) {
    /** AI 차례이고 입력을 받는 구간이면 "AI가 생각 중이에요…"를 보인다. */
    val aiThinking: Boolean
        get() = aiSeat != null && snapshot.phase == Phase.Playing && snapshot.turnPlayer == aiSeat

    val canSubmit: Boolean get() = !error && snapshot.isMyTurn

    fun nameOf(player: Int): String = if (player == snapshot.you) myName else opponentName
}

sealed interface StartOutcome {
    data object Started : StartOutcome

    /** 시작 단어 후보가 없다 — 설정 화면으로 돌아가 안내한다(ffi-contract §6.1). */
    data object NoStartWord : StartOutcome

    data object Failed : StartOutcome
}

/**
 * 대결 진행(한 기기·AI 대결). 엔진 호출, 응답 접기, Tick 시계, 연출 구간, 확인 창을 맡는다.
 * 판정은 하지 않는다. 화면 스레드 한 곳에서만 부른다.
 */
class BattleSession(
    private val engine: GameEngine,
    private val clock: MonotonicClock,
) {
    private val _state = MutableStateFlow(BattleState())
    val state: StateFlow<BattleState> = _state.asStateFlow()

    private var lastFrameNanos: Long? = null
    private var carryNanos: Long = 0
    private var presentUntilNanos: Long = 0
    private var paused = false

    /** 같은 설정으로 다시 하기용. */
    var lastSettings: AiMatchSettings? = null
        private set

    fun start(settings: AiMatchSettings, seed: ULong): StartOutcome {
        lastSettings = settings
        val reply = engine.startMatch(settings.toStartConfig(seed))
        if (reply is EngineReply.Failed) {
            return if (reply.code == EngineReply.CODE_NO_START_WORD) StartOutcome.NoStartWord else StartOutcome.Failed
        }
        _state.value = BattleState(
            snapshot = MatchSnapshot(you = Seats.HUMAN),
            myName = settings.myName,
            opponentName = GameText.AI_NAME,
            aiSeat = Seats.AI,
            inputResetCount = _state.value.inputResetCount + 1,
        )
        resetClock()
        apply(reply)
        return StartOutcome.Started
    }

    // ───────────────────────── 입력 ─────────────────────────

    /** 아이가 친 글자. 고치지 않는다 — 길이 상한만 둔다(ADR-0042 §1). 새 입력을 시작하면 안내를 지운다. */
    fun onInputChange(text: String) {
        if (text.length > MAX_INPUT_UTF16) return
        _state.update { st ->
            val clearNotice = text != st.input && st.notice() != null
            st.copy(
                input = text,
                snapshot = if (clearNotice) st.snapshot.copy(notice = null) else st.snapshot,
            )
        }
    }

    /** "내기". 내 차례에만 엔진으로 보낸다(ADR-0048). */
    fun submit() {
        val st = _state.value
        if (!st.canSubmit || st.dialog != null) return
        if (st.input.isEmpty()) return
        call { engine.submitWord(st.snapshot.you, st.input) }
    }

    fun requestGiveUp() {
        if (!_state.value.canSubmit) return
        _state.update { it.copy(dialog = BattleDialog.GiveUp) }
    }

    fun confirmGiveUp() {
        val st = _state.value
        _state.update { it.copy(dialog = null) }
        if (st.dialog != BattleDialog.GiveUp || !st.canSubmit) return
        call { engine.giveUpTurn(st.snapshot.you) }
    }

    fun requestForfeit() {
        val st = _state.value
        if (st.error || st.snapshot.phase == Phase.Ended || st.snapshot.phase == Phase.Waiting) return
        _state.update { it.copy(dialog = BattleDialog.Forfeit) }
    }

    /** "그만하기" — 누가 그만두는지 묻지 않는다. player는 내 자리(ADR-0048). */
    fun confirmForfeit() {
        val st = _state.value
        _state.update { it.copy(dialog = null) }
        if (st.dialog != BattleDialog.Forfeit || st.snapshot.end != null) return
        call { engine.forfeit(st.snapshot.you) }
    }

    fun dismissDialog() {
        _state.update { it.copy(dialog = null) }
    }

    // ───────────────────────── 시계 ─────────────────────────

    /** 앱이 뒤로 갔다 — tick을 보내지 않는다. */
    fun onPause() {
        paused = true
    }

    /** 앱이 돌아왔다 — 첫 간격은 버린다(쉬던 시간이 한꺼번에 들어가지 않게). */
    fun onResume() {
        paused = false
        lastFrameNanos = null
        carryNanos = 0
    }

    /**
     * 시계 한 번(코루틴이 TICK_INTERVAL_MS마다 부른다).
     * - 연출 구간: tick 없음. 끝나면 입력을 연다(대결이 끝났으면 Ended).
     * - 대결 중: 지난번 뒤로 흐른 시간을 보낸다. 한 번에 250ms 상한(넘는 시간은 버린다), ms 미만은 다음으로 넘긴다.
     * - 응답의 timer가 null이면 보내지 않는다.
     */
    fun onFrame() {
        val now = clock.nowNanos()
        val last = lastFrameNanos
        lastFrameNanos = now
        if (paused || last == null) return
        val st = _state.value
        if (st.error) return
        when (st.snapshot.phase) {
            Phase.Presenting -> if (now - presentUntilNanos >= 0) finishPresentation()
            Phase.Playing -> {
                if (st.snapshot.timer == null) return
                carryNanos += (now - last).coerceAtLeast(0)
                var elapsedMs = carryNanos / NANOS_PER_MS
                carryNanos -= elapsedMs * NANOS_PER_MS
                if (elapsedMs > MAX_TICK_MS) {
                    elapsedMs = MAX_TICK_MS
                    carryNanos = 0
                }
                if (elapsedMs > 0) call { engine.tick(elapsedMs) }
            }
            Phase.Waiting, Phase.Ended -> Unit
        }
    }

    private fun finishPresentation() {
        resetClock()
        _state.update { st ->
            val phase = if (st.snapshot.end != null) Phase.Ended else Phase.Playing
            st.copy(snapshot = st.snapshot.copy(phase = phase))
        }
    }

    private fun resetClock() {
        lastFrameNanos = clock.nowNanos()
        carryNanos = 0
    }

    // ───────────────────────── 엔진 ─────────────────────────

    private inline fun call(command: () -> EngineReply) {
        apply(command())
    }

    private fun apply(reply: EngineReply) {
        when (reply) {
            is EngineReply.Failed -> _state.update { it.copy(error = true, dialog = null) }
            is EngineReply.Ok -> {
                val before = _state.value
                val result = SnapshotFolder.fold(before.snapshot, reply)
                var snap = result.snapshot
                if (result.presentationMs > 0) {
                    presentUntilNanos = clock.nowNanos() + result.presentationMs * NANOS_PER_MS
                    snap = snap.copy(phase = Phase.Presenting)
                } else if (snap.end != null) {
                    snap = snap.copy(phase = Phase.Ended)
                }
                // 차례가 넘어가면 '모르겠어요' 창은 뜻이 없다 — 닫는다. 대결이 끝나면 모든 창을 닫는다.
                val dialog = when {
                    snap.end != null -> null
                    before.dialog == BattleDialog.GiveUp && snap.turn != before.snapshot.turn -> null
                    else -> before.dialog
                }
                _state.value = before.copy(
                    snapshot = snap,
                    input = if (result.clearInput) "" else before.input,
                    inputResetCount = if (result.clearInput) before.inputResetCount + 1 else before.inputResetCount,
                    dialog = dialog,
                )
            }
        }
    }

    private fun BattleState.notice(): Notice? = snapshot.notice

    companion object {
        /** tick 주기(100ms 이하 — architecture.md §12.3). */
        const val TICK_INTERVAL_MS = 50L

        /** 한 번에 보내는 경과 시간의 상한(ffi-contract §4.4의 3). */
        const val MAX_TICK_MS = 250L

        /** 입력창 길이 상한(UTF-16 단위 — ffi-contract §14.7 (1)). */
        const val MAX_INPUT_UTF16 = 40

        private const val NANOS_PER_MS = 1_000_000L
    }
}
