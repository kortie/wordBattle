package app.wordchain.game

// 대결 화면 상태 하나(MatchSnapshot — architecture.md §12.11.4, ffi-contract §14.7 (2)).
// 한 기기 대결에서는 엔진 응답을 접어(fold) 만든다. ui/는 이 값만 그린다.
// 여기 있는 산수는 표시용뿐이다(남은 풍선 = hits_to_win − hits[상대]). 판정은 없다.

enum class Phase {
    /** 대결 전. */
    Waiting,

    /** 입력을 받고 시간이 흐른다. */
    Playing,

    /** 연출 구간(대결 시작·타격·판 바뀜·종료). 입력 막음, tick 없음, 남은 시간 숨김(ADR-0044 §5). */
    Presenting,

    /** 대결 끝. 결과 화면으로 간다. */
    Ended,
}

/** 채팅 기록의 한 줄. 말풍선의 글은 엔진이 준 단어뿐이다(architecture.md §12.5의 1). */
sealed interface LogEntry {
    /** 시작 단어(가운데). */
    data class Start(val word: String) : LogEntry

    /**
     * 수락된 단어(0번 왼쪽, 1번 오른쪽). [deadEnd]는 엔진의 word_accepted.dead_end 값 그대로(이을 단어가 없는 한방단어 —
     * 표시용, ADR-0063). BLE view에서는 "d":true로 실린다(ffi-contract §14.7 (2)).
     */
    data class Word(val player: Int, val word: String, val deadEnd: Boolean = false) : LogEntry

    /** 타격 시스템 줄(가운데). */
    data class Hit(val attacker: Int, val defender: Int, val cause: HitCause) : LogEntry

    /** 판 구분 줄. */
    data class Round(val round: Int) : LogEntry
}

/** 기록 밖의 안내 칸 하나(ADR-0044 §3). id가 바뀌면 새 안내다. */
sealed interface Notice {
    val id: Int

    /** 거절 안내. word는 문구 표와 엔진 값이 모두 허락할 때만 null이 아니다. */
    data class Rejected(override val id: Int, val reason: RejectReason, val word: String?) : Notice

    data class NotYourTurn(override val id: Int) : Notice
}

/** 남은 시간 표시(엔진 응답의 timer). warning은 timer_warning 이벤트에서만 켠다. */
data class TimerView(val remainingMs: Long, val limitMs: Long, val warning: Boolean) {
    /** 막대의 비율(0~1). */
    val fraction: Float get() = if (limitMs <= 0) 0f else (remainingMs.toFloat() / limitMs).coerceIn(0f, 1f)

    /** 화면의 초(올림). */
    val seconds: Int get() = ((remainingMs + 999) / 1000).toInt()
}

/** 대결 끝. shownWinner는 hits_reached일 때만 값이 있다(ADR-0027 — 기권·시작 단어 없음·끊김은 승자 표시 없음). */
data class MatchEnd(val reason: EndReason, val shownWinner: Int?)

data class MatchSnapshot(
    val phase: Phase = Phase.Waiting,
    /** 이 기기의 자리(AI 대결은 0). */
    val you: Int = 0,
    val hits: List<Int> = listOf(0, 0),
    val hitsToWin: Int = 0,
    val round: Int = 0,
    /** 차례 번호. 차례가 바뀔 때마다 1씩 는다. */
    val turn: Int = 0,
    val turnPlayer: Int? = null,
    val nextChars: List<String> = emptyList(),
    val timer: TimerView? = null,
    val log: List<LogEntry> = emptyList(),
    val notice: Notice? = null,
    val end: MatchEnd? = null,
) {
    /** 선수 p의 남은 풍선 = hits_to_win − hits[상대] (표시용 산수 — architecture.md §12.4). */
    fun balloonsLeft(player: Int): Int {
        val opponentHits = hits.getOrElse(1 - player) { 0 }
        return (hitsToWin - opponentHits).coerceIn(0, hitsToWin.coerceAtLeast(0))
    }

    val isMyTurn: Boolean get() = phase == Phase.Playing && turnPlayer == you

    /**
     * "이을 낱말이 없어요" 안내를 보일 때(ADR-0063, game-rules §9.1): 내 차례이고, 기록의 마지막 줄이 **상대가 낸** 단어이며
     * 엔진이 그 단어를 한방단어라고 알려 줬다. 판정이 아니라 엔진 값의 표시다. 거절 안내가 떠 있으면 그것이 먼저다.
     */
    val deadEndHint: Boolean
        get() {
            if (!isMyTurn || end != null) return false
            val last = log.lastOrNull() as? LogEntry.Word ?: return false
            return last.deadEnd && last.player != you
        }

    /** 기록에서 센 내 자리의 수락 단어 수(경험치 요청용 — ADR-0064 §1. 판정이 아니다). */
    val myAcceptedWords: Int get() = log.count { it is LogEntry.Word && it.player == you }
}

