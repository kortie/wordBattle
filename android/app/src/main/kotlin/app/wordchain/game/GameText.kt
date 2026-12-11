package app.wordchain.game

// 화면에 보이는 모든 문구를 모은 곳(한 곳 — ADR-0044 §3).
//
// - 거절 안내(RejectReason → 문구)는 docs/game-rules.md §9 표를 **글자 그대로** 옮겼다. 고치려면 ADR.
//   숨김 사유 3종(BannedWord, ExcludedWordKind, BannedCategory)은 한 문구로 통일(ADR-0021).
// - 단어나 글자를 문장 속에 끼워 넣지 않는다(조사 어긋남 방지). 이름·단어는 따로 띄운다.
// - "~해요"체, 비난하지 않는 말.
// - 30초 같은 규칙 숫자는 대결 화면에서는 엔진 응답의 timer 값으로만 보여 준다(ADR-0013).
//   설정 화면의 "한 차례 30초"는 바꿀 수 없는 규칙의 안내 문구다(ADR-0056).
// - Unity GameText.cs에서 지금도 쓰는 문구만 옮겼다. 종목·테마·한방단어 스위치 문구는 옮기지 않았다(ADR-0045·0049).
// - 한방단어는 라운드 첫 수에서만 막힌다(ADR-0057) — 앱에서도 DeadEndOnFirstMove 문구가 나온다. DeadEndWord 행은 계약에 남아 있어 둔다.

/** 거절 사유 한 줄(game-rules.md §9 표의 한 행). */
data class RejectEntry(
    val reason: RejectReason,
    /** 안내 문구(§9 표 그대로). */
    val message: String,
    /**
     * 낸 단어를 따로 다시 보여 줄 수 있는 사유인가. 참이어도 **엔진이 word를 실어 준 때만** 보여 준다(ADR-0020).
     * 거짓이면 엔진이 word를 실어 와도 보여 주지 않는다(방어).
     */
    val mayRedisplayWord: Boolean,
    /** 입력창을 비우는가(숨김 사유 3종 — ADR-0021). */
    val clearInput: Boolean,
    /** 허용 첫 글자 칩을 강조하는가(WrongStartChar — ADR-0044 §3). */
    val highlightNextChars: Boolean = false,
)

object GameText {
    // ───────────────────────── 거절 안내 (game-rules.md §9) ─────────────────────────

    /** 숨김 사유 3종의 통일 문구(ADR-0021). */
    const val HIDDEN_WORD_MESSAGE = "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요"

    private val rejectTable: Map<RejectReason, RejectEntry> = listOf(
        RejectEntry(RejectReason.InvalidInput, "한글로만 써 볼까요? 숫자, 영어, 기호는 쓸 수 없어요", false, false),
        RejectEntry(RejectReason.TooShort, "두 글자 이상인 단어를 써 주세요", false, false),
        RejectEntry(RejectReason.WrongStartChar, "첫 글자가 달라요. 아래 글자로 시작해 볼까요?", true, false, highlightNextChars = true),
        RejectEntry(RejectReason.AlreadyUsed, "아까 나온 단어예요. 다른 단어를 찾아봐요", true, false),
        RejectEntry(RejectReason.BannedWord, HIDDEN_WORD_MESSAGE, false, true),
        RejectEntry(RejectReason.NotInDictionary, "아쉬워요! 사전에 없는 단어예요", false, false),
        RejectEntry(RejectReason.NotNoun, "이름을 나타내는 말이 아니에요. 다른 단어를 찾아봐요", true, false),
        RejectEntry(RejectReason.ExcludedWordKind, HIDDEN_WORD_MESSAGE, false, true),
        RejectEntry(RejectReason.BannedCategory, HIDDEN_WORD_MESSAGE, false, true),
        RejectEntry(RejectReason.DeadEndWord, "이 단어 다음에는 이을 단어가 없어요. 다른 단어를 찾아봐요", true, false),
        RejectEntry(
            RejectReason.DeadEndOnFirstMove,
            "이 단어 다음에는 이을 단어가 없어요. 처음에는 상대가 이을 수 있는 단어를 내 봐요",
            true,
            false,
        ),
    ).associateBy { it.reason }

    /** 사유별 안내. 사유는 엔진의 reason 값으로만 정한다. */
    fun reject(reason: RejectReason): RejectEntry = rejectTable.getValue(reason)

    val allRejectEntries: Collection<RejectEntry> get() = rejectTable.values

    // ───────────────────────── 시작 화면 ─────────────────────────

