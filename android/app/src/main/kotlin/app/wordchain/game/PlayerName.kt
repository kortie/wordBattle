package app.wordchain.game

import kotlin.random.Random

// 선수 이름(ADR-0056). 앱이 켜질 때 "동물 이름 + 4자리 숫자"를 무작위로 만든다(예: 펭귄1234).
// - 아이가 이름을 눌러 고칠 수 있다(최대 8자, 한글·영문·숫자만). 비우면 만든 이름으로 돌아간다.
//   만든 이름·고친 이름은 이 기기에만 저장한다(ProfileStore, ADR-0062).
// - BLE 대결에서는 자유 글을 보내지 않는다. 보내는 것은 만든 이름의 (동물 번호, 숫자)뿐이고
//   형식은 `a<번호>-<숫자 4자리>`다(ffi-contract §14.7 (4), [NearbyName]).

/** 귀여운 동물 이름(4자 이하 — 숫자 4자리와 합쳐 8자 안). 순서를 바꾸지 않는다(BLE 대결은 번호를 보낸다). 뒤에 덧붙이기만 한다. */
object Animals {
    val NAMES: List<String> = listOf(
        "펭귄",
        "토끼",
        "다람쥐",
        "고양이",
        "강아지",
        "코알라",
        "판다",
        "수달",
        "부엉이",
        "돌고래",
        "병아리",
        "거북이",
        "햄스터",
        "고래",
    )
}

/** BLE 대결로 보낼 수 있는 이름 정보(번호만 — 자유 글 없음). */
data class NearbyName(val animal: Int, val number: Int) {
    /** 보낼 글: `a<번호>-<숫자 4자리>`(예: a0-1234). */
    fun encode(): String = "a$animal-${PlayerName.formatNumber(number)}"

    /** 받은 쪽이 보일 이름. 모르는 번호면 null. */
    fun displayOrNull(): String? {
        val animalName = Animals.NAMES.getOrNull(animal) ?: return null
        if (number !in 0..PlayerName.MAX_NUMBER) return null
        return animalName + PlayerName.formatNumber(number)
    }

    companion object {
        /** ffi-contract §14.7 (4)의 형식. 번호는 0~99, 앞자리 0 없음. */
        val WIRE_FORMAT = Regex("^a(0|[1-9][0-9]?)-[0-9]{4}$")

        /** 받은 글 → 번호. 형식이 틀리면 null. */
        fun decode(text: String): NearbyName? {
            if (!WIRE_FORMAT.matches(text)) return null
            val (a, n) = text.substring(1).split('-')
            return NearbyName(a.toInt(), n.toInt())
        }

        /** 받은 글 → 화면에 그릴 이름. 형식이 틀리거나 번호가 목록 밖이면 "친구". 받은 글을 그대로 그리지 않는다. */
        fun displayForReceived(text: String): String =
            decode(text)?.displayOrNull() ?: GameText.NEARBY_UNKNOWN_NAME
    }
}

/**
 * 내 이름. [custom]이 있으면 그것을 보이고, 없으면 동물 이름 + 4자리 숫자.
 * [custom]은 이 기기에만 저장하고(ADR-0062) BLE로 보내지 않는다.
 */
data class PlayerName(val animal: Int, val number: Int, val custom: String? = null) {
    val generated: String get() = Animals.NAMES[animal.coerceIn(0, Animals.NAMES.lastIndex)] + formatNumber(number)

    val display: String get() = custom ?: generated

    /** BLE로 보낼 것(고친 이름은 보내지 않는다). */
    fun toNearby(): NearbyName = NearbyName(animal.coerceIn(0, Animals.NAMES.lastIndex), number.coerceIn(0, MAX_NUMBER))

    /**
     * 아이가 고친 이름을 적용한다(ADR-0056 §3).
     * - 비우면(공백·낱자만 남은 것도) 만든 이름으로 돌아간다.
     * - 9자 이상이거나 공백·기호·그림 문자가 있으면 받지 않는다(이전 이름 그대로).
     * 끝나지 않은 한글 낱자(ㅋ, ㅏ 등)는 버린다.
     */
    fun rename(input: String): PlayerName {
        if (input.all { it.isWhitespace() || isComposingJamo(it) }) return copy(custom = null)
        val cleaned = finishEdit(input) ?: return this
        return copy(custom = if (cleaned == generated) null else cleaned)
    }

    companion object {
        const val MAX_LENGTH = 8
        const val MAX_NUMBER = 9999

        fun formatNumber(number: Int): String = number.coerceIn(0, MAX_NUMBER).toString().padStart(4, '0')

        fun random(random: Random): PlayerName =
            PlayerName(random.nextInt(Animals.NAMES.size), random.nextInt(MAX_NUMBER + 1))

        /** 완성형 한글 음절·영문·숫자. */
        fun isNameChar(c: Char): Boolean =
            c in '가'..'힣' || c in 'a'..'z' || c in 'A'..'Z' || c in '0'..'9'

        /** 입력 중에만 받는 한글 낱자(자판으로 조합하는 동안 잠깐 보인다). */
        internal fun isComposingJamo(c: Char): Boolean = c in 'ㄱ'..'ㆎ' || c in 'ᄀ'..'ᇿ'

        /** 입력창이 받아들일 글인가(입력 중). 글자 종류와 길이만 본다. */
        fun acceptsWhileTyping(text: String): Boolean =
            text.length <= MAX_LENGTH && text.all { isNameChar(it) || isComposingJamo(it) }

        /** 입력을 마쳤을 때: 낱자를 빼고 규칙에 맞으면 그 글, 아니면 null. */
        fun finishEdit(text: String): String? {
            val cleaned = text.filterNot { isComposingJamo(it) }
            if (cleaned.isEmpty() || cleaned.length > MAX_LENGTH) return null
            return if (cleaned.all(::isNameChar)) cleaned else null
        }
    }
}