/** 응답 하나를 접은 결과. */
data class FoldResult(
    val snapshot: MatchSnapshot,
    /** 입력창을 비운다(단어 수락, 숨김 사유 3종). */
    val clearInput: Boolean,
    /** 이번 응답이 연출을 시작하는가, 시작하면 얼마나(ms). */
    val presentationMs: Long,
)

/** 엔진 응답 → 화면 상태. 순수 함수(시험 대상). */
object SnapshotFolder {
    /** 연출 구간 길이(클라이언트 상수 — 한 구간 2초 이하, ADR-0044 §5). */
    const val PRESENT_START_MS = 1_200L
    const val PRESENT_HIT_MS = 1_600L
    const val PRESENT_END_MS = 1_800L

    fun fold(prev: MatchSnapshot, reply: EngineReply.Ok): FoldResult {
        var s = prev
        var clearInput = false
        var presentMs = 0L
        var warning = prev.timer?.warning ?: false
        var noticeId = prev.notice?.id ?: 0

        for (event in reply.events) {
            when (event) {
                is GameEvent.MatchStarted -> {
                    s = MatchSnapshot(
                        phase = Phase.Playing,
                        you = prev.you,
                        hits = listOf(0, 0),
                        hitsToWin = event.hitsToWin,
                        round = 1,
                        turn = prev.turn + 1,
                        turnPlayer = event.firstPlayer,
                        nextChars = event.nextChars,
                        log = listOf(LogEntry.Start(event.startWord)),
                    )
                    warning = false
                    clearInput = true
                    presentMs = maxOf(presentMs, PRESENT_START_MS)
                }

                is GameEvent.WordAccepted -> {
                    s = s.copy(
                        log = s.log + LogEntry.Word(event.player, event.word, event.deadEnd),
                        nextChars = event.nextChars,
                        turnPlayer = event.nextPlayer,
                        turn = s.turn + 1,
                        notice = null,
                    )
                    warning = false
                    if (event.player == s.you) clearInput = true
                }

                is GameEvent.WordRejected -> {
                    // 낸 사람(이 기기)에게만 보인다. 기록은 바뀌지 않는다(ADR-0044 §3).
                    if (event.player == s.you) {
                        val entry = GameText.reject(event.reason)
                        val shown = if (entry.mayRedisplayWord) event.word else null
                        noticeId += 1
                        s = s.copy(notice = Notice.Rejected(noticeId, event.reason, shown))
                        if (entry.clearInput) clearInput = true
                    }
                }

                is GameEvent.TimerWarning -> warning = true

                is GameEvent.AttackHit -> {
                    s = s.copy(
                        hits = event.hits,
                        log = s.log + LogEntry.Hit(event.attacker, event.defender, event.cause),
                        notice = null,
                    )
                    warning = false
                    presentMs = maxOf(presentMs, PRESENT_HIT_MS)
                }

                is GameEvent.RoundReset -> {
                    s = s.copy(
                        round = event.round,
                        log = s.log + LogEntry.Round(event.round) + LogEntry.Start(event.startWord),
                        turnPlayer = event.firstPlayer,
                        turn = s.turn + 1,
                        nextChars = event.nextChars,
                        notice = null,
                    )
                    warning = false
                    presentMs = maxOf(presentMs, PRESENT_HIT_MS)
                }

                is GameEvent.MatchEnded -> {
                    val shownWinner = if (event.reason == EndReason.HitsReached) event.winner else null
                    s = s.copy(
                        hits = event.hits,
                        end = MatchEnd(event.reason, shownWinner),
                        notice = null,
                        turnPlayer = null,
                    )
                    warning = false
                    presentMs = maxOf(presentMs, PRESENT_END_MS)
                }

                is GameEvent.CommandIgnored -> {
                    // 차례 안내만. ai_controlled·no_match_in_progress는 아이에게 보이지 않는다(§14.3).
                    if (event.player == s.you && event.reason == IgnoredReason.NotYourTurn) {
                        noticeId += 1
                        s = s.copy(notice = Notice.NotYourTurn(noticeId))
                    }
                }
            }
        }

        val timer = reply.timer
        s = if (timer == null) {
            s.copy(timer = null)
        } else {
            s.copy(
                timer = TimerView(timer.remainingMs, timer.limitMs, warning),
                // 차례는 엔진의 timer.player가 진실이다.
                turnPlayer = if (s.end == null) timer.player else s.turnPlayer,
            )
        }
        return FoldResult(s, clearInput, presentMs)
    }
}
