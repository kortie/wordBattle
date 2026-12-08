# 배포 빌드의 코드 줄이기(R8) 규칙. 디버그 빌드에는 쓰이지 않는다.

# ── JNI(bridge/) ──
# native 메서드와 그 클래스 이름은 기본 규칙(proguard-android-optimize.txt)이 지킨다.
# 네이티브 쪽(wordchain-jni)은 Kotlin 클래스를 이름으로 찾지 않는다(FindClass 없음).

# ── BLE Proximity 0.1.0 (ADR-0055) ──
# AAR·JAR에 소비자 규칙이 없다. 리플렉션은 쓰지 않지만 0.1.0을 그대로 두려고 통째로 지킨다(이름도 그대로).
-keep class dev.proximity.** { *; }

# ── nearby/ 경계(ADR-0053 §2) ──
# API 31 미만에서는 nearby/의 클래스를 불러오지 않는다. R8이 nearby/의 코드를 바깥 클래스(AppViewModel 등)로
# 합치거나 끼워 넣지 못하게 클래스와 멤버를 남긴다(이름은 줄여도 된다).
-keep,allowobfuscation class app.wordchain.nearby.** { *; }

# ── Bouncy Castle(bcprov) ──
# 라이브러리는 가벼운 API(org.bouncycastle.crypto.*)만 직접 부른다 — 규칙 없이 쓰는 것만 남기고 줄인다.
# (R8이 빠진 클래스를 알리지 않아 -dontwarn도 두지 않는다.)
