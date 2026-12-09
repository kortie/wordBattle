package app.wordchain.game

// bridge/(ffi-bridge 소유)와 game/을 잇는 단 하나의 파일.
// - bridge의 WordChainEngine·명령·이벤트를 game의 GameEngine·GameEvent로 옮긴다(값은 그대로, 판정 없음).
// - 예외는 EngineReply.Failed(code)로 바꾼다 — 화면은 code로만 나눈다.
// - 엔진 준비(사전 복사 → 라이브러리·ABI 확인 → 엔진 열기)도 여기서 bridge를 부른다.
//   .so나 사전이 없으면 앱이 죽지 않고 "엔진 준비 중"을 보인다.

import android.content.Context
import app.wordchain.bridge.AiLevel as BridgeAiLevel
import app.wordchain.bridge.AiSeat as BridgeAiSeat
import app.wordchain.bridge.AttackHit
import app.wordchain.bridge.CommandIgnored
import app.wordchain.bridge.DictionaryInstallFailure
import app.wordchain.bridge.DictionaryInstallResult
import app.wordchain.bridge.DictionaryInstaller
import app.wordchain.bridge.EngineResponse
import app.wordchain.bridge.Forfeit
import app.wordchain.bridge.GiveUpTurn
import app.wordchain.bridge.HitCause as BridgeHitCause
import app.wordchain.bridge.IgnoreReason
import app.wordchain.bridge.MatchConfig
import app.wordchain.bridge.MatchEndReason
import app.wordchain.bridge.MatchEnded
import app.wordchain.bridge.MatchStarted
import app.wordchain.bridge.ProgressCalculator
import app.wordchain.bridge.ProgressEndKind
import app.wordchain.bridge.ProgressMatchResult
import app.wordchain.bridge.ProgressOpponent
import app.wordchain.bridge.ProgressRequest
import app.wordchain.bridge.RejectReason as BridgeRejectReason
import app.wordchain.bridge.RoundReset
import app.wordchain.bridge.RuleOptions
import app.wordchain.bridge.StartMatch
import app.wordchain.bridge.SubmitWord
import app.wordchain.bridge.Tick
import app.wordchain.bridge.TimerWarning
import app.wordchain.bridge.WordAccepted
import app.wordchain.bridge.WordChainCommand
import app.wordchain.bridge.WordChainEngine
import app.wordchain.bridge.WordChainEngineException
import app.wordchain.bridge.WordChainErrorCodes
import app.wordchain.bridge.WordChainEvent
import app.wordchain.bridge.WordChainLibraryException
import app.wordchain.bridge.WordChainNative
import app.wordchain.bridge.WordChainProtocolException
import app.wordchain.bridge.WordRejected

/** bridge의 [WordChainEngine]을 [GameEngine]으로. AI 대결의 경험치 계산도 같은 엔진으로 한다(ADR-0064 §4). */
class BridgeGameEngine(private val engine: WordChainEngine) : GameEngine, ProgressPort by BridgeProgressPort(engine) {
    override fun startMatch(config: StartConfig): EngineReply = send(
        StartMatch(
            MatchConfig(
                hitsToWin = config.hitsToWin,
                bannedWords = config.bannedWords,
                bannedCategories = config.bannedCategories,
                rules = RuleOptions(
                    dueumForward = config.dueumForward,
                    dueumReverse = config.dueumReverse,
                    allowDeadEndWords = config.allowDeadEndWords,
                    allowDialect = config.allowDialect,
                    allowNorthKorean = config.allowNorthKorean,
                    allowArchaic = config.allowArchaic,
                    allowOpendictOnly = config.allowOpendictOnly,
                ),
                seed = config.seed,
                aiPlayers = config.aiPlayers.map { BridgeAiSeat(it.player, it.level.toBridge()) },
            ),
        ),
    )

    override fun submitWord(player: Int, word: String): EngineReply = send(SubmitWord(player, word))

    override fun giveUpTurn(player: Int): EngineReply = send(GiveUpTurn(player))

    override fun tick(elapsedMs: Long): EngineReply =
        send(Tick(elapsedMs.coerceIn(0L, Int.MAX_VALUE.toLong()).toInt()))

    override fun forfeit(player: Int): EngineReply = send(Forfeit(player))

    override fun close() = engine.close()

