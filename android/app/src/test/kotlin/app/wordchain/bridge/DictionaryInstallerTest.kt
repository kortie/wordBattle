package app.wordchain.bridge

import java.io.File
import java.io.IOException
import java.io.InputStream
import java.security.MessageDigest
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder

/** 사전 복사 절차(계약 §9.2·§9.3)를 임시 폴더로 시험한다. */
class DictionaryInstallerTest {
    @get:Rule
    val temp = TemporaryFolder()

    private fun sha256(bytes: ByteArray) =
        MessageDigest.getInstance("SHA-256").digest(bytes).joinToString("") { "%02x".format(it) }

    private fun manifest(bytes: ByteArray, file: String = "words.sqlite", size: Long = bytes.size.toLong()) =
        """{"builder":"test","db":{"bytes":$size,"file":"$file","sha256":"${sha256(bytes)}"},"extra":{"a":1}}"""

    private fun bundle(db: ByteArray, manifestText: String = manifest(db)): File {
        val folder = temp.newFolder()
        File(folder, "words.sqlite").writeBytes(db)
        File(folder, "manifest.json").writeText(manifestText)
        return folder
    }

    private class Run(val result: DictionaryInstallResult, val closes: Int, val progress: List<Float>)

    private fun install(bundleFolder: File, device: File, bundle: DictionaryBundle = FolderDictionaryBundle(bundleFolder)): Run {
        var closes = 0
        val progress = mutableListOf<Float>()
        val result = DictionaryInstaller(bundle, device) { closes++ }.install { progress += it }
        return Run(result, closes, progress)
    }

    private val dbV1 = ByteArray(200_000) { (it % 251).toByte() }
    private val dbV2 = ByteArray(150_000) { (it % 13).toByte() }

    @Test
    fun firstRunCopiesTheDatabaseAndWritesTheManifestLast() {
        val device = File(temp.newFolder(), "dict")
        val run = install(bundle(dbV1), device)

        val ready = run.result as DictionaryInstallResult.Ready
        assertTrue(ready.copied)
        assertEquals(File(device, "words.sqlite"), ready.dbFile)
        assertArrayEquals(dbV1, ready.dbFile.readBytes())
        assertEquals(manifest(dbV1), File(device, "manifest.json").readText())
        assertEquals(setOf("words.sqlite", "manifest.json"), device.list()!!.toSet())
        assertEquals(1, run.closes)
        assertEquals(1f, run.progress.last())
        assertTrue(run.progress.zipWithNext().all { (a, b) -> a <= b })
    }

    @Test
    fun secondRunWithTheSameBundleDoesNotCopyOrCloseTheEngine() {
        val device = File(temp.newFolder(), "dict")
        val bundleFolder = bundle(dbV1)
        install(bundleFolder, device)
        val stamp = File(device, "words.sqlite").lastModified()

        val run = install(bundleFolder, device)
        val ready = run.result as DictionaryInstallResult.Ready
        assertFalse(ready.copied)
        assertEquals(0, run.closes)
        assertTrue(run.progress.isEmpty())
        assertEquals(stamp, File(device, "words.sqlite").lastModified())
    }

    @Test
    fun aChangedBundleReplacesTheDatabaseAfterClosingTheEngine() {
        val device = File(temp.newFolder(), "dict")
        install(bundle(dbV1), device)

        val run = install(bundle(dbV2), device)
        val ready = run.result as DictionaryInstallResult.Ready
        assertTrue(ready.copied)
        assertEquals(1, run.closes)
        assertArrayEquals(dbV2, ready.dbFile.readBytes())
        assertEquals(manifest(dbV2), File(device, "manifest.json").readText())
    }

    @Test
    fun aMissingOrWrongSizedDeviceDatabaseIsCopiedAgain() {
        val device = File(temp.newFolder(), "dict")
        val bundleFolder = bundle(dbV1)
        install(bundleFolder, device)

        File(device, "words.sqlite").writeBytes(dbV1.copyOf(10)) // 잘린 파일
        assertTrue((install(bundleFolder, device).result as DictionaryInstallResult.Ready).copied)
        assertArrayEquals(dbV1, File(device, "words.sqlite").readBytes())

        File(device, "words.sqlite").delete()
        assertTrue((install(bundleFolder, device).result as DictionaryInstallResult.Ready).copied)

        // manifest가 없으면(복사 도중 꺼짐) DB가 있어도 다시 복사한다.
        File(device, "manifest.json").delete()
        File(device, "words.sqlite.tmp").writeBytes(ByteArray(5))
        assertTrue((install(bundleFolder, device).result as DictionaryInstallResult.Ready).copied)
        assertEquals(setOf("words.sqlite", "manifest.json"), device.list()!!.toSet())
    }

