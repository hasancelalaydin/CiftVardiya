using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    public enum SkillBranch { Surus, Kurye, Golge }

    public class SkillDef
    {
        public string id, name, desc;
        public SkillBranch branch;
        public int tier;            // 1-3, ağaçtaki satır
        public int cost;
        public string[] requires;   // hepsi açılmış olmalı
        public Action<Modifiers> Apply;
    }

    /// <summary>Beceri ağacı: üç dal (Sürüş, Kuryelik, Gölge), her dalda üç kademe.</summary>
    public static class SkillTree
    {
        public static readonly string[] BranchNames = { "SÜRÜŞ", "KURYELİK", "GÖLGE" };
        public static readonly Color[] BranchColors =
        {
            new Color(0.25f, 0.6f, 1f),
            new Color(1f, 0.55f, 0.15f),
            new Color(0.62f, 0.35f, 0.95f),
        };

        public static readonly List<SkillDef> All = new List<SkillDef>
        {
            // --- Sürüş ---
            new SkillDef { id = "gaz1", name = "Gaz Kolu I", desc = "Azami hız +%8.", branch = SkillBranch.Surus, tier = 1, cost = 1,
                Apply = m => m.speedMul += 0.08f },
            new SkillDef { id = "viraj", name = "Viraj Ustası", desc = "Dönüş keskinliği +%20.", branch = SkillBranch.Surus, tier = 1, cost = 1,
                Apply = m => m.handlingMul += 0.2f },
            new SkillDef { id = "gaz2", name = "Gaz Kolu II", desc = "Azami hız +%8, ivmelenme +%12.", branch = SkillBranch.Surus, tier = 2, cost = 2,
                requires = new[] { "gaz1" }, Apply = m => { m.speedMul += 0.08f; m.accelMul += 0.12f; } },
            new SkillDef { id = "eko", name = "Ekonomik Sürüş", desc = "Yakıt tüketimi -%25.", branch = SkillBranch.Surus, tier = 2, cost = 1,
                requires = new[] { "viraj" }, Apply = m => m.fuelUseMul -= 0.25f },
            new SkillDef { id = "nitro", name = "Nitro Tüpü", desc = "Boost kapasitesi +%60.", branch = SkillBranch.Surus, tier = 3, cost = 2,
                requires = new[] { "gaz2" }, Apply = m => m.boostCapMul += 0.6f },

            // --- Kuryelik ---
            new SkillDef { id = "guler", name = "Güler Yüz", desc = "Bahşişler +%15.", branch = SkillBranch.Kurye, tier = 1, cost = 1,
                Apply = m => m.tipMul += 0.15f },
            new SkillDef { id = "saglam", name = "Sağlam Bagaj", desc = "Çarpışmada paket hasarı -%40.", branch = SkillBranch.Kurye, tier = 1, cost = 1,
                Apply = m => m.damageMul -= 0.4f },
            new SkillDef { id = "kestirme", name = "Kestirme Bilgisi", desc = "Teslimat süreleri +%20.", branch = SkillBranch.Kurye, tier = 2, cost = 1,
                requires = new[] { "guler" }, Apply = m => m.timeMul += 0.2f },
            new SkillDef { id = "abi", name = "Mahalle Abisi", desc = "İtibar kazancı +%50.", branch = SkillBranch.Kurye, tier = 2, cost = 2,
                requires = new[] { "saglam" }, Apply = m => m.repGainMul += 0.5f },
            new SkillDef { id = "cift", name = "Çift Paket", desc = "Aynı anda 2 iş taşıyabilirsin.", branch = SkillBranch.Kurye, tier = 3, cost = 2,
                requires = new[] { "kestirme" }, Apply = m => m.capacity = Mathf.Max(m.capacity, 2) },

            // --- Gölge ---
            new SkillDef { id = "sessiz", name = "Sessiz Motor", desc = "Polisin seni fark etme mesafesi -%25.", branch = SkillBranch.Golge, tier = 1, cost = 1,
                Apply = m => m.detectMul -= 0.25f },
            new SkillDef { id = "soguk", name = "Soğukkanlı", desc = "Şüphe artışı -%30.", branch = SkillBranch.Golge, tier = 1, cost = 1,
                Apply = m => m.suspicionMul -= 0.3f },
            new SkillDef { id = "arasokak", name = "Ara Sokak Bilgisi", desc = "Polisi atlatma süresi -%35.", branch = SkillBranch.Golge, tier = 2, cost = 2,
                requires = new[] { "sessiz" }, Apply = m => m.escapeMul -= 0.35f },
            new SkillDef { id = "guven", name = "Güvenilir Kurye", desc = "Gece işlerinin ödemesi +%25.", branch = SkillBranch.Golge, tier = 2, cost = 1,
                requires = new[] { "soguk" }, Apply = m => m.shadyPayMul += 0.25f },
            new SkillDef { id = "rusvet", name = "Tanıdık Var", desc = "Yakalanınca rüşvet verip paketi kurtarabilirsin.", branch = SkillBranch.Golge, tier = 3, cost = 2,
                requires = new[] { "arasokak", "guven" }, Apply = m => m.canBribe = true },
        };

        public static SkillDef Get(string id) => All.Find(s => s.id == id);

        public static bool CanUnlock(PlayerProfile p, SkillDef s, out string reason)
        {
            reason = null;
            if (p.HasSkill(s.id)) { reason = "Zaten açık"; return false; }
            if (s.requires != null)
                foreach (var r in s.requires)
                    if (!p.HasSkill(r)) { reason = "Önce: " + Get(r).name; return false; }
            if (p.skillPoints < s.cost) { reason = "Yetersiz beceri puanı"; return false; }
            return true;
        }

        public static bool Unlock(PlayerProfile p, SkillDef s)
        {
            if (!CanUnlock(p, s, out _)) return false;
            p.skillPoints -= s.cost;
            p.skills.Add(s.id);
            return true;
        }
    }

    public class UpgradeDef
    {
        public string name, desc;
        public int[] costs;
    }

    /// <summary>Garajda parayla alınan motor yükseltmeleri.</summary>
    public static class Upgrades
    {
        public const int Motor = 0, Tank = 1, Thermo = 2;
        public const int Count = 3;

        public static readonly UpgradeDef[] Defs =
        {
            new UpgradeDef { name = "Motor Bakımı", desc = "Her seviye: hız ve ivme +%7", costs = new[] { 350, 800, 1600 } },
            new UpgradeDef { name = "Büyük Yakıt Deposu", desc = "Her seviye: depo +1.5 L", costs = new[] { 250, 600 } },
            new UpgradeDef { name = "Termo Çanta", desc = "Her seviye: bahşiş +%10, paket hasarı -%15", costs = new[] { 300, 750 } },
        };

        public static void Apply(PlayerProfile p, Modifiers m)
        {
            int motor = p.UpgradeLevel(Motor);
            m.speedMul += 0.07f * motor;
            m.accelMul += 0.07f * motor;
            m.tankLiters += 1.5f * p.UpgradeLevel(Tank);
            int thermo = p.UpgradeLevel(Thermo);
            m.tipMul += 0.1f * thermo;
            m.damageMul -= 0.15f * thermo;
            m.damageMul = Mathf.Max(0.1f, m.damageMul);
            m.fuelUseMul = Mathf.Max(0.3f, m.fuelUseMul);
            m.detectMul = Mathf.Max(0.3f, m.detectMul);
            m.suspicionMul = Mathf.Max(0.3f, m.suspicionMul);
            m.escapeMul = Mathf.Max(0.3f, m.escapeMul);
        }
    }
}