    const val APP_TITLE_LINE1 = "끝말잇기"
    const val APP_TITLE_LINE2 = "배틀"
    const val PLAY_AI_BUTTON = "AI와 대결"
    const val PLAY_NEARBY_BUTTON = "친구 폰과 대결"
    /** 제목 화면의 About 버튼(ADR-0059 — "자료 출처"에서 바뀜). */
    const val ABOUT_BUTTON = "About"
    const val LOADING = "단어 사전을 준비하고 있어요"
    const val ENGINE_NOT_READY_TITLE = "엔진 준비 중"
    const val ENGINE_NOT_READY_NOTE = "게임을 준비하고 있어요. 다음에 다시 만나요!"
    const val STARTUP_DICTIONARY_FAILED = "단어 사전을 준비하지 못했어요. 선생님이나 어른에게 알려 주세요"
    const val STARTUP_STORAGE_HINT = "기기의 저장 공간이 넉넉한지 어른이 확인해 주세요"
    const val RETRY_BUTTON = "다시 해 보기"
    const val BACK_BUTTON = "돌아가기"

    // ───────────────────────── 친구 폰과 대결 (BLE — 단위 B3, ADR-0052·0054) ─────────────────────────
    // 라이브러리의 안내 글은 그리지 않는다. 단계·사유 값으로 아래 표에서 고른다(ADR-0052 §5).
    // 누구 탓인지 말하지 않는다. 기기 이름·주소를 넣지 않는다. 상대 이름은 따로 띄운다(문장에 끼워 넣지 않는다).

    /** 한 단계의 화면 글(제목 + 설명 한두 줄). */
    data class NearbyCopy(val title: String, val note: String? = null)

    const val NEARBY_PREPARING = "준비하고 있어요"

    // 권한 안내(시스템 창 앞 — ADR-0054 §3)
    const val NEARBY_PERMISSION_TITLE = "어른과 함께 해요"
    const val NEARBY_PERMISSION_NOTE = "친구 폰을 찾으려면 블루투스 허락이 필요해요. 선생님이나 보호자와 함께 눌러 주세요"
    const val NEARBY_PERMISSION_FACT_INTERNET = "인터넷은 쓰지 않아요. 옆에 있는 폰하고만 이어져요"
    const val NEARBY_PERMISSION_FACT_LOCATION = "내 위치는 쓰지 않아요"
    const val NEARBY_PERMISSION_ALLOW = "허락하러 가기"
    const val NEARBY_PERMISSION_LATER = "다음에 할래요"

    // 거절했을 때 — 탓하지 않고 AI 대결로
    const val NEARBY_DECLINED_TITLE = "괜찮아요"
    const val NEARBY_DECLINED_NOTE = "AI와 대결할 수 있어요"
    const val NEARBY_DECLINED_ASK_AGAIN = "다시 허락하러 가기"

    // 다시 물을 수 없게 거절됐을 때 — 기기의 앱 설정(웹 주소가 아니다)
    const val NEARBY_BLOCKED_TITLE = "어른에게 부탁해요"
    const val NEARBY_BLOCKED_NOTE = "기기 설정에서 이 앱의 '근처 기기' 권한을 켜 주세요"
    const val NEARBY_OPEN_SETTINGS = "설정 열기 (어른과 함께)"

    // 블루투스 꺼짐
    const val NEARBY_BLUETOOTH_OFF_TITLE = "블루투스가 꺼져 있어요"
    const val NEARBY_BLUETOOTH_OFF_NOTE = "블루투스를 켜야 친구 폰을 찾을 수 있어요"
    const val NEARBY_BLUETOOTH_ON = "블루투스 켜기"

    // 이 기기에서는 안 될 때
    const val NEARBY_UNSUPPORTED_TITLE = "이 기기에서는 할 수 없어요"
    const val NEARBY_UNSUPPORTED_NOTE = "이 기기는 친구 폰과 대결을 할 수 없어요. AI와 대결해 봐요"
    const val NEARBY_RESTRICTED_TITLE = "지금은 할 수 없어요"
    const val NEARBY_RESTRICTED_NOTE = "기기 설정이 블루투스를 막고 있어요. 어른에게 알려 주세요"

    // 부딪히기
    const val NEARBY_BUMP_TITLE = "친구 폰과 살짝 부딪혀요"
    const val NEARBY_BUMP_NOTE = "두 사람 모두 이 화면을 켜 두어요"
    const val NEARBY_BUMP_AGAIN_TITLE = "다시 부딪혀 봐요"
    const val NEARBY_BUMP_AGAIN_NOTE = "친구 폰을 찾지 못했어요. 한 번 더 살짝 부딪혀요"
    const val NEARBY_CREATE_ROOM = "방 만들기"
    const val NEARBY_SEARCHING = "친구 폰을 찾고 있어요"

    // 확인 숫자
    const val NEARBY_CONFIRM_TITLE = "두 화면의 숫자가 같나요?"
    const val NEARBY_CONFIRM_NOTE = "친구 화면의 숫자와 같으면 눌러요"
    const val NEARBY_CONFIRM_YES = "같아요"
    const val NEARBY_CONFIRM_NO = "달라요"
    const val NEARBY_CONFIRM_WAITING = "친구가 누르기를 기다리고 있어요"

