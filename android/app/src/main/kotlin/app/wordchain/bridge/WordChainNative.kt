// 실제 엔진: 라이브러리 불러오기, ABI 확인, 핸들 관리 (docs/ffi-contract.md §14.6).
package app.wordchain.bridge

import java.io.File

/**
 * 네이티브 엔진으로 들어가는 문. 앱이 켜질 때 [ensureLoaded]로 라이브러리와 ABI를 확인하고,
 * 사전 복사([DictionaryInstaller])가 끝난 뒤 [openEngine]으로 엔진을 만든다.
 */
object WordChainNative {
    /** 이 브리지가 기대하는 계약 버전(계약 §7). Rust의 `WC_ABI_VERSION`과 함께 고친다. */
    const val EXPECTED_ABI_VERSION: Int = 4

    private const val LIBRARY_NAME = "wordchain_jni"

    private val loadLock = Any()
    private var loaded = false

    /**
     * 라이브러리를 불러오고 ABI 버전을 기대값과 견준다. 여러 번 불러도 된다(한 번만 불러온다).
     *
     * @throws WordChainLibraryException 라이브러리가 없거나, JNI 함수가 없거나, ABI 버전이 다르다.
     *   엔진을 만들지 않고 "앱을 다시 설치해 주세요" 안내로 간다.
     */
    fun ensureLoaded() = ensureLoaded { System.loadLibrary(LIBRARY_NAME) }

    /** 시험용: 불러오는 방법만 바꾼다(JVM 단위 시험이 호스트용 `.so`를 절대 경로로 불러온다). */
    internal fun ensureLoaded(load: () -> Unit) {
        synchronized(loadLock) {
            if (loaded) return
            val version = try {
                load()
                NativeEngine.nativeAbiVersion()
            } catch (e: LinkageError) { // UnsatisfiedLinkError 포함
                throw WordChainLibraryException("native library is not available", e)
            } catch (e: SecurityException) {
                throw WordChainLibraryException("native library is not available", e)
            }
            if (version != EXPECTED_ABI_VERSION) {
                throw WordChainLibraryException(
                    "native ABI version is $version, expected $EXPECTED_ABI_VERSION",
                )
            }
            loaded = true
        }
    }

    /**
     * 경험치 계산기(계약 §15.3). 엔진을 열지 않고 쓸 수 있다(사전 복사 전, BLE로 들어온 기기 등).
     *
     * @throws WordChainLibraryException [ensureLoaded]와 같다.
     */
    fun progressCalculator(): ProgressCalculator {
        ensureLoaded()
        return NativeProgressCalculator
    }

    /**
     * 사전 DB 파일로 엔진을 만든다. 대결은 시작하지 않는다. 화면 스레드 밖에서 부른다.
     *
     * @param dictDbFile [DictionaryInstaller]가 돌려준 복사본(`filesDir/dict/words.sqlite`).
     *   엔진이 열려 있는 동안 이 파일을 바꾸거나 지우지 않는다(계약 §9.4).
     * @throws WordChainLibraryException [ensureLoaded]와 같다.
     * @throws WordChainEngineException 사전을 열 수 없다(`dict_open_failed`, `dict_schema_mismatch` 등).
     */
    fun openEngine(dictDbFile: File): WordChainEngine {
        ensureLoaded()
        val path = dictDbFile.absolutePath.toByteArray(Charsets.UTF_8)
        val outError = arrayOfNulls<ByteArray>(1)
        val handle = NativeEngine.nativeEngineNew(path, outError)
        if (handle != 0L) return NativeWordChainEngine(handle)
        val errorJson = outError[0]
            ?: throw WordChainEngineException(
                WordChainErrorCodes.INTERNAL_ERROR,
                "native engine creation failed without an error",
            )
        // 오류 JSON은 ok:false이므로 parseResponse가 예외를 던진다.
        WordChainJson.parseResponse(String(errorJson, Charsets.UTF_8))
        throw WordChainProtocolException("engine creation failed but the error response says ok")
    }
}

/** 핸들 하나를 가진 실제 엔진. 호출을 잠금으로 줄 세운다(계약 §14.6의 7). */
internal class NativeWordChainEngine(private var handle: Long) : WordChainEngine {
    private val lock = Any()

    override fun apply(command: WordChainCommand): EngineResponse {
        val commandJson = WordChainJson.encodeCommand(command).toByteArray(Charsets.UTF_8)
        val responseJson = synchronized(lock) {
            check(handle != 0L) { "engine is closed" }
            NativeEngine.nativeEngineApply(handle, commandJson)
        } ?: throw WordChainEngineException(
            // JNI 자체의 실패(계약 §14.6의 5). 엔진의 상태를 알 수 없으므로 internal_error로 다룬다.
            WordChainErrorCodes.INTERNAL_ERROR,
            "native apply returned no response",
        )
        return WordChainJson.parseResponse(String(responseJson, Charsets.UTF_8))
    }

    /** 상태가 없는 계산이라 핸들을 쓰지 않는다. 닫은 뒤에도 부를 수 있다. */
    override fun progressApply(request: ProgressRequest): ProgressResponse =
        NativeProgressCalculator.progressApply(request)

    override fun close() {
        synchronized(lock) {
            val current = handle
            handle = 0L
            if (current != 0L) NativeEngine.nativeEngineFree(current)
        }
    }
}
