package app.wordchain.game

// 꾸밈 글꼴(원주체)을 써도 되는 문자열인지 실행 중에 확인한다(ADR-0046 §2의 3·4).
// 원주체에는 한글 2,350자 + 인쇄 가능한 ASCII에만 외곽선이 있다. 나머지 글자는 빈칸으로 그려질 수 있다.
// 그래서 문자열의 **모든** 글자가 범위 안일 때만 원주체, 하나라도 밖이면 문구 전체를 Noto로(한 문구 안에서 섞지 않는다).
// 범위의 원본은 res/raw/wonju_outlined_chars.txt(글꼴 파일에서 뽑은 목록 — 손으로 고치지 않는다).

object DisplayCharset {
    /**
     * 목록 파일 내용 → 쓸 수 있는 글자(코드 포인트) 집합.
     * '#'로 시작하는 줄은 머리말. 공백·줄바꿈은 글자가 아니다.
     * 목록에 있어도 한글 완성형 음절과 인쇄 가능한 ASCII만 받는다(ADR-0046 §2의 3 — 그 밖의 기호는 Noto).
     */
    fun parse(fileText: String): Set<Int> {
        val set = HashSet<Int>()
        fileText.replace("\r", "").split('\n').forEach { line ->
            if (line.startsWith("#")) return@forEach
            var i = 0
            while (i < line.length) {
                val cp = line.codePointAt(i)
                i += Character.charCount(cp)
                if (!Character.isWhitespace(cp) && isAllowedDisplayChar(cp)) set.add(cp)
            }
        }
        return set
    }

    /** 꾸밈 문구가 쓸 수 있는 글자의 종류: 한글 완성형 음절 또는 인쇄 가능한 ASCII. */
    fun isAllowedDisplayChar(cp: Int): Boolean = (cp in 0xAC00..0xD7A3) || (cp in 0x21..0x7E)

    /** 문자열의 모든 글자가 외곽선 범위 안인가(공백·줄바꿈은 통과). 빈 집합이면 거짓(글꼴이 없는 것과 같다). */
    fun canRender(text: String, outlined: Set<Int>): Boolean {
        if (outlined.isEmpty()) return false
        var i = 0
        while (i < text.length) {
            val cp = text.codePointAt(i)
            i += Character.charCount(cp)
            if (cp == ' '.code || cp == '\n'.code) continue
            if (cp !in outlined) return false
        }
        return true
    }
}