    // 들어가기·방
    const val NEARBY_JOINING = "친구 폰과 이어지고 있어요"
    const val NEARBY_WAITING_FRIEND_TITLE = "친구를 기다리고 있어요"
    const val NEARBY_WAITING_FRIEND_NOTE = "친구 폰과 살짝 부딪혀요"

    // ── 방 번호로 들어가기(ADR-0065 — kid-safety-reviewer 검토 전 제안) ──
    const val NEARBY_CODE_ENTRY_BUTTON = "번호로 들어가기"
    const val NEARBY_CODE_ENTRY_TITLE = "방 번호를 넣어요"
    const val NEARBY_CODE_ENTRY_NOTE = "친구 화면에 보이는 숫자가 6개예요"
    const val NEARBY_CODE_JOIN = "들어가기"
    const val NEARBY_CODE_DELETE = "지우기"
    const val NEARBY_CODE_BUMP_INSTEAD = "부딪히기로 하기"
    const val NEARBY_CODE_REST_TITLE = "번호가 맞지 않았어요. 잠깐 쉬었다가 다시 해 봐요"
    const val NEARBY_CODE_WAITING_TITLE = "친구가 숫자를 보고 있어요"
    const val NEARBY_CODE_WAITING_NOTE = "친구 화면에 이 숫자가 보이면 친구가 '들어와요'를 눌러요"
    const val NEARBY_CODE_FAILED_TITLE = "번호로 방을 찾지 못했어요"
    const val NEARBY_CODE_FAILED_NOTE = "친구 화면의 번호를 다시 보고 넣어 봐요"
    const val NEARBY_CODE_TRY_AGAIN = "다시 넣기"
    const val NEARBY_ROOM_CODE_LABEL = "방 번호"
    const val NEARBY_ROOM_CODE_NOTE = "친구가 부딪히기 어려우면 이 번호를 넣어요"
    const val NEARBY_ROOM_CODE_ONLY_FRIEND = "번호는 같이 할 친구에게만 보여 줘요"
    const val NEARBY_ROOM_CODE_CHANGED = "번호가 바뀌었어요. 친구에게 새 번호를 보여 줘요"
    const val NEARBY_APPROVE_TITLE = "친구가 번호로 들어오려고 해요"
    const val NEARBY_APPROVE_NOTE = "숫자가 같을 때만 '들어와요'를 눌러요. 모르는 친구면 '들어오지 마요'를 눌러요"
    const val NEARBY_APPROVE_YES = "들어와요"
    const val NEARBY_APPROVE_NO = "들어오지 마요"
    const val NEARBY_ROOM_CLOSED_TITLE = "친구가 오지 않아서 방을 닫았어요"
    const val NEARBY_ROOM_REOPEN = "다시 방 만들기"

    /** 쉬는 동안 남은 초(올림). */
    fun nearbyRestSeconds(remainingMs: Long): String = "${(remainingMs.coerceAtLeast(0) + 999) / 1000}초"

    /** 번호로 들어가지 못한 까닭별 글. 모든 [CodeFailure]에 있다(시험). */
    fun nearbyCodeFailure(reason: CodeFailure): NearbyCopy = when (reason) {
        CodeFailure.NotFound -> NearbyCopy(NEARBY_CODE_FAILED_TITLE, NEARBY_CODE_FAILED_NOTE)
    }

    // 대결 중
    const val NEARBY_RECONNECTING = "다시 연결하고 있어요"
    const val NEARBY_RECONNECTING_NOTE = "잠시만 기다려요"

    /** BLE 대결에서 상대 차례일 때 힌트 줄("AI가 생각 중이에요…" 자리). */
    const val OPPONENT_TURN = "상대 차례예요"

    // 결과 화면(BLE)
    const val NEARBY_REMATCH_WAITING = "친구가 누르면 다시 시작해요"
    const val NEARBY_REMATCH_FRIEND_READY = "친구는 한 번 더 할 준비가 됐어요"
    const val NEARBY_FRIEND_LEFT = "친구와 연결이 끝났어요"

    /** 합류가 안 된 까닭별 글. 모든 [NearbyFailure]에 있다(시험). */
    fun nearbyFailure(reason: NearbyFailure): NearbyCopy = when (reason) {
        NearbyFailure.NoPeerFound -> NearbyCopy("친구 폰을 찾지 못했어요", "다시 부딪혀 봐요")
        NearbyFailure.Refused -> NearbyCopy("이번에는 함께하지 못했어요", "다시 해 볼까요?")
        NearbyFailure.VersionMismatch -> NearbyCopy("앱 버전이 달라요", "두 폰의 앱을 같은 버전으로 맞춰 달라고 어른에게 부탁해요")
        NearbyFailure.TimedOut -> NearbyCopy("시간이 지났어요", "다시 해 볼까요?")
        NearbyFailure.Cancelled -> NearbyCopy("그만두었어요", "다시 해 볼까요?")
        NearbyFailure.Other -> NearbyCopy("잘 이어지지 않았어요", "다시 해 볼까요?")
    }

