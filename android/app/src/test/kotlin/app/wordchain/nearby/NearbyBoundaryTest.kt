package app.wordchain.nearby

import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** BLE 대결의 코드 경계(ADR-0052~0055, CLAUDE.md Android 규칙) — 소스를 읽어 확인한다. */
class NearbyBoundaryTest {
    private val root = File("src/main/kotlin/app/wordchain")
    private val sources: List<File> = root.walkTopDown().filter { it.isFile && it.extension == "kt" }.toList()

    private fun File.rel(): String = relativeTo(root).path.replace(File.separatorChar, '/')

    @Test
    fun `라이브러리 형은 nearby 안에서만`() {
        assertTrue(sources.isNotEmpty())
        val outside = sources.filter { !it.rel().startsWith("nearby/") && "dev.proximity" in it.readText() }
        assertEquals(emptyList<String>(), outside.map { it.rel() })
    }

    @Test
    fun `앱 코드는 블루투스 API를 직접 부르지 않는다`() {
        val users = sources.filter { "android.bluetooth" in it.readText() }
        assertEquals(emptyList<String>(), users.map { it.rel() })
    }

    @Test
    fun `nearby 밖에서는 들머리 함수 하나만 부른다`() {
        // API 31 미만에서 nearby/의 클래스를 불러오지 않도록, 밖에서는 openNearbyGateway만 이름으로 부른다.
        val names = listOf("ProximityNearbyGateway", "WordChainGameModule", "NearbyHostCore", "NearbyClientCore", "NearbyWire")
        val outside = sources.filter { f -> !f.rel().startsWith("nearby/") && names.any { it in f.readText() } }
        assertEquals(emptyList<String>(), outside.map { it.rel() })
    }

    @Test
    fun `nearby는 기록을 남기지 않고 social을 읽지 않는다`() {
        val nearby = sources.filter { it.rel().startsWith("nearby/") }
        assertTrue(nearby.size >= 5)
        for (f in nearby) {
            val text = f.readText()
            assertFalse("${f.rel()} logs", Regex("""\bLog\.[a-z]\(""").containsMatchIn(text) || "println(" in text || "debugLog" in text)
            assertFalse("${f.rel()} reads socials", Regex("""\.socials\b""").containsMatchIn(text.replace(Regex("//.*"), "")))
            assertFalse("${f.rel()} sends social", "sendSocial" in text)
            // 방 번호 합류는 쓴다(ADR-0065). QR은 여전히 없다(ADR-0055).
            assertFalse("${f.rel()} uses QR join", "joinWithQr" in text || "refreshQr" in text || ".qr" in text)
        }
    }

    @Test
    fun `보내는 이름은 동물 번호 형식뿐이다`() {
        val gateway = File(root, "nearby/ProximityNearbyGateway.kt").readText()
        assertEquals(1, Regex("""setDisplayName\(""").findAll(gateway).count())
        assertTrue("setDisplayName(name.toNearby().encode())" in gateway)
    }

    @Test
    fun `게이트웨이는 AppViewModel 한 곳에서, 지원 판단 뒤에만 연다`() {
        val callers = sources.filter { !it.rel().startsWith("nearby/") && "openNearbyGateway(" in it.readText() }
        assertEquals(listOf("AppViewModel.kt"), callers.map { it.rel() })
        val vm = File(root, "AppViewModel.kt").readText()
        val open = vm.indexOf("openNearbyGateway(")
        val check = vm.indexOf("NearbyAvailability.isSupported(")
        assertTrue("지원 판단이 먼저", check in 0 until open)
        // 앱 시작 경로(init 블록)에서 열지 않는다.
        val init = vm.substring(vm.indexOf("init {"), vm.indexOf("private fun prepareEngine"))
        assertFalse("openNearby" in init)
    }

    @Test
    fun `친구 폰과 대결 화면은 아무것도 저장하지 않고 기록하지 않는다`() {
        val files = listOf("game/NearbyFlow.kt", "game/NearbyMatchGateway.kt", "ui/NearbyRoute.kt", "ui/NearbyScreens.kt") +
            sources.map { it.rel() }.filter { it.startsWith("nearby/") }
        for (rel in files) {
            val text = File(root, rel).readText()
            assertFalse("$rel stores", "SharedPreferences" in text || "getSharedPreferences" in text || "openFileOutput" in text || "DataStore" in text)
            assertFalse("$rel logs", Regex("""\bLog\.[a-z]\(""").containsMatchIn(text) || "println(" in text)
        }
        // 화면은 라이브러리의 안내 글·기기 이름을 그리지 않는다 — 합류 화면의 글은 모두 문구 표에서 온다.
        val screens = File(root, "ui/NearbyScreens.kt").readText() + File(root, "ui/NearbyRoute.kt").readText()
        assertFalse(Regex("""BodyText\("[^"]""").containsMatchIn(screens))
        assertFalse("deviceName" in screens || "getName()" in screens || "address" in screens)
    }
}
