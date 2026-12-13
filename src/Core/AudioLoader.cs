using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace more_medicine.Core
{
    /// <summary>
    /// 从插件嵌入资源读取 16-bit PCM WAV 并转成 AudioClip。
    /// 游戏没有给 mod 留 Resources/Sounds 入口，所以声音和贴图一样走嵌入资源；
    /// 导出脚本见 ../ECG-monitor-Test/export_audio.py。
    /// </summary>
    public static class AudioLoader
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        /// <summary>加载 assets/audio/&lt;key&gt;.wav；失败返回 null，不抛异常。</summary>
        public static AudioClip Load(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            byte[] wav = ReadEmbeddedWav(key);
            if (wav == null)
            {
                Plugin.Log?.LogWarning($"audio '{key}' not found in embedded resources");
                return null;
            }

            AudioClip clip = ParseWav(key, wav);
            if (clip != null)
            {
                Cache[key] = clip;
            }

            return clip;
        }

        private static byte[] ReadEmbeddedWav(string key)
        {
            string resource = $"more_medicine.assets.audio.{key}.wav";
            var asm = typeof(AudioLoader).Assembly;
            using Stream stream = asm.GetManifestResourceStream(resource);
            if (stream != null)
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ms.ToArray();
            }

            // 兜底：开发时直接放在插件旁的 assets/audio 目录也能加载。
            string onDisk = Path.Combine(
                Path.GetDirectoryName(asm.Location) ?? ".",
                "assets",
                "audio",
                key + ".wav");
            return File.Exists(onDisk) ? File.ReadAllBytes(onDisk) : null;
        }

        private static AudioClip ParseWav(string key, byte[] bytes)
        {
            try
            {
                if (bytes.Length < 44
                    || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
                    || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                {
                    Plugin.Log?.LogError($"audio '{key}': not a RIFF/WAVE file");
                    return null;
                }

                int channels = 0;
                int sampleRate = 0;
                int bitsPerSample = 0;
                int audioFormat = 0;
                int dataOffset = -1;
                int dataSize = 0;

                int offset = 12;
                while (offset + 8 <= bytes.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(bytes, offset, 4);
                    int chunkSize = BitConverter.ToInt32(bytes, offset + 4);
                    int body = offset + 8;
                    if (chunkSize < 0 || body + chunkSize > bytes.Length)
                    {
                        break;
                    }

                    if (chunkId == "fmt " && chunkSize >= 16)
                    {
                        audioFormat = BitConverter.ToInt16(bytes, body);
                        channels = BitConverter.ToInt16(bytes, body + 2);
                        sampleRate = BitConverter.ToInt32(bytes, body + 4);
                        bitsPerSample = BitConverter.ToInt16(bytes, body + 14);
                    }
                    else if (chunkId == "data")
                    {
                        dataOffset = body;
                        dataSize = chunkSize;
                        break;
                    }

                    offset = body + chunkSize + (chunkSize & 1);
                }

                if (dataOffset < 0 || channels <= 0 || sampleRate <= 0)
                {
                    Plugin.Log?.LogError($"audio '{key}': missing fmt/data chunk");
                    return null;
                }

                int bytesPerSample = bitsPerSample / 8;
                if (bytesPerSample <= 0)
                {
                    Plugin.Log?.LogError($"audio '{key}': invalid bits per sample {bitsPerSample}");
                    return null;
                }

                int sampleCount = dataSize / bytesPerSample;
                int frameCount = sampleCount / channels;
                if (frameCount <= 0)
                {
                    Plugin.Log?.LogError($"audio '{key}': empty sample data");
                    return null;
                }

                float[] samples = new float[frameCount * channels];
                for (int i = 0; i < samples.Length; i++)
                {
                    int p = dataOffset + i * bytesPerSample;
                    if (audioFormat == 1 && bitsPerSample == 16)
                    {
                        samples[i] = BitConverter.ToInt16(bytes, p) / 32768f;
                    }
                    else if (audioFormat == 1 && bitsPerSample == 8)
                    {
                        samples[i] = (bytes[p] - 128) / 128f;
                    }
                    else if (audioFormat == 3 && bitsPerSample == 32)
                    {
                        samples[i] = BitConverter.ToSingle(bytes, p);
                    }
                    else
                    {
                        Plugin.Log?.LogError($"audio '{key}': unsupported WAV format {audioFormat}/{bitsPerSample}bit");
                        return null;
                    }
                }

                AudioClip clip = AudioClip.Create(key, frameCount, channels, sampleRate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"audio '{key}': failed to parse WAV: {e}");
                return null;
            }
        }
    }
}
