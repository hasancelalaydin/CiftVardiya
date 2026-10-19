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
