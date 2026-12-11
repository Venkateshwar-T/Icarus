using System;
using System.Collections.Generic;
using Icarus.Hazards;
using Icarus.Powerups;
using UnityEngine;

namespace Icarus.World
{
    /// <summary>
    /// Reachable anchor point passed from the top of one chunk into the start of the next.
    /// </summary>
    public readonly struct PlatformAnchor
    {
        public readonly Vector2 Position;
        public readonly float Width;

        public PlatformAnchor(Vector2 position, float width)
        {
            Position = position;
            Width = width;
        }
    }

    /// <summary>
    /// Tracks all pooled objects belonging to one generated vertical chunk and handles recycling and origin rebasing.
    /// </summary>
    public class ChunkInstance
    {
        private readonly List<Platform> _platforms = new List<Platform>(12);
        private readonly List<HazardDamage> _hazards = new List<HazardDamage>(6);
        private readonly List<HazardDamage> _trapPlatforms = new List<HazardDamage>(4);
        private readonly List<PowerupPickup> _powerups = new List<PowerupPickup>(2);
        private readonly List<CoinPickup> _coins = new List<CoinPickup>(6);
        private readonly List<ThermalColumn> _thermals = new List<ThermalColumn>(2);
        private readonly List<AerialFoe> _aerialFoes = new List<AerialFoe>(3);

        public int ChunkIndex { get; private set; }
        public float BottomY { get; private set; }
        public float TopY { get; private set; }
        public PlatformAnchor ExitAnchor { get; private set; }
        public int PlatformCount => _platforms.Count;
        public int HazardCount => _hazards.Count;
        public int TrapPlatformCount => _trapPlatforms.Count;
        public int PowerupCount => _powerups.Count;
        public int CoinCount => _coins.Count;
        public int ThermalCount => _thermals.Count;
        public int AerialFoeCount => _aerialFoes.Count;

        public void BeginChunk(int chunkIndex, float bottomY)
        {
            ChunkIndex = chunkIndex;
            BottomY = bottomY;
            TopY = bottomY;
            _platforms.Clear();
            _hazards.Clear();
            _trapPlatforms.Clear();
            _powerups.Clear();
            _coins.Clear();
            _thermals.Clear();
            _aerialFoes.Clear();
        }

        public void AddPlatform(Platform platform) { if (platform != null) _platforms.Add(platform); }
        public void AddHazard(HazardDamage hazard) { if (hazard != null) _hazards.Add(hazard); }
        public void AddTrapPlatform(HazardDamage trapPlatform) { if (trapPlatform != null) _trapPlatforms.Add(trapPlatform); }
        public void AddPowerup(PowerupPickup powerup) { if (powerup != null) _powerups.Add(powerup); }
        public void AddCoin(CoinPickup coin) { if (coin != null) _coins.Add(coin); }
        public void AddThermal(ThermalColumn thermal) { if (thermal != null) _thermals.Add(thermal); }
        public void AddAerialFoe(AerialFoe foe) { if (foe != null) _aerialFoes.Add(foe); }

        public void CompleteChunk(PlatformAnchor exitAnchor, float topY)
        {
            ExitAnchor = exitAnchor;
            TopY = topY;
        }

        /// <summary>
        /// Shifts all owned chunk bounds and active objects vertically during a world-origin rebase.
        /// </summary>
        public void RebaseY(float deltaY)
        {
            BottomY += deltaY;
            TopY += deltaY;
            ExitAnchor = new PlatformAnchor(ExitAnchor.Position + new Vector2(0f, deltaY), ExitAnchor.Width);

            for (int i = 0; i < _platforms.Count; i++)
            {
                if (_platforms[i] != null) _platforms[i].RebaseY(deltaY);
            }

            ShiftTransformList(_hazards, deltaY);
            ShiftTransformList(_trapPlatforms, deltaY);
            ShiftTransformList(_powerups, deltaY);
            ShiftTransformList(_coins, deltaY);

            for (int i = 0; i < _thermals.Count; i++)
            {
                if (_thermals[i] != null) _thermals[i].RebaseY(deltaY);
            }

            for (int i = 0; i < _aerialFoes.Count; i++)
            {
                if (_aerialFoes[i] != null) _aerialFoes[i].RebaseY(deltaY);
            }
        }

        /// <summary>
        /// Returns every owned platform, hazard, trap platform, powerup, coin, thermal, and aerial foe to its pool exactly once.
        /// </summary>
        public void ReleaseAll(
            Action<Platform> returnPlatform,
            Action<HazardDamage> returnHazard = null,
            Action<HazardDamage> returnTrapPlatform = null,
            Action<PowerupPickup> returnPowerup = null,
            Action<CoinPickup> returnCoin = null,
            Action<ThermalColumn> returnThermal = null,
            Action<AerialFoe> returnAerialFoe = null)
        {
            ReleaseList(_platforms, returnPlatform);
            ReleaseList(_hazards, returnHazard);
            ReleaseList(_trapPlatforms, returnTrapPlatform);
            ReleaseList(_powerups, returnPowerup);
            ReleaseList(_coins, returnCoin);
            ReleaseList(_thermals, returnThermal);
            ReleaseList(_aerialFoes, returnAerialFoe);

            ChunkIndex = -1;
            BottomY = 0f;
            TopY = 0f;
            ExitAnchor = default;
        }

        private static void ShiftTransformList<T>(List<T> items, float deltaY) where T : Component
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    items[i].transform.position += new Vector3(0f, deltaY, 0f);
                }
            }
        }

        private static void ReleaseList<T>(List<T> items, Action<T> returnFn) where T : class
        {
            if (returnFn != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] != null)
                    {
                        returnFn(items[i]);
                    }
                }
            }

            items.Clear();
        }
    }
}
