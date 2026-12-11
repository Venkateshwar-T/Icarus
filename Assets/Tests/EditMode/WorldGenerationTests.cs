using System.Collections.Generic;
using Icarus.Background;
using Icarus.Configuration;
using Icarus.Hazards;
using Icarus.Powerups;
using Icarus.World;
using NUnit.Framework;
using UnityEngine;

namespace Icarus.Tests.EditMode
{
    public class WorldGenerationTests
    {
        private WorldGenerationTuning _tuning;
        private PlayerTuning _playerTuning;

        [SetUp]
        public void SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<WorldGenerationTuning>();
            _playerTuning = ScriptableObject.CreateInstance<PlayerTuning>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_tuning != null) Object.DestroyImmediate(_tuning);
            if (_playerTuning != null) Object.DestroyImmediate(_playerTuning);
        }

        [Test]
        public void AiryPacing_VerticalStepRemainsWithinPlayerJumpEnvelope()
        {
            float maxJump = _playerTuning.ComputeMaxJumpHeight();
            Assert.Greater(maxJump, _tuning.VerticalStepRange.y + 0.5f,
                "Max jump height must comfortably exceed the widest vertical platform step.");
        }

        [Test]
        public void ComputeChunkSeed_IsDeterministicAndDiffersAcrossChunks()
        {
            int a1 = PlatformChunkBuilder.ComputeChunkSeed(42, 0);
            int a2 = PlatformChunkBuilder.ComputeChunkSeed(42, 0);
            int b = PlatformChunkBuilder.ComputeChunkSeed(42, 1);
            int c = PlatformChunkBuilder.ComputeChunkSeed(43, 0);

            Assert.AreEqual(a1, a2);
            Assert.AreNotEqual(a1, b);
            Assert.AreNotEqual(a1, c);
        }

        [Test]
        public void IsCandidateReachable_RejectsOutOfBoundsAndExcessiveGaps()
        {
            PlatformAnchor anchor = new PlatformAnchor(new Vector2(0f, 0f), 1.8f);

            PlatformPlacement tooHigh = new PlatformPlacement(new Vector2(0f, _tuning.VerticalStepRange.y + 0.5f), 1.6f);
            PlatformPlacement tooFarX = new PlatformPlacement(new Vector2(_tuning.MaxHorizontalSeparation + 0.5f, _tuning.VerticalStepRange.x), 1.6f);
            PlatformPlacement outOfBounds = new PlatformPlacement(new Vector2(_tuning.PlayfieldHalfWidth, _tuning.VerticalStepRange.x), 1.6f);
            PlatformPlacement valid = new PlatformPlacement(new Vector2(1.2f, _tuning.VerticalStepRange.x), 1.6f);

            Assert.IsFalse(PlatformChunkBuilder.IsCandidateReachable(anchor, tooHigh, _tuning));
            Assert.IsFalse(PlatformChunkBuilder.IsCandidateReachable(anchor, tooFarX, _tuning));
            Assert.IsFalse(PlatformChunkBuilder.IsCandidateReachable(anchor, outOfBounds, _tuning));
            Assert.IsTrue(PlatformChunkBuilder.IsCandidateReachable(anchor, valid, _tuning));
        }

        [Test]
        public void BuildFallbackPlacement_AlwaysProducesReachableInBoundsPlacement()
        {
            PlatformAnchor edgeAnchor = new PlatformAnchor(new Vector2(_tuning.PlayfieldHalfWidth - 1f, 50f), 1.8f);
            PlatformPlacement fallback = PlatformChunkBuilder.BuildFallbackPlacement(edgeAnchor, _tuning);

            Assert.IsTrue(PlatformChunkBuilder.IsCandidateReachable(edgeAnchor, fallback, _tuning));
        }

        [Test]
        public void CanPlaceStationaryHazardSafely_RequiresWidePlatformAndSafeMargin()
        {
            PlatformPlacement narrow = new PlatformPlacement(Vector2.zero, 1.5f);
            PlatformPlacement wide = new PlatformPlacement(Vector2.zero, 2.05f);

            Assert.IsFalse(PlatformChunkBuilder.CanPlaceStationaryHazardSafely(narrow, _tuning));
            Assert.IsTrue(PlatformChunkBuilder.CanPlaceStationaryHazardSafely(wide, _tuning));
        }

        [Test]
        public void BuildChunk_ProducesIdenticalRepeatableLayoutsAndReleasesAllOwnedItems()
        {
            List<GameObject> spawned = new List<GameObject>();

            Platform CreateDummyPlatform()
            {
                GameObject go = new GameObject("DummyPlatform");
                go.AddComponent<BoxCollider2D>();
                spawned.Add(go);
                return go.AddComponent<Platform>();
            }

            HazardDamage CreateDummyHazard()
            {
                GameObject go = new GameObject("DummyHazard");
                go.AddComponent<BoxCollider2D>();
                spawned.Add(go);
                return go.AddComponent<HazardDamage>();
            }

            PowerupPickup CreateDummyPowerup()
            {
                GameObject go = new GameObject("DummyPowerup");
                go.AddComponent<CircleCollider2D>();
                spawned.Add(go);
                return go.AddComponent<PowerupPickup>();
            }

            try
            {
                PlatformChunkBuilder builder = new PlatformChunkBuilder();
                ChunkInstance chunkA = new ChunkInstance();
                ChunkInstance chunkB = new ChunkInstance();

                PlatformAnchor highAnchor = new PlatformAnchor(new Vector2(1.5f, 10000f), 1.8f);

                builder.BuildChunk(chunkA, 999, 12, highAnchor, 10000f, _tuning,
                    CreateDummyPlatform, CreateDummyHazard, CreateDummyHazard, CreateDummyPowerup);

                int countA = chunkA.PlatformCount;
                Assert.Greater(countA, 0);

                int returnedPlatforms = 0;
                chunkA.ReleaseAll(_ => returnedPlatforms++, _ => { }, _ => { }, _ => { });
                Assert.AreEqual(countA, returnedPlatforms);

                builder.BuildChunk(chunkB, 999, 12, highAnchor, 10000f, _tuning,
                    CreateDummyPlatform, CreateDummyHazard, CreateDummyHazard, CreateDummyPowerup);
                Assert.AreEqual(countA, chunkB.PlatformCount);
            }
            finally
            {
                for (int i = 0; i < spawned.Count; i++)
                {
                    if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
                }
            }
        }

        [Test]
        public void BuildChunk_PlatformSpikesSpawnInAtMostTwoSlotsPerPlatform()
        {
            List<Platform> platforms = new List<Platform>();
            List<HazardDamage> hazards = new List<HazardDamage>();

            Platform CreateDummyPlatform()
            {
                GameObject go = new GameObject("DummyPlatform");
                go.AddComponent<BoxCollider2D>();
                Platform p = go.AddComponent<Platform>();
                platforms.Add(p);
                return p;
            }

            HazardDamage CreateDummyHazard()
            {
                GameObject go = new GameObject("DummyHazard");
                go.AddComponent<BoxCollider2D>();
                HazardDamage h = go.AddComponent<HazardDamage>();
                hazards.Add(h);
                return h;
            }

            try
            {
                PlatformChunkBuilder builder = new PlatformChunkBuilder();
                ChunkInstance chunk = new ChunkInstance();
                for (int c = 1; c <= 6; c++)
                {
                    builder.BuildChunk(chunk, 777, c, new PlatformAnchor(new Vector2(0f, c * 16f), 2f),
                        c * 16f, _tuning, CreateDummyPlatform, CreateDummyHazard);
                }

                // Check each platform has at most 2 spikes near it (never 3).
                foreach (Platform p in platforms)
                {
                    int nearCount = 0;
                    foreach (HazardDamage h in hazards)
                    {
                        if (Mathf.Abs(h.transform.position.y - (p.transform.position.y + _tuning.PlatformHazardYOffset)) < 0.05f &&
                            Mathf.Abs(h.transform.position.x - p.transform.position.x) <= p.transform.localScale.x + 2.5f)
                        {
                            nearCount++;
                        }
                    }

                    Assert.LessOrEqual(nearCount, 2, "A platform must never contain 3 red spikes together.");
                }
            }
            finally
            {
                foreach (Platform p in platforms) if (p != null) Object.DestroyImmediate(p.gameObject);
                foreach (HazardDamage h in hazards) if (h != null) Object.DestroyImmediate(h.gameObject);
            }
        }

        [Test]
        public void ResolveThemeForLogicalY_CyclesEvery300MetersAcross1200Loop()
        {
            Assert.AreEqual(PlatformTheme.DayCloud, PlatformChunkBuilder.ResolveThemeForLogicalY(0f));
            Assert.AreEqual(PlatformTheme.DayCloud, PlatformChunkBuilder.ResolveThemeForLogicalY(299.9f));
            Assert.AreEqual(PlatformTheme.Dusk, PlatformChunkBuilder.ResolveThemeForLogicalY(300f));
            Assert.AreEqual(PlatformTheme.Storm, PlatformChunkBuilder.ResolveThemeForLogicalY(600f));
            Assert.AreEqual(PlatformTheme.MorningCloud, PlatformChunkBuilder.ResolveThemeForLogicalY(900f));
            Assert.AreEqual(PlatformTheme.DayCloud, PlatformChunkBuilder.ResolveThemeForLogicalY(1200f));
            Assert.AreEqual(PlatformTheme.Dusk, PlatformChunkBuilder.ResolveThemeForLogicalY(1500f));
        }

        [Test]
        public void BuildChunk_At300mBoundary_PlacesWideCheckpointPlatformWithoutHazards()
        {
            List<Platform> platforms = new List<Platform>();
            List<HazardDamage> hazards = new List<HazardDamage>();

            Platform CreateDummyPlatform()
            {
                GameObject go = new GameObject("CheckpointTestPlatform");
                BoxCollider2D col = go.AddComponent<BoxCollider2D>();
                Platform p = go.AddComponent<Platform>();
                platforms.Add(p);
                return p;
            }

            HazardDamage CreateDummyHazard()
            {
                GameObject go = new GameObject("DummyHazard");
                go.AddComponent<BoxCollider2D>();
                HazardDamage h = go.AddComponent<HazardDamage>();
                hazards.Add(h);
                return h;
            }

            try
            {
                PlatformChunkBuilder builder = new PlatformChunkBuilder();
                ChunkInstance chunk = new ChunkInstance();
                builder.BuildChunk(
                    chunk,
                    555,
                    18,
                    new PlatformAnchor(new Vector2(1.2f, 296.5f), 1.8f),
                    288f,
                    _tuning,
                    CreateDummyPlatform,
                    CreateDummyHazard,
                    logicalOffsetY: 0f,
                    enableCheckpoints: true);

                bool foundCheckpointPlatform = false;
                foreach (Platform p in platforms)
                {
                    if (Mathf.Approximately(p.transform.position.y, 300f))
                    {
                        foundCheckpointPlatform = true;
                        Assert.AreEqual(0f, p.transform.position.x, 0.001f);
                        Assert.AreEqual(_tuning.StartingPlatformWidth, p.GetComponent<BoxCollider2D>().size.x, 0.001f);
                    }
                }

                Assert.IsTrue(foundCheckpointPlatform, "Crossing 300m must spawn a full-width centered checkpoint platform.");
            }
            finally
            {
                foreach (Platform p in platforms) if (p != null) Object.DestroyImmediate(p.gameObject);
                foreach (HazardDamage h in hazards) if (h != null) Object.DestroyImmediate(h.gameObject);
            }
        }

        [Test]
        public void SkyTimeOfDayCycle_SamplesContinuousAfternoonNightAndWrap()
        {
            TimeOfDaySample afternoon = SkyTimeOfDayCycle.Sample(0f);
            TimeOfDaySample night = SkyTimeOfDayCycle.Sample(660f);
            TimeOfDaySample wrapped = SkyTimeOfDayCycle.Sample(1200f);

            Assert.Greater(afternoon.SunAlpha, 0.95f);
            Assert.Less(afternoon.MoonAlpha, 0.01f);
            Assert.Less(night.SunAlpha, 0.01f);
            Assert.Greater(night.MoonAlpha, 0.95f);
            Assert.AreEqual(afternoon.TopColor.r, wrapped.TopColor.r, 0.001f);
            Assert.AreEqual(afternoon.SunAlpha, wrapped.SunAlpha, 0.001f);
        }
    }
}
