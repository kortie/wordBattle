package app.wordchain.billing

import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** 후원 결제의 코드 경계(ADR-0060 §3, architecture.md §12.13.4) — 소스를 읽어 확인한다. */
class BillingBoundaryTest {
    private val root = File("src/main/kotlin/app/wordchain")
    private val sources: List<File> = root.walkTopDown().filter { it.isFile && it.extension == "kt" }.toList()

    private fun File.rel(): String = relativeTo(root).path.replace(File.separatorChar, '/')

    @Test
    fun playBillingTypes_onlyInBillingPackage() {
        assertTrue(sources.isNotEmpty())
        val outside = sources.filter { !it.rel().startsWith("billing/") && "com.android.billingclient" in it.readText() }
        assertEquals(emptyList<String>(), outside.map { it.rel() })
    }

    @Test
    fun playBillingGateway_onlyBuiltInViewModelFactory() {
        // billing/ 밖에서 PlayBillingGateway를 부르는 곳은 AppViewModel의 gatewayFactory 하나뿐이다.
        val users = sources.filter { !it.rel().startsWith("billing/") && "PlayBillingGateway" in it.readText() }
        assertEquals(listOf("AppViewModel.kt"), users.map { it.rel() })
        val vm = File(root, "AppViewModel.kt").readText()
        val calls = Regex("""PlayBillingGateway\(""").findAll(vm).toList()
        assertEquals(1, calls.size)
        val before = vm.substring(0, calls.single().range.first)
        assertTrue(before.trimEnd().endsWith("gatewayFactory = {"))
    }

    @Test
    fun appStartPath_doesNotTouchBilling() {
        // Activity 생성 경로: MainActivity는 billing/의 클래스를 이름으로 부르지 않는다.
        val activity = File(root, "MainActivity.kt").readText()
        for (name in listOf("PlayBillingGateway", "CoffeeDonation", "app.wordchain.billing")) {
            assertFalse("MainActivity mentions $name", name in activity)
        }
        // ViewModel의 init 블록은 후원을 건드리지 않는다.
        val vm = File(root, "AppViewModel.kt").readText()
        val init = vm.substringAfter("    init {").substringBefore("\n    }\n")
        for (name in listOf("coffee", "Billing", "finishLeftovers")) {
            assertFalse("AppViewModel.init mentions $name", name in init)
        }
        // 흐름 객체도 필드 초기화로 만들지 않는다(About이 처음 읽을 때 만든다).
        assertFalse(Regex("""val\s+\w+\s*=\s*CoffeeDonation\(""").containsMatchIn(vm))
    }

    @Test
    fun onlyAboutScreen_usesSupport() {
        val ui = sources.filter { it.rel().startsWith("ui/") && "app.wordchain.billing" in it.readText() }
        assertEquals(listOf("ui/AboutScreen.kt"), ui.map { it.rel() })
    }

    @Test
    fun billingPackage_writesNoLogs() {
        val billing = sources.filter { it.rel().startsWith("billing/") }
        assertTrue(billing.isNotEmpty())
        for (f in billing) {
            val text = f.readText()
            assertFalse("${f.rel()} uses Log", Regex("""\bLog\.[a-z]\(""").containsMatchIn(text) || "println(" in text)
        }
    }

    @Test
    fun contactEmail_isNotSelectable() {
        // ADR-0059 §3: 문의 메일은 누를 수 없고 고르기·복사도 없다.
        val about = File(root, "ui/AboutScreen.kt").readText()
        assertFalse("SelectionContainer" in about)
        assertFalse("mailto" in about)
    }
}
