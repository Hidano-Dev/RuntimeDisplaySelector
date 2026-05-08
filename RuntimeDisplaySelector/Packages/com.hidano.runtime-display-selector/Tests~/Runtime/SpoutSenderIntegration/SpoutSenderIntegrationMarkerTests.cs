using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// EditMode と PlayMode の双方で本テストアセンブリが Test Runner に
    /// 認識されることを検証するためのマーカー (タスク 1.2 の観測可能な完了状態)。
    /// 本クラスはタスク 1.3 以降で本格的なテストが追加された段階で削除可能。
    /// </summary>
    public sealed class SpoutSenderIntegrationMarkerTests
    {
        [Test]
        public void EditModeAssembly_IsDiscoveredByTestRunner()
        {
            Assert.Pass();
        }

        [UnityTest]
        public IEnumerator PlayModeAssembly_IsDiscoveredByTestRunner()
        {
            yield return null;
            Assert.Pass();
        }
    }
}
