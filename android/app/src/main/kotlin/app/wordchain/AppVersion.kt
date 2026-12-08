package app.wordchain

/**
 * 앱 버전 규칙(ADR-0059). 값은 app/build.gradle.kts의 세 숫자가 정하고 BuildConfig로 들어온다.
 * - versionCode = MAJOR*10000 + MINOR*100 + PATCH (MINOR·PATCH는 0~99)
 * - 화면 표시: PATCH가 0이면 "1.0", 아니면 "1.0.3"
 */
object AppVersion {
    fun code(major: Int, minor: Int, patch: Int): Int {
        require(major >= 0 && minor in 0..99 && patch in 0..99)
        return major * 10000 + minor * 100 + patch
    }

    fun name(major: Int, minor: Int, patch: Int): String = "$major.$minor.$patch"

    fun display(major: Int, minor: Int, patch: Int): String = if (patch == 0) "$major.$minor" else name(major, minor, patch)

    /** 이 빌드의 표시 버전. */
    val current: String
        get() = display(BuildConfig.VERSION_MAJOR, BuildConfig.VERSION_MINOR, BuildConfig.VERSION_PATCH)
}
