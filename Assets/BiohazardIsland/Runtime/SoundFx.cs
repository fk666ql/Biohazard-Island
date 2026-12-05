using System.Collections.Generic;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>本地合成音效缓存与播放入口；同帧同类声音合并，避免齐射造成音量叠加。</summary>
    public static class SoundFx
    {
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        private static string lastId = string.Empty;
        private static float lastPlayTime = -1f;

        public static void Play(string id, float volume = 0.16f)
        {
            if (!Application.isPlaying || Camera.main == null)
            {
                return;
            }
            // 霰弹与首领环形弹幕会在同一帧生成多枚弹丸，同类射击音合并为一次播放。
            if (id == lastId && Time.time - lastPlayTime < 0.035f)
            {
                return;
            }
            lastId = id;
            lastPlayTime = Time.time;

            AudioClip clip;
            if (!Clips.TryGetValue(id, out clip) || clip == null)
            {
                clip = Generate(id);
                Clips[id] = clip;
            }

            var host = new GameObject("SFX_" + id);
            host.transform.position = Camera.main.transform.position;
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = 0f;
            source.Play();
            Object.Destroy(host, clip.length + 0.05f);
        }

        private static AudioClip Generate(string id)
        {
            const int sampleRate = 22050;
            float duration = id == "level" ? 0.36f : id == "hurt" ? 0.18f : id == "pickup" ? 0.13f :
                id == "shot_rail" ? 0.16f : id == "shot_heavy" ? 0.1f : 0.075f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            var samples = new float[count];
            var random = new System.Random(id.GetHashCode());
            float noise = 0f;
            bool isGunshot = id == "shot" || id == "shot_heavy" || id == "shot_rail";
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float envelope = Mathf.Pow(1f - i / (float)count, id == "level" ? 1.2f : 2.2f);
                float frequency = id == "pickup" ? 600f + 1300f * t : id == "level" ? 420f + 900f * t : id == "hurt" ? 150f - 300f * t :
                    id == "shot_rail" ? 320f + 1900f * t : id == "shot_heavy" ? 430f - 2600f * t : 900f - 7000f * t;
                noise = Mathf.Lerp(noise, (float)random.NextDouble() * 2f - 1f, 0.55f);
                float tone = Mathf.Sin(2f * Mathf.PI * frequency * t);
                float mix = isGunshot ? tone * 0.45f + noise * 0.55f : tone * 0.75f + noise * 0.25f;
                samples[i] = mix * envelope * 0.65f;
            }
            var clip = AudioClip.Create(id, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
