// 사전 DB를 APK의 assets/dict/ 에서 앱 내부 저장소(filesDir/dict/)로 복사한다
// (docs/ffi-contract.md §9.2·§9.3의 절차 그대로, §14.9 — 읽기만 AssetManager로 바뀌었다).
// SQLite는 APK 안의 파일을 직접 열 수 없다. 이 복사는 기기 안의 파일 읽기이며 네트워크 호출이 아니다.
package app.wordchain.bridge

import android.content.Context
import android.content.res.AssetManager
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.io.InputStream
import java.security.MessageDigest
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.longOrNull

/** 앱에 번들된 사전(읽기 전용). 실제는 [AssetDictionaryBundle], 시험은 [FolderDictionaryBundle]. */
interface DictionaryBundle {
    /** 번들 안의 파일을 연다. 부른 쪽이 닫는다. 없으면 [IOException]. */
    @Throws(IOException::class)
    fun open(fileName: String): InputStream
}

/** APK의 `assets/<folder>/`. `AssetManager.open()`은 네트워크 API가 아니다. */
class AssetDictionaryBundle(
    private val assets: AssetManager,
    private val folder: String = DictionaryInstaller.FOLDER_NAME,
) : DictionaryBundle {
    override fun open(fileName: String): InputStream = assets.open("$folder/$fileName")
}

/** 일반 폴더를 번들로 본다(JVM 단위 시험용). */
class FolderDictionaryBundle(private val folder: File) : DictionaryBundle {
    override fun open(fileName: String): InputStream = File(folder, fileName).inputStream()
}

/** 사전 준비가 실패한 까닭. 화면은 종류와 무관하게 "어른에게 알려 주세요" 안내를 보인다. */
enum class DictionaryInstallFailure {
    /** 번들의 manifest를 읽을 수 없거나 필요한 값(`db.file`, `db.bytes`, `db.sha256`)이 없다. 앱 빌드의 문제다. */
    BUNDLE_MANIFEST_INVALID,
    /** 번들의 DB를 읽거나 기기에 쓰지 못했다(저장 공간 부족 포함). */
    COPY_FAILED,
    /** 복사한 파일의 크기나 SHA-256이 manifest와 다르다. */
    VERIFY_FAILED,
}

/** [DictionaryInstaller.install]의 결과. */
sealed interface DictionaryInstallResult {
    /**
     * @property dbFile [WordChainNative.openEngine]에 넘길 파일.
     * @property copied 이번에 복사했는가(거짓이면 이미 있던 것을 그대로 쓴다).
     */
    data class Ready(val dbFile: File, val copied: Boolean) : DictionaryInstallResult

    /** @property detail 개발자용 설명. 아이에게 보여 주지 않는다. */
    data class Failed(val failure: DictionaryInstallFailure, val detail: String) : DictionaryInstallResult
}

/**
 * 사전 DB 복사기.
 *
 * 실행할 때마다 [install]을 부른다(화면 스레드 밖에서). 번들과 기기의 manifest가 같은 DB(SHA-256)를 가리키고
 * 기기의 DB 크기가 맞으면 복사하지 않는다. 아니면 계약 §9.3의 순서로 복사한다 — 중간에 꺼져도 깨진 DB를 쓰지 않는다
 * (기기 쪽 manifest를 먼저 지우고 마지막에 쓴다).
 *
 * @param bundle 번들된 사전.
 * @param deviceFolder 복사할 곳(`filesDir/dict`).
 * @param closeEngineBeforeCopy **필수.** 복사가 필요하면 파일을 건드리기 전에 부른다. 열려 있는 엔진을 닫아야 한다
 *   (엔진은 사전 파일이 바뀌지 않는다고 믿고 열어 둔다 — 계약 §9.4). 열린 엔진이 없으면 아무 일도 하지 않는다.
 */
