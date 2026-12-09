package app.wordchain.game

/** 시험용 profile 저장소(맵). 형이 틀린 값은 SharedPreferences처럼 ClassCastException을 던진다. */
class MapBackend(val map: MutableMap<String, Any> = mutableMapOf()) : ProfileBackend {
    override fun getInt(key: String): Int? = map[key]?.let { it as Int }
    override fun getString(key: String): String? = map[key]?.let { it as String }
    override fun getLong(key: String): Long? = map[key]?.let { it as Long }
    override fun keys(): Set<String> = map.keys.toSet()
    override fun edit(block: ProfileBackend.Editor.() -> Unit) {
        object : ProfileBackend.Editor {
            override fun putInt(key: String, value: Int) { map[key] = value }
            override fun putString(key: String, value: String) { map[key] = value }
            override fun putLong(key: String, value: Long) { map[key] = value }
            override fun remove(key: String) { map.remove(key) }
        }.block()
    }
}
