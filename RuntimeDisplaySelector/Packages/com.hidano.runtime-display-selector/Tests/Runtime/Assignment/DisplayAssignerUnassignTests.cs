using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.Unassign"/> の正常経路 (タスク 8.1) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 6.1 / 6.2 を観測する。
    /// - アサイン済み論理番号への <c>Unassign</c> で <c>FakeSpoutSenderStore.Release(index)</c> が呼ばれる (Req 6.1)。
    /// - 内部スロットから該当エントリが消去される (Req 6.2)。
    /// </remarks>
    public sealed class DisplayAssignerUnassignTests
    {
        [Test]
        public void Unassign_OnAssignedCameraSlot_CallsStoreReleaseAndRemovesSlot()
        {
            // Req 6.1 / 6.2: Camera アサイン済みの論理番号に対する Unassign で
            //   - ISpoutSenderStore.Release(index) が呼ばれる (Req 6.1)
            //   - 内部スロットから該当エントリが消去される (Req 6.2)
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassign");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 1, null);
                Assert.That(assigner.Slots.TryGet(1, out _), Is.True,
                    "前提: AssignCamera 後はスロットが存在する。");

                store.ResetRecording();

                assigner.Unassign(1);

                // Req 6.1: Release(1) が 1 回呼ばれる。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Unassign は ISpoutSenderStore.Release を 1 回呼ぶ (Req 6.1)。");
                var call = store.Calls[0];
                Assert.That(call.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release));
                Assert.That(call.DisplayIndex, Is.EqualTo(1));

                // Req 6.2: 内部スロットから該当論理番号のエントリが消去される。
                Assert.That(assigner.Slots.TryGet(1, out _), Is.False,
                    "Unassign 後、該当論理番号のスロットは削除される (Req 6.2)。");
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnAssignedRenderTextureSlot_CallsStoreReleaseAndRemovesSlot()
        {
            // Req 6.1 / 6.2: RenderTexture アサイン済みの論理番号に対する Unassign でも
            // 同様に Release(index) 呼び出しと内部スロット削除が行われる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(64, 64, 0);
                rt.Create();
                assigner.AssignRenderTexture(rt, 2);
                Assert.That(assigner.Slots.TryGet(2, out _), Is.True,
                    "前提: AssignRenderTexture 後はスロットが存在する。");

                store.ResetRecording();

                assigner.Unassign(2);

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Unassign は ISpoutSenderStore.Release を 1 回呼ぶ (Req 6.1)。");
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(2));

                Assert.That(assigner.Slots.TryGet(2, out _), Is.False,
                    "Unassign 後、該当論理番号のスロットは削除される (Req 6.2)。");
            }
            finally
            {
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }

        [Test]
        public void Unassign_OnAssignedSlot_DoesNotAffectOtherAssignedSlots()
        {
            // Req 6.2 / Req 7.5 (独立スロット): 1 つの論理番号を Unassign しても
            // 他の論理番号のアサインは影響を受けない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CameraForUnassignKeepA");
            var goB = new GameObject("CameraForUnassignKeepB");
            try
            {
                var camA = goA.AddComponent<Camera>();
                var camB = goB.AddComponent<Camera>();
                assigner.AssignCamera(camA, 0, null);
                assigner.AssignCamera(camB, 1, null);

                store.ResetRecording();

                assigner.Unassign(0);

                // 0 のみ消去、1 は残存。
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
                Assert.That(assigner.Slots.TryGet(1, out var slotB), Is.True);
                Assert.That(slotB, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slotB).Camera, Is.SameAs(camB));

                // Release は対象論理番号 0 のみ。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        // ======== タスク 8.2: 未アサイン論理番号への Unassign が no-op であることを保証する ========
        // Req 6.3 / design line 274 「未アサイン番号への Unassign は no-op (Spout 依存なし)」:
        //   - 例外を投げずに正常終了する。
        //   - 設計契約に従い ISpoutSenderStore.Release は呼ばれない (Spout 列が空)。
        //   - 内部スロット状態は呼び出し前後で変化しない。

        [Test]
        public void Unassign_OnEmptyTable_IsNoOpAndDoesNotThrow()
        {
            // Req 6.3: スロットテーブルが空の状態で Unassign を呼んでも例外を投げず、
            // ISpoutSenderStore.Release も呼ばれない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            Assert.That(assigner.Slots.Count, Is.EqualTo(0),
                "前提: スロットテーブルは空である。");

            Assert.DoesNotThrow(() => assigner.Unassign(0),
                "Req 6.3: 未アサイン論理番号への Unassign は例外を投げない。");

            // 設計契約 (design line 274): Release は呼ばれない (Spout 依存列が空)。
            Assert.That(
                store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                Is.EqualTo(0),
                "Req 6.3 / design 274: 未アサインの場合 ISpoutSenderStore.Release は呼ばれない。");
            Assert.That(store.Calls.Count, Is.EqualTo(0),
                "Req 6.3: 未アサインの no-op 経路では ISpoutSenderStore に対する一切の呼び出しが発生しない。");

            // 内部スロット状態は変化しない (空のまま)。
            Assert.That(assigner.Slots.Count, Is.EqualTo(0),
                "Req 6.3: 未アサインの no-op 経路では内部スロット状態が変化しない。");
        }

        [Test]
        public void Unassign_OnUnassignedIndexWithOtherSlotsPresent_IsNoOpAndPreservesState()
        {
            // Req 6.3: 他の論理番号がアサイン済みの状態で、別の未アサイン論理番号を Unassign しても
            // 例外を投げず、Release も呼ばれず、既存スロット状態 (種別・参照・件数) も不変であることを検証する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassignNoop");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 1, null);
                Assert.That(assigner.Slots.TryGet(1, out _), Is.True,
                    "前提: 論理番号 1 は AssignCamera 済みである。");
                Assert.That(assigner.Slots.Count, Is.EqualTo(1));

                store.ResetRecording();

                // 未アサインの論理番号 0 に対する Unassign。
                Assert.DoesNotThrow(() => assigner.Unassign(0),
                    "Req 6.3: 未アサイン論理番号への Unassign は例外を投げない。");

                // 設計契約 (design line 274): Release は呼ばれない。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0),
                    "Req 6.3 / design 274: 未アサインの場合 Release は呼ばれない。");
                Assert.That(store.Calls.Count, Is.EqualTo(0),
                    "Req 6.3: ISpoutSenderStore に対する一切の呼び出しが発生しない。");

                // 既存スロット (論理番号 1) の状態は完全に保持される。
                Assert.That(assigner.Slots.Count, Is.EqualTo(1),
                    "Req 6.3: 既存スロット件数は変化しない。");
                Assert.That(assigner.Slots.TryGet(1, out var slotKept), Is.True);
                Assert.That(slotKept, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slotKept).Camera, Is.SameAs(camera),
                    "Req 6.3: 既存スロットの Camera 参照は維持される。");

                // 未アサイン番号 0 のスロットは依然として存在しない。
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnPreviouslyAssignedThenUnassignedIndex_IsNoOpOnSecondCall()
        {
            // Req 6.3: 一度アサインして Unassign 済みの論理番号に対して再度 Unassign を呼んでも
            // 例外なく no-op として扱われ、Release が再度呼ばれない (冪等性) ことを検証する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassignIdempotent");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 2, null);
                assigner.Unassign(2);
                Assert.That(assigner.Slots.TryGet(2, out _), Is.False,
                    "前提: 1 回目の Unassign 後はスロットが消去されている。");

                store.ResetRecording();

                Assert.DoesNotThrow(() => assigner.Unassign(2),
                    "Req 6.3: 既に Unassign 済みの番号への再 Unassign は no-op (例外なし)。");

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0),
                    "Req 6.3 / design 274: 2 回目の Unassign では Release が呼ばれない (冪等)。");
                Assert.That(store.Calls.Count, Is.EqualTo(0));
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnNegativeIndexWhenUnassigned_IsNoOpAndDoesNotValidate()
        {
            // Req 6.3 / design line 388 「Unassign: logicalIndex の型が int であれば可
            // (負値 / 未アサインは no-op、有効集合外でも no-op で掃除を許可する 6.7)」:
            // 負値であってもスロットに存在しない以上は no-op として扱い、例外も投げない。
            // また有効集合検証 (DisplayIndexValidator) も走らないため、IDisplayInfoProvider の
            // 例外が誘発されないこと (= GetDisplays が呼ばれないこと) を観測可能にする。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            provider.ResetRecording();

            Assert.DoesNotThrow(() => assigner.Unassign(-1),
                "Req 6.3: 負値であっても未アサインなら no-op として扱う。");

            Assert.That(
                store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                Is.EqualTo(0),
                "Req 6.3: 未アサインの no-op 経路では Release は呼ばれない。");
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0),
                "Req 6.3: 未アサインの no-op 経路では論理番号の有効性検証も発生しない (Provider 非依存)。");
            Assert.That(assigner.Slots.Count, Is.EqualTo(0));
        }

        // ======== タスク 8.3: IDisplayInfoProvider の有効集合から外れた番号への Unassign も許可する ========
        // Req 6.7 / design line 278「6.7 有効集合外番号の Unassign を許可 | DisplayAssigner | - | -」:
        //   - アサイン済みの論理番号がその後 IDisplayInfoProvider の有効集合から外れた場合でも、
        //     Unassign は ISpoutSenderStore.Release を呼んで内部スロットを削除する。
        //   - InvalidDisplayIndexException は投げない (有効性検証を迂回する条件分岐)。
        //   - 「掃除」操作が常に成功することを保証することで、ホットプラグ等で構成が変化した
        //     後の状態整合性回復を可能にする。

        [Test]
        public void Unassign_OnIndexNoLongerInValidSet_StillReleasesAndRemovesSlot()
        {
            // Req 6.7: provider が当初 [0,1,2] を返す状況で 2 にアサイン → provider を [0,1] に
            // 構成変更 (2 が有効集合外になった状態) → Unassign(2) で Release(2) が呼ばれ、
            // 内部スロットが削除されること。InvalidDisplayIndexException は投げない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassignOutOfValidSet");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 2, null);
                Assert.That(assigner.Slots.TryGet(2, out _), Is.True,
                    "前提: AssignCamera 完了時点では 2 は有効集合内のためスロットが存在する。");

                // 構成変更: 論理番号 2 を有効集合から外す (ホットプラグで切断された状況に相当)。
                provider.Configure(new[] { 0, 1 }, 1920, 1080);
                Assert.That(provider.CurrentDisplays.Count, Is.EqualTo(2),
                    "前提: provider は [0,1] のみを返す状態に変更された (2 は有効集合外)。");

                store.ResetRecording();
                provider.ResetRecording();

                // Req 6.7: 有効集合外の番号への Unassign でも例外を投げない。
                Assert.DoesNotThrow(() => assigner.Unassign(2),
                    "Req 6.7: 有効集合外の番号への Unassign で InvalidDisplayIndexException を投げない。");

                // Req 6.7 / design 278: Release(2) が 1 回呼ばれる。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Req 6.7: 有効集合外であっても Unassign は ISpoutSenderStore.Release を 1 回呼ぶ。");
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(2),
                    "Req 6.7: Release は当初アサインされていた論理番号 2 に対して呼ばれる。");

                // Req 6.7: 内部スロットから該当エントリが削除される (掃除完了)。
                Assert.That(assigner.Slots.TryGet(2, out _), Is.False,
                    "Req 6.7: 有効集合外であってもスロットは削除される (掃除許可)。");
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnIndexNoLongerInValidSet_BypassesProviderValidation()
        {
            // Req 6.7 / design line 388 「Unassign 経路では論理番号の有効性検証を迂回する条件分岐」:
            // 有効集合外でも Unassign は DisplayIndexValidator を呼ばない。
            // Provider.GetDisplays が呼び出されない (= 検証が走らない) ことを観測可能にする。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassignBypassValidator");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 2, null);

                // 構成変更: 2 を有効集合外へ。
                provider.Configure(new[] { 0, 1 }, 1920, 1080);

                store.ResetRecording();
                provider.ResetRecording();

                assigner.Unassign(2);

                // Req 6.7: Unassign 経路では論理番号の有効性検証を行わない。
                // 直接の観測点として、Provider.GetDisplays が一度も呼ばれていないことを検証する。
                Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0),
                    "Req 6.7 / design 388: Unassign 経路では DisplayIndexValidator を呼ばないため "
                    + "IDisplayInfoProvider.GetDisplays は呼び出されない。");

                // 副次的な観測: Release は呼ばれ、スロットは削除される。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1));
                Assert.That(assigner.Slots.TryGet(2, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnIndexAfterProviderBecameEmpty_StillReleasesAndRemovesSlot()
        {
            // Req 6.7: provider が空の有効集合に変化した極端なケースでも、
            // 既にアサイン済みのスロットは Unassign で掃除可能であること。
            // (全ディスプレイが切断された後の整合性回復シナリオ)
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassignProviderEmpty");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, null);

                // すべてのディスプレイが切断された状況に相当 (有効集合が空)。
                provider.Configure(System.Array.Empty<int>(), 1920, 1080);

                store.ResetRecording();

                Assert.DoesNotThrow(() => assigner.Unassign(0),
                    "Req 6.7: 有効集合が空であっても、既存スロットへの Unassign は例外を投げない。");

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Req 6.7: 空有効集合でも Release は呼ばれる (掃除許可)。");
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(0));
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnRenderTextureSlotNoLongerInValidSet_StillReleasesAndRemovesSlot()
        {
            // Req 6.7: RenderTexture モードでアサインされたスロットでも、有効集合外への変化後の
            // Unassign が同様に Release + 削除で動作する (Camera モードと対称的に振る舞う)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(64, 64, 0);
                rt.Create();
                assigner.AssignRenderTexture(rt, 2);
                Assert.That(assigner.Slots.TryGet(2, out _), Is.True,
                    "前提: RenderTexture アサイン後はスロットが存在する。");

                // 構成変更: 2 を有効集合外へ。
                provider.Configure(new[] { 0, 1 }, 1920, 1080);

                store.ResetRecording();
                provider.ResetRecording();

                Assert.DoesNotThrow(() => assigner.Unassign(2),
                    "Req 6.7: RenderTexture スロットでも有効集合外で例外を投げない。");

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Req 6.7: RenderTexture スロットでも Release は呼ばれる。");
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(2));
                Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0),
                    "Req 6.7: RenderTexture スロットでも有効性検証は迂回される。");
                Assert.That(assigner.Slots.TryGet(2, out _), Is.False);
            }
            finally
            {
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }
    }
}
