// 그리지 않고 누름만 받는 칸. 스티커 버튼의 터치 영역(버튼 칸 전체)이다.
using UnityEngine.UI;

namespace WordChainBattle.Visual
{
    /// <summary>그리지 않고 누름만 받는 칸.</summary>
    public sealed class TouchArea : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
