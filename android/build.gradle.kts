// 루트 빌드 파일: 플러그인 버전만 선언한다 (버전은 gradle/libs.versions.toml 한 곳에서).
plugins {
    alias(libs.plugins.android.application) apply false
    alias(libs.plugins.kotlin.android) apply false
    alias(libs.plugins.kotlin.compose) apply false
    alias(libs.plugins.kotlin.serialization) apply false
}
