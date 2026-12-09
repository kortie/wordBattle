package app.wordchain.ui

import android.app.Activity
import android.content.Context
import android.content.ContextWrapper
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.provider.Settings
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalView
import androidx.core.app.ActivityCompat
import androidx.core.content.ContextCompat
import app.wordchain.game.AiLevel
import app.wordchain.game.EndReason
import app.wordchain.game.GameText
import app.wordchain.game.NearbyBattleState
import app.wordchain.game.NearbyFlow
import app.wordchain.game.NearbyStage
import app.wordchain.game.RecordedMatch
import app.wordchain.game.nearbyStageOf

// 친구 폰과 대결 화면 묶음(단위 B3). 단계는 nearbyStageOf가 정하고, 여기는 시스템 창(권한·블루투스·앱 설정)을 여는 일과
// 단계별 화면 고르기만 한다. BLE 라이브러리의 형이 없다(NearbyFlow·NearbyMatchGateway만 안다).
// - 권한은 안내 화면의 "허락하러 가기"를 눌러야만 묻는다(ADR-0054 §3).
// - "설정 열기"는 기기의 이 앱 설정 화면이다(웹 주소·외부 링크가 아니다).
// - 세션 동안 화면을 켜 둔다(창 속성 — 권한이 필요 없다, ADR-0052 §3).

@Composable
fun NearbyRoute(
    flow: NearbyFlow,
    level: AiLevel,
    onHome: () -> Unit,
    onUseAi: () -> Unit,
    /** 끝난 대결의 경험치 기록(차례 번호로 찾는다 — 내 것만, BLE로 오가지 않는다. ADR-0064 §7). */
    xpFor: (turn: Int) -> RecordedMatch? = { null },
    onCelebrated: (turn: Int) -> Unit = {},
) {
    val context = LocalContext.current
    val activity = remember(context) { context.findActivity() }
    val gateway = flow.gateway
    val lobby by gateway.lobby.collectAsState()
    val battle by gateway.battle.collectAsState()
    val permission by flow.permission.collectAsState()
    val stage = nearbyStageOf(lobby, battle, permission)

    val view = LocalView.current
    DisposableEffect(view) {
        view.keepScreenOn = true
        onDispose { view.keepScreenOn = false }
    }

    // ── 시스템 권한 창 ──
    var rationaleBefore by rememberSaveable { mutableStateOf(false) }
    val permissionLauncher = rememberLauncherForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { result ->
        val perms = flow.permissionsToRequest
        val granted = perms.all { result[it] == true || context.isGranted(it) }
        val after = activity != null && perms.any { ActivityCompat.shouldShowRequestPermissionRationale(activity, it) }
        flow.onPermissionResult(granted, rationaleBefore, after)
    }
    val bluetoothLauncher = rememberLauncherForActivityResult(ActivityResultContracts.StartActivityForResult()) {
        // 결과는 무선 상태 흐름이 알려 준다(켜지면 부딪히기 화면으로).
        flow.onResume()
    }

    val lobbyActions = NearbyLobbyActions(
        onAllow = {
            val perms = flow.permissionsToRequest
            rationaleBefore = activity != null && perms.any { ActivityCompat.shouldShowRequestPermissionRationale(activity, it) }
            flow.onPermissionRequested()
            if (perms.isEmpty()) flow.onPermissionResult(true, false, false) else permissionLauncher.launch(perms.toTypedArray())
        },
        onAskAgain = flow::backToPermissionIntro,
        onUseAi = onUseAi,
        onOpenSettings = {
            runCatching {
                context.startActivity(
                    Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null)),
                )
            }
        },
        onBluetoothOn = {
            val intent = gateway.enableBluetoothIntent()
            if (intent != null) runCatching { bluetoothLauncher.launch(intent) }
        },
        onCreateRoom = gateway::createRoom,
        onCancel = gateway::cancel,
        onAccept = gateway::accept,
        onDecline = gateway::decline,
        onLeaveRoom = flow::leaveRoom,
        onRetry = gateway::retry,
        onHome = onHome,
        onOpenCodeEntry = gateway::openCodeEntry,
        onCloseCodeEntry = gateway::closeCodeEntry,
        onJoinWithCode = gateway::joinWithCode,
        onAnswerCodeJoin = gateway::answerCodeJoin,
    )

    when (stage) {
        is NearbyStage.Battle -> {
            val st = stage.state
            BackHandler { if (st.battle.dialog != null) gateway.dismissDialog() else gateway.requestForfeit() }
            BattleScreen(
                st = st.battle,
                level = level,
                actions = BattleActions(
                    onInput = gateway::onInputChange,
                    onSubmit = gateway::submit,
                    onGiveUp = gateway::requestGiveUp,
                    onConfirmGiveUp = gateway::confirmGiveUp,
                    onForfeit = gateway::requestForfeit,
                    onConfirmForfeit = gateway::confirmForfeit,
                    onDismissDialog = gateway::dismissDialog,
                    onHome = onHome,
                ),
                reconnecting = st.reconnecting,
            )
        }
        is NearbyStage.Result -> {
            BackHandler { onHome() }
            val again = nearbyRematchOf(stage.state)
            ResultScreen(
                st = stage.state.battle,
                level = level,
                onAgain = gateway::rematch,
                onHome = onHome,
                showAgain = again.show,
                againEnabled = again.enabled,
                againNote = again.note,
                xp = xpFor(stage.state.battle.snapshot.turn),
                onCelebrated = { onCelebrated(stage.state.battle.snapshot.turn) },
            )
        }
        else -> {
            // 번호 화면에서 뒤로: 기다리는 중이면 그만두고, 넣는 중이면 부딪히기로 돌아간다. 방장 승인 화면은 "아니에요".
            BackHandler {
                when (stage) {
                    is NearbyStage.CodeWaiting -> gateway.cancel()
                    is NearbyStage.EnteringCode, is NearbyStage.CodeJoinFailed -> gateway.closeCodeEntry()
                    is NearbyStage.ApproveCodeJoin -> gateway.answerCodeJoin(false)
                    else -> onHome()
                }
            }
            NearbyLobbyScreen(stage, lobbyActions)
        }
    }
}