    private fun send(command: WordChainCommand): EngineReply = try {
        engine.apply(command).toReply()
    } catch (e: WordChainEngineException) {
        // NoStartWordException도 여기로 온다(code = no_start_word).
        EngineReply.Failed(e.code)
    } catch (e: WordChainProtocolException) {
        EngineReply.Failed(WordChainErrorCodes.INTERNAL_ERROR)
    } catch (e: IllegalStateException) {
        EngineReply.Failed(WordChainErrorCodes.INTERNAL_ERROR)
    } catch (e: IllegalArgumentException) {
        EngineReply.Failed(WordChainErrorCodes.INTERNAL_ERROR)
    }
}

private fun AiLevel.toBridge(): BridgeAiLevel = when (this) {
    AiLevel.Easy -> BridgeAiLevel.EASY
    AiLevel.Normal -> BridgeAiLevel.NORMAL
    AiLevel.Hard -> BridgeAiLevel.HARD
    AiLevel.Expert -> BridgeAiLevel.EXPERT
}

private fun EngineResponse.toReply(): EngineReply.Ok = EngineReply.Ok(
    events = events.map { it.toGameEvent() },
    timer = timer?.let { TurnTimer(it.player, it.remainingMs, it.limitMs) },
)

private fun WordChainEvent.toGameEvent(): GameEvent = when (this) {
    is MatchStarted -> GameEvent.MatchStarted(firstPlayer, startWord, nextChars, hitsToWin)
    is WordAccepted -> GameEvent.WordAccepted(player, word, nextChars, nextPlayer, deadEnd)
    is WordRejected -> GameEvent.WordRejected(player, reason.toGame(), word)
    is TimerWarning -> GameEvent.TimerWarning(player, remainingMs)
    is AttackHit -> GameEvent.AttackHit(attacker, defender, hits, cause.toGame())
    is RoundReset -> GameEvent.RoundReset(round.toInt(), firstPlayer, startWord, nextChars)
    is MatchEnded -> GameEvent.MatchEnded(winner, reason.toGame(), hits)
    is CommandIgnored -> GameEvent.CommandIgnored(player, reason.toGame())
}

private fun BridgeRejectReason.toGame(): RejectReason = when (this) {
    BridgeRejectReason.INVALID_INPUT -> RejectReason.InvalidInput
    BridgeRejectReason.TOO_SHORT -> RejectReason.TooShort
    BridgeRejectReason.WRONG_START_CHAR -> RejectReason.WrongStartChar
    BridgeRejectReason.ALREADY_USED -> RejectReason.AlreadyUsed
    BridgeRejectReason.BANNED_WORD -> RejectReason.BannedWord
    BridgeRejectReason.NOT_IN_DICTIONARY -> RejectReason.NotInDictionary
    BridgeRejectReason.NOT_NOUN -> RejectReason.NotNoun
    BridgeRejectReason.EXCLUDED_WORD_KIND -> RejectReason.ExcludedWordKind
    BridgeRejectReason.BANNED_CATEGORY -> RejectReason.BannedCategory
    BridgeRejectReason.DEAD_END_WORD -> RejectReason.DeadEndWord
    BridgeRejectReason.DEAD_END_ON_FIRST_MOVE -> RejectReason.DeadEndOnFirstMove
}

private fun BridgeHitCause.toGame(): HitCause = when (this) {
    BridgeHitCause.TIMEOUT -> HitCause.Timeout
    BridgeHitCause.GAVE_UP -> HitCause.GaveUp
}

private fun MatchEndReason.toGame(): EndReason = when (this) {
    MatchEndReason.HITS_REACHED -> EndReason.HitsReached
    MatchEndReason.FORFEIT -> EndReason.Forfeit
    MatchEndReason.NO_START_WORD -> EndReason.NoStartWord
}

private fun IgnoreReason.toGame(): IgnoredReason = when (this) {
    IgnoreReason.NOT_YOUR_TURN -> IgnoredReason.NotYourTurn
    IgnoreReason.NO_MATCH_IN_PROGRESS -> IgnoredReason.NoMatchInProgress
    IgnoreReason.AI_CONTROLLED -> IgnoredReason.AiControlled
}

// ───────────────────────── 경험치 (ffi-contract §15.3) ─────────────────────────

/**
 * bridge의 [ProgressCalculator]를 [ProgressPort]로. 값을 옮기기만 한다 — 계산은 Rust.
 * 오류(라이브러리 없음·오류 응답·계약과 다른 응답)는 null로 바꾼다: 레벨 표시만 숨기고 대결은 막지 않는다.
 */