    /** 무선 상태별 글. 모든 [NearbyRadio]에 있다(시험). */
    fun nearbyRadio(radio: NearbyRadio): NearbyCopy = when (radio) {
        NearbyRadio.Ready -> NearbyCopy(NEARBY_PREPARING)
        NearbyRadio.BluetoothOff -> NearbyCopy(NEARBY_BLUETOOTH_OFF_TITLE, NEARBY_BLUETOOTH_OFF_NOTE)
        NearbyRadio.PermissionNeeded -> NearbyCopy(NEARBY_PERMISSION_TITLE, NEARBY_PERMISSION_NOTE)
        NearbyRadio.PermissionDeniedForever -> NearbyCopy(NEARBY_BLOCKED_TITLE, NEARBY_BLOCKED_NOTE)
        NearbyRadio.BackgroundRestricted -> NearbyCopy(NEARBY_RESTRICTED_TITLE, NEARBY_RESTRICTED_NOTE)
        NearbyRadio.Unsupported -> NearbyCopy(NEARBY_UNSUPPORTED_TITLE, NEARBY_UNSUPPORTED_NOTE)
    }

    /** 단계별 제목·설명(대결·결과 단계는 대결·결과 화면이 그리므로 null). 모든 [NearbyStage]에 답한다(시험). */
    fun nearbyStage(stage: NearbyStage): NearbyCopy? = when (stage) {
        NearbyStage.Preparing -> NearbyCopy(NEARBY_PREPARING)
        NearbyStage.PermissionIntro -> nearbyRadio(NearbyRadio.PermissionNeeded)
        NearbyStage.PermissionDeclined -> NearbyCopy(NEARBY_DECLINED_TITLE, NEARBY_DECLINED_NOTE)
        NearbyStage.PermissionBlocked -> nearbyRadio(NearbyRadio.PermissionDeniedForever)
        NearbyStage.BluetoothOff -> nearbyRadio(NearbyRadio.BluetoothOff)
        is NearbyStage.RadioUnavailable -> nearbyRadio(stage.radio)
        is NearbyStage.WaitingForBump ->
            if (stage.again) NearbyCopy(NEARBY_BUMP_AGAIN_TITLE, NEARBY_BUMP_AGAIN_NOTE) else NearbyCopy(NEARBY_BUMP_TITLE, NEARBY_BUMP_NOTE)
        NearbyStage.Searching -> NearbyCopy(NEARBY_SEARCHING)
        is NearbyStage.Confirm ->
            NearbyCopy(NEARBY_CONFIRM_TITLE, if (stage.waitingForPeer) NEARBY_CONFIRM_WAITING else NEARBY_CONFIRM_NOTE)
        NearbyStage.Joining -> NearbyCopy(NEARBY_JOINING)
        is NearbyStage.WaitingForFriend -> NearbyCopy(NEARBY_WAITING_FRIEND_TITLE, NEARBY_WAITING_FRIEND_NOTE)
        is NearbyStage.EnteringCode ->
            if (stage.restMs != null) NearbyCopy(NEARBY_CODE_REST_TITLE) else NearbyCopy(NEARBY_CODE_ENTRY_TITLE, NEARBY_CODE_ENTRY_NOTE)
        is NearbyStage.CodeWaiting ->
            if (stage.confirmCode == null) NearbyCopy(NEARBY_SEARCHING) else NearbyCopy(NEARBY_CODE_WAITING_TITLE, NEARBY_CODE_WAITING_NOTE)
        is NearbyStage.CodeJoinFailed -> nearbyCodeFailure(stage.reason)
        is NearbyStage.ApproveCodeJoin -> NearbyCopy(NEARBY_APPROVE_TITLE, NEARBY_APPROVE_NOTE)
        NearbyStage.RoomClosedIdle -> NearbyCopy(NEARBY_ROOM_CLOSED_TITLE)
        is NearbyStage.Failed -> nearbyFailure(stage.reason)
        is NearbyStage.Battle, is NearbyStage.Result -> null
    }

    // ───────────────────────── AI 설정 화면 ─────────────────────────

