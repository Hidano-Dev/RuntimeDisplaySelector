using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 6.4 のうち、Awake (多重配置検知) 経路における
    /// <c>Logger</c> 差し替え観測の PlayMode テスト (Req 5.3 + 6.6 / 9.5 / 12.3 系の Logger 経路)。
    /// </summary>
    /// <remarks>
    /// EditMode では <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> が許容されないため
    /// (<c>DuplicateInstanceBehavior.DestroyNewInstance</c> 経路の Destroy がエラーとなる)、
    /// 本ケースは PlayMode に配置する。
    /// 検証: 2 つ目の Facade を <c>SetActive(false)</c> 状態で AddComponent し、<c>Logger</c> を差し込んだ後に
    /// <c>SetActive(true)</c> で <c>Awake</c> を発火させる。多重配置検知の <see cref="LogLevel.Warning"/> が
    /// <c>Logger</c> へ到達することを確認する。
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorLoggerDuplicateDetectionPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            EnsureCurrentIsNull();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            _spawned.Clear();
            EnsureCurrentIsNull();
        }

        private static void EnsureCurrentIsNull()
        {
            var leftover = RuntimeDisplaySelector.Current;
            if (leftover != null)
            {
                UnityEngine.Object.DestroyImmediate(leftover.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator DuplicateDetection_DestroyNewInstance_LogsWarningViaInjectedLogger()
        {
            // Req 5.3 + Logger 経路 (タスク 6.4): DestroyNewInstance + 別 GameObject の多重配置検知時に、
            // Awake で発火する LogWarning が差し込み済み Logger に届くこと。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null,
                "前提: 既存 Current が null である状態で開始する。");

            var go1 = new GameObject("FirstLogger");
            _spawned.Add(go1);
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "前提: 1 つ目の Facade が Current を取得していること。");

            // 2 つ目を inactive 化した状態で AddComponent → Logger を設定 → SetActive(true) で Awake 発火。
            var go2 = new GameObject("SecondLogger");
            _spawned.Add(go2);
            go2.SetActive(false);
            var second = go2.AddComponent<RuntimeDisplaySelector>();
            second.DuplicateBehavior = DuplicateInstanceBehavior.DestroyNewInstance;

            var captured = new List<(LogLevel level, string message, Exception exception)>();
            second.Logger = (level, msg, ex) => captured.Add((level, msg, ex));

            // Destroy(gameObject) が走る経路。Unity が直接 Debug.LogWarning を発火しないように Logger 経由となるため、
            // LogAssert.Expect は不要。go2 は Destroy(gameObject) で破棄される。
            go2.SetActive(true);
            yield return null;

            // Req 5.3: 2 つ目は Destroy(gameObject) で破棄される。
            Assert.That(go2 == null, Is.True,
                "Req 5.3: DestroyNewInstance + 別 GameObject では Destroy(gameObject) で 2 つ目の GameObject が破棄される。");

            Assert.That(captured.Count, Is.GreaterThanOrEqualTo(1),
                "Req 5.3 + Logger 経路: 多重配置検知時の Warning が差し込み済み Logger へ届くこと。");
            Assert.That(captured[0].level, Is.EqualTo(LogLevel.Warning),
                "Req 5.3 + Logger 経路: 通知レベルは Warning。");
            Assert.That(captured[0].message, Does.Contain("多重配置"),
                "Req 5.3 + Logger 経路: メッセージには 多重配置 の旨が含まれる。");

            // 既存 Current は維持される (Req 4.3 後段)。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 4.3: 既存 Current は多重配置検知後も維持される。");
        }
    }
}
