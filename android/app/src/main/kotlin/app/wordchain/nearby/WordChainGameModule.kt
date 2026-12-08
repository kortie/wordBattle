package app.wordchain.nearby

import app.wordchain.game.GameEngine
import app.wordchain.game.MatchRules
import dev.proximity.core.api.ActionResult
import dev.proximity.core.api.GameDescriptor
import dev.proximity.core.api.GameHostContext
import dev.proximity.core.api.JoinDecision
import dev.proximity.core.api.LeaveReason
import dev.proximity.core.api.Participant
import dev.proximity.core.api.Role
import dev.proximity.core.api.Target
import dev.proximity.core.interfaces.GameModule

/**
 * BLE Proximity의 GameModule — 호스트 기기에서만 불린다(ADR-0052 §2). 콜백을 [NearbyHostCore]로 옮기기만 한다.
 *
 * - 관전자·세 번째 사람은 합류에서 거절한다(allowSpectators=false, 자리 2개).
 * - 행동은 늘 Accepted로 답한다: 버린 행동(차례 번호가 다름·형식 오류)의 까닭을 보낸 기기에 알리지 않는다 — 화면은 view로만 바뀐다.
 * - 라이브러리의 social 메시지는 설정(max_msg_per_min 0)으로 막혀 있고, 이 모듈은 받지도 않는다.
 */
internal class WordChainGameModule(
    engine: GameEngine,
    rules: () -> MatchRules,
    newSeed: () -> ULong,
) : GameModule {
    private var ctx: GameHostContext? = null

    private val output = object : HostOutput {
        override fun publishViews() {
            ctx?.publishViews()
        }

        override fun sendCue(bytes: ByteArray) {
            ctx?.sendEvent(Target.AllPlayers, bytes)
        }

        override fun schedule(delayMs: Long, token: String) {
            ctx?.schedule(delayMs, token)
        }

        override fun cancel(token: String) {
            ctx?.cancel(token)
        }

        override fun endSession() {
            ctx?.endSession(null)
        }
    }

    internal val core = NearbyHostCore(engine, rules, newSeed, output)

    override fun descriptor(): GameDescriptor = DESCRIPTOR

    override fun onJoinRequest(role: Role, displayName: String): JoinDecision = when {
        role != Role.Player -> JoinDecision.Refuse(REFUSE_NO_SPECTATORS)
        !core.hasFreeSeat() -> JoinDecision.Refuse(REFUSE_FULL)
        else -> JoinDecision.Admit
    }

    override fun onJoin(ctx: GameHostContext, participant: Participant) {
        this.ctx = ctx
        if (participant.role != Role.Player) return
        core.onJoin(participant.id.value, ctx.now())
    }

    override fun onAction(ctx: GameHostContext, sender: Participant, action: ByteArray): ActionResult {
        this.ctx = ctx
        core.onAction(sender.id.value, action, ctx.now())
        return ActionResult.Accepted
    }

    override fun viewFor(participant: Participant): ByteArray = core.viewFor(participant.id.value)

    override fun onTimer(ctx: GameHostContext, token: String) {
        this.ctx = ctx
        core.onTimer(token, ctx.now())
    }

    override fun onLeave(ctx: GameHostContext, participant: Participant, reason: LeaveReason) {
        this.ctx = ctx
        core.onLeave(participant.id.value, ctx.now())
    }

    override fun onSessionEnd() {
        core.onSessionEnd()
        ctx = null
    }

    companion object {
        /** 메시지 형식이 바뀌면 [NEARBY_FORMAT_VERSION]과 함께 올린다 — 다른 버전끼리는 합류 단계에서 막힌다. */
        val DESCRIPTOR = GameDescriptor(
            gameId = "com.juanstudio.wordchainbattle",
            gameVersion = NEARBY_FORMAT_VERSION,
            minCompatibleVersion = NEARBY_FORMAT_VERSION,
            minPlayers = 2,
            maxPlayers = 2,
            allowSpectators = false,
        )

        const val REFUSE_NO_SPECTATORS = 1
        const val REFUSE_FULL = 2
    }
}