    const val SETUP_LEVEL_HEADER = "AI 난이도"
    const val SETUP_NAME_HEADER = "내 이름"
    const val NAME_EDIT_HINT = "눌러서 바꿀 수 있어요"
    const val NAME_EDIT_RULE = "한글·영어·숫자로 8글자까지"
    const val NAME_EDIT_DONE = "확인"
    const val NAME_EDIT_PRIVACY = "진짜 이름은 쓰지 마요. 별명만 써요. 이 기기를 쓰는 다른 사람도 볼 수 있어요"
    const val NAME_NEW_BUTTON = "새 이름 받기"
    const val SETTINGS_RESET_BUTTON = "처음으로 되돌리기"
    /** 버튼 위 설명(ADR-0062·0064): 이름과 레벨 진행을 함께 지운다는 것이 분명하게. */
    const val SETTINGS_RESET_NOTE = "저장된 이름과 레벨이 지워져요. 새 이름으로 레벨 1부터 시작해요"
    /** 확인 창(game-rules §9.1 제안 문구 — 제목과 설명을 ". "으로 이으면 글자 그대로 같다). */
    const val RESET_CONFIRM_TITLE = "레벨과 이름이 처음으로 돌아가요"
    const val RESET_CONFIRM_NOTE = "되돌릴까요?"
    const val RESET_CONFIRM_FULL = "$RESET_CONFIRM_TITLE. $RESET_CONFIRM_NOTE"
    const val RESET_CONFIRM_YES = "네, 되돌릴래요"
    const val RESET_CONFIRM_NO = "그만두기"
    const val ON = "켜짐"
    const val OFF = "꺼짐"
    const val SELECTED = "골랐어요"
    const val START_BATTLE_BUTTON = "대결 시작!"

    /** start_match가 no_start_word로 실패했을 때(ffi-contract §6.1 — 설정 화면 안내). */
    const val NO_START_WORD_SETUP = "금지 설정이 너무 많아서 시작 단어를 고르지 못했어요. 설정에서 금지 설정을 조금 줄여 주세요"

    fun levelName(level: AiLevel): String = when (level) {
        AiLevel.Easy -> "쉬움"
        AiLevel.Normal -> "보통"
        AiLevel.Hard -> "어려움"
        AiLevel.Expert -> "전문가"
    }

    /**
     * 난이도 카드의 한 줄 설명(없으면 null). 전문가만(ADR-0063 §7 제안 문구 — kid-safety-reviewer 검토 대상).
     * 난이도 카드에 승리 점수를 적지 않는다(ADR-0064 §5).
     */
    fun levelNote(level: AiLevel): String? = when (level) {
        AiLevel.Expert -> "이을 단어가 없는 단어(한방단어)도 써요"
        else -> null
    }

    // ───────────────────────── 설정 화면 (ADR-0056) ─────────────────────────

    const val SETTINGS_BUTTON = "설정"
    const val SETTINGS_TITLE = "설정"
    const val SETTINGS_RULES_HEADER = "규칙"
    const val RULE_DUEUM_REVERSE = "두음법칙 역방향"
    const val RULE_DUEUM_REVERSE_NOTE = "역 → 력/녁으로도 시작할 수 있어요"
    const val KIND_DIALECT = "방언 쓰기"
    const val KIND_DIALECT_NOTE = "지역마다 다르게 쓰는 말"
    const val KIND_NORTH_KOREAN = "북한어 쓰기"
    const val KIND_NORTH_KOREAN_NOTE = "북한에서 쓰는 말"
    const val KIND_ARCHAIC = "옛말 쓰기"
    const val KIND_ARCHAIC_NOTE = "옛날에 쓰던 말"
    const val KIND_OPENDICT_ONLY = "우리말샘에만 있는 말 쓰기"
    const val KIND_OPENDICT_ONLY_NOTE = "다른 사전에는 없고 우리말샘에만 있는 말"

    /** 바꿀 수 없는 규칙 안내(설정 화면). */
    const val FIXED_RULE_TIME = "한 차례 30초"
    const val FIXED_RULE_DEAD_END = "첫 단어로는 끝이 막히는 말(한방단어)을 쓸 수 없어요"

    const val SETTINGS_ADULT_HEADER = "어른과 함께 정해요"
    const val BANNED_WORDS_LABEL = "쓰지 않을 단어"
    const val BANNED_WORDS_NOTE = "여기에 넣은 단어는 대결 화면에 보이지 않아요"
    const val BANNED_WORD_PLACEHOLDER = "단어 넣기"
    const val BANNED_WORD_ADD = "넣기"
    const val BANNED_WORD_REMOVE = "지우기"
    const val BANNED_WORDS_EMPTY = "아직 없어요"
    const val CATEGORIES_LABEL = "더 막을 종류"
    const val ALWAYS_BLOCKED_LABEL = "늘 막혀 있어요"
    const val ALWAYS_ON = "늘 켜짐"

    fun categoryName(category: OptionalCategory): String = when (category) {
        OptionalCategory.Specialized -> "어려운 전문어 막기"
        OptionalCategory.Religion -> "종교 용어 막기"
        OptionalCategory.Military -> "군사 용어 막기"
        OptionalCategory.Metal -> "금속 이름 막기"
        OptionalCategory.Mimetic -> "의성어·의태어 막기"
    }