    @Test
    fun aDatabaseThatDoesNotMatchTheManifestIsNotInstalled() {
        val device = File(temp.newFolder(), "dict")
        install(bundle(dbV1), device) // 옛 사전이 있는 상태

        // 해시가 다름
        val wrongHash = install(bundle(dbV2, manifest(dbV1, size = dbV2.size.toLong())), device)
        assertEquals(DictionaryInstallFailure.VERIFY_FAILED, (wrongHash.result as DictionaryInstallResult.Failed).failure)
        // 깨진 DB도, 옛 manifest도 남지 않는다 → 다음 실행에서 다시 복사한다.
        assertTrue(device.list()!!.isEmpty())

        // 크기가 다름
        val wrongSize = install(bundle(dbV2, manifest(dbV2, size = 7)), device)
        assertEquals(DictionaryInstallFailure.VERIFY_FAILED, (wrongSize.result as DictionaryInstallResult.Failed).failure)
        assertTrue(device.list()!!.isEmpty())
    }

    @Test
    fun aBrokenBundleManifestFailsWithoutTouchingTheDevice() {
        val device = File(temp.newFolder(), "dict")
        val good = bundle(dbV1)
        install(good, device)

        val bad = listOf(
            "not json",
            """{"db":{"file":"words.sqlite","bytes":10}}""",
            """{"db":{"file":"../words.sqlite","bytes":10,"sha256":"${sha256(dbV1)}"}}""",
            """{"db":{"file":"manifest.json","bytes":10,"sha256":"${sha256(dbV1)}"}}""",
            """{"db":{"file":"words.sqlite","bytes":"10","sha256":"${sha256(dbV1)}"}}""",
            """{"db":{"file":"words.sqlite","bytes":0,"sha256":"${sha256(dbV1)}"}}""",
            """{"db":{"file":"words.sqlite","bytes":10,"sha256":"abc"}}""",
        )
        for (text in bad) {
            val run = install(bundle(dbV1, text), device)
            assertEquals(text, DictionaryInstallFailure.BUNDLE_MANIFEST_INVALID, (run.result as DictionaryInstallResult.Failed).failure)
            assertEquals(0, run.closes)
        }
        val empty = install(temp.newFolder(), device)
        assertEquals(DictionaryInstallFailure.BUNDLE_MANIFEST_INVALID, (empty.result as DictionaryInstallResult.Failed).failure)
        // 기기 쪽은 그대로다.
        assertArrayEquals(dbV1, File(device, "words.sqlite").readBytes())
        assertFalse((install(good, device).result as DictionaryInstallResult.Ready).copied)
    }

    @Test
    fun aReadFailureDuringTheCopyLeavesNoDatabaseAndNoManifest() {
        val device = File(temp.newFolder(), "dict")
        val folder = bundle(dbV1)
        val failing = object : DictionaryBundle {
            override fun open(fileName: String): InputStream {
                val inner = File(folder, fileName).inputStream()
                if (fileName != "words.sqlite") return inner
                return object : InputStream() {
                    var served = 0
                    override fun read(): Int = throw IOException("unused")
                    override fun read(b: ByteArray, off: Int, len: Int): Int {
                        if (served > 50_000) throw IOException("disk went away")
                        return inner.read(b, off, minOf(len, 4096)).also { if (it > 0) served += it }
                    }
                    override fun close() = inner.close()
                }
            }
        }
        val run = install(folder, device, failing)
        val failed = run.result as DictionaryInstallResult.Failed
        assertEquals(DictionaryInstallFailure.COPY_FAILED, failed.failure)
        assertTrue(device.list()!!.isEmpty())
    }

    @Test
    fun theManifestParserReadsOnlyTheThreeValues() {
        val parsed = DictionaryManifest.parse(manifest(dbV1))
        assertNotNull(parsed)
        assertEquals(DictionaryManifest("words.sqlite", dbV1.size.toLong(), sha256(dbV1)), parsed)
        assertNull(DictionaryManifest.parse("{}"))
        assertNull(DictionaryManifest.parse("[]"))
    }
}
