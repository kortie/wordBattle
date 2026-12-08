package app.wordchain

import android.app.Activity
import android.app.Application
import android.content.Context
import android.content.SharedPreferences
import android.os.SystemClock
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import app.wordchain.billing.CoffeeDonation
import app.wordchain.billing.CoffeeSupport
import app.wordchain.billing.PlayBillingGateway
import app.wordchain.game.AiLevel
import app.wordchain.game.AiMatchSettings
import app.wordchain.game.BattleSession
import app.wordchain.game.EngineStartup
import app.wordchain.game.GameEngine
import app.wordchain.game.GameText
import app.wordchain.game.KeyValueStore
import app.wordchain.game.MatchRules
import app.wordchain.game.MonotonicClock
import app.wordchain.game.NearbyAvailability
import app.wordchain.game.NearbyFlow
import app.wordchain.game.Phase
import app.wordchain.game.PlayerName
import app.wordchain.game.RulesStore
import app.wordchain.game.StartOutcome
import app.wordchain.game.openGameEngine
import app.wordchain.nearby.openNearbyGateway
import java.lang.ref.WeakReference
import java.security.SecureRandom
import kotlin.random.asKotlinRandom
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** 화면(Activity 하나 안에서 상태 값으로 바꾼다 — ADR-0042 §2). [Nearby]는 친구 폰과 대결 전체(합류·대결·결과 — 단계는 NearbyFlow가 정한다). */
enum class Screen { Splash, Title, Setup, Settings, Battle, Result, About, Nearby, EngineNotReady, EngineFailed }

/** 엔진 준비 상태(Title에 보인다). */
enum class EngineStatus { Preparing, Ready, NotBundled, Failed }

data class AppState(
    /** 앱은 스플래시로 시작해 약 2초 뒤 제목 화면으로 간다(ADR-0059). 스플래시로는 다시 돌아오지 않는다. */
    val screen: Screen = Screen.Splash,
    val engineStatus: EngineStatus = EngineStatus.Preparing,
    val settings: AiMatchSettings = AiMatchSettings(),
    /** 설정 화면의 안내(예: no_start_word). */
    val setupNotice: String? = null,
)

/**
 * 회전에도 살아남는 보관자. 엔진 핸들과 대결 진행(BattleSession)을 갖는다.
 * 화면은 읽기만 한다. 프로세스가 죽으면 대결은 버린다(계약 §13의 7).
 */
class AppViewModel(app: Application) : AndroidViewModel(app) {
    private val rulesStore = RulesStore(PrefsStore(app.getSharedPreferences(PREFS, Context.MODE_PRIVATE)))
        .also { it.removeUnknownKeys() }

    private val random = SecureRandom()

    // 이름은 앱이 켜질 때마다 새로 만든다(저장하지 않는다 — ADR-0056). 스위치 값은 저장한 것을 읽고, 금지어는 빈 목록에서 시작한다.
    private val _state = MutableStateFlow(
        AppState(
            settings = AiMatchSettings(name = PlayerName.random(random.asKotlinRandom()), rules = rulesStore.load()),
        ),
    )
    val state: StateFlow<AppState> = _state.asStateFlow()

    private var engine: GameEngine? = null
    private val clock = MonotonicClock { SystemClock.elapsedRealtimeNanos() }

    /** 지금 대결(없으면 null). */
    var session: BattleSession? = null
        private set

    /**
     * 친구 폰과 대결(없으면 null). [openNearby]에서만 만든다 — NearbyAvailability가 참이고 엔진이 준비됐을 때만.
     * API 31 미만에서는 만들지 않아 nearby/의 클래스가 불리지 않는다(ADR-0053). 화면을 떠나면 [closeNearby].
     */
    private val _nearby = MutableStateFlow<NearbyFlow?>(null)
    val nearby: StateFlow<NearbyFlow?> = _nearby.asStateFlow()

    /** 지금 화면에 있는 Activity(약한 참조) — 후원 결제 창을 띄울 곳. billing/의 객체가 아니다. */
    private var host: WeakReference<Activity>? = null

