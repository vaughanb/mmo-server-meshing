using System;
using System.Collections.Generic;
using Insthync.SpatialPartitioningSystems;
using LiteNetLibManager;
using MultiplayerARPG;
using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The grid interest manager keeps one native result list per query in a pool. A list that is
    /// reserved for a pass and never handed back is lost for good: it is persistent native memory
    /// that nothing disposes. Each test runs passes against spatial components only (no players,
    /// no spawned objects), shuts the manager down and asks Unity's leak tracker what is left.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class InterestManagerResultListTests : KitTestFixture
    {
        private sealed class Area : ISpatialObjectComponent
        {
            public bool Throws;
            public uint SpatialObjectId { get; set; }
            public bool SpatialObjectEnabled => true;
            public float3 SpatialObjectPosition => float3.zero;
            public float SpatialObjectRadius => 5f;
            public float3 SpatialObjectExtents => float3.zero;

            public SpatialObjectShape SpatialObjectShape
            {
                get
                {
                    if (Throws)
                        throw new InvalidOperationException("broken area");
                    return SpatialObjectShape.Sphere;
                }
            }

            public void ClearSubscribers() { }
            public void AddSubscriber(uint id) { }
        }

        private readonly List<Area> _areas = new List<Area>();
        private JobifiedGridSpatialPartitioningAOI _aoi;
        private NativeLeakDetectionMode _leakDetectionMode;

        [SetUp]
        public void SetUp()
        {
            _leakDetectionMode = UnsafeUtility.GetLeakDetectionMode();
            if (_leakDetectionMode == NativeLeakDetectionMode.Disabled)
                UnsafeUtility.SetLeakDetectionMode(NativeLeakDetectionMode.Enabled);
            UnsafeUtility.ForgiveLeaks();

            // Awake does not run outside play mode, so the manager is wired by hand
            GameObject gameObject = Objects.NewGameObject("Manager");
            LiteNetLibAssets assets = gameObject.AddComponent<LiteNetLibAssets>();
            LiteNetLibGameManager manager = gameObject.AddComponent<LiteNetLibGameManager>();
            TestReflection.SetProperty(manager, "Assets", assets);
            _aoi = gameObject.AddComponent<JobifiedGridSpatialPartitioningAOI>();
            TestReflection.SetProperty(_aoi, "Manager", manager);
            TestReflection.SetField(_aoi, "_system", new JobifiedGridSpatialPartitioningSystem(
                new Bounds(Vector3.zero, Vector3.one * 100f), 10f, 16, false, true, false));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Area area in _areas)
            {
                SpatialObjectContainer.Remove(area);
            }
            _areas.Clear();
            TestReflection.Invoke(_aoi, "OnDestroy");
            UnsafeUtility.ForgiveLeaks();
            UnsafeUtility.SetLeakDetectionMode(_leakDetectionMode);
        }

        private Area AddArea(bool throws = false)
        {
            Area area = new Area { Throws = throws };
            SpatialObjectContainer.Add(area);
            _areas.Add(area);
            return area;
        }

        private void EndFrame()
        {
            TestReflection.Invoke(_aoi, "LateUpdate");
        }

        private int NativeAllocationsLeftAfterShutdown()
        {
            TestReflection.Invoke(_aoi, "OnDestroy");
            return UnsafeUtility.CheckForLeaks();
        }

        [Test]
        public void APassReturnsItsLists()
        {
            AddArea();
            AddArea();

            for (int frame = 0; frame < 3; ++frame)
            {
                _aoi.UpdateInterestManagementImmediate();
                EndFrame();
            }

            Assert.That(NativeAllocationsLeftAfterShutdown(), Is.EqualTo(0));
        }

        [Test]
        public void UpdatingAgainBeforeTheFrameEndsLosesNoLists()
        {
            AddArea();
            AddArea();

            _aoi.UpdateInterestManagementImmediate();
            _aoi.UpdateInterestManagementImmediate();
            _aoi.UpdateInterestManagementImmediate();
            EndFrame();

            Assert.That(NativeAllocationsLeftAfterShutdown(), Is.EqualTo(0));
        }

        [Test]
        public void APassThatThrowsLosesNoLists()
        {
            AddArea();
            Area broken = AddArea(throws: true);

            for (int pass = 0; pass < 3; ++pass)
            {
                Assert.Throws<InvalidOperationException>(() => _aoi.UpdateInterestManagementImmediate());
                EndFrame();
            }
            broken.Throws = false;
            _aoi.UpdateInterestManagementImmediate();
            EndFrame();

            Assert.That(NativeAllocationsLeftAfterShutdown(), Is.EqualTo(0));
        }
    }
}
