using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ScaryParty.City.UrbanProps
{
    /// <summary>
    /// Utilitário determinístico para derivação independente de streams de RNG e assinaturas FNV-1a.
    /// Evita completamente string.GetHashCode() e UnityEngine.Random global.
    /// </summary>
    public static class UrbanDeterminism
    {
        public const uint SubsystemSpecialLots = 0x53504C54u;   // 'SPLT'
        public const uint SubsystemCourts      = 0x43525453u;   // 'CRTS'
        public const uint SubsystemPlazas      = 0x504C5A53u;   // 'PLZS'
        public const uint SubsystemStreetProps = 0x50524F50u;   // 'PROP'
        public const uint SubsystemStreetNames = 0x53544E4Du;   // 'STNM'
        public const uint SubsystemVisualOnly  = 0x5649534Cu;   // 'VISL'
        public const uint SubsystemCatalog     = 0x4341544Cu;   // 'CATL'
        public const uint SubsystemManifest    = 0x4D4E4653u;   // 'MNFS'

        private const uint Fnv1aOffset32 = 2166136261u;
        private const uint Fnv1aPrime32 = 16777619u;
        private const ulong Fnv1aOffset64 = 14695981039346656037ul;
        private const ulong Fnv1aPrime64 = 1099511628211ul;

        public static uint ComputeFnv1a32(string text)
        {
            uint hash = Fnv1aOffset32;
            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    hash ^= (byte)(c & 0xFF);
                    hash *= Fnv1aPrime32;
                    hash ^= (byte)((c >> 8) & 0xFF);
                    hash *= Fnv1aPrime32;
                }
            }
            return hash;
        }

        public static ulong ComputeFnv1a64(string text)
        {
            ulong hash = Fnv1aOffset64;
            if (!string.IsNullOrEmpty(text))
            {
                byte[] utf8 = Encoding.UTF8.GetBytes(text);
                for (int i = 0; i < utf8.Length; i++)
                {
                    hash ^= utf8[i];
                    hash *= Fnv1aPrime64;
                }
            }
            return hash;
        }

        public static uint HashInt32(uint hash, int value)
        {
            unchecked
            {
                uint u = (uint)value;
                hash ^= (u & 0xFFu); hash *= Fnv1aPrime32;
                hash ^= ((u >> 8) & 0xFFu); hash *= Fnv1aPrime32;
                hash ^= ((u >> 16) & 0xFFu); hash *= Fnv1aPrime32;
                hash ^= ((u >> 24) & 0xFFu); hash *= Fnv1aPrime32;
                return hash;
            }
        }

        public static uint HashUInt32(uint hash, uint value)
        {
            unchecked
            {
                hash ^= (value & 0xFFu); hash *= Fnv1aPrime32;
                hash ^= ((value >> 8) & 0xFFu); hash *= Fnv1aPrime32;
                hash ^= ((value >> 16) & 0xFFu); hash *= Fnv1aPrime32;
                hash ^= ((value >> 24) & 0xFFu); hash *= Fnv1aPrime32;
                return hash;
            }
        }

        public static uint HashFloatQuantized(uint hash, float value, float scale = 100f)
        {
            int q = Mathf.RoundToInt(value * scale);
            return HashInt32(hash, q);
        }

        public static uint HashString(uint hash, string text)
        {
            uint strHash = ComputeFnv1a32(text ?? string.Empty);
            return HashUInt32(hash, strHash);
        }

        public static ulong HashInt64(ulong hash, int value)
        {
            unchecked
            {
                uint u = (uint)value;
                hash ^= (u & 0xFFu); hash *= Fnv1aPrime64;
                hash ^= ((u >> 8) & 0xFFu); hash *= Fnv1aPrime64;
                hash ^= ((u >> 16) & 0xFFu); hash *= Fnv1aPrime64;
                hash ^= ((u >> 24) & 0xFFu); hash *= Fnv1aPrime64;
                return hash;
            }
        }

        public static ulong HashUInt64(ulong hash, uint value)
        {
            unchecked
            {
                hash ^= (value & 0xFFu); hash *= Fnv1aPrime64;
                hash ^= ((value >> 8) & 0xFFu); hash *= Fnv1aPrime64;
                hash ^= ((value >> 16) & 0xFFu); hash *= Fnv1aPrime64;
                hash ^= ((value >> 24) & 0xFFu); hash *= Fnv1aPrime64;
                return hash;
            }
        }

        public static ulong HashFloatQuantized64(ulong hash, float value, float scale = 100f)
        {
            int q = Mathf.RoundToInt(value * scale);
            return HashInt64(hash, q);
        }

        public static ulong HashString64(ulong hash, string text)
        {
            ulong sHash = ComputeFnv1a64(text ?? string.Empty);
            hash ^= (sHash & 0xFFFFFFFFul);
            hash *= Fnv1aPrime64;
            hash ^= ((sHash >> 32) & 0xFFFFFFFFul);
            hash *= Fnv1aPrime64;
            return hash;
        }

        public static ulong StartHash64(uint subsystemTag)
        {
            return HashUInt64(Fnv1aOffset64, subsystemTag);
        }

        /// <summary>
        /// Deriva uma seed assinada positiva (1..int.MaxValue) estável e isolada por subsistema e índices.
        /// </summary>
        public static int DeriveSeed(int citySeed, uint subsystemTag, int indexA = 0, int indexB = 0, int indexC = 0)
        {
            unchecked
            {
                uint h = Fnv1aOffset32;
                h = HashUInt32(h, subsystemTag);
                h = HashInt32(h, citySeed);
                h = HashInt32(h, indexA);
                h = HashInt32(h, indexB);
                h = HashInt32(h, indexC);
                // Mix avalanche (Murmur3 finalizer) para boa distribuição inicial em System.Random
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                int result = (int)(h & 0x7FFFFFFFu);
                return result == 0 ? 1 : result;
            }
        }

        public static int PickWeightedIndex<T>(IReadOnlyList<T> items, Func<T, float> weightSelector, System.Random rng)
        {
            if (items == null || items.Count == 0) return -1;
            float totalWeight = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                float w = Mathf.Max(0f, weightSelector(items[i]));
                totalWeight += w;
            }

            if (totalWeight <= 0.0001f)
            {
                return 0;
            }

            double roll = (rng != null ? rng.NextDouble() : 0.5d) * totalWeight;
            float acc = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                float w = Mathf.Max(0f, weightSelector(items[i]));
                acc += w;
                if (roll <= acc)
                {
                    return i;
                }
            }
            return items.Count - 1;
        }
    }
}