    /** 카테고리 설명 줄(없으면 null). */
    fun categoryNote(category: OptionalCategory): String? = when (category) {
        OptionalCategory.Metal -> "마그네슘처럼 금속 이름"
        OptionalCategory.Mimetic -> "쿵, 퐁당처럼 소리·모양을 흉내 낸 말"
        else -> null
    }

    /** 기본 안전 프리셋 5종(엔진이 늘 적용 — 끌 수 없다, CLAUDE.md §6). 보이기만 한다. */
    val SAFETY_PRESET_NAMES: List<String> = listOf(
        "비속어·욕설",
        "성적 표현",
        "폭력·범죄",
        "혐오·차별",
        "약물·음주·흡연",
    )

    /** BLE 대결에서 받은 이름이 형식에 맞지 않을 때 보일 이름(ADR-0056 시험 N4). */
    const val NEARBY_UNKNOWN_NAME = "친구"

    /** AI 자리의 이름(이름 칸·말풍선 위). */
    const val AI_NAME = "AI"

    // ───────────────────────── 대결 화면 ─────────────────────────

    const val START_WORD_LABEL = "시작 단어"
    const val NEXT_CHARS_LABEL = "이 글자로 시작해요"
    const val INPUT_PLACEHOLDER = "단어를 써요"
    const val SUBMIT_BUTTON = "내기"
    const val GIVE_UP_BUTTON = "모르겠어요"
    const val FORFEIT_BUTTON = "그만하기"
    const val REMAINING_TIME_LABEL = "남은 시간"
    const val TIME_RUNNING_LOW = "시간이 얼마 안 남았어요"
    const val MY_TURN = "내 차례예요"
    const val AI_THINKING = "AI가 생각 중이에요…"

    /**
     * 상대가 낸 단어가 한방단어일 때, 내 차례의 안내 칸(game-rules §9.1, ADR-0063 — 글자 그대로. 제안 문구, 검토 대상).
     * 엔진의 word_accepted.dead_end 값으로만 정한다(판정이 아니다).
     */
    const val DEAD_END_HINT = "이 글자로 시작하는 단어가 없어요. '모르겠어요'를 눌러도 괜찮아요"

    /** CommandIgnored(not_your_turn) — 거절 문구가 아니라 차례 안내("친구" → "상대", ADR-0048). */
    const val NOT_YOUR_TURN = "지금은 상대 차례예요"

    const val MATCH_START_BANNER = "준비, 시작!"
    const val HIT_TITLE = "공격 성공!"

    /** 시간 초과로 턴 실패. */
    const val HIT_BY_TIMEOUT = "시간이 다 됐어요"

    /** '모르겠어요'로 턴 실패. */
    const val HIT_BY_GIVE_UP = "다음에 다시 도전해요"

    /** 풍선 터짐 소리 글자(연출). */
    const val POP_SOUND = "뿅"

    const val GIVE_UP_CONFIRM_TITLE = "이번 차례를 넘길까요?"

    /** 제목과 이 줄을 띄어 이으면 game-rules.md §9.1의 문구와 글자 그대로 같다(2026-12-07 "친구" → "상대"). */
    const val GIVE_UP_CONFIRM_NOTE = "넘기면 상대가 공격에 성공해요"
    const val GIVE_UP_CONFIRM_FULL = "$GIVE_UP_CONFIRM_TITLE $GIVE_UP_CONFIRM_NOTE"
    const val GIVE_UP_CONFIRM_YES = "네, 넘길래요"
    const val GIVE_UP_CONFIRM_NO = "더 생각해 볼래요"

    /** "그만하기" 창 — 누가 그만두는지 묻지 않는다(architecture.md §12.4, ADR-0048). */
    const val FORFEIT_CONFIRM_TITLE = "대결을 그만할까요?"
    const val FORFEIT_CONFIRM_NOTE = "그만하면 대결이 바로 끝나요"
    const val FORFEIT_CONFIRM_YES = "네, 그만할래요"
    const val FORFEIT_CONFIRM_NO = "계속하기"

    /** 대결 화면의 종료 안내. 이긴 선수 이름을 붙이지 않는다. */
    const val MATCH_OVER_BANNER = "대결 끝!"

    /** 엔진 오류로 대결을 이어 갈 수 없을 때(아이를 탓하지 않고 어른에게 알리게). */
    const val BATTLE_ERROR = "문제가 생겨서 대결을 이어 갈 수 없어요. 선생님이나 어른에게 알려 주세요"

    /** "2번째 판". */
    fun roundLabel(round: Int): String = "${round}번째 판"

    /** 남은 초(엔진의 remaining_ms를 올림한 값). */
    fun seconds(seconds: Int): String = "${seconds}초"

    // ───────────────────────── 결과 화면 ─────────────────────────

    const val RESULT_I_WON = "내가 이겼어요!"