class DictionaryInstaller(
    private val bundle: DictionaryBundle,
    private val deviceFolder: File,
    private val closeEngineBeforeCopy: () -> Unit,
) {
    /**
     * 사전을 준비한다. 예외를 던지지 않고 결과로 알린다.
     *
     * @param onProgress 복사 진행(0.0~1.0). 복사하지 않으면 불리지 않는다. 부른 스레드에서 불린다.
     */
    fun install(onProgress: (Float) -> Unit = {}): DictionaryInstallResult {
        // §9.2의 1: 번들 manifest
        val bundleManifestText = try {
            bundle.open(MANIFEST_FILE_NAME).use { it.readBytes().toString(Charsets.UTF_8) }
        } catch (e: IOException) {
            return failed(DictionaryInstallFailure.BUNDLE_MANIFEST_INVALID, "bundled manifest cannot be read", e)
        }
        val bundled = DictionaryManifest.parse(bundleManifestText)
            ?: return failed(DictionaryInstallFailure.BUNDLE_MANIFEST_INVALID, "bundled manifest is invalid", null)

        val deviceManifestFile = File(deviceFolder, MANIFEST_FILE_NAME)
        val deviceDbFile = File(deviceFolder, bundled.dbFile)

        // §9.2의 2~3: 기기 쪽이 같은 DB이면 복사하지 않는다(전체 해시는 다시 계산하지 않는다).
        val onDevice = try {
            if (deviceManifestFile.isFile) DictionaryManifest.parse(deviceManifestFile.readText(Charsets.UTF_8)) else null
        } catch (e: IOException) {
            null
        }
        if (onDevice != null && onDevice.dbSha256 == bundled.dbSha256 &&
            onDevice.dbFile == bundled.dbFile && deviceDbFile.isFile && deviceDbFile.length() == bundled.dbBytes
        ) {
            return DictionaryInstallResult.Ready(deviceDbFile, copied = false)
        }

        // §9.3
        val tempDbFile = File(deviceFolder, bundled.dbFile + TEMP_SUFFIX)
        try {
            closeEngineBeforeCopy() // 1
            if (!deviceFolder.isDirectory && !deviceFolder.mkdirs()) {
                return failed(DictionaryInstallFailure.COPY_FAILED, "device folder cannot be created", null)
            }
            deleteOrThrow(deviceManifestFile) // 2: manifest를 먼저 지운다
            if (onDevice != null && onDevice.dbFile != bundled.dbFile) {
                deleteOrThrow(File(deviceFolder, onDevice.dbFile)) // 이름이 바뀐 옛 DB
            }
            deleteOrThrow(deviceDbFile) // 3
            deleteOrThrow(tempDbFile)

            // 4~5: 파일로 바로 쓰면서 크기와 SHA-256을 함께 센다(전체를 메모리에 올리지 않는다).
            val digest = MessageDigest.getInstance("SHA-256")
            var written = 0L
            bundle.open(bundled.dbFile).use { input ->
                FileOutputStream(tempDbFile).use { output ->
                    val buffer = ByteArray(COPY_BUFFER_BYTES)
                    while (true) {
                        val read = input.read(buffer)
                        if (read < 0) break
                        output.write(buffer, 0, read)
                        digest.update(buffer, 0, read)
                        written += read
                        if (bundled.dbBytes > 0) {
                            onProgress((written.toFloat() / bundled.dbBytes).coerceAtMost(1f))
                        }
                    }
                    output.flush()
                    output.fd.sync() // 6: 디스크에 내려 쓴다
                }
            }
            val sha256 = digest.digest().joinToString("") { "%02x".format(it) }
            if (written != bundled.dbBytes || tempDbFile.length() != bundled.dbBytes ||
                !sha256.equals(bundled.dbSha256, ignoreCase = true)
            ) {
                tempDbFile.delete()
                return failed(DictionaryInstallFailure.VERIFY_FAILED, "copied database does not match the manifest", null)
            }
            // 6: 대상이 없는 상태의 단순 이름 바꾸기
            if (!tempDbFile.renameTo(deviceDbFile)) {
                tempDbFile.delete()
                return failed(DictionaryInstallFailure.COPY_FAILED, "database cannot be renamed into place", null)
            }
            // 7: 마지막에 manifest(임시 파일 → 내려 쓰기 → 이름 바꾸기)
            val tempManifestFile = File(deviceFolder, MANIFEST_FILE_NAME + TEMP_SUFFIX)
            deleteOrThrow(tempManifestFile)
            FileOutputStream(tempManifestFile).use { output ->
                output.write(bundleManifestText.toByteArray(Charsets.UTF_8))
                output.flush()
                output.fd.sync()
            }
            if (!tempManifestFile.renameTo(deviceManifestFile)) {
                tempManifestFile.delete()
                return failed(DictionaryInstallFailure.COPY_FAILED, "manifest cannot be renamed into place", null)
            }
            return DictionaryInstallResult.Ready(deviceDbFile, copied = true)
        } catch (e: IOException) {
            tempDbFile.delete()
            return failed(DictionaryInstallFailure.COPY_FAILED, "database cannot be copied", e)
        } catch (e: SecurityException) {
            tempDbFile.delete()
            return failed(DictionaryInstallFailure.COPY_FAILED, "database cannot be copied", e)
        }
    }

    private fun failed(failure: DictionaryInstallFailure, what: String, cause: Exception?): DictionaryInstallResult =
        DictionaryInstallResult.Failed(
            failure,
            if (cause == null) what else "$what (${cause::class.simpleName})",
        )

    private fun deleteOrThrow(file: File) {
        if (file.exists() && !file.delete()) throw IOException("cannot delete ${file.name}")
    }

    companion object {
        /** 번들(`assets/dict`)과 기기(`filesDir/dict`)의 폴더 이름. */
        const val FOLDER_NAME = "dict"
        const val MANIFEST_FILE_NAME = "manifest.json"
        /** 크레딧 화면이 번들에서 읽는 라이선스 파일. 기기로 복사하지 않는다. */
        const val LICENSE_FILE_NAME = "DATA_LICENSE.txt"
        private const val TEMP_SUFFIX = ".tmp"
        private const val COPY_BUFFER_BYTES = 64 * 1024

        /** `assets/dict/` → `filesDir/dict/` 복사기(계약 §14.9). 앱 내부 저장소라 다른 앱이 건드릴 수 없다. */
        fun forApp(context: Context, closeEngineBeforeCopy: () -> Unit): DictionaryInstaller =
            DictionaryInstaller(
                AssetDictionaryBundle(context.assets),
                File(context.filesDir, FOLDER_NAME),
                closeEngineBeforeCopy,
            )
    }
}