/** BLE 결과 화면의 "한 번 더!" 상태. */
data class NearbyRematchView(val show: Boolean, val enabled: Boolean, val note: String?)

/**
 * "한 번 더!"를 보일지·누를 수 있는지·위 안내(순수 함수 — 시험 대상).
 * 상대가 나갔거나 세션이 끝나면 숨긴다. 연결이 끊겨 끝난 결과에는 결과 문구가 이미 그 까닭을 말하므로 더 적지 않는다.
 */
fun nearbyRematchOf(st: NearbyBattleState): NearbyRematchView {
    val snap = st.battle.snapshot
    val me = snap.you
    val myReady = st.rematch.getOrElse(me) { false }
    val friendReady = st.rematch.getOrElse(1 - me) { false }
    val available = !st.sessionOver && st.opponentPresent
    if (!available) {
        val note = if (snap.end?.reason == EndReason.Disconnected) null else GameText.NEARBY_FRIEND_LEFT
        return NearbyRematchView(show = false, enabled = false, note = note)
    }
    val note = when {
        myReady -> GameText.NEARBY_REMATCH_WAITING
        friendReady -> GameText.NEARBY_REMATCH_FRIEND_READY
        else -> null
    }
    return NearbyRematchView(show = true, enabled = !myReady && !st.reconnecting, note = note)
}

private fun Context.isGranted(permission: String): Boolean =
    ContextCompat.checkSelfPermission(this, permission) == PackageManager.PERMISSION_GRANTED

private tailrec fun Context.findActivity(): Activity? = when (this) {
    is Activity -> this
    is ContextWrapper -> baseContext.findActivity()
    else -> null
}
