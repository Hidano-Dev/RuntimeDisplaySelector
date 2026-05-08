using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// 引数検証共通パイプライン (タスク 4.3) を担う <see cref="AssignmentArgumentValidator"/> の
    /// internal 契約を検証する EditMode テスト。<see cref="UnityEngine.Object"/> 派生引数の
    /// <c>null</c> / Destroyed 検出 (Req 10.1 / 10.3) と ViewportRect 各成分の <c>[0, 1]</c>
    /// 範囲検証 (Req 4.3) を網羅する。
    /// </summary>
    public sealed class AssignmentArgumentValidatorTests
    {
        // -------------------------------------------------------------------
        // RequireAliveUnityObject: managed null → ArgumentNullException (Req 10.1)
        // -------------------------------------------------------------------

        [Test]
        public void RequireAliveUnityObject_WithManagedNull_ThrowsArgumentNullExceptionWithParamName()
        {
            var ex = Assert.Throws<ArgumentNullException>(
                () => AssignmentArgumentValidator.RequireAliveUnityObject(null, "Camera", "camera"));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        [Test]
        public void RequireAliveUnityObject_WithManagedNull_DoesNotThrowDestroyedException()
        {
            // managed null は ArgumentNullException が優先され、DestroyedUnityObjectException
            // は発生しない (Req 10.1 / 10.3 の役割分担を担保)。
            Assert.Throws<ArgumentNullException>(
                () => AssignmentArgumentValidator.RequireAliveUnityObject(null, "Camera", "camera"));
        }

        // -------------------------------------------------------------------
        // RequireAliveUnityObject: 生存している Unity オブジェクトは検証通過
        // -------------------------------------------------------------------

        [Test]
        public void RequireAliveUnityObject_WithAliveCamera_DoesNotThrow()
        {
            var go = new GameObject("AliveCameraForValidator");
            try
            {
                var camera = go.AddComponent<Camera>();
                Assert.DoesNotThrow(
                    () => AssignmentArgumentValidator.RequireAliveUnityObject(camera, "Camera", "camera"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void RequireAliveUnityObject_WithAliveRenderTexture_DoesNotThrow()
        {
            var rt = new RenderTexture(64, 64, 0);
            try
            {
                Assert.DoesNotThrow(
                    () => AssignmentArgumentValidator.RequireAliveUnityObject(rt, "RenderTexture", "texture"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        // -------------------------------------------------------------------
        // RequireAliveUnityObject: Destroyed (fake-null) → DestroyedUnityObjectException (Req 10.3)
        // -------------------------------------------------------------------

        [Test]
        public void RequireAliveUnityObject_WithDestroyedCamera_ThrowsDestroyedUnityObjectException()
        {
            var go = new GameObject("DestroyedCameraForValidator");
            var camera = go.AddComponent<Camera>();
            UnityEngine.Object.DestroyImmediate(go);

            // managed reference 自体は非 null だが、Unity == 演算子で fake-null と判定される。
            Assert.That(ReferenceEquals(camera, null), Is.False,
                "DestroyImmediate しても managed reference は残るため、ReferenceEquals では検出されない。");

            var ex = Assert.Throws<DestroyedUnityObjectException>(
                () => AssignmentArgumentValidator.RequireAliveUnityObject(camera, "Camera", "camera"));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
            Assert.That(ex.ObjectTypeName, Is.EqualTo("Camera"));
            Assert.That(ex.Message, Does.Contain("Camera"));
        }

        [Test]
        public void RequireAliveUnityObject_WithDestroyedRenderTexture_ThrowsDestroyedUnityObjectException()
        {
            var rt = new RenderTexture(64, 64, 0);
            UnityEngine.Object.DestroyImmediate(rt);

            var ex = Assert.Throws<DestroyedUnityObjectException>(
                () => AssignmentArgumentValidator.RequireAliveUnityObject(rt, "RenderTexture", "texture"));

            Assert.That(ex.ParamName, Is.EqualTo("texture"));
            Assert.That(ex.ObjectTypeName, Is.EqualTo("RenderTexture"));
            Assert.That(ex.Message, Does.Contain("RenderTexture"));
        }

        // -------------------------------------------------------------------
        // RequireNormalizedViewportRect: 範囲内 (Req 4.3 境界包含)
        // -------------------------------------------------------------------

        [Test]
        public void RequireNormalizedViewportRect_WithFullRect_DoesNotThrow()
        {
            Assert.DoesNotThrow(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, 0f, 1f, 1f), "viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithHalfWidth_DoesNotThrow()
        {
            Assert.DoesNotThrow(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, 0f, 0.5f, 1f), "viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithBoundaryUpperEdge_DoesNotThrow()
        {
            // 境界包含: 1.0 は許容 (各成分が [0, 1] の範囲内)。
            Assert.DoesNotThrow(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(1f, 1f, 1f, 1f), "viewportRect"));
        }

        // -------------------------------------------------------------------
        // RequireNormalizedViewportRect: 範囲外 → ArgumentOutOfRangeException (Req 4.3)
        // -------------------------------------------------------------------

        [Test]
        public void RequireNormalizedViewportRect_WithNegativeX_ThrowsArgumentOutOfRangeException()
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(-0.1f, 0f, 1f, 1f), "viewportRect"));

            Assert.That(ex.ParamName, Is.EqualTo("viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithNegativeY_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, -0.5f, 1f, 1f), "viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithWidthAboveOne_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, 0f, 1.5f, 1f), "viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithHeightAboveOne_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, 0f, 1f, 2f), "viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithNegativeWidth_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, 0f, -0.1f, 1f), "viewportRect"));
        }

        [Test]
        public void RequireNormalizedViewportRect_WithNegativeHeight_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    new Rect(0f, 0f, 1f, -0.1f), "viewportRect"));
        }
    }
}