/** manifest.json에서 복사에 쓰는 세 값(계약 §9.1). 나머지 필드는 보지 않는다(dict-builder가 더할 수 있다). */
internal data class DictionaryManifest(val dbFile: String, val dbBytes: Long, val dbSha256: String) {
    companion object {
        private val SHA256 = Regex("^[0-9a-fA-F]{64}$")

        /** 읽을 수 없거나 값이 이상하면 `null`. */
        fun parse(text: String): DictionaryManifest? {
            val db = try {
                (Json.parseToJsonElement(text) as? JsonObject)?.get("db") as? JsonObject
            } catch (e: IllegalArgumentException) {
                null
            } ?: return null
            val file = (db["file"] as? JsonPrimitive)?.takeIf { it.isString }?.content ?: return null
            val bytes = (db["bytes"] as? JsonPrimitive)?.takeIf { !it.isString }?.longOrNull ?: return null
            val sha256 = (db["sha256"] as? JsonPrimitive)?.takeIf { it.isString }?.content ?: return null
            // 파일 이름은 폴더를 벗어날 수 없다.
            if (file.isEmpty() || file.contains('/') || file.contains('\\') || file.startsWith(".") ||
                file == DictionaryInstaller.MANIFEST_FILE_NAME
            ) return null
            if (bytes <= 0 || !SHA256.matches(sha256)) return null
            return DictionaryManifest(file, bytes, sha256)
        }
    }
}
