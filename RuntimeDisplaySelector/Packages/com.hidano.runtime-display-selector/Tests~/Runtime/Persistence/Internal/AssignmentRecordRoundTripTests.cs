using System;
using Hidano.RuntimeDisplaySelector.Internal;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests.Internal
{
    /// <summary>
    /// assignment-persistence タスク 2.2: <see cref="AssignmentRecord"/> の JSON ラウンドトリップが
    /// <c>package-foundation</c> spec が定義した 4 フィールド (<see cref="AssignmentRecord.CameraPath"/> /
    /// <see cref="AssignmentRecord.DisplayIndex"/> / <see cref="AssignmentRecord.ViewportRect"/> /
    /// <see cref="AssignmentRecord.SenderName"/>) をそのまま保持することを pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本テストは Req 2.4 (Save → Load の往復で AssignmentRecord 4 フィールドが保存される) と
    /// Req 9.5 (未知 JSON フィールドが含まれていても例外を投げず既知フィールドが取得できる) を担保する。
    /// </para>
    /// <para>
    /// シリアライズ / 逆直列化は <see cref="PersistedAssignmentDocument"/> 経由で行い、
    /// <c>display-assignment</c> spec へ委譲される副作用 (Camera 解決・Rect 変換) を含めない。
    /// </para>
    /// </remarks>
    public sealed class AssignmentRecordRoundTripTests
    {
        // -----------------------------------------------------------------
        // Round-trip pin (Req 2.4): null / non-null 双方で 4 フィールドが保持される
        // -----------------------------------------------------------------

        [Test]
        public void RoundTrip_NonNullViewportAndSenderName_PreservesAllFields()
        {
            var original = new AssignmentRecord(
                cameraPath: "Root/Group/Camera",
                displayIndex: 2,
                viewportRect: new ViewportRectValue(0.25f, 0.5f, 0.75f, 1f),
                senderName: "MainSender");

            var restored = RoundTripSingleRecord(original);

            Assert.That(restored.CameraPath, Is.EqualTo(original.CameraPath),
                "CameraPath は往復後も維持される必要がある");
            Assert.That(restored.DisplayIndex, Is.EqualTo(original.DisplayIndex),
                "DisplayIndex は往復後も維持される必要がある");
            Assert.That(restored.SenderName, Is.EqualTo(original.SenderName),
                "SenderName は往復後も維持される必要がある");

            Assert.That(restored.ViewportRect, Is.Not.Null,
                "非 null ViewportRect は往復後も非 null のまま維持される必要がある");
            Assert.That(restored.ViewportRect.Value.X, Is.EqualTo(original.ViewportRect.Value.X),
                "ViewportRect.X は往復後も維持される必要がある");
            Assert.That(restored.ViewportRect.Value.Y, Is.EqualTo(original.ViewportRect.Value.Y),
                "ViewportRect.Y は往復後も維持される必要がある");
            Assert.That(restored.ViewportRect.Value.Width, Is.EqualTo(original.ViewportRect.Value.Width),
                "ViewportRect.Width は往復後も維持される必要がある");
            Assert.That(restored.ViewportRect.Value.Height, Is.EqualTo(original.ViewportRect.Value.Height),
                "ViewportRect.Height は往復後も維持される必要がある");
        }

        [Test]
        public void RoundTrip_NullViewportAndSenderName_PreservesNullSemantics()
        {
            var original = new AssignmentRecord(
                cameraPath: "Root/Camera",
                displayIndex: 0,
                viewportRect: null,
                senderName: null);

            var restored = RoundTripSingleRecord(original);

            Assert.That(restored.CameraPath, Is.EqualTo(original.CameraPath),
                "CameraPath は null セマンティクスケースでも往復後に維持される");
            Assert.That(restored.DisplayIndex, Is.EqualTo(original.DisplayIndex),
                "DisplayIndex は null セマンティクスケースでも往復後に維持される");
            Assert.That(restored.ViewportRect, Is.Null,
                "null ViewportRect (既存 Camera.rect 不変の意図) は往復後も null として維持される");
            Assert.That(restored.SenderName, Is.Null,
                "null SenderName (既定テンプレート委譲の意図) は往復後も null として維持される");
        }

        [Test]
        public void RoundTrip_RecordCollection_PreservesOrderAndPerFieldEquality()
        {
            var original = new[]
            {
                new AssignmentRecord("Root/Camera", 0, new ViewportRectValue(0f, 0f, 1f, 1f), "SenderA"),
                new AssignmentRecord("Root/Group/Camera[1]", 1, null, null),
                new AssignmentRecord("[DontDestroyOnLoad]/Persistent/Camera", 2, new ViewportRectValue(0.1f, 0.2f, 0.3f, 0.4f), null),
                new AssignmentRecord("Stage::Root/Camera", 3, null, "SenderD"),
            };

            var documentOriginal = new PersistedAssignmentDocument
            {
                Version = 1,
                Records = original,
            };

            var json = JsonConvert.SerializeObject(documentOriginal, Formatting.Indented);
            var documentRestored = JsonConvert.DeserializeObject<PersistedAssignmentDocument>(json);

            Assert.That(documentRestored, Is.Not.Null, "逆直列化結果は null ではない");
            Assert.That(documentRestored.Version, Is.EqualTo(documentOriginal.Version),
                "Version は往復後も維持される");
            Assert.That(documentRestored.Records, Is.Not.Null, "Records は逆直列化後も null ではない");
            Assert.That(documentRestored.Records.Length, Is.EqualTo(original.Length),
                "Records 件数は往復後も維持される");

            for (var i = 0; i < original.Length; i++)
            {
                AssertRecordsEquivalent(documentRestored.Records[i], original[i], i);
            }
        }

        // -----------------------------------------------------------------
        // Unknown field tolerance (Req 9.5): MissingMemberHandling.Ignore
        // -----------------------------------------------------------------

        [Test]
        public void Deserialize_DocumentWithUnknownFields_DoesNotThrowAndKeepsKnownFields()
        {
            // Records 内の各 AssignmentRecord にも、ルート Document にも未知フィールドを含める。
            const string jsonWithUnknown =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"FutureRoot\": \"ignored-root-extension\",\n" +
                "  \"Records\": [\n" +
                "    {\n" +
                "      \"CameraPath\": \"Root/Camera\",\n" +
                "      \"DisplayIndex\": 7,\n" +
                "      \"ViewportRect\": {\n" +
                "        \"X\": 0.1,\n" +
                "        \"Y\": 0.2,\n" +
                "        \"Width\": 0.3,\n" +
                "        \"Height\": 0.4,\n" +
                "        \"FutureRectField\": 99\n" +
                "      },\n" +
                "      \"SenderName\": \"FutureSender\",\n" +
                "      \"FutureRecordField\": [1, 2, 3]\n" +
                "    }\n" +
                "  ]\n" +
                "}";

            var settings = new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Ignore,
            };

            PersistedAssignmentDocument document = null;
            Assert.DoesNotThrow(
                () => document = JsonConvert.DeserializeObject<PersistedAssignmentDocument>(jsonWithUnknown, settings),
                "MissingMemberHandling.Ignore 設定下で未知フィールドが混在しても例外は投げない (Req 9.5)");

            Assert.That(document, Is.Not.Null, "未知フィールド混在 JSON でもドキュメントは復元される");
            Assert.That(document.Version, Is.EqualTo(1), "既知ルートフィールド Version は復元される");
            Assert.That(document.Records, Is.Not.Null, "Records は null ではない");
            Assert.That(document.Records.Length, Is.EqualTo(1), "Records 件数は JSON と一致する");

            var record = document.Records[0];
            Assert.That(record.CameraPath, Is.EqualTo("Root/Camera"), "既知フィールド CameraPath は復元される");
            Assert.That(record.DisplayIndex, Is.EqualTo(7), "既知フィールド DisplayIndex は復元される");
            Assert.That(record.SenderName, Is.EqualTo("FutureSender"), "既知フィールド SenderName は復元される");
            Assert.That(record.ViewportRect, Is.Not.Null, "既知フィールド ViewportRect は復元される");
            Assert.That(record.ViewportRect.Value.X, Is.EqualTo(0.1f).Within(1e-6f), "ViewportRect.X は維持される");
            Assert.That(record.ViewportRect.Value.Y, Is.EqualTo(0.2f).Within(1e-6f), "ViewportRect.Y は維持される");
            Assert.That(record.ViewportRect.Value.Width, Is.EqualTo(0.3f).Within(1e-6f), "ViewportRect.Width は維持される");
            Assert.That(record.ViewportRect.Value.Height, Is.EqualTo(0.4f).Within(1e-6f), "ViewportRect.Height は維持される");
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static AssignmentRecord RoundTripSingleRecord(AssignmentRecord original)
        {
            var documentOriginal = new PersistedAssignmentDocument
            {
                Version = 1,
                Records = new[] { original },
            };

            var json = JsonConvert.SerializeObject(documentOriginal, Formatting.Indented);
            var documentRestored = JsonConvert.DeserializeObject<PersistedAssignmentDocument>(json);

            Assert.That(documentRestored, Is.Not.Null, "逆直列化結果は null ではない");
            Assert.That(documentRestored.Records, Is.Not.Null, "Records は null ではない");
            Assert.That(documentRestored.Records.Length, Is.EqualTo(1),
                "単一レコードの往復は 1 件のレコードを返す");

            return documentRestored.Records[0];
        }

        private static void AssertRecordsEquivalent(AssignmentRecord actual, AssignmentRecord expected, int index)
        {
            Assert.That(actual, Is.Not.Null, $"[{index}] レコードは null ではない");
            Assert.That(actual.CameraPath, Is.EqualTo(expected.CameraPath),
                $"[{index}] CameraPath が往復後も一致する");
            Assert.That(actual.DisplayIndex, Is.EqualTo(expected.DisplayIndex),
                $"[{index}] DisplayIndex が往復後も一致する");
            Assert.That(actual.SenderName, Is.EqualTo(expected.SenderName),
                $"[{index}] SenderName が往復後も一致する (null 含む)");

            if (expected.ViewportRect.HasValue)
            {
                Assert.That(actual.ViewportRect, Is.Not.Null,
                    $"[{index}] 非 null ViewportRect は往復後も非 null");
                Assert.That(actual.ViewportRect.Value.X, Is.EqualTo(expected.ViewportRect.Value.X),
                    $"[{index}] ViewportRect.X が往復後も一致する");
                Assert.That(actual.ViewportRect.Value.Y, Is.EqualTo(expected.ViewportRect.Value.Y),
                    $"[{index}] ViewportRect.Y が往復後も一致する");
                Assert.That(actual.ViewportRect.Value.Width, Is.EqualTo(expected.ViewportRect.Value.Width),
                    $"[{index}] ViewportRect.Width が往復後も一致する");
                Assert.That(actual.ViewportRect.Value.Height, Is.EqualTo(expected.ViewportRect.Value.Height),
                    $"[{index}] ViewportRect.Height が往復後も一致する");
            }
            else
            {
                Assert.That(actual.ViewportRect, Is.Null,
                    $"[{index}] null ViewportRect (既存 Camera.rect 不変の意図) は往復後も null");
            }
        }
    }
}
