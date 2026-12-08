package app.wordchain.ui

import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.snapshotFlow

// 채팅 기록이 늘 마지막 항목까지 보이게 따라간다(대결 화면).
//
// 예전에는 LaunchedEffect(항목 수)만 썼다. 그래서
// - AI '생각 중' 점 말풍선이 AI 단어로 바뀔 때(항목 수가 같다 — 점 1개 빠지고 단어 1개 들어옴) 스크롤하지 않았고,
//   더 큰 단어 말풍선의 아래쪽이 잘렸다.
// - 키보드가 열려 목록 높이가 줄거나 마지막 항목의 높이가 바뀔 때도 아무 일이 없었다.
// - animateScrollToItem은 어림한 크기로 움직이다 끝나서, 도중에 크기가 바뀌면 끝에 못 미칠 수 있었다.
// 지금은 (1) 내용이 바뀌면(항목 수·생각 중 여부) 마지막 항목으로 가고, (2) 끝에 붙어 있었는데 사용자가 굴리지 않았는데도
// 끝에서 떨어지면(키보드·크기 변화) 다시 끝으로 붙인다. 움직인 뒤에는 한 번 더 바로 맞춘다.

/** 언제 끝으로 따라갈지(순수 함수 — 단위 시험). */
internal object ChatFollow {
    /**
     * @param contentChanged 항목이 더해지거나 마지막 항목이 바뀌었다
     * @param userScrolling 지금 스크롤 중이다(손가락·관성)
     * @param wasAtEnd 바로 전에 끝에 붙어 있었다
     * @param atEnd 지금 끝이다(더 아래로 갈 수 없다)
     */
    fun shouldFollow(contentChanged: Boolean, userScrolling: Boolean, wasAtEnd: Boolean, atEnd: Boolean): Boolean =
        contentChanged || (!userScrolling && wasAtEnd && !atEnd)
}

/** 따라가기의 바탕 값. [itemCount]는 목록의 항목 수, [thinking]은 AI 점 말풍선이 있는지. */
internal data class ChatContentKey(val itemCount: Int, val thinking: Boolean)

@Composable
internal fun FollowChatEnd(listState: LazyListState, key: ChatContentKey, reducedMotion: Boolean) {
    val currentKey by rememberUpdatedState(key)
    val reduced by rememberUpdatedState(reducedMotion)
    LaunchedEffect(listState) {
        var lastKey: ChatContentKey? = null
        var wasAtEnd = true
        // canScrollForward가 바뀌는 때(키보드로 높이가 줄었다, 마지막 말풍선이 커졌다)와 내용이 바뀌는 때에만 깬다.
        snapshotFlow { Triple(currentKey, listState.canScrollForward, listState.isScrollInProgress) }
            .collect { (k, canForward, scrolling) ->
                val atEnd = !canForward
                val changed = k != lastKey
                lastKey = k
                val follow = k.itemCount > 0 &&
                    ChatFollow.shouldFollow(contentChanged = changed, userScrolling = scrolling, wasAtEnd = wasAtEnd, atEnd = atEnd)
                wasAtEnd = atEnd
                if (follow) {
                    val last = k.itemCount - 1
                    if (changed && !reduced) listState.animateScrollToItem(last)
                    // 마지막 항목 맨 위로 가라고 하면 목록이 끝에서 멈춘다(더 내려갈 곳이 없다) — 그래서 끝까지 다 보인다.
                    // 움직이는 동안 크기가 바뀌었어도 여기서 바로 맞춘다.
                    listState.scrollToItem((currentKey.itemCount - 1).coerceAtLeast(0))
                    wasAtEnd = true
                }
            }
    }
}
