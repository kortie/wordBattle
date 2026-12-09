package app.wordchain.game

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

// 경험치·레벨의 화면 쪽 보관자(ADR-0064 §4). **계산하지 않는다.**
// - 끝난 MatchSnapshot에서 요청(종료 사유·승패·내 수락 단어 수·상대)을 만들어 대결마다 한 번 Rust에 묻고,
//   응답의 total_xp를 profile의 xp_total에 저장한다. 레벨·막대 값은 응답을 그대로 들고 있을 뿐이다.
// - 한 기기 대결과 BLE 대결(호스트·들어온 기기)이 같은 길이다 — MatchSnapshot만 본다.
// - BLE로 아무것도 보내지 않는다. 경험치·레벨을 로그에 쓰지 않는다.

/** 대결 하나에 대해 기록한 것. [key]는 대결을 가리키는 값(같은 대결을 두 번 기록하지 않게). */
data class RecordedMatch(
    val key: Any,
    val end: EndReason,
    /** Rust의 응답. 오류였으면 null(결과 화면의 경험치 구역을 숨긴다). */
    val progress: LevelProgress?,
    /** 레벨업 색종이를 아직 보이지 않았다(결과 화면에서 한 번만 — 회전해도 다시 하지 않는다). */
    val celebrationPending: Boolean,
) {
    override fun toString(): String = "RecordedMatch(end=$end, <hidden>)"
}

data class ProgressState(
    /** 제목 화면의 레벨 칩. 계산기를 쓸 수 없으면 null(칩을 숨긴다). */
    val current: LevelProgress? = null,
    /** 마지막으로 기록한 대결. */
    val lastMatch: RecordedMatch? = null,
)

class ProgressKeeper(private val store: ProfileStore) {
    private val _state = MutableStateFlow(ProgressState())
    val state: StateFlow<ProgressState> = _state.asStateFlow()

    /** 지금 레벨만 묻는다(result = null). 제목 화면의 칩. */
    fun refresh(port: ProgressPort?) {
        val p = port?.apply(store.loadXp(), null)
        _state.update { it.copy(current = p) }
    }

    /**
     * 끝난 대결을 한 번 기록한다. 끝나지 않았거나 시작하지 않은 대결(기록이 비었다)은 무시한다.
     * 같은 [key]로 다시 부르면 아무것도 하지 않고 앞의 기록을 돌려준다(같은 종료 상태를 두 번 접어도 한 번만).
     */
    fun record(key: Any, snapshot: MatchSnapshot, opponent: MatchOpponent, port: ProgressPort?): RecordedMatch? {
        val end = snapshot.end ?: return null
        if (snapshot.log.isEmpty()) return null
        _state.value.lastMatch?.let { if (it.key == key) return it }
        val outcome = MatchOutcome(
            opponent = opponent,
            end = end.reason,
            won = end.shownWinner != null && end.shownWinner == snapshot.you,
            acceptedWords = snapshot.myAcceptedWords,
        )
        val p = port?.apply(store.loadXp(), outcome)
        if (p != null) store.saveXp(p.totalXp)
        val recorded = RecordedMatch(key, end.reason, p, celebrationPending = p?.leveledUp == true)
        _state.update { st -> st.copy(current = p ?: st.current, lastMatch = recorded) }
        return recorded
    }

    /** [key]의 대결 기록(결과 화면용). 아직 기록하지 않았거나 다른 대결이면 null. */
    fun recordFor(key: Any): RecordedMatch? = _state.value.lastMatch?.takeIf { it.key == key }

    /** 레벨업 색종이를 보였다. */
    fun celebrationShown(key: Any) {
        _state.update { st ->
            val m = st.lastMatch
            if (m != null && m.key == key) st.copy(lastMatch = m.copy(celebrationPending = false)) else st
        }
    }

    /** "처음으로 되돌리기": 누적 경험치를 지우고 칩을 다시 묻는다. */
    fun reset(port: ProgressPort?) {
        store.clearXp()
        _state.value = ProgressState()
        refresh(port)
    }
}
