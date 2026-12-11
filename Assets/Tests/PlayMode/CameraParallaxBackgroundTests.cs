using System.Collections;
using Icarus.Background;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Icarus.Tests.PlayMode
{
    public class CameraParallaxBackgroundTests
    {
        private GameObject _cameraObj;
        private Camera _camera;
        private GameObject _rigObj;
        private GameObject _skyObj;
        private GameObject _sunObj;
        private MeshRenderer _sunRenderer;
        private GameObject _moonObj;
        private MeshRenderer _moonRenderer;
        private CameraParallaxBackground _parallax;
        private Transform[] _farBands;
        private Transform[] _midBands;
        private Transform[] _nearBands;

        [SetUp]
        public void Setup()
        {
            _cameraObj = new GameObject("TestParallaxCamera");
            _camera = _cameraObj.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 8f;
            _camera.aspect = 9f / 16f;
            _cameraObj.transform.position = new Vector3(0f, 6f, -10f);

            _rigObj = new GameObject("BackgroundRig");
            _rigObj.transform.SetParent(_cameraObj.transform, false);

            _skyObj = new GameObject("SkyBase");
            _skyObj.transform.SetParent(_rigObj.transform, false);
            _sunObj = new GameObject("Sun");
            _sunObj.transform.SetParent(_rigObj.transform, false);
            _sunRenderer = _sunObj.AddComponent<MeshRenderer>();

            _moonObj = new GameObject("Moon");
            _moonObj.transform.SetParent(_rigObj.transform, false);
            _moonRenderer = _moonObj.AddComponent<MeshRenderer>();

            _farBands = CreateLayerBands("FarClouds", 4);
            _midBands = CreateLayerBands("MidClouds", 4);
            _nearBands = CreateLayerBands("NearClouds", 4);

            _parallax = _rigObj.AddComponent<CameraParallaxBackground>();
            CameraParallaxBackground.CloudLayer[] layers =
            {
                new CameraParallaxBackground.CloudLayer
                {
                    name = "FarClouds",
                    layerRoot = _farBands[0].parent,
                    scrollFactor = 0.08f,
                    bandHeight = 10f,
                    bands = _farBands
                },
                new CameraParallaxBackground.CloudLayer
                {
                    name = "MidClouds",
                    layerRoot = _midBands[0].parent,
                    scrollFactor = 0.20f,
                    bandHeight = 10f,
                    bands = _midBands
                },
                new CameraParallaxBackground.CloudLayer
                {
                    name = "NearClouds",
                    layerRoot = _nearBands[0].parent,
                    scrollFactor = 0.40f,
                    bandHeight = 10f,
                    bands = _nearBands
                }
            };

            _parallax.Initialize(_camera, _skyObj.transform, _sunObj.transform, layers, 7919, _moonObj.transform);
        }

        [TearDown]
        public void Teardown()
        {
            if (_cameraObj != null)
            {
                Object.Destroy(_cameraObj);
            }
        }

        [UnityTest]
        public IEnumerator ParallaxLayers_MoveProportionallyToCameraClimb_AndStopWhenCameraStops()
        {
            float initialFarY = _farBands[1].localPosition.y;
            float initialMidY = _midBands[1].localPosition.y;
            float initialNearY = _nearBands[1].localPosition.y;

            _cameraObj.transform.position = new Vector3(0f, 16f, -10f);
            yield return null;

            float farDelta = _farBands[1].localPosition.y - initialFarY;
            float midDelta = _midBands[1].localPosition.y - initialMidY;
            float nearDelta = _nearBands[1].localPosition.y - initialNearY;

            Assert.That(farDelta, Is.EqualTo(-0.8f).Within(0.01f));
            Assert.That(midDelta, Is.EqualTo(-2.0f).Within(0.01f));
            Assert.That(nearDelta, Is.EqualTo(-4.0f).Within(0.01f));

            // Wait another frame without moving camera: parallax offsets remain unchanged.
            float stoppedNearY = _nearBands[1].localPosition.y;
            yield return null;
            Assert.That(_nearBands[1].localPosition.y, Is.EqualTo(stoppedNearY).Within(0.0001f));
        }

        [UnityTest]
        public IEnumerator LongClimb_WrapsBandsWithinBoundedPositions_WithoutGrowingObjects()
        {
            int childCountBefore = _nearBands[0].parent.childCount;

            for (int step = 0; step < 30; step++)
            {
                _cameraObj.transform.position += new Vector3(0f, 8f, 0f);
                yield return null;
            }

            Assert.AreEqual(childCountBefore, _nearBands[0].parent.childCount);

            for (int i = 0; i < _nearBands.Length; i++)
            {
                float y = _nearBands[i].localPosition.y;
                Assert.That(y, Is.GreaterThanOrEqualTo(-19.5f));
                Assert.That(y, Is.LessThanOrEqualTo(35f));
            }
        }

        [UnityTest]
        public IEnumerator ResetAndRebase_CauseNoParallaxSnap()
        {
            _cameraObj.transform.position = new Vector3(0f, 1006f, -10f);
            yield return null;

            // Rebase downward by 1000 units.
            float expectedBeforeRebase = _nearBands[1].localPosition.y;
            _cameraObj.transform.position = new Vector3(0f, 6f, -10f);
            _parallax.NotifyOriginRebase(-1000f);
            yield return null;

            Assert.That(_nearBands[1].localPosition.y, Is.EqualTo(expectedBeforeRebase).Within(0.001f));

            // Full run reset back to initial framing.
            _cameraObj.transform.position = new Vector3(0f, 50f, -10f);
            yield return null;

            _cameraObj.transform.position = new Vector3(0f, 6f, -10f);
            _parallax.ResetParallax();
            yield return null;

            Assert.That(_nearBands[1].localPosition.y, Is.EqualTo(0f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator TimeOfDay_ShiftsSunToMoonAt600mNightAndBackAt1200m()
        {
            _parallax.SetLogicalAltitude(0f);
            yield return null;
            Assert.IsTrue(_sunRenderer.enabled);
            Assert.IsFalse(_moonRenderer.enabled);
            Vector3 afternoonSunPos = _sunObj.transform.localPosition;

            _parallax.SetLogicalAltitude(336f);
            yield return null;
            Assert.IsTrue(_sunRenderer.enabled);
            Assert.Less(_sunObj.transform.localPosition.y, afternoonSunPos.y);

            _parallax.SetLogicalAltitude(660f);
            yield return null;
            Assert.IsFalse(_sunRenderer.enabled);
            Assert.IsTrue(_moonRenderer.enabled);

            _parallax.SetLogicalAltitude(1200f);
            yield return null;
            Assert.IsTrue(_sunRenderer.enabled);
            Assert.IsFalse(_moonRenderer.enabled);
            Assert.That(_sunObj.transform.localPosition.x, Is.EqualTo(afternoonSunPos.x).Within(0.05f));
        }

        private Transform[] CreateLayerBands(string layerName, int count)
        {
            GameObject root = new GameObject(layerName);
            root.transform.SetParent(_rigObj.transform, false);
            Transform[] bands = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                GameObject band = new GameObject($"{layerName}_Band_{i}");
                band.transform.SetParent(root.transform, false);
                bands[i] = band.transform;
            }

            return bands;
        }
    }
}
