package app.wordchain.ui

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test

/** 대결 화면 채팅 기록의 끝 따라가기 판단. */
class ChatFollowTest {
    @Test
    fun newContent_alwaysFollows() {
        // 새 말풍선·구분선·타격 줄: 사용자가 위로 올려 둔 때에도 가장 최근 항목을 보여 준다.
        assertTrue(ChatFollow.shouldFollow(contentChanged = true, userScrolling = false, wasAtEnd = false, atEnd = false))
        assertTrue(ChatFollow.shouldFollow(contentChanged = true, userScrolling = false, wasAtEnd = true, atEnd = true))
    }

    @Test
    fun thinkingDotsBecomeWord_keyChangesEvenWithSameCount() {
        // 점 말풍선(항목 1) → AI 단어(항목 1): 항목 수는 같아도 따라가기 키가 바뀐다(예전 버그의 원인).
        val thinking = ChatContentKey(itemCount = 5, thinking = true)
        val word = ChatContentKey(itemCount = 5, thinking = false)
        assertNotEquals(thinking, word)
    }

    @Test
    fun layoutShrinkOrLastItemGrows_whileAtEnd_follows() {
        // 키보드가 열려 목록이 줄거나 마지막 말풍선이 커져 끝에서 떨어졌다(손가락은 가만히).
        assertTrue(ChatFollow.shouldFollow(contentChanged = false, userScrolling = false, wasAtEnd = true, atEnd = false))
    }

    @Test
    fun userScrollingUp_isNotFought() {
        assertFalse(ChatFollow.shouldFollow(contentChanged = false, userScrolling = true, wasAtEnd = true, atEnd = false))
        // 사용자가 올려 둔 뒤(이미 끝이 아니었다)에는 크기가 바뀌어도 끌어내리지 않는다.
        assertFalse(ChatFollow.shouldFollow(contentChanged = false, userScrolling = false, wasAtEnd = false, atEnd = false))
    }

    @Test
    fun alreadyAtEnd_noop() {
        assertFalse(ChatFollow.shouldFollow(contentChanged = false, userScrolling = false, wasAtEnd = true, atEnd = true))
        assertEquals(ChatContentKey(3, false), ChatContentKey(3, false))
    }
}
