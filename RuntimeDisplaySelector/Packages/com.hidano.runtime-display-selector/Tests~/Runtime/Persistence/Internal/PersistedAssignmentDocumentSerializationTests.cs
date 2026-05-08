using System;
using System.Reflection;
using Hidano.RuntimeDisplaySelector.Internal;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests.Internal
{
    /// <summary>
    /// assignment-persistence タスク 2.1: <see cref="PersistedAssignmentDocument"/> の
    /// Newtonsoft.Json マッピング契約 (Req 2.1 / 2.2 / 2.3 / 2.5) を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本テストは「JSON ルートが <c>Version</c> と <c>Records</c> の固定名で直列化される」契約を
    /// <see cref="JsonPropertyAttribute"/> リフレクションと、空アサイン (<c>Version=1</c>,
    /// <c>Records=[]</c>) の <see cref="JsonConvert.SerializeObject(object, Formatting)"/>
    /// 出力の byte-for-byte 期待文字列照合の二段で固定する。
    /// </para>
    /// <para>
    /// 改行は環境依存 (<see cref="Environment.NewLine"/>) を排除するため LF (<c>\n</c>) に正規化したうえで
    /// 期待文字列と比較する。これは設計 (assignment-persistence design.md, Formatting Invariants 2.5)
    /// が「LF のみ」「2 スペースインデント」「UTF-8 BOM なし」を不変条件として宣言していることと整合する。
    /// </para>
    /// </remarks>
    public sealed class PersistedAssignmentDocumentSerializationTests
    {
        private static Type Target => typeof(PersistedAssignmentDocument);

        // -----------------------------------------------------------------
        // JSON property name pin (Req 2.2 / 2.4)
        // -----------------------------------------------------------------

        [Test]
        public void Version_HasJsonPropertyAttribute_WithExactName()
        {
            var property = Target.GetProperty(
                "Version",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(property, Is.Not.Null, "Version プロパティが存在する必要がある");

            var attr = property.GetCustomAttribute<JsonPropertyAttribute>();
            Assert.That(attr, Is.Not.Null, "Version には [JsonProperty] が付与されている必要がある");
            Assert.That(attr.PropertyName, Is.EqualTo("Version"),
                "[JsonProperty] のプロパティ名は \"Version\" 固定である必要がある (リネーム耐性)");
        }

        [Test]
        public void Records_HasJsonPropertyAttribute_WithExactName()
        {
            var property = Target.GetProperty(
                "Records",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(property, Is.Not.Null, "Records プロパティが存在する必要がある");

            var attr = property.GetCustomAttribute<JsonPropertyAttribute>();
            Assert.That(attr, Is.Not.Null, "Records には [JsonProperty] が付与されている必要がある");
            Assert.That(attr.PropertyName, Is.EqualTo("Records"),
                "[JsonProperty] のプロパティ名は \"Records\" 固定である必要がある (リネーム耐性)");
        }

        // -----------------------------------------------------------------
        // Default state pin (空アサイン用既定値)
        // -----------------------------------------------------------------

        [Test]
        public void Records_DefaultsToEmptyArray()
        {
            var document = new PersistedAssignmentDocument();
            Assert.That(document.Records, Is.Not.Null, "Records 既定値は null ではない");
            Assert.That(document.Records, Is.Empty, "Records 既定値は空配列");
            Assert.That(document.Records, Is.InstanceOf<AssignmentRecord[]>(),
                "Records 既定値は AssignmentRecord[] 型");
        }

        // -----------------------------------------------------------------
        // Byte-for-byte serialization pin (Req 2.2 / 2.3 / 2.5)
        // -----------------------------------------------------------------

        [Test]
        public void Serialize_EmptyDocument_ProducesExactExpectedJson()
        {
            var document = new PersistedAssignmentDocument
            {
                Version = 1,
            };

            var actual = NormalizeNewlines(
                JsonConvert.SerializeObject(document, Formatting.Indented));

            const string expected =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": []\n" +
                "}";

            Assert.That(actual, Is.EqualTo(expected),
                "空アサインの直列化結果は固定の byte-for-byte 期待値と一致する必要がある (Req 2.2 / 2.3 / 2.5)");
        }

        [Test]
        public void Serialize_EmptyDocument_ContainsVersionAndRecordsTokens()
        {
            var document = new PersistedAssignmentDocument
            {
                Version = 1,
            };

            var json = JsonConvert.SerializeObject(document, Formatting.Indented);

            Assert.That(json, Does.Contain("\"Version\": 1"),
                "JSON 出力には \"Version\": 1 トークンが含まれる必要がある (Req 2.3)");
            Assert.That(json, Does.Contain("\"Records\": []"),
                "JSON 出力には \"Records\": [] トークンが含まれる必要がある (Req 2.2)");
        }

        // -----------------------------------------------------------------
        // Default serializer settings pin (TypeNameHandling = None) (Req 2.1)
        // -----------------------------------------------------------------

        [Test]
        public void DefaultSerializerSettings_HaveTypeNameHandlingNone()
        {
            var settings = new JsonSerializerSettings();

            Assert.That(settings.TypeNameHandling, Is.EqualTo(TypeNameHandling.None),
                "Newtonsoft.Json の既定 TypeNameHandling は None である必要がある (insecure deserialization 防止)");
        }

        [Test]
        public void Serialize_EmptyDocument_DoesNotEmitTypeMetadata()
        {
            var document = new PersistedAssignmentDocument
            {
                Version = 1,
            };

            var json = JsonConvert.SerializeObject(document, Formatting.Indented);

            Assert.That(json, Does.Not.Contain("$type"),
                "既定直列化では型メタデータ (\"$type\") を出力しない (TypeNameHandling = None 前提)");
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static string NormalizeNewlines(string text)
            => text == null ? null : text.Replace("\r\n", "\n").Replace("\r", "\n");
    }
}