    /**
     * 커피 후원(ADR-0060). 앱 시작 경로에서는 billing/의 객체를 만들지 않는다(§3) — About 화면이 처음 [coffee]를
     * 읽을 때 흐름 객체를 만들고, Play 결제 게이트웨이는 그 안에서 어른 확인을 통과한 뒤에야 만든다(§2의 7).
     */
    private var coffeeDonation: CoffeeDonation? = null

    /** About 화면에서만 읽는다. */
    val coffee: CoffeeSupport
        get() = coffeeDonation ?: CoffeeDonation(
            gatewayFactory = { PlayBillingGateway(getApplication()) { host?.get() } },
            scope = viewModelScope,
            random = random.asKotlinRandom(),
        ).also { coffeeDonation = it }

    /** MainActivity가 onResume에서 자기를, onDestroy에서 null을 알려 준다. */
    fun attachHost(activity: Activity?) {
        host = activity?.let { WeakReference(it) }
    }

    init {
        // 스플래시 2초 동안 사전 준비(DictionaryInstaller)가 함께 돈다.
        prepareEngine()
        viewModelScope.launch {
            delay(SPLASH_MS)
            _state.update { if (it.screen == Screen.Splash) it.copy(screen = Screen.Title) else it }
        }
        viewModelScope.launch {
            // Tick 시계: 단조 시계로 잰 경과 시간을 BattleSession이 엔진에 보낸다(architecture.md §12.3).
            while (isActive) {
                delay(BattleSession.TICK_INTERVAL_MS)
                val s = session ?: continue
                if (_state.value.screen != Screen.Battle) continue
                s.onFrame()
                if (s.state.value.snapshot.phase == Phase.Ended) {
                    _state.update { it.copy(screen = Screen.Result) }
                }
            }
        }
        viewModelScope.launch {
            // 친구 폰과 대결의 화면 시계(남은 시간 표시만 줄인다 — 시간 판정은 호스트 엔진이 한다).
            while (isActive) {
                delay(NearbyFlow.FRAME_MS)
                if (_state.value.screen == Screen.Nearby) _nearby.value?.onFrame()
            }
        }
    }

    private fun prepareEngine() {
        _state.update { it.copy(engineStatus = EngineStatus.Preparing) }
        viewModelScope.launch {
            val result = withContext(Dispatchers.IO) {
                openGameEngine(getApplication()) { closeEngine() }
            }
            val status = when (result) {
                is EngineStartup.Ready -> {
                    engine = result.engine
                    EngineStatus.Ready
                }
                EngineStartup.NotBundled -> EngineStatus.NotBundled
                EngineStartup.Failed -> EngineStatus.Failed
            }
            _state.update { it.copy(engineStatus = status) }
        }
    }

    fun retryEngine() {
        if (_state.value.engineStatus == EngineStatus.Preparing) return
        prepareEngine()
    }

    private fun closeEngine() {
        engine?.close()
        engine = null
    }

    // ───────────────────────── 이동 ─────────────────────────

    fun go(screen: Screen) {
        _state.update { it.copy(screen = screen, setupNotice = if (screen == Screen.Setup) it.setupNotice else null) }
    }

    fun openSetup() {
        _state.update { it.copy(screen = Screen.Setup, setupNotice = null) }
    }

    fun goHome() {
        session = null
        closeNearby()
        _state.update { it.copy(screen = Screen.Title) }
    }

    // ───────────────────────── 친구 폰과 대결 (BLE) ─────────────────────────

    /**
     * 제목 화면의 "친구 폰과 대결". BLE를 쓸 수 있는 기기이고 엔진이 준비됐을 때만 게이트웨이를 연다.
     * 권한은 여기서 묻지 않는다 — 안내 화면에서 아이가 누를 때 묻는다(ADR-0054 §3).
     */
    fun openNearby() {
        val app = getApplication<Application>()
        if (!NearbyAvailability.isSupported(app)) {
            // 버튼이 보이지 않는 기기다(ADR-0053). 들어올 길이 없지만 혹시 와도 아무것도 만들지 않는다.
            _state.update { it.copy(screen = Screen.Title) }
            return
        }
        val current = engine
        if (current == null) {
            val screen = if (_state.value.engineStatus == EngineStatus.Failed) Screen.EngineFailed else Screen.EngineNotReady
            _state.update { it.copy(screen = screen) }
            return
        }
        session = null
        closeNearby()
        // 규칙은 대결을 시작할 때마다 읽는다(호스트일 때만 쓰인다). 보내는 이름은 동물 번호뿐(게이트웨이가 정한다).
        val gateway = openNearbyGateway(app, current, { _state.value.settings.rules }, _state.value.settings.name)
        _nearby.value = NearbyFlow(gateway)
        _state.update { it.copy(screen = Screen.Nearby) }
    }

