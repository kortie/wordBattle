package app.wordchain

import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Density
import app.wordchain.game.GameText
import app.wordchain.game.NearbyAvailability
import app.wordchain.ui.BattleActions
import app.wordchain.ui.BattleScreen
import app.wordchain.ui.AboutScreen
import app.wordchain.ui.CoffeeActions
import app.wordchain.ui.SplashScreen
import app.wordchain.ui.DisplayFonts
import app.wordchain.ui.LocalDisplayFonts
import app.wordchain.ui.LocalReducedMotion
import app.wordchain.ui.MessageScreen
import app.wordchain.ui.NearbyRoute
import app.wordchain.ui.Palette
import app.wordchain.ui.ResultScreen
import app.wordchain.ui.SettingsScreen
import app.wordchain.ui.SetupScreen
import app.wordchain.ui.TitleScreen

/** 앱의 유일한 Activity (ADR-0042 §2). 화면 전환은 상태 값 하나로 한다. 회전해도 AppViewModel이 대결을 지킨다. */
class MainActivity : ComponentActivity() {
    private val viewModel: AppViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        val fonts = DisplayFonts.load(this)
        setContent {
            val context = LocalContext.current
            val reduced = remember {
                Settings.Global.getFloat(context.contentResolver, Settings.Global.ANIMATOR_DURATION_SCALE, 1f) == 0f
            }
            val density = LocalDensity.current
            // 글자 크기는 dp 고정(ADR-0046 §4) — 기기 글자 배율을 1로 둔다.
            CompositionLocalProvider(
                LocalDensity provides Density(density.density, fontScale = 1f),
                LocalDisplayFonts provides fonts,
                LocalReducedMotion provides reduced,
            ) {
                Box(
                    Modifier
                        .fillMaxSize()
                        .background(Palette.White)
                        .windowInsetsPadding(WindowInsets.safeDrawing)
                        .imePadding(),
                ) {
                    App(viewModel)
                }
            }
        }
    }

    override fun onPause() {
        super.onPause()
        viewModel.onPause()
    }

    override fun onResume() {
        super.onResume()
        viewModel.onResume()
        // 커피 후원 결제 창을 띄울 Activity(약한 참조). 결제 쪽 객체는 여기서 만들지 않는다(ADR-0060).
        viewModel.attachHost(this)
    }

    override fun onDestroy() {
        viewModel.attachHost(null)
        super.onDestroy()
    }
}

@Composable
private fun App(vm: AppViewModel) {
    val state by vm.state.collectAsState()
    val progress by vm.progress.collectAsState()
    val session = vm.session
    // BLE 대결을 보일지는 NearbyAvailability 한 곳에서만 정한다(ADR-0053 §3). nearby/의 클래스는 여기서 만들지 않는다.
    val context = LocalContext.current
    val showNearby = remember { NearbyAvailability.isSupported(context) }

    when (state.screen) {
        Screen.Title -> TitleScreen(
            engineStatus = state.engineStatus,
            showNearby = showNearby,
            onPlayAi = vm::openSetup,
            onNearby = vm::openNearby,
            onSettings = { vm.go(Screen.Settings) },
            onAbout = { vm.go(Screen.About) },
            onRetry = vm::retryEngine,
            level = progress.current,
        )
        Screen.Setup -> {
            BackHandler { vm.go(Screen.Title) }
            SetupScreen(
                settings = state.settings,
                notice = state.setupNotice,
                onLevel = vm::setLevel,
                onRename = vm::rename,
                onNewName = vm::newName,
                onStart = vm::startBattle,
                onBack = { vm.go(Screen.Title) },
            )
        }
        Screen.Settings -> {
            BackHandler { vm.go(Screen.Title) }
            SettingsScreen(
                rules = state.settings.rules,
                onChange = vm::updateRules,
                onResetProfile = vm::resetProfile,
                onBack = { vm.go(Screen.Title) },
            )
        }
        Screen.Battle -> {
            if (session == null) {
                LaunchedEffect(Unit) { vm.goHome() }
                return
            }
            val st by session.state.collectAsState()
            // 뒤로 가기 = "그만하기"(확인 창을 거친다). 창이 떠 있으면 창을 닫는다.
            BackHandler { if (st.dialog != null) session.dismissDialog() else session.requestForfeit() }
            BattleScreen(
                st = st,
                level = session.lastSettings?.level ?: state.settings.level,
                actions = BattleActions(
                    onInput = session::onInputChange,
                    onSubmit = session::submit,
                    onGiveUp = session::requestGiveUp,
                    onConfirmGiveUp = session::confirmGiveUp,
                    onForfeit = session::requestForfeit,
                    onConfirmForfeit = session::confirmForfeit,
                    onDismissDialog = session::dismissDialog,
                    onHome = vm::goHome,
                ),
            )
        }
        Screen.Result -> {
            if (session == null) {
                LaunchedEffect(Unit) { vm.goHome() }
                return
            }
            val st by session.state.collectAsState()
            BackHandler { vm.goHome() }
            ResultScreen(
                st = st,
                level = session.lastSettings?.level ?: state.settings.level,
                onAgain = vm::startBattle,
                onHome = vm::goHome,
                // 이 대결의 기록만(대결 화면에는 레벨을 보이지 않는다 — R1).
                xp = progress.lastMatch?.takeIf { it.key === session },
                onCelebrated = { vm.celebrationShown(session) },
            )
        }
        Screen.Splash -> SplashScreen()
        Screen.About -> {
            val coffee by vm.coffee.state.collectAsState()
            BackHandler { vm.go(Screen.Title) }
            AboutScreen(
                coffee = coffee,
                coffeeActions = CoffeeActions(
                    onRequest = vm.coffee::request,
                    onAnswer = vm.coffee::answer,
                    onDismiss = vm.coffee::dismiss,
                ),
                onClose = { vm.go(Screen.Title) },
            )
        }
        Screen.Nearby -> {
            val flow by vm.nearby.collectAsState()
            val current = flow
            if (current == null) {
                LaunchedEffect(Unit) { vm.goHome() }
                return
            }
            NearbyRoute(
                flow = current,
                level = state.settings.level,
                onHome = vm::goHome,
                onUseAi = vm::nearbyToAi,
                xpFor = { turn -> progress.lastMatch?.takeIf { it.key == vm.nearbyMatchKey(current, turn) } },
                onCelebrated = { turn -> vm.celebrationShown(vm.nearbyMatchKey(current, turn)) },
            )
        }
        Screen.EngineNotReady -> {
            BackHandler { vm.go(Screen.Title) }
            MessageScreen(GameText.ENGINE_NOT_READY_TITLE, GameText.ENGINE_NOT_READY_NOTE, onBack = { vm.go(Screen.Title) })
        }
        Screen.EngineFailed -> {
            BackHandler { vm.go(Screen.Title) }
            MessageScreen(
                GameText.ENGINE_NOT_READY_TITLE,
                GameText.STARTUP_DICTIONARY_FAILED,
                onBack = { vm.go(Screen.Title) },
                extraNote = GameText.STARTUP_STORAGE_HINT,
            )
        }
    }
}