    /** AI가 이겼을 때. 진 쪽을 깎아내리지 않고 다음을 권한다(아래 줄은 승인된 문구 "다음에 다시 도전해요"). */
    const val RESULT_AI_WON = "AI가 이겼어요"
    const val RESULT_AI_WON_NOTE = HIT_BY_GIVE_UP

    /** BLE 대결에서 상대가 이겼을 때(이름을 끼워 넣지 않는다). 아래 줄은 AI 대결과 같다. */
    const val RESULT_FRIEND_WON = "친구가 이겼어요"
    const val RESULT_FRIEND_WON_NOTE = HIT_BY_GIVE_UP

    /** 승자를 보여 주지 않는 종료(그만하기·시작 단어 없음)의 제목(ADR-0027). */
    const val RESULT_NO_WINNER_TITLE = MATCH_OVER_BANNER

    /** 그만하기로 끝난 대결의 까닭 줄(game-rules.md §9.1). 이긴 쪽을 보여 주지 않는다. */
    const val RESULT_BY_FORFEIT = "그만하기로 대결이 끝났어요"

    /** 새 판 시작 단어가 없어 승자 없이 끝났을 때. */
    const val RESULT_NO_START_WORD = "새로 시작할 단어가 없어서 여기까지 했어요"

    /** 연결이 끊겨 끝났을 때(BLE 대결 — game-rules.md §9.1, 글자 그대로). 승자 표시 없음. */
    const val RESULT_DISCONNECTED = "연결이 끊겨서 대결이 끝났어요"

    const val RESULT_ME = "나"

    // ───────────────────────── 경험치·레벨 (ADR-0064, game-rules §9.1) ─────────────────────────
    // 숫자는 모두 Rust 응답 값이다. 진 쪽을 비교·놀리는 말, "조금만 더 하면…" 같은 권유 문구를 두지 않는다.

    /** 레벨 칩·결과 화면의 "레벨 3". */
    fun levelLabel(level: Int): String = "레벨 $level"

    /** 결과 화면의 "경험치 +47"(받은 것이 0이면 화면이 이 줄을 숨긴다). */
    fun xpGained(gained: Int): String = "경험치 +$gained"

    /** 레벨이 올랐을 때 "레벨 4가 됐어요!" / "레벨 3이 됐어요!" — 조사는 숫자를 읽은 끝소리로 고른다. */
    fun levelUp(level: Int): String = "레벨 $level${numberSubjectParticle(level)} 됐어요!"

    /** 아라비아 숫자를 한자어로 읽었을 때의 주격 조사(끝자리 2·4·5·9 → "가", 그 밖 → "이" — 0은 십·백 등 받침). */
    fun numberSubjectParticle(n: Int): String = when (kotlin.math.abs(n) % 10) {
        2, 4, 5, 9 -> "가"
        else -> "이"
    }
    const val PLAY_AGAIN = "한 번 더!"
    const val GO_HOME = "처음으로"

    // ───────────────────────── About (ADR-0059) ─────────────────────────

    const val ABOUT_TITLE = "About"
    const val APP_NAME = "끝말잇기 배틀"
    const val VERSION_LABEL = "버전"
    const val MAKER_LABEL = "제작자"
    const val MAKER = "JuanStudio"
    const val CONTACT_LABEL = "문의 메일"

    /** 글자로만 보인다 — 링크·자동 링크 인식·길게 눌러 고르기·복사가 없다(ADR-0059 §3). */
    const val CONTACT_EMAIL = "kortie00@gmail.com"
    const val LICENSES_HEADER = "라이선스"
    const val LICENSE_EXPANDED = "펼쳐짐"
    const val LICENSE_COLLAPSED = "접힘"
    const val CLOSE_BUTTON = "닫기"
    const val FONT_LICENSE_HEADER = "Noto Sans KR 글꼴 라이선스 전문"

    /** Bouncy Castle(bcprov) 라이선스 전문의 머리말. 본문은 bcprov jar 안의 META-INF/LICENSE.md 그대로(res/raw). */
    const val BOUNCY_CASTLE_LICENSE_HEADER = "Bouncy Castle 라이선스 전문"
    const val OPEN_SOURCE_HEADER = "오픈소스 라이브러리"