    /** 친구 폰과 대결을 닫는다(세션에서 나가고 광고·검색을 멈춘다). 남기는 것이 없다. */
    fun closeNearby() {
        val flow = _nearby.value ?: return
        _nearby.value = null
        flow.close()
    }

    /** 친구 폰과 대결에서 AI 대결로(권한을 거절했거나 지원하지 않는 기기). */
    fun nearbyToAi() {
        closeNearby()
        openSetup()
    }

    // ───────────────────────── 설정 ─────────────────────────

    fun setLevel(level: AiLevel) {
        _state.update { it.copy(settings = it.settings.copy(level = level), setupNotice = null) }
    }

    /** 이름 고치기(PlayerName.rename — 비우면 만든 이름, 규칙에 안 맞으면 그대로). 저장하지 않는다. */
    fun rename(input: String) {
        _state.update { it.copy(settings = it.settings.copy(name = it.settings.name.rename(input))) }
    }

    /** 설정 화면의 규칙·금지 설정. 스위치 값은 바로 저장하고, 금지어는 메모리에만 둔다. */
    fun updateRules(transform: (MatchRules) -> MatchRules) {
        _state.update { it.copy(settings = it.settings.copy(rules = transform(it.settings.rules)), setupNotice = null) }
        rulesStore.save(_state.value.settings.rules)
    }

    // ───────────────────────── 대결 ─────────────────────────

    /** "대결 시작!" / "한 번 더!" — 같은 설정, 새 seed. */
    fun startBattle() {
        val current = engine
        if (current == null) {
            val screen = when (_state.value.engineStatus) {
                EngineStatus.Failed -> Screen.EngineFailed
                else -> Screen.EngineNotReady
            }
            _state.update { it.copy(screen = screen) }
            return
        }
        val newSession = BattleSession(current, clock)
        when (newSession.start(_state.value.settings, random.nextLong().toULong())) {
            StartOutcome.Started -> {
                session = newSession
                _state.update { it.copy(screen = Screen.Battle, setupNotice = null) }
            }
            StartOutcome.NoStartWord ->
                _state.update { it.copy(screen = Screen.Setup, setupNotice = GameText.NO_START_WORD_SETUP) }
            StartOutcome.Failed -> _state.update { it.copy(screen = Screen.EngineFailed) }
        }
    }

    fun onPause() {
        session?.onPause()
    }

    fun onResume() {
        session?.onResume()
        // 기기 설정에서 권한·블루투스를 켜고 돌아왔을 수 있다.
        _nearby.value?.onResume()
    }

    override fun onCleared() {
        closeNearby()
        closeEngine()
        coffeeDonation?.close()
    }

    private companion object {
        const val PREFS = "wordchain"

        /** 스플래시 시간(ADR-0059). */
        const val SPLASH_MS = 2_000L

        // 저장하는 키는 RulesStore가 정한다(스위치 값뿐 — 금지어·이름은 저장하지 않는다, ADR-0056).
    }
}

/** SharedPreferences를 [KeyValueStore]로. */
private class PrefsStore(private val prefs: SharedPreferences) : KeyValueStore {
    override fun getBoolean(key: String): Boolean? = if (prefs.contains(key)) prefs.getBoolean(key, false) else null

    override fun getStringSet(key: String): Set<String>? = if (prefs.contains(key)) prefs.getStringSet(key, null) else null

    override fun keys(): Set<String> = prefs.all.keys.toSet()

    override fun edit(block: KeyValueStore.Editor.() -> Unit) {
        val editor = prefs.edit()
        object : KeyValueStore.Editor {
            override fun putBoolean(key: String, value: Boolean) {
                editor.putBoolean(key, value)
            }

            override fun putStringSet(key: String, value: Set<String>) {
                editor.putStringSet(key, value)
            }

            override fun remove(key: String) {
                editor.remove(key)
            }
        }.block()
        editor.apply()
    }
}
