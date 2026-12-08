package app.wordchain

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test

/** 버전 규칙(ADR-0059): versionCode = MAJOR*10000 + MINOR*100 + PATCH. */
class AppVersionTest {
    @Test
    fun code_isMajorMinorPatchPacked() {
        assertEquals(10000, AppVersion.code(1, 0, 0))
        assertEquals(10203, AppVersion.code(1, 2, 3))
        assertEquals(29999, AppVersion.code(2, 99, 99))
        // 다음 판은 늘 더 크다
        assertEquals(true, AppVersion.code(1, 0, 99) < AppVersion.code(1, 1, 0))
        assertEquals(true, AppVersion.code(1, 99, 99) < AppVersion.code(2, 0, 0))
    }

    @Test
    fun code_rejectsOutOfRange() {
        assertThrows(IllegalArgumentException::class.java) { AppVersion.code(1, 100, 0) }
        assertThrows(IllegalArgumentException::class.java) { AppVersion.code(1, 0, 100) }
    }

    @Test
    fun display_dropsZeroPatch() {
        assertEquals("1.0", AppVersion.display(1, 0, 0))
        assertEquals("1.2.3", AppVersion.display(1, 2, 3))
    }

    /** gradle이 만든 값(BuildConfig)이 같은 식을 따르는가. 이번 판은 1.0.0 / 10000. */
    @Test
    fun buildConfig_followsFormula() {
        val code = AppVersion.code(BuildConfig.VERSION_MAJOR, BuildConfig.VERSION_MINOR, BuildConfig.VERSION_PATCH)
        assertEquals(code, BuildConfig.VERSION_CODE)
        assertEquals(
            AppVersion.name(BuildConfig.VERSION_MAJOR, BuildConfig.VERSION_MINOR, BuildConfig.VERSION_PATCH),
            BuildConfig.VERSION_NAME,
        )
        assertEquals(10000, BuildConfig.VERSION_CODE)
        assertEquals("1.0.0", BuildConfig.VERSION_NAME)
        assertEquals("1.0", AppVersion.current)
    }
}
