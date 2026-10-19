using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// AudioListener'ın bulunduğu nesneye eklenir; duyulan son karışımı kaydedip 16-bit WAV yazar.
    /// Otomatik testte sesleri ölçmek (kırpılma, tık, tizlik) için kullanılır.
    /// </summary>
    public class AudioCapture : MonoBehaviour
    {
        readonly List<float> buffer = new List<float>();
        readonly object gate = new object();
        volatile bool recording;
        int channels = 2;

        public void Begin()
        {
            lock (gate) buffer.Clear();
            recording = true;
        }

        public void End(string path)
        {
            recording = false;
            float[] data;
            lock (gate) data = buffer.ToArray();
            WriteWav(path, data, channels, AudioSettings.outputSampleRate);
        }

        void OnAudioFilterRead(float[] data, int ch)
        {
            if (!recording) return;
            channels = ch;
            lock (gate) buffer.AddRange(data);
        }

        static void WriteWav(string path, float[] samples, int channels, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = samples.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                foreach (var s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
            }
        }
    }
}
