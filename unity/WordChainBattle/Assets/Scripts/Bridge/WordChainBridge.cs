// 네이티브 라이브러리(libwordchain_ffi.so)를 부르는 유일한 곳 (docs/ffi-contract.md §1, §7, §8.1).
//
// - [DllImport]는 이 파일의 Native 클래스에만 있다. 다른 스크립트는 IWordChainEngine에 의존한다.
// - 받은 문자열은 UTF-8로 복사한 뒤 곧바로 wc_string_free로 돌려준다(try/finally).
// - 명령·응답 JSON을 로그로 남기지 않는다(기기 로그에 아이의 입력과 금지어 목록이 남는다 — §6.4).
// - 판정 로직이 없다.
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WordChainBattle.Bridge
{
    /// <summary>실제 규칙 엔진(Rust). <see cref="Open"/>으로 만들고 <see cref="Dispose"/>로 닫는다.</summary>
    public sealed class WordChainBridge : IWordChainEngine
    {
        /// <summary>이 C# 바인딩이 기대하는 계약 버전(§7). 라이브러리의 값과 다르면 엔진을 만들지 않는다.</summary>
        public const uint ExpectedAbiVersion = 2;

        private readonly EngineHandle _handle;
        private int _busy;

        private WordChainBridge(EngineHandle handle)
        {
            _handle = handle;
        }

        /// <summary>
        /// 라이브러리를 쓸 수 있는지 확인한다. 시작할 때 가장 먼저 부른다(§1.2).
        /// 라이브러리가 없거나, 함수가 없거나, 버전이 다르면 모두 <see cref="WordChainLibraryException"/>이다.
        /// </summary>
        public static void EnsureCompatible()
        {
            uint actual;
            try
            {
                actual = Native.wc_abi_version();
            }
            catch (DllNotFoundException e)
            {
                throw new WordChainLibraryException("native library " + Native.Lib + " was not found", e);
            }
            catch (EntryPointNotFoundException e)
            {
                throw new WordChainLibraryException("native library " + Native.Lib + " has no wc_abi_version", e);
            }

            if (actual != ExpectedAbiVersion)
            {
                throw new WordChainLibraryException(
                    "ABI version mismatch: expected " + ExpectedAbiVersion + ", library has " + actual);
            }
        }

        /// <summary>
        /// 엔진을 만든다. 대결은 시작하지 않는다.
        /// </summary>
        /// <param name="dictDbPath">
        /// 사전 DB <b>파일</b>(words.sqlite)의 실제 절대 경로. Android의 StreamingAssets(APK 안) 경로는 넘길 수 없다 —
        /// <see cref="DictionaryInstaller"/>가 복사해 둔 경로를 넘긴다(§9).
        /// </param>
        /// <exception cref="WordChainLibraryException">라이브러리를 쓸 수 없다(없음, 버전 불일치).</exception>
        /// <exception cref="WordChainEngineException">사전을 열 수 없다(<c>dict_open_failed</c>, <c>dict_schema_mismatch</c> 등).</exception>
        public static WordChainBridge Open(string dictDbPath)
        {
            if (dictDbPath == null)
            {
                throw new ArgumentNullException(nameof(dictDbPath));
            }

            EnsureCompatible();

            IntPtr engine;
            IntPtr error;
            try
            {
                engine = Native.wc_engine_new(ToUtf8Z(dictDbPath, nameof(dictDbPath)), out error);
            }
            catch (EntryPointNotFoundException e)
            {
                throw new WordChainLibraryException("native library " + Native.Lib + " has no wc_engine_new", e);
            }

            if (engine != IntPtr.Zero)
            {
                // 성공하면 *out_error는 NULL이다. 그래도 값이 있으면 해제한다(NULL은 무시된다).
                Native.wc_string_free(error);
                return new WordChainBridge(new EngineHandle(engine));
            }

            if (error == IntPtr.Zero)
            {
                throw new WordChainProtocolException("wc_engine_new returned NULL without an error");
            }

            throw WordChainJson.ParseError(TakeString(error));
        }

        /// <inheritdoc />
        public EngineResponse Apply(WordChainCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            var commandUtf8 = ToUtf8Z(WordChainJson.SerializeCommand(command), nameof(command));

            // 한 핸들에 대한 호출은 겹치면 안 된다(§8.1). 겹치지 않게 하는 책임은 C#에 있으므로 여기서 막는다.
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            {
                throw new InvalidOperationException("WordChainBridge.Apply calls must not overlap");
            }

            string responseJson;
            try
            {
                var addedRef = false;
                try
                {
                    // 이미 닫은 핸들이면 여기서 ObjectDisposedException이 난다(해제 뒤 사용 차단).
                    _handle.DangerousAddRef(ref addedRef);
                    responseJson = TakeString(Native.wc_engine_apply(_handle.DangerousGetHandle(), commandUtf8));
                }
                finally
                {
                    if (addedRef)
                    {
                        _handle.DangerousRelease();
                    }
                }
            }
            finally
            {
                Volatile.Write(ref _busy, 0);
            }

            return WordChainJson.ParseResponse(responseJson);
        }

        /// <summary>엔진을 닫는다(사전 DB도 닫힌다). 여러 번 불러도 된다.</summary>
        public void Dispose()
        {
            _handle.Dispose();
        }

        /// <summary>NUL로 끝나는 UTF-8 바이트열로 바꾼다. 기본 string 마샬링은 UTF-8이 아닐 수 있어 쓰지 않는다.</summary>
        private static byte[] ToUtf8Z(string text, string what)
        {
            if (text.IndexOf('\0') >= 0)
            {
                throw new ArgumentException(what + " must not contain a NUL character");
            }

            var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            return bytes;
        }

        /// <summary>Rust가 돌려준 문자열을 복사하고 <b>곧바로</b> 해제한다. 버퍼의 내용은 고치지 않는다(§1.3).</summary>
        private static string TakeString(IntPtr raw)
        {
            if (raw == IntPtr.Zero)
            {
                throw new WordChainProtocolException("the native library returned a NULL string");
            }

            try
            {
                var length = 0;
                while (Marshal.ReadByte(raw, length) != 0)
                {
                    length++;
                }

                var bytes = new byte[length];
                Marshal.Copy(raw, bytes, 0, length);
                return Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                // 정적 오류 문자열(§6.3)이 와도 구분하지 않고 부른다. Rust가 알아보고 해제하지 않는다.
                Native.wc_string_free(raw);
            }
        }

        /// <summary>
        /// 엔진 핸들을 <b>감싸기만</b> 한다(해제 누락 방지, 해제 뒤 사용 차단).
        /// P/Invoke 인자로는 넘기지 않는다 — 선언은 IntPtr이다(§8.1).
        /// Dispose를 놓치면 종료자 스레드가 wc_engine_free를 부른다(계약이 허용한다).
        /// </summary>
        private sealed class EngineHandle : SafeHandle
        {
            internal EngineHandle(IntPtr engine)
                : base(IntPtr.Zero, true)
            {
                SetHandle(engine);
            }

            public override bool IsInvalid => handle == IntPtr.Zero;

            protected override bool ReleaseHandle()
            {
                Native.wc_engine_free(handle);
                return true;
            }
        }

        /// <summary>C 함수 다섯 개(§1.1). 포인터는 모두 IntPtr로 선언한다.</summary>
        private static class Native
        {
            // Android: libwordchain_ffi.so (Plugins/Android/libs/arm64-v8a), 에디터: Plugins/Editor/<호스트>/
            internal const string Lib = "wordchain_ffi";

            [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
            internal static extern uint wc_abi_version();

            [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr wc_engine_new(byte[] dictDbPathUtf8NullTerminated, out IntPtr outError);

            [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr wc_engine_apply(IntPtr engine, byte[] commandJsonUtf8NullTerminated);

            [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void wc_string_free(IntPtr s);

            [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void wc_engine_free(IntPtr engine);
        }
    }
}