class BridgeProgressPort(private val calculator: ProgressCalculator) : ProgressPort {
    override fun apply(totalXp: Long, outcome: MatchOutcome?): LevelProgress? = try {
        val request = ProgressRequest(
            totalXp = totalXp.coerceAtLeast(0),
            result = outcome?.let {
                ProgressMatchResult(
                    opponent = it.opponent.toBridge(),
                    end = it.end.toProgressEnd(),
                    won = it.won,
                    acceptedWords = it.acceptedWords.coerceAtLeast(0),
                )
            },
        )
        val r = calculator.progressApply(request)
        LevelProgress(r.gained, r.leveledUp, r.totalXp, r.level, r.levelXp, r.levelXpNeeded, r.maxLevel)
    } catch (e: WordChainEngineException) {
        null
    } catch (e: WordChainProtocolException) {
        null
    } catch (e: WordChainLibraryException) {
        null
    } catch (e: IllegalStateException) {
        null
    } catch (e: IllegalArgumentException) {
        null
    } catch (e: LinkageError) {
        null
    }
}

/** 엔진 없이 쓰는 경험치 계산기(제목 화면·BLE 대결). 네이티브 라이브러리를 쓸 수 없으면 null. */
fun nativeProgressPort(): ProgressPort? = try {
    BridgeProgressPort(WordChainNative.progressCalculator())
} catch (e: WordChainLibraryException) {
    null
} catch (e: LinkageError) {
    null
}

private fun MatchOpponent.toBridge(): ProgressOpponent = when (this) {
    MatchOpponent.AiEasy -> ProgressOpponent.of(BridgeAiLevel.EASY)
    MatchOpponent.AiNormal -> ProgressOpponent.of(BridgeAiLevel.NORMAL)
    MatchOpponent.AiHard -> ProgressOpponent.of(BridgeAiLevel.HARD)
    MatchOpponent.AiExpert -> ProgressOpponent.of(BridgeAiLevel.EXPERT)
    MatchOpponent.Nearby -> ProgressOpponent.NEARBY
}

private fun EndReason.toProgressEnd(): ProgressEndKind = when (this) {
    EndReason.HitsReached -> ProgressEndKind.of(MatchEndReason.HITS_REACHED)
    EndReason.Forfeit -> ProgressEndKind.of(MatchEndReason.FORFEIT)
    EndReason.NoStartWord -> ProgressEndKind.of(MatchEndReason.NO_START_WORD)
    // 엔진의 종료 사유에는 없다(BLE 화면 전용 — ADR-0052).
    EndReason.Disconnected -> ProgressEndKind.DISCONNECTED
}

// ───────────────────────── 엔진 준비 ─────────────────────────

/** 엔진 준비의 결과. 화면은 종류만 보고 문구를 고른다(개발자용 설명은 보이지 않는다). */
sealed interface EngineStartup {
    data class Ready(val engine: GameEngine) : EngineStartup

    /** 네이티브 라이브러리나 사전이 APK에 아직 없다(개발 빌드) — "엔진 준비 중". */
    data object NotBundled : EngineStartup

    /** 사전 복사·엔진 열기에 실패했다 — "어른에게 알려 주세요". */
    data object Failed : EngineStartup
}

/**
 * 사전 복사 → 라이브러리·ABI 확인 → 엔진 열기. 화면 스레드 밖에서 부른다.
 * 예외를 던지지 않는다.
 */
fun openGameEngine(context: Context, closeOpenEngine: () -> Unit): EngineStartup {
    try {
        WordChainNative.ensureLoaded()
    } catch (e: WordChainLibraryException) {
        return EngineStartup.NotBundled
    }
    val installed = DictionaryInstaller.forApp(context, closeOpenEngine).install()
    val dbFile = when (installed) {
        is DictionaryInstallResult.Ready -> installed.dbFile
        is DictionaryInstallResult.Failed ->
            return if (installed.failure == DictionaryInstallFailure.BUNDLE_MANIFEST_INVALID) {
                EngineStartup.NotBundled // 사전이 아직 번들되지 않았다
            } else {
                EngineStartup.Failed
            }
    }
    return try {
        EngineStartup.Ready(BridgeGameEngine(WordChainNative.openEngine(dbFile)))
    } catch (e: WordChainLibraryException) {
        EngineStartup.NotBundled
    } catch (e: WordChainEngineException) {
        EngineStartup.Failed
    } catch (e: WordChainProtocolException) {
        EngineStartup.Failed
    }
}
