package app.wordchain.game

import kotlin.random.Random

// 이름과 누적 경험치 저장(ADR-0062·0064). 규칙 저장소(RulesStore)와 다른 파일 `profile`에 둔다.
// - 키: name_animal(정수), name_number(정수), name_custom(문자열, 없을 수 있다), xp_total(Long — 누적 경험치 하나).
// - 레벨·막대 값은 저장하지 않는다(늘 Rust에 물어 얻는다). 대결 기록·낸 단어·승수·날짜도 저장하지 않는다.
// - 읽을 때 범위 밖·규칙 밖 값은 버린다(번호가 틀리면 새로 만들고, 고친 이름만 틀리면 그것만 버린다).
// - 고친 이름·경험치는 BLE로 보내지 않는다(PlayerName.toNearby). 이름·경험치를 logcat에 쓰지 않는다.

/** 이름 저장용 키-값(앱에서는 별도 SharedPreferences 파일, 시험에서는 맵). */
interface ProfileBackend {
    fun getInt(key: String): Int?
    fun getString(key: String): String?
    fun getLong(key: String): Long?
    fun keys(): Set<String>
    fun edit(block: Editor.() -> Unit)

    interface Editor {
        fun putInt(key: String, value: Int)
        fun putString(key: String, value: String)
        fun putLong(key: String, value: Long)
        fun remove(key: String)
    }
}

class ProfileStore(private val backend: ProfileBackend, private val random: Random) {
    /** 저장된 이름. 쓸 수 있는 값이 없으면 새로 만들어 저장한다. */
    fun loadOrCreate(): PlayerName {
        val animal = safeInt(KEY_ANIMAL)
        val number = safeInt(KEY_NUMBER)
        if (animal == null || number == null || animal !in Animals.NAMES.indices || number !in 0..PlayerName.MAX_NUMBER) {
            return createNew()
        }
        val base = PlayerName(animal, number)
        val custom = safeString(KEY_CUSTOM)?.let { PlayerName.finishEdit(it) }
        val name = if (custom == null) base else base.rename(custom)
        // 고친 이름이 규칙을 못 넘었는데 키가 남아 있으면 지운다.
        if (custom == null && KEY_CUSTOM in backend.keys()) backend.edit { remove(KEY_CUSTOM) }
        return name
    }

    /** 이름을 저장한다(고친 이름이 없으면 name_custom 키를 지운다). */
    fun save(name: PlayerName) {
        backend.edit {
            putInt(KEY_ANIMAL, name.animal.coerceIn(0, Animals.NAMES.lastIndex))
            putInt(KEY_NUMBER, name.number.coerceIn(0, PlayerName.MAX_NUMBER))
            val c = name.custom
            if (c == null) remove(KEY_CUSTOM) else putString(KEY_CUSTOM, c)
        }
    }

    /** "새 이름 받기" / "처음으로 되돌리기": 저장된 이름을 지우고 새 무작위 이름을 만들어 저장한다. */
    fun createNew(): PlayerName = PlayerName.random(random).also(::save)

    /** 저장된 누적 경험치. 없거나 형이 틀렸거나 음수면 0(ADR-0064 §6 — 상한 밖은 Rust가 자른다). */
    fun loadXp(): Long {
        val v = try {
            backend.getLong(KEY_XP)
        } catch (e: ClassCastException) {
            null
        }
        return if (v == null || v < 0) 0L else v
    }

    /** Rust가 돌려준 누적 경험치(응답의 total_xp)를 그대로 저장한다. */
    fun saveXp(totalXp: Long) {
        backend.edit { putLong(KEY_XP, totalXp.coerceAtLeast(0)) }
    }

    /** "처음으로 되돌리기": 누적 경험치를 지운다(= 레벨 1). */
    fun clearXp() {
        backend.edit { remove(KEY_XP) }
    }

    private fun safeInt(key: String): Int? = try {
        backend.getInt(key)
    } catch (e: ClassCastException) {
        null
    }

    private fun safeString(key: String): String? = try {
        backend.getString(key)
    } catch (e: ClassCastException) {
        null
    }

    companion object {
        const val KEY_ANIMAL = "name_animal"
        const val KEY_NUMBER = "name_number"
        const val KEY_CUSTOM = "name_custom"
        const val KEY_XP = "xp_total"
    }
}
