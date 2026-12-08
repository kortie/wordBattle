package app.wordchain.game

import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import androidx.annotation.ChecksSdkIntAtLeast

/**
 * 가까운 기기(BLE) 대결을 보일지 정하는 단 한 곳(ADR-0053 §3). 이 판단은 BLE 라이브러리 클래스를 건드리지 않는다 —
 * `nearby/`의 클래스는 [isSupported]가 참일 때만 만든다.
 *
 * - API 31 미만: 버튼이 없다(잠긴 버튼·안내 글도 없다). 권한 안내·요청도 일어나지 않는다.
 * - 기기에 BLE가 없다(`FEATURE_BLUETOOTH_LE`): 버튼이 없다.
 * - BLE 광고를 못 하는 기기(31 이상): 버튼은 있고, 들어간 뒤 라이브러리의 무선 확인이 "지원하지 않는 기기"를 알린다
 *   ([NearbyRadio.Unsupported] — 광고 지원 여부는 블루투스를 켜야 알 수 있어 여기서 보지 않는다).
 */
object NearbyAvailability {
    const val MIN_SDK = 31

    /** 순수 판단(시험 대상). */
    fun isSupported(sdkInt: Int, hasBluetoothLe: Boolean): Boolean = sdkInt >= MIN_SDK && hasBluetoothLe

    /** 이 기기에서. PackageManager만 본다(블루투스 API·권한을 부르지 않는다). 참이면 API 31 이상이다(정적 검사가 안다). */
    @ChecksSdkIntAtLeast(api = MIN_SDK)
    fun isSupported(context: Context): Boolean =
        isSupported(Build.VERSION.SDK_INT, context.packageManager.hasSystemFeature(PackageManager.FEATURE_BLUETOOTH_LE))
}
