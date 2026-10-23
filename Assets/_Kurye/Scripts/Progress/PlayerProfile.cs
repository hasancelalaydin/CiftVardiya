using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Kaydedilen tüm oyuncu durumu. JsonUtility ile diske yazılır.</summary>
    [Serializable]
    public class PlayerProfile
    {
        public int money = 150;
        public float reputation = 50f;      // 0-100, gündüz müşteri puanı
        public float shadowTrust = 0f;      // 0-100, gece işvereninin güveni
        public int xp;
        public int level = 1;
        public int skillPoints = 1;
        public List<string> skills = new List<string>();
        public int[] upgrades = new int[Upgrades.Count];

        public int day = 1;
        public float hour = 7.5f;
        public float fuel = 4f;

        /// <summary>Motorun sağlamlığı (0-100). Kazalarda düşer; 0'da motor çalışmaz, %10 altında zor çalışır ve stop eder.</summary>
        public float scooterHealth = 100f;
        /// <summary>Tokluk (100 = tok). Zamanla düşer; marketten alınanlar yenerek dolar.</summary>
        public float hunger = 85f;
        /// <summary>Enerji / uyku (100 = dinç). Uyanıkken düşer, uyuyunca dolar.</summary>
        public float energy = 90f;
        public int faints;
        /// <summary>Çantadaki yiyecek/içecekler (ürün kimliği + adet).</summary>
        public List<InventoryItem> inventory = new List<InventoryItem>();

        public int CountOf(string id)
        {
            foreach (var it in inventory) if (it.id == id) return it.count;
            return 0;
        }

        public void AddItem(string id, int n = 1)
        {
            foreach (var it in inventory)
                if (it.id == id) { it.count += n; return; }
            inventory.Add(new InventoryItem { id = id, count = n });
        }

        public bool TakeItem(string id)
        {
            for (int i = 0; i < inventory.Count; i++)
            {
                if (inventory[i].id != id) continue;
                inventory[i].count--;
                if (inventory[i].count <= 0) inventory.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Bankaya toplam borç (çekilen kredi + %20). Kredi limiti seviyeyle artar.</summary>
        public int loanDebt;
        public const float LoanInterest = 0.2f;
        public int LoanLimit => Mathf.Min(3000, 500 + level * 250);
        /// <summary>Daha çekilebilecek kredi (anapara).</summary>
        public int LoanAvailable => Mathf.Max(0, LoanLimit - Mathf.CeilToInt(loanDebt / (1f + LoanInterest)));

        public int deliveriesFood, deliveriesShady, failedJobs, busts;
        public int earnedFood, earnedShady, earnedToday;
        public bool shadyUnlocked;
        public List<PhoneMessage> messages = new List<PhoneMessage>();

        public bool hasPosition;
        public Vector3 position;
        public float yaw;

        public static int XpToNext(int level) => 80 + level * 45;

        public bool HasSkill(string id) => skills.Contains(id);

        public int UpgradeLevel(int index)
        {
            if (upgrades == null || upgrades.Length < Upgrades.Count)
            {
                var fixedArr = new int[Upgrades.Count];
                if (upgrades != null) Array.Copy(upgrades, fixedArr, Mathf.Min(upgrades.Length, fixedArr.Length));
                upgrades = fixedArr;
            }
            return upgrades[index];
        }
    }

    [Serializable]
    public class InventoryItem
    {
        public string id;
        public int count;
    }

    /// <summary>Beceri ve yükseltmelerden hesaplanan çarpanlar. Profil değişince yeniden hesaplanır.</summary>
    public class Modifiers
    {
        // Sürüş
        public float speedMul = 1f, accelMul = 1f, handlingMul = 1f, fuelUseMul = 1f, boostCapMul = 1f;
        public float tankLiters = 4f;
        // Kuryelik
        public float tipMul = 1f, timeMul = 1f, damageMul = 1f, repGainMul = 1f;
        public int capacity = 1;
        // Gölge
        public float detectMul = 1f, suspicionMul = 1f, escapeMul = 1f, shadyPayMul = 1f;
        public bool canBribe;

        public static Modifiers From(PlayerProfile p)
        {
            var m = new Modifiers();
            foreach (var id in p.skills)
            {
                var def = SkillTree.Get(id);
                def?.Apply?.Invoke(m);
            }
            Upgrades.Apply(p, m);
            return m;
        }
    }
}
