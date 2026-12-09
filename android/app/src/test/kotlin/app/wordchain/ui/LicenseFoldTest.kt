package app.wordchain.ui

import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class LicenseFoldTest {
    @Test
    fun collapsedByDefault() = assertFalse(LicenseFold.DEFAULT_EXPANDED)

    @Test
    fun toggleOpensAndCloses() {
        val opened = LicenseFold.toggle(LicenseFold.DEFAULT_EXPANDED)
        assertTrue(opened)
        assertFalse(LicenseFold.toggle(opened))
    }

    @Test
    fun coffeeIsAboveLicenses_andStateNotSaved() {
        val f = listOf("src/main/kotlin", "app/src/main/kotlin").map { File(it, "app/wordchain/ui/AboutScreen.kt") }.first { it.exists() }
        val t = f.readText()
        assertTrue(t.indexOf("GameText.COFFEE_BUTTON") < t.indexOf("GameText.LICENSES_HEADER"))
        assertEquals(0, Regex("rememberSaveable\\(\\)").findAll(t).count())
    }
}
