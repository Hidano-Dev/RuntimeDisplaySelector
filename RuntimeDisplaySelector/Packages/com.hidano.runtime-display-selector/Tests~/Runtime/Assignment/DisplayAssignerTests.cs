using System.Collections.Generic;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner"/> 具象実装の EditMode テスト受け皿 (タスク 1.1)。
    /// 後続の TDD タスク (1.2 以降) で本クラスへ赤→緑のテストを追加していく足場として配置する。
    /// </summary>
    public sealed class DisplayAssignerTests
    {
        [Test]
        public void Constructor_WithInjectedAbstractions_CanBeInstantiated()
        {
            IDisplayInfoProvider infoProvider = new StubDisplayInfoProvider();
            ISpoutSenderStore senderStore = new StubSpoutSenderStore();

            var assigner = new DisplayAssigner(infoProvider, senderStore);

            Assert.IsNotNull(assigner);
        }

        private sealed class StubDisplayInfoProvider : IDisplayInfoProvider
        {
            public IReadOnlyList<DisplayInfo> GetDisplays() => System.Array.Empty<DisplayInfo>();
        }

        private sealed class StubSpoutSenderStore : ISpoutSenderStore
        {
            public void AssignCamera(int displayIndex, string senderName, UnityEngine.Camera camera) { }
            public void AssignRenderTexture(int displayIndex, string senderName, UnityEngine.RenderTexture texture) { }
            public void Release(int displayIndex) { }
            public void ReleaseAll() { }
            public bool Contains(int displayIndex) => false;
        }
    }
}
