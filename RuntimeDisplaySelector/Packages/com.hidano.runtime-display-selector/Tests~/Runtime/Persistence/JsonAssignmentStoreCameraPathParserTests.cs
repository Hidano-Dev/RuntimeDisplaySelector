using NUnit.Framework;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 3.2: CameraPath プレフィックス解析
    /// (<c>[DontDestroyOnLoad]/</c> と <c>{sceneName}::</c>) と兄弟インデックス記法
    /// (<c>name[idx]</c>) を抽出する内部パーサ <see cref="JsonAssignmentStore.ParseCameraPath"/>
    /// の挙動を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) プレフィックスの組合せ (なし / DDoL のみ / シーン名のみ / 両方) と
    /// 兄弟インデックス指定の有無を網羅した表形式テスト (Req 7.2 / 7.3 / 7.4 / 7.5)、
    /// (b) <c>idx</c> 指定がない場合は 0 番目扱い、(c) 数値でない <c>[...]</c> 記法は
    /// 構文エラーとして扱わず「名前の一部」と判定する安全側倒し方針。
    /// </para>
    /// <para>
    /// パーサは <c>internal static</c> として公開され、
    /// <c>InternalsVisibleTo("Hidano.RuntimeDisplaySelector.Persistence.Tests")</c>
    /// 経由でのみテストアセンブリから参照される。Restore ループ本体への組み込みおよび
    /// 実 GameObject ヒエラルキーに対する逆引きはタスク 3.3 / 4.2 で扱う。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreCameraPathParserTests
    {
        // -----------------------------------------------------------------
        // プレフィックスの組合せ × 兄弟インデックス有無の表形式網羅 (Req 7.2 / 7.3 / 7.4 / 7.5)
        // -----------------------------------------------------------------

        [Test]
        public void ParseCameraPath_PlainPath_HasNoPrefixAndZeroIndexedTokens()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Camera");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False,
                "プレフィックスなしの基本パスでは DontDestroyOnLoad フラグは false (Req 7.2)。");
            Assert.That(result.SceneName, Is.Null,
                "プレフィックスなしの基本パスでは SceneName は null (Req 7.2)。");
            AssertTokens(result, ("Root", 0), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_WithDontDestroyOnLoadPrefix_StripsPrefixAndKeepsTokens()
        {
            var result = JsonAssignmentStore.ParseCameraPath("[DontDestroyOnLoad]/Root/Camera");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.True,
                "[DontDestroyOnLoad]/ プレフィックスは検出される (Req 7.3)。");
            Assert.That(result.SceneName, Is.Null);
            AssertTokens(result, ("Root", 0), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_WithSceneNamePrefix_ExtractsSceneNameAndKeepsTokens()
        {
            var result = JsonAssignmentStore.ParseCameraPath("MyScene::Root/Camera");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            Assert.That(result.SceneName, Is.EqualTo("MyScene"),
                "{sceneName}:: プレフィックスは SceneName として抽出される (Req 7.4)。");
            AssertTokens(result, ("Root", 0), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_WithBothPrefixes_DetectsDontDestroyOnLoadAndSceneName()
        {
            var result = JsonAssignmentStore.ParseCameraPath("[DontDestroyOnLoad]/MyScene::Root/Camera");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.True,
                "DontDestroyOnLoad とシーン名が併用されても DontDestroyOnLoad が検出される (Req 7.2)。");
            Assert.That(result.SceneName, Is.EqualTo("MyScene"),
                "DontDestroyOnLoad とシーン名が併用されても SceneName が抽出される (Req 7.2 / 7.4)。");
            AssertTokens(result, ("Root", 0), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 兄弟インデックス記法の網羅 (Req 7.5)
        // -----------------------------------------------------------------

        [Test]
        public void ParseCameraPath_WithSiblingIndexOnLeaf_ParsesIndex()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Group/Camera[1]");

            AssertTokens(result, ("Root", 0), ("Group", 0), ("Camera", 1));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_WithSiblingIndexOnIntermediate_ParsesIndex()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root[2]/Camera");

            AssertTokens(result, ("Root", 2), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_WithMultiDigitIndex_ParsesIndex()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Group[12]/Camera[345]");

            AssertTokens(result, ("Root", 0), ("Group", 12), ("Camera", 345));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_WithoutSiblingIndex_DefaultsToZero()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Group/Camera");

            AssertTokens(result, ("Root", 0), ("Group", 0), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_DontDestroyOnLoadWithSiblingIndex_CombinesPrefixAndIndex()
        {
            var result = JsonAssignmentStore.ParseCameraPath("[DontDestroyOnLoad]/Group/Camera[2]");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.True);
            Assert.That(result.SceneName, Is.Null);
            AssertTokens(result, ("Group", 0), ("Camera", 2));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_SceneNameWithSiblingIndex_CombinesPrefixAndIndex()
        {
            var result = JsonAssignmentStore.ParseCameraPath("MyScene::Group/Camera[3]");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            Assert.That(result.SceneName, Is.EqualTo("MyScene"));
            AssertTokens(result, ("Group", 0), ("Camera", 3));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_BothPrefixesWithSiblingIndex_CombinesAll()
        {
            var result = JsonAssignmentStore.ParseCameraPath(
                "[DontDestroyOnLoad]/MyScene::Root/Group/Camera[1]");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.True);
            Assert.That(result.SceneName, Is.EqualTo("MyScene"));
            AssertTokens(result, ("Root", 0), ("Group", 0), ("Camera", 1));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 安全側倒し: 非数値 [...] / 空 [] はトークン名の一部として扱う
        // -----------------------------------------------------------------

        [Test]
        public void ParseCameraPath_NonNumericBracket_TreatsBracketAsPartOfName()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Camera[abc]");

            AssertTokens(result, ("Root", 0), ("Camera[abc]", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_EmptyBracket_TreatsBracketAsPartOfName()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Camera[]");

            AssertTokens(result, ("Root", 0), ("Camera[]", 0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_BracketOnlySegment_TreatsBracketAsName()
        {
            // 名前部が空 (`[1]` のみ) の場合は安全側倒しでセグメント全体を名前扱いとし、idx=0 とする。
            var result = JsonAssignmentStore.ParseCameraPath("Root/[1]");

            AssertTokens(result, ("Root", 0), ("[1]", 0));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 入力境界: null / 空 / プレフィックスのみ
        // -----------------------------------------------------------------

        [Test]
        public void ParseCameraPath_NullInput_ReturnsEmpty()
        {
            var result = JsonAssignmentStore.ParseCameraPath(null);

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            Assert.That(result.SceneName, Is.Null);
            Assert.That(result.Tokens, Is.Not.Null);
            Assert.That(result.Tokens.Count, Is.EqualTo(0),
                "null 入力は空のトークン列を返す (パーサ自体は CameraPath 空をエラー扱いしない)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_EmptyInput_ReturnsEmpty()
        {
            var result = JsonAssignmentStore.ParseCameraPath(string.Empty);

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            Assert.That(result.SceneName, Is.Null);
            Assert.That(result.Tokens.Count, Is.EqualTo(0));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_DontDestroyOnLoadOnly_ReturnsEmptyTokens()
        {
            var result = JsonAssignmentStore.ParseCameraPath("[DontDestroyOnLoad]/");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.True);
            Assert.That(result.SceneName, Is.Null);
            Assert.That(result.Tokens.Count, Is.EqualTo(0),
                "プレフィックスのみで本体が空ならトークン列は空。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ParseCameraPath_SceneNameOnly_ReturnsEmptyTokens()
        {
            var result = JsonAssignmentStore.ParseCameraPath("MyScene::");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            Assert.That(result.SceneName, Is.EqualTo("MyScene"));
            Assert.That(result.Tokens.Count, Is.EqualTo(0));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // `::` の出現位置: 最初の `/` より後の `::` はシーン区切りではない
        // -----------------------------------------------------------------

        [Test]
        public void ParseCameraPath_DoubleColonAfterSlash_IsTreatedAsTokenName()
        {
            var result = JsonAssignmentStore.ParseCameraPath("Root/Bar::Baz");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            Assert.That(result.SceneName, Is.Null,
                "最初の '/' より後に出現する '::' はシーン区切りではなくトークン名の一部 (Req 7.4 安全側倒し)。");
            AssertTokens(result, ("Root", 0), ("Bar::Baz", 0));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 非 DDoL の `[...]` プレフィックス相当: シーン名トークンと混同しない
        // -----------------------------------------------------------------

        [Test]
        public void ParseCameraPath_BracketLikePrefixWithoutTrailingSlash_IsNotDontDestroyOnLoad()
        {
            // `[DontDestroyOnLoad]` の直後に '/' が無ければプレフィックス扱いしない
            // (当該文字列はトークン名として残る)。
            var result = JsonAssignmentStore.ParseCameraPath("[DontDestroyOnLoad]Root/Camera");

            Assert.That(result.HasDontDestroyOnLoadPrefix, Is.False);
            AssertTokens(result, ("[DontDestroyOnLoad]Root", 0), ("Camera", 0));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // ヘルパー
        // -----------------------------------------------------------------

        private static void AssertTokens(
            JsonAssignmentStore.ParsedCameraPath result,
            params (string name, int siblingIndex)[] expected)
        {
            Assert.That(result.Tokens, Is.Not.Null);
            Assert.That(result.Tokens.Count, Is.EqualTo(expected.Length),
                "Tokens.Count が期待値と一致する。");
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.That(result.Tokens[i].Name, Is.EqualTo(expected[i].name),
                    $"Tokens[{i}].Name が期待値と一致する。");
                Assert.That(result.Tokens[i].SiblingIndex, Is.EqualTo(expected[i].siblingIndex),
                    $"Tokens[{i}].SiblingIndex が期待値と一致する。");
            }
        }
    }
}
