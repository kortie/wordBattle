// Android manifest 글에서 지정한 권한을 지우는 순수 함수(Unity API를 쓰지 않는다 — 에디터 없이 검사할 수 있게).
// 쓰는 곳: OfflineManifestPostprocessor.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace WordChainBattle.Bridge.Editor
{
    internal static class AndroidManifestPermissionStripper
    {
        internal const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        internal const string ToolsNamespace = "http://schemas.android.com/tools";

        // 권한을 선언하는 요소들. SDK 버전 조건이 붙은 변형도 같은 권한을 넣는다.
        private static readonly string[] PermissionElements =
        {
            "uses-permission",
            "uses-permission-sdk-23",
            "uses-permission-sdk-m",
        };

        /// <summary>
        /// manifest 글에서 <paramref name="permission"/> 선언을 모두 지운다.
        /// <paramref name="addRemoveMarker"/>가 참이면 <c>tools:node="remove"</c> 표시를 하나 남긴다.
        /// 이 표시는 Gradle의 manifest 병합기가 라이브러리(.aar 등)에서 들어오는 같은 권한까지 지우게 한다.
        /// 표시는 앱 모듈(launcher)의 manifest에만 넣는다(병합 우선순위가 가장 높다).
        /// </summary>
        /// <param name="removed">지운 선언 수(이미 있던 remove 표시는 세지 않는다).</param>
        internal static string Strip(string manifestXml, string permission, bool addRemoveMarker, out int removed)
        {
            if (manifestXml == null)
            {
                throw new ArgumentNullException(nameof(manifestXml));
            }

            if (string.IsNullOrEmpty(permission))
            {
                throw new ArgumentException("permission is empty", nameof(permission));
            }

            var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            document.LoadXml(manifestXml);

            var root = document.DocumentElement;
            if (root == null || root.Name != "manifest")
            {
                throw new XmlException("root element is not <manifest>");
            }

            var targets = new List<XmlElement>();
            foreach (XmlNode node in root.ChildNodes)
            {
                if (node is XmlElement element
                    && Array.IndexOf(PermissionElements, element.Name) >= 0
                    && element.GetAttribute("name", AndroidNamespace) == permission)
                {
                    targets.Add(element);
                }
            }

            removed = 0;
            foreach (var element in targets)
            {
                if (!IsRemoveMarker(element))
                {
                    removed++;
                }

                // 요소 앞의 들여쓰기(공백 노드)도 같이 지워 빈 줄이 남지 않게 한다.
                if (element.PreviousSibling is XmlWhitespace || element.PreviousSibling is XmlSignificantWhitespace)
                {
                    root.RemoveChild(element.PreviousSibling);
                }

                root.RemoveChild(element);
            }

            if (addRemoveMarker)
            {
                if (string.IsNullOrEmpty(root.GetAttribute("xmlns:tools")))
                {
                    root.SetAttribute("xmlns:tools", ToolsNamespace);
                }

                var marker = document.CreateElement("uses-permission");
                marker.SetAttribute("name", AndroidNamespace, permission);
                marker.SetAttribute("node", ToolsNamespace, "remove");
                // 접두사를 고정한다(android:, tools:).
                marker.Attributes["name", AndroidNamespace].Prefix = "android";
                marker.Attributes["node", ToolsNamespace].Prefix = "tools";

                root.InsertBefore(marker, root.FirstChild);
                root.InsertBefore(document.CreateWhitespace("\n    "), marker);
            }

            var settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                OmitXmlDeclaration = !(document.FirstChild is XmlDeclaration),
            };

            using (var stream = new MemoryStream())
            {
                using (var writer = XmlWriter.Create(stream, settings))
                {
                    document.Save(writer);
                }

                return settings.Encoding.GetString(stream.ToArray());
            }
        }

        /// <summary>권한 선언이 남아 있는지(remove 표시는 선언으로 보지 않는다).</summary>
        internal static bool Declares(string manifestXml, string permission)
        {
            var document = new XmlDocument { XmlResolver = null };
            document.LoadXml(manifestXml);
            var root = document.DocumentElement;
            if (root == null)
            {
                return false;
            }

            foreach (XmlNode node in root.ChildNodes)
            {
                if (node is XmlElement element
                    && Array.IndexOf(PermissionElements, element.Name) >= 0
                    && element.GetAttribute("name", AndroidNamespace) == permission
                    && !IsRemoveMarker(element))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsRemoveMarker(XmlElement element)
        {
            return element.GetAttribute("node", ToolsNamespace) == "remove";
        }
    }
}
