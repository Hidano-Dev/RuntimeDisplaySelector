using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// ミラー送出状態下で <see cref="DisplayAssigner.AssignCamera"/> /
    /// <see cref="DisplayAssigner.SetViewportRect"/> に異なる ViewportRect を
    /// 論理番号ごとに渡した場合の <see cref="Camera.rect"/> の挙動を検証する EditMode テスト
    /// (タスク 9.7 / Req 4.7 / Req 7.7)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象 (タスク 9.7 / Req 4.7 / Req 7.7):
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     ミラー送出 (同一 Camera が 2 以上の論理番号に並行アサインされる) 状態下では
    ///     <see cref="UnityEngine.Camera.rect"/> は中間 RT への描画に 1 回だけ適用される
    ///     (= ミラー先論理番号ごとに別々の Rect を意味あるように適用することはできない)。
    ///   </item>
    ///   <item>
    ///     アサイン API / 再設定 API のいずれの経路でも、最後に適用された Rect が
    ///     <see cref="UnityEngine.Camera.rect"/> に残る (= 「最後の適用が勝つ」)。
    ///   </item>
    ///   <item>
    ///     ミラー + 画面分割 (論理番号ごとに異なる Rect) の併用は成立しないため、本挙動は
    ///     XML ドキュメントコメントで利用者に注意喚起される対象である (Req 7.7)。
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerMirrorViewportRectTests
    {
        [Test]
        public void AssignCamera_MirrorWithDifferentRectsPerIndex_LastAppliedRectRemainsOnCamera()
        {
            // タスク 9.7 / Req 4.7 / Req 7.7:
            // ミラー検知 (2 番号に同一 Camera をアサイン) で異なる Rect を順に与えると、
            // Camera.rect は「最後に適用された値」になる (Camera.rect は 1 つしか持てないため)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorViewportRectCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var firstRect = new Rect(0f, 0f, 0.5f, 1f);
                var secondRect = new Rect(0.5f, 0f, 0.5f, 1f);

                // 1 回目: 通常 Camera モードアサイン (firstRect を Camera.rect に適用)。
                assigner.AssignCamera(camera, 0, firstRect);
                Assert.That(camera.rect, Is.EqualTo(firstRect),
                    "前提: 1 回目アサインで firstRect が Camera.rect に反映されている。");

                // 2 回目: 同一 Camera を別論理番号にアサイン → ミラー検知 + secondRect を Camera.rect へ適用。
                assigner.AssignCamera(camera, 1, secondRect);

                // Req 4.7 / Req 7.7: Camera.rect は最後に適用された値 (secondRect) が残る。
                Assert.That(camera.rect, Is.EqualTo(secondRect),
                    "Req 4.7 / Req 7.7: ミラー状態でも Camera.rect は 1 つしか持てないため、"
                    + "最後に適用された Rect (secondRect) がそのまま残る。");

                // 副次的観測: ミラー検知が成立していること (中間 RT が確保されている)。
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handle),
                    Is.True,
                    "前提: 2 つ目のアサインでミラー検知が発火し中間 RT が確保される (Req 7.1)。");
                Assert.That(handle.RefCount, Is.EqualTo(2),
                    "前提: 初回ミラー検知の RefCount は 2 (両端点ぶん)。");

                // 各論理番号スロットには「アサイン時に与えられた」Rect がそれぞれ独立に保持される
                // (Req 4.7 前段: アサインスロットには各 ViewportRect を独立に保存する)。
                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(assigner.Slots.TryGet(1, out var slot1), Is.True);
                Assert.That(slot0, Is.InstanceOf<CameraSlot>());
                Assert.That(slot1, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slot0).ViewportRect, Is.EqualTo(firstRect),
                    "Req 4.7 前段: 論理番号 0 スロットには firstRect が独立に保持される。");
                Assert.That(((CameraSlot)slot1).ViewportRect, Is.EqualTo(secondRect),
                    "Req 4.7 前段: 論理番号 1 スロットには secondRect が独立に保持される。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SetViewportRect_OnMirroredCamera_LastAppliedRectRemainsOnCamera()
        {
            // タスク 9.7 / Req 4.7 / Req 7.7:
            // ミラー状態下で SetViewportRect を異なる論理番号に対して順に呼び出した場合も、
            // Camera.rect は「最後に適用された値」になる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorSetViewportRectCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                // ミラーを成立させる (両論理番号に同一 Camera をアサイン)。
                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out _),
                    Is.True,
                    "前提: ミラー検知が成立している。");

                var rectForIndex0 = new Rect(0f, 0f, 0.5f, 1f);
                var rectForIndex1 = new Rect(0.5f, 0f, 0.5f, 1f);

                // 論理番号 0 → 1 の順に SetViewportRect を呼び出す。
                assigner.SetViewportRect(camera, 0, rectForIndex0);
                Assert.That(camera.rect, Is.EqualTo(rectForIndex0),
                    "途中観測: 論理番号 0 への SetViewportRect 直後は rectForIndex0 が Camera.rect に残る。");

                assigner.SetViewportRect(camera, 1, rectForIndex1);

                // Req 4.7 / Req 7.7: 最後に適用された rectForIndex1 が Camera.rect に残る。
                Assert.That(camera.rect, Is.EqualTo(rectForIndex1),
                    "Req 4.7 / Req 7.7: ミラー状態下で SetViewportRect を順に呼ぶと、"
                    + "最後に適用された Rect (rectForIndex1) がそのまま残る。");

                // 各スロットには論理番号ごとに独立した Rect が保持される (Req 4.7 前段)。
                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(assigner.Slots.TryGet(1, out var slot1), Is.True);
                Assert.That(((CameraSlot)slot0).ViewportRect, Is.EqualTo(rectForIndex0));
                Assert.That(((CameraSlot)slot1).ViewportRect, Is.EqualTo(rectForIndex1));
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
