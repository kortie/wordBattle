package app.wordchain.nearby

import dev.proximity.core.interfaces.AccelSample
import dev.proximity.core.interfaces.BumpSensor
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.filter

/**
 * 라이브러리의 [BumpSensor]를 감싸 [blocked]가 참인 동안 가속도 표본을 버린다.
 * 번호 화면(넣기·기다리기·못 들어감)에 있는 동안 부딪힘으로 다른 합류가 시작되지 않게 한다(ADR-0065 §2, §7 G4).
 * 라이브러리 인터페이스만 쓴다 — 라이브러리는 고치지 않는다.
 */
internal class GatedBumpSensor(private val inner: BumpSensor, private val blocked: () -> Boolean) : BumpSensor {
    override val samples: Flow<AccelSample>
        get() = inner.samples.filter { !blocked() }

    override fun start() = inner.start()

    override fun stop() = inner.stop()
}
