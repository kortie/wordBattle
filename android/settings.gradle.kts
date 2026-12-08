// 끝말잇기 배틀 — 네이티브 Android 클라이언트 (ADR-0041·0047)
pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    // 저장소는 google()과 mavenCentral()만 (ADR-0042)
    repositories {
        google()
        mavenCentral()
    }
}

rootProject.name = "wordchain-battle"
include(":app")
