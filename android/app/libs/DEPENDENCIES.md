# BLE Proximity 0.1.0 — 받는 쪽 설정

라이브러리 파일로 배포하므로 아래 의존을 앱이 직접 추가한다 (minSdk 31 이상).

```kotlin
dependencies {
    implementation(files("libs/proximity-core-0.1.0.aar"))
    implementation(files("libs/proximity-platform-0.1.0.aar"))
    implementation(files("libs/proximity-crypto-0.1.0.jar"))
    testImplementation(files("libs/proximity-testing-0.1.0.aar"))   // Fake·계약 테스트 키트 (게임 개발용)

    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-core:1.10.2")
    implementation("com.squareup.wire:wire-runtime:5.5.1")
    implementation("org.bouncycastle:bcprov-jdk18on:1.85")
}
```

빌드 정보: Kotlin 2.2.21, AGP 8.13.2, compileSdk 36
