using System;
using UnityEngine;

namespace Kurye
{
    public enum Shift { Day, Night }
    public enum NoticeType { Info, Good, Bad, Police }

    /// <summary>
    /// Sistemler birbirini doğrudan tanımadan haberleşsin diye merkezi olaylar (Observer).
    /// Sahne yeniden yüklenince <see cref="Reset"/> ile tüm aboneler temizlenir.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<string, NoticeType> Notice;
        public static event Action<string, Color> Banner;
        public static event Action<Shift> ShiftChanged;
        public static event Action JobsChanged;
        public static event Action StatsChanged;
        public static event Action<PhoneMessage> MessageReceived;

        public static void Reset()
        {
            Notice = null;
            Banner = null;
            ShiftChanged = null;
            JobsChanged = null;
            StatsChanged = null;
            MessageReceived = null;
        }

        public static void RaiseNotice(string text, NoticeType type = NoticeType.Info) => Notice?.Invoke(text, type);
        public static void RaiseBanner(string text, Color color) => Banner?.Invoke(text, color);
        public static void RaiseShiftChanged(Shift s) => ShiftChanged?.Invoke(s);
        public static void RaiseJobsChanged() => JobsChanged?.Invoke();
        public static void RaiseStatsChanged() => StatsChanged?.Invoke();
        public static void RaiseMessage(PhoneMessage m) => MessageReceived?.Invoke(m);
    }

    [Serializable]
    public class PhoneMessage
    {
        public string from;
        public string text;
        public string time;
        public bool shady;
    }

    /// <summary>Projede tanımlı katmanlar (ProjectSettings/TagManager.asset ile aynı sıra).</summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int IgnoreRaycast = 2;
        public const int Minimap = 8;
        public const int Vehicle = 9;
        public const int Player = 10;
        /// <summary>Kişiler: grafik kalitesine göre uzaktan çizilmez.</summary>
        public const int Detail = 11;

        /// <summary>Görüş hattı kontrolünde sadece binalar/duvarlar engel olsun.</summary>
        public static int SightBlockers => 1 << Default;
    }
}
