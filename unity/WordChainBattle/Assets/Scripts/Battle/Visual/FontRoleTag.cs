// 글자 칸의 글꼴 역할 표시(시험 F4가 훑는다). 화면 동작에는 쓰지 않는다.
using UnityEngine;

namespace WordChainBattle.Visual
{
    /// <summary>글자 칸이 어떤 역할(<see cref="FontRole"/>)로 만들어졌는지.</summary>
    public sealed class FontRoleTag : MonoBehaviour
    {
        public FontRole Role;
    }
}