    /**
     * 앱에 들어가는 라이브러리와 라이선스 이름. 라이선스 이름은 각 라이브러리의 Maven POM <licenses> 값 그대로다
     * (listenablefuture는 부모 POM guava-parent 26.0-android의 값). 무리별로 묶었다.
     */
    val OPEN_SOURCE_LIBRARIES: List<Pair<String, String>> = listOf(
        "AndroidX (Jetpack Compose, Activity, Lifecycle, Core 등)" to "The Apache Software License, Version 2.0",
        "Kotlin 표준 라이브러리, kotlinx.coroutines, kotlinx.serialization" to "Apache-2.0",
        "Google Play 결제 라이브러리 (billing, billing-ktx 9.1.0)" to "Android Software Development Kit License",
        "Google Play 서비스 (base, basement, tasks, location, places-placereport — 결제 라이브러리에 딸림)" to
            "Android Software Development Kit License",
        "Google datatransport, Firebase encoders (결제 라이브러리에 딸림)" to "The Apache Software License, Version 2.0",
        "Guava listenablefuture, javax.inject, JetBrains annotations, JSpecify" to "The Apache Software License, Version 2.0",
        // 가까운 친구와 대결(BLE — ADR-0055). BLE Proximity의 라이선스는 Apache-2.0(2026-12-08 사용자 결정,
        // 전문은 android/app/libs/LICENSE-proximity.txt). 이름·버전·라이선스 이름만 적는다(제작자 표기 없음).
        "BLE Proximity 0.1.0" to "Apache License 2.0",
        "Wire 런타임 (wire-runtime 5.5.1)" to "Apache-2.0",
        "Okio (3.9.1)" to "The Apache Software License, Version 2.0",
        "Bouncy Castle (bcprov-jdk18on 1.85)" to "Bouncy Castle Licence",
    )

    // ───────────────────────── 커피 후원 (ADR-0060) ─────────────────────────

    const val COFFEE_BUTTON = "개발자에게 커피 한 잔 ☕"
    const val ADULT_CHECK_TITLE = "어른이 풀어 주세요"
    const val ADULT_CHECK_NOTE = "후원은 어른만 할 수 있어요"
    const val ADULT_CHECK_WRONG = "답이 달라요. 새 문제를 풀어 주세요"
    const val ADULT_CHECK_PLACEHOLDER = "답"
    const val ADULT_CHECK_OK = "확인"
    const val CANCEL_BUTTON = "그만두기"
    const val COFFEE_WORKING = "잠시만요"
    const val COFFEE_PENDING = "결제를 기다리고 있어요"
    const val COFFEE_PENDING_NOTE = "결제가 끝나면 커피가 도착해요"
    const val COFFEE_THANKS = "고마워요!"
    const val COFFEE_THANKS_NOTE = "보내 준 커피 잘 마실게요"
    const val COFFEE_UNAVAILABLE = "지금은 후원할 수 없어요"
    const val COFFEE_UNAVAILABLE_NOTE = "다음에 다시 해 봐요"

    // ───────────────────────── 스플래시 (ADR-0059) ─────────────────────────

    const val SPLASH_MAKER = MAKER

    // ───────────────────────── 자료 출처 (About 안) ─────────────────────────

    /** THIRD_PARTY_NOTICES.md §2 "앱 크레딧 화면 표기"를 줄 단위로 그대로 옮겼다(Unity GameText). 주소는 눌리지 않는 글자다. */
    val DICTIONARY_CREDITS: List<String> = listOf(
        "단어 자료 출처",
        "국립국어원 「한국어기초사전」「표준국어대사전」「우리말샘」",
        "(krdict.korean.go.kr · stdict.korean.go.kr · opendict.korean.go.kr)",
        "github.com/spellcheck-ko/korean-dict-nikl 에서 받은 자료를",
        "끝말잇기용으로 고르고 다시 엮었습니다.",
        "라이선스: 크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 (CC BY-SA 2.0 KR)",
        "creativecommons.org/licenses/by-sa/2.0/kr/",
        "고쳐 엮은 단어 자료도 같은 라이선스로 배포합니다.",
    )

    /** 원주체 표기 — 확인된 사실만(ADR-0046 §3). 라이선스 이름을 적지 않는다. 웹 주소 없음. */
    val WONJU_FONT_CREDITS: List<String> = listOf(
        "글꼴: 원주체",
        "제작: Tlab Inc. ((주)티랩)",
        "Copyright © 2026 Wonju City Government",
        "라이선스 문서를 아직 받지 못했어요(출시 전에 확인)",
    )

    /** 글꼴 표기(Unity FontCredits 그대로 — THIRD_PARTY_NOTICES.md §3과 같게). */
    val FONT_CREDITS: List<String> = listOf(
        "글꼴: Noto Sans KR (버전 2.004)",
        "© 2014-2021 Adobe (http://www.adobe.com/).",
        "라이선스: SIL Open Font License, Version 1.1",
        "",
    ) + WONJU_FONT_CREDITS

    // ───────────────────────── 꾸밈 글꼴 문구 (ADR-0046 §2) ─────────────────────────

    /**
     * 꾸밈 글꼴(원주체)로 그리는 고정 문구 전체 — 앱 제목(36dp)만(ADR-0056)(시험 F1이 모든 글자가 외곽선 범위 안인지 본다).
     * 실행 중에 만든 글(닉네임·숫자·단어·이어 붙인 글)은 넣지 않는다.
     */
    val DISPLAY_STRINGS: List<String> = listOf(
        APP_TITLE_LINE1,
        APP_TITLE_LINE2,
    )
}
