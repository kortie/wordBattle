package app.wordchain.game

import android.content.Intent
import kotlinx.coroutines.flow.MutableStateFlow

/**
 * 시험용 가짜 게이트웨이(BLE 라이브러리 없음). 합류 단계는 시험이 [lobby]에 직접 넣고,
 * 대결 상태는 [battle]에 넣거나 [onAction]으로 진짜 화면 쪽 코어에 잇는다. 부른 것을 [calls]에 적는다.
 */
class FakeNearbyGateway(
    override val requiredPermissions: List<String> = listOf(
        "android.permission.BLUETOOTH_SCAN",
        "android.permission.BLUETOOTH_ADVERTISE",
        "android.permission.BLUETOOTH_CONNECT",
    ),
) : NearbyMatchGateway {
    override val lobby = MutableStateFlow<NearbyLobby>(NearbyLobby.Preparing)
    override val battle = MutableStateFlow<NearbyBattleState?>(null)

    val calls = mutableListOf<String>()
    var closed = false
        private set

    /** 대결 동작을 받을 곳(없으면 적기만 한다). */
    var onAction: (String) -> Unit = {}

    private fun record(name: String) {
        calls += name
        onAction(name)
    }

    override fun refreshRadio(permanentlyDenied: Boolean) = record("refreshRadio:$permanentlyDenied")

    override fun enableBluetoothIntent(): Intent? {
        record("enableBluetooth")
        return null
    }

    override fun createRoom() = record("createRoom")

    override fun accept() = record("accept")

    override fun decline() = record("decline")

    override fun cancel() = record("cancel")

    override fun retry() = record("retry")

    override fun openCodeEntry() = record("openCodeEntry")

    override fun closeCodeEntry() = record("closeCodeEntry")

    /** 번호 자체는 적지 않는다(시험 기록에도 번호를 남기지 않는 습관). */
    override fun joinWithCode(code: String) = record("joinWithCode")

    override fun answerCodeJoin(accept: Boolean) = record("answerCodeJoin:$accept")

    override fun onInputChange(text: String) = record("input")

    override fun submit() = record("submit")

    override fun requestGiveUp() = record("requestGiveUp")

    override fun confirmGiveUp() = record("confirmGiveUp")

    override fun requestForfeit() = record("requestForfeit")

    override fun confirmForfeit() = record("confirmForfeit")

    override fun dismissDialog() = record("dismissDialog")

    override fun rematch() = record("rematch")

    override fun leave() = record("leave")

    override fun onFrame() = record("frame")

    override fun close() {
        calls += "close"
        closed = true
    }
}
