using System;
using System.IO;
using UnityEngine;

namespace Kurye
{
    public static class SaveSystem
    {
        static string FilePath => Path.Combine(Application.persistentDataPath, "kurye_kayit.json");

        public static bool HasSave => File.Exists(FilePath);

        public static void Save(PlayerProfile p)
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(p, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt yazılamadı: " + e.Message);
            }
        }

        public static PlayerProfile Load()
        {
            try
            {
                if (!HasSave) return null;
                return JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt okunamadı: " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            try
            {
                if (HasSave) File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt silinemedi: " + e.Message);
            }
        }
    }
}
