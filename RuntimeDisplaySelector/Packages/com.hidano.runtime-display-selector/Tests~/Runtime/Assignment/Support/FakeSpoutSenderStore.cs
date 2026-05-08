using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests.Support
{
    /// <summary>
    /// テスト専用の <see cref="ISpoutSenderStore"/> 実装。
    /// <see cref="AssignCamera"/> / <see cref="AssignRenderTexture"/> / <see cref="Release"/> /
    /// <see cref="ReleaseAll"/> / <see cref="Contains"/> の呼び出し履歴と引数を順序維持でキャプチャし、
    /// 任意のメソッドで <see cref="SpoutSenderCreationException"/> 等の例外を投げる「失敗モード」を持つ
    /// (タスク 1.2 / Req 10.5 の再伝播検証用)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 注入先 (<c>DisplayAssigner</c>) からの呼び出し回数・順序・引数を観測するスパイ兼スタブ。
    /// 既定では <see cref="Release"/> の no-op 契約 (spout-sender-integration Req 5.4) を踏襲し、
    /// <see cref="Contains"/> は内部レジストリに従って <c>true</c> / <c>false</c> を返す。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.Assignment.Tests</c>) に閉じており、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4 / 12.4)。
    /// </para>
    /// </remarks>
    public sealed class FakeSpoutSenderStore : ISpoutSenderStore
    {
        /// <summary>呼び出し種別。</summary>
        public enum CallKind
        {
            /// <see cref="ISpoutSenderStore.AssignCamera"/>
            AssignCamera,

            /// <see cref="ISpoutSenderStore.AssignRenderTexture"/>
            AssignRenderTexture,

            /// <see cref="ISpoutSenderStore.Release"/>
            Release,

            /// <see cref="ISpoutSenderStore.ReleaseAll"/>
            ReleaseAll,

            /// <see cref="ISpoutSenderStore.Contains"/>
            Contains,
        }

        /// <summary>
        /// <see cref="ISpoutSenderStore"/> 各メソッドの呼び出し記録。
        /// </summary>
        public readonly struct CallRecord
        {
            public CallKind Kind { get; }

            /// <summary>
            /// 呼び出し対象の論理ディスプレイ番号。
            /// <see cref="CallKind.ReleaseAll"/> の場合は <c>-1</c>。
            /// </summary>
            public int DisplayIndex { get; }

            /// <summary>
            /// 解決済みセンダー名 (Camera / RT モードのみ)。それ以外は <c>null</c>。
            /// </summary>
            public string SenderName { get; }

            /// <summary>
            /// Camera モード呼び出し時の引数 Camera (それ以外は <c>null</c>)。
            /// </summary>
            public Camera Camera { get; }

            /// <summary>
            /// RT モード呼び出し時の引数 RenderTexture (それ以外は <c>null</c>)。
            /// </summary>
            public RenderTexture RenderTexture { get; }

            public CallRecord(CallKind kind, int displayIndex, string senderName, Camera camera, RenderTexture renderTexture)
            {
                Kind = kind;
                DisplayIndex = displayIndex;
                SenderName = senderName;
                Camera = camera;
                RenderTexture = renderTexture;
            }
        }

        private readonly List<CallRecord> _calls = new List<CallRecord>();
        private readonly Dictionary<int, bool> _registry = new Dictionary<int, bool>();

        /// <summary>
        /// すべての呼び出しの履歴 (呼び出し順)。
        /// </summary>
        public IReadOnlyList<CallRecord> Calls => new ReadOnlyCollection<CallRecord>(_calls);

        /// <summary>
        /// 指定種別の呼び出し回数。
        /// </summary>
        public int CountOf(CallKind kind)
        {
            var c = 0;
            for (var i = 0; i < _calls.Count; i++)
            {
                if (_calls[i].Kind == kind)
                {
                    c++;
                }
            }
            return c;
        }

        /// <summary>
        /// 指定論理番号で <see cref="Contains"/> が <c>true</c> を返すように内部レジストリを更新する。
        /// </summary>
        public void SeedContains(int displayIndex, bool present = true)
        {
            _registry[displayIndex] = present;
        }

        /// <summary>
        /// 呼び出し履歴をクリアする。失敗モードや内部レジストリは保持する。
        /// </summary>
        public void ResetRecording()
        {
            _calls.Clear();
        }

        // -------- 失敗モード (例: SpoutSenderCreationException 再伝播の検証用) --------

        /// <summary>
        /// <see cref="AssignCamera(int, string, Camera)"/> 呼び出し時に強制的に投げる例外。
        /// <c>null</c> の場合は通常通り正常終了する。
        /// </summary>
        public Func<int, string, Camera, Exception> AssignCameraExceptionFactory { get; set; }

        /// <summary>
        /// <see cref="AssignRenderTexture(int, string, RenderTexture)"/> 呼び出し時に強制的に投げる例外。
        /// <c>null</c> の場合は通常通り正常終了する。
        /// </summary>
        public Func<int, string, RenderTexture, Exception> AssignRenderTextureExceptionFactory { get; set; }

        /// <summary>
        /// <see cref="Release(int)"/> 呼び出し時に強制的に投げる例外。
        /// <c>null</c> の場合は通常通り no-op として終了する。
        /// </summary>
        public Func<int, Exception> ReleaseExceptionFactory { get; set; }

        /// <summary>
        /// <see cref="AssignCameraExceptionFactory"/> に <see cref="SpoutSenderCreationException"/> を設定する shorthand。
        /// </summary>
        public void ThrowSpoutSenderCreationOnAssignCamera(string message = null)
        {
            AssignCameraExceptionFactory = (idx, name, _) =>
                new SpoutSenderCreationException(idx, name, new InvalidOperationException(message ?? "FakeSpoutSenderStore: forced failure on AssignCamera"));
        }

        /// <summary>
        /// <see cref="AssignRenderTextureExceptionFactory"/> に <see cref="SpoutSenderCreationException"/> を設定する shorthand。
        /// </summary>
        public void ThrowSpoutSenderCreationOnAssignRenderTexture(string message = null)
        {
            AssignRenderTextureExceptionFactory = (idx, name, _) =>
                new SpoutSenderCreationException(idx, name, new InvalidOperationException(message ?? "FakeSpoutSenderStore: forced failure on AssignRenderTexture"));
        }

        // -------- ISpoutSenderStore 実装 --------

        /// <inheritdoc />
        public void AssignCamera(int displayIndex, string senderName, Camera camera)
        {
            _calls.Add(new CallRecord(CallKind.AssignCamera, displayIndex, senderName, camera, null));
            var ex = AssignCameraExceptionFactory?.Invoke(displayIndex, senderName, camera);
            if (ex != null)
            {
                throw ex;
            }

            _registry[displayIndex] = true;
        }

        /// <inheritdoc />
        public void AssignRenderTexture(int displayIndex, string senderName, RenderTexture texture)
        {
            _calls.Add(new CallRecord(CallKind.AssignRenderTexture, displayIndex, senderName, null, texture));
            var ex = AssignRenderTextureExceptionFactory?.Invoke(displayIndex, senderName, texture);
            if (ex != null)
            {
                throw ex;
            }

            _registry[displayIndex] = true;
        }

        /// <inheritdoc />
        public void Release(int displayIndex)
        {
            _calls.Add(new CallRecord(CallKind.Release, displayIndex, null, null, null));
            var ex = ReleaseExceptionFactory?.Invoke(displayIndex);
            if (ex != null)
            {
                throw ex;
            }

            _registry.Remove(displayIndex);
        }

        /// <inheritdoc />
        public void ReleaseAll()
        {
            _calls.Add(new CallRecord(CallKind.ReleaseAll, -1, null, null, null));
            _registry.Clear();
        }

        /// <inheritdoc />
        public bool Contains(int displayIndex)
        {
            _calls.Add(new CallRecord(CallKind.Contains, displayIndex, null, null, null));
            return _registry.TryGetValue(displayIndex, out var present) && present;
        }
    }
}
