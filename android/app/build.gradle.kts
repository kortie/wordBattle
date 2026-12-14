import java.util.Properties

// 앱 모듈 (ADR-0047: :app 하나, 패키지 bridge / game / ui 로 나눈다)
plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.android)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

kotlin {
    jvmToolchain(libs.versions.jvmTarget.get().toInt())
}

// 앱 버전(ADR-0059): 세 숫자만 고치면 versionName·versionCode가 함께 바뀐다.
// versionCode = MAJOR*10000 + MINOR*100 + PATCH (MINOR·PATCH는 0~99) — 1.0.0 → 10000, 1.2.3 → 10203.
// 같은 식이 시험(AppVersionTest)에도 있다.
val appVersionMajor = 1
val appVersionMinor = 3
val appVersionPatch = 0
require(appVersionMinor in 0..99 && appVersionPatch in 0..99) { "MINOR·PATCH는 0~99" }
val appVersionCode = appVersionMajor * 10000 + appVersionMinor * 100 + appVersionPatch
val appVersionName = "$appVersionMajor.$appVersionMinor.$appVersionPatch"

android {
    namespace = "app.wordchain"
    compileSdk = libs.versions.compileSdk.get().toInt()

    defaultConfig {
        // 앱 식별자(ADR-0059). namespace·Kotlin 패키지는 app.wordchain 그대로(JNI 기호가 묶여 있다).
        applicationId = "com.juanstudio.wordchainbattle"
        minSdk = libs.versions.minSdk.get().toInt()
        targetSdk = libs.versions.targetSdk.get().toInt()
        versionCode = appVersionCode
        versionName = appVersionName
        buildConfigField("int", "VERSION_MAJOR", "$appVersionMajor")
        buildConfigField("int", "VERSION_MINOR", "$appVersionMinor")
        buildConfigField("int", "VERSION_PATCH", "$appVersionPatch")
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        ndk {
            // arm64-v8a 만 (ADR-0015)
            abiFilters += "arm64-v8a"
        }
    }

    // 원주체(Wonju)는 라이선스 미확인이라 커밋하지 않는다 (ADR-0046, .gitignore의 res/font/wonju*.ttf).
    // 코드는 리소스를 이름으로 찾으므로 파일이 없어도 빌드된다 — 그때는 Noto Sans KR Bold로 그린다.

    // Google Play 업로드 키. android/keystore.properties(→ ~/keys)와 키 파일은 커밋하지 않는다.
    // 파일이 없으면 release는 서명되지 않은 채로 빌드된다.
    val keystoreFile = rootProject.file("keystore.properties")
    if (keystoreFile.exists()) {
        val keystore = Properties().apply { keystoreFile.reader().use(::load) }
        signingConfigs {
            create("upload") {
                storeFile = rootProject.file(keystore.getProperty("storeFile"))
                storePassword = keystore.getProperty("storePassword")
                keyAlias = keystore.getProperty("keyAlias")
                keyPassword = keystore.getProperty("keyPassword")
            }
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.findByName("upload")
            // 코드 줄이기(R8, ADR-0055 §확인 필요): 암호 라이브러리(bcprov)가 커서 쓰지 않는 클래스를 지운다.
            // 리소스 줄이기는 켜지 않는다 — 원주체 글꼴을 이름으로 찾는다(위 주석).
            isMinifyEnabled = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }

    buildFeatures {
        compose = true
        // About 화면의 버전 표시(BuildConfig.VERSION_NAME)
        buildConfig = true
    }

    // 사전 DB는 압축하지 않고 넣는다 (복사·크기 측정이 쉽도록)
    androidResources {
        noCompress += "sqlite"
    }

    // bcprov에 딸린 데이터 파일(양자내성 Picnic 표·X.509 안내 문구)은 BLE 라이브러리가 쓰지 않는다
    // (X25519·HKDF-SHA256·ChaCha20-Poly1305만 쓴다) — APK에 넣지 않는다(압축해서 약 1.3MB).
    packaging {
        resources.excludes += listOf("org/bouncycastle/pqc/**", "org/bouncycastle/x509/**")
    }

    testOptions {
        unitTests.isReturnDefaultValues = true
    }
}

dependencies {
    val composeBom = platform(libs.compose.bom)
    implementation(composeBom)
    implementation(libs.compose.ui)
    implementation(libs.compose.foundation)
    implementation(libs.compose.animation)
    implementation(libs.compose.material3)
    implementation(libs.compose.ui.tooling.preview)
    debugImplementation(libs.compose.ui.tooling)
    implementation(libs.activity.compose)
    implementation(libs.lifecycle.viewmodel.compose)
    implementation(libs.lifecycle.runtime.compose)
    implementation(libs.kotlinx.coroutines.android)
    implementation(libs.kotlinx.serialization.json)
    // 커피 후원(ADR-0060). 이 라이브러리 타입은 billing/ 패키지 안에서만 쓴다.
    implementation(libs.billing.ktx)

    // 가까운 친구와 대결(BLE Proximity 0.1.1 — ADR-0052·0055·0067). 파일은 libs/에 체크섬과 함께 있다(ffi-bridge 소유).
    // 이 라이브러리 타입은 nearby/ 패키지 안에서만 쓴다. minSdk 31 AAR이라 manifest에 overrideLibrary(ADR-0053).
    implementation(files("libs/proximity-core-0.1.1.aar"))
    implementation(files("libs/proximity-platform-0.1.1.aar"))
    implementation(files("libs/proximity-crypto-0.1.1.jar"))
    testImplementation(files("libs/proximity-testing-0.1.1.aar"))
    implementation(libs.kotlinx.coroutines.core)
    implementation(libs.wire.runtime)
    implementation(libs.bcprov.jdk18on)

    testImplementation(libs.junit)
    testImplementation(libs.kotlinx.coroutines.test)

    androidTestImplementation(composeBom)
    androidTestImplementation(libs.compose.ui.test.junit4)
    androidTestImplementation(libs.androidx.test.runner)
    androidTestImplementation(libs.androidx.test.ext.junit)
    debugImplementation(libs.compose.ui.test.manifest)
}
