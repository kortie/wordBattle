// JNI 선언 (docs/ffi-contract.md §14.6). 이 패키지 안에서만 쓴다 — 다른 패키지는 WordChainEngine만 안다.
// Rust 쪽 이름: Java_app_wordchain_bridge_NativeEngine_*  (core/crates/wordchain-jni)
// 이 객체의 이름·패키지·함수 이름·인자·반환을 바꾸면 JNI 기호가 바뀐다 → ABI +1.
package app.wordchain.bridge

internal object NativeEngine {
    /** `wc_abi_version`의 값 그대로. 엔진 없이 부를 수 있다. */
    external fun nativeAbiVersion(): Int

    /**
     * 성공: 0이 아닌 핸들. 실패: 0을 돌려주고 `outError[0]`에 오류 JSON(UTF-8)을 넣는다(JNI 자체가 실패하면 `null`일 수 있다).
     * `outError`는 길이 1 이상이어야 한다.
     */
    external fun nativeEngineNew(dictDbPathUtf8: ByteArray, outError: Array<ByteArray?>): Long

    /** 응답 JSON(UTF-8). JNI 자체가 실패하면 `null`. */
    external fun nativeEngineApply(handle: Long, commandJsonUtf8: ByteArray): ByteArray?

    /** 핸들을 해제한다. 0은 아무 일도 하지 않는다. 한 핸들에 정확히 한 번만 부른다. */
    external fun nativeEngineFree(handle: Long)

    /** 경험치 요청(JSON, UTF-8) → 응답 JSON(계약 §15.3, ABI 4). 엔진 핸들이 필요 없다. JNI 자체가 실패하면 `null`. */
    external fun nativeProgressApply(requestJsonUtf8: ByteArray): ByteArray?
}
