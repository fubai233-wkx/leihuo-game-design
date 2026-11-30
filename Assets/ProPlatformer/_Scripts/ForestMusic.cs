using UnityEngine;

namespace Myd.Platform
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ForestMusic : MonoBehaviour
    {
        private const string ResourcePath = "ForestDemo/Music/bgm_forest_01_extended";
        private const float MixGain = .65f;
        private static ForestMusic current;
        private AudioSource Source => GetComponent<AudioSource>();

        private void OnEnable() => current = this;

        public static void Play(float volume)
        {
            if (!current)
            {
                AudioClip clip = Resources.Load<AudioClip>(ResourcePath);
                if (!clip) return;

                var player = new GameObject("Forest BGM");
                var music = player.AddComponent<ForestMusic>();
                DontDestroyOnLoad(player);
                AudioSource source = music.Source;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.loop = true;
                source.priority = 32;
                source.clip = clip;
            }

            SetVolume(volume);
            var musicSource = current.Source;
            if (!musicSource.isPlaying) musicSource.Play();
        }

        public static void SetVolume(float volume)
        {
            if (current) current.Source.volume = volume * MixGain;
        }

        public static void Stop()
        {
            if (current) current.Source.Stop();
        }
    }
}
