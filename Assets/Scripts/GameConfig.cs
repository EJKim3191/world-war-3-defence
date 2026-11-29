using UnityEngine;

namespace WW3D
{
    public enum UnitType { Rifleman, MachineGunner, Sniper, Mortar, AntiTank }

    public struct UnitDef
    {
        public string name;
        public Color color;
        public float range;
        public float damage;
        public float cooldown;
        public float splash;     // 0 = single target
        public bool antiArmor;   // x2 vs armored instead of x0.5
    }

    /// <summary>All balance numbers live here so tuning never touches game logic.</summary>
    public static class GameConfig
    {
        public static readonly UnitDef[] Units =
        {
            new UnitDef { name = "보병",   color = new Color(0.45f, 0.70f, 0.35f), range = 3.0f, damage = 6f,   cooldown = 0.60f },
            new UnitDef { name = "기관총", color = new Color(0.85f, 0.75f, 0.30f), range = 2.6f, damage = 2.5f, cooldown = 0.15f },
            new UnitDef { name = "저격수", color = new Color(0.40f, 0.60f, 0.90f), range = 6.0f, damage = 30f,  cooldown = 2.00f },
            new UnitDef { name = "박격포", color = new Color(0.85f, 0.45f, 0.30f), range = 4.5f, damage = 10f,  cooldown = 1.60f, splash = 1.2f },
            new UnitDef { name = "대전차", color = new Color(0.65f, 0.40f, 0.80f), range = 3.5f, damage = 14f,  cooldown = 1.20f, antiArmor = true },
        };

        public static readonly string[] TierNames = { "일반", "희귀", "영웅", "전설" };
        public static readonly Color[] TierColors =
        {
            new Color(0.85f, 0.85f, 0.85f),
            new Color(0.30f, 0.80f, 1.00f),
            new Color(0.75f, 0.35f, 1.00f),
            new Color(1.00f, 0.60f, 0.10f),
        };
        public static readonly float[] TierDamageMul = { 1f, 3f, 8f, 20f };
        public const int MaxTier = 3;
        public const int MergeCount = 3;
        public const float SummonTier1Chance = 0.08f;

        // Economy
        public const int StartGold = 100;
        public const int SummonBaseCost = 20;
        public const int SummonCostStep = 1;
        public const int KillReward = 1;
        public const int BossReward = 60;
        public const int WaveStartBonus = 20;
        public const int SellBase = 10;

        // Waves (siege: enemies march from the borders toward the capital)
        public const int FinalWave = 20;
        public const float FirstWaveDelay = 5f;
        public const float WaveDuration = 25f;
        public const int EnemiesPerWave = 40;
        public const float SpawnInterval = 0.8f;   // between squads
        public const int SquadMin = 4, SquadMax = 7;
        public const int CapitalMaxHp = 100;
        public const float CapitalRadius = 1.3f;

        public static bool IsBossWave(int wave) => wave % 5 == 0;
        public static bool IsArmoredWave(int wave) => wave % 4 == 3;
        public static float EnemyHp(int wave) => 8f * Mathf.Pow(1.18f, wave - 1);
        /// <summary>Hostile borders grow over time: 1 front for waves 1-4, 2 for 5-8, ... up to 4.</summary>
        public static int FrontsForWave(int wave) => Mathf.Min(4, 1 + (wave - 1) / 4);
        public static readonly string[] FrontNames = { "정면", "우측", "좌측", "측면" };

        public static float Range(UnitType t, int tier) => Units[(int)t].range * (1f + 0.1f * tier);
        public static float Damage(UnitType t, int tier) => Units[(int)t].damage * TierDamageMul[tier];
        public static float Cooldown(UnitType t, int tier) => Units[(int)t].cooldown * (1f - 0.08f * tier);
        public static int SellValue(int tier) => SellBase * (int)Mathf.Pow(3, tier);
    }
}
