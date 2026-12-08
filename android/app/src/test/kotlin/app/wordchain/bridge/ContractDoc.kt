// 계약 문서(docs/ffi-contract.md)의 JSON 예시를 그대로 읽는다(문서-코드 어긋남 방지 — 계약 §11, §14.9).
package app.wordchain.bridge

import java.io.File
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject

internal object ContractDoc {
    private val text: String by lazy {
        // 단위 시험의 작업 폴더는 android/app 이다.
        val candidates = listOf("../../docs/ffi-contract.md", "../docs/ffi-contract.md", "docs/ffi-contract.md")
        val file = candidates.map(::File).firstOrNull { it.isFile }
            ?: error("docs/ffi-contract.md not found from ${File(".").absolutePath}")
        file.readText(Charsets.UTF_8)
    }

    /** [start]부터 [end] 앞까지의 ```json 블록을 순서대로. */
    fun examples(start: String, end: String): List<JsonObject> {
        val from = text.indexOf(start).also { check(it >= 0) { "section not found: $start" } }
        val to = text.indexOf(end, from + start.length).also { check(it >= 0) { "section not found: $end" } }
        val section = text.substring(from, to)
        val blocks = mutableListOf<JsonObject>()
        var rest = section
        while (true) {
            val open = rest.indexOf("```json\n")
            if (open < 0) break
            val body = rest.substring(open + "```json\n".length)
            val close = body.indexOf("```").also { check(it >= 0) { "unclosed json block" } }
            blocks += Json.parseToJsonElement(body.substring(0, close)) as JsonObject
            rest = body.substring(close + 3)
        }
        return blocks
    }

    fun parse(text: String): JsonElement = Json.parseToJsonElement(text)
}
