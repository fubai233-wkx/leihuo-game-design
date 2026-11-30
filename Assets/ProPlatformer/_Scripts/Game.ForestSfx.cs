using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private AudioSource forestSfx, climbLoop;
        private const string MasterVolumeKey = "Audio.Master";
        private const string EffectsVolumeKey = "Audio.Effects";
        private const string MusicVolumeKey = "Audio.Music";
        private float masterVolume, effectsVolume, musicVolume;
        private bool audioSettingsDirty;
        private AudioClip bossAttackClip, guardianWhipClip, guardianVinesClip;
        private AudioClip enemyAttackClip, dashClip, hurtClip, landClip, mushroomJumpClip;
        private AudioClip enemyDeathClip, uiConfirmClip;
        private AudioClip archerDrawClip, archerReleaseClip;

        private void LoadForestSfx()
        {
            const string folder = "ForestDemo/Sfx/";
            forestSfx = gameObject.AddComponent<AudioSource>();
            forestSfx.playOnAwake = false;

            bossAttackClip = Resources.Load<AudioClip>(folder + "sfx_boss_hit_01");
            guardianWhipClip = Resources.Load<AudioClip>(folder + "sfx_guardian_whip_01");
            guardianVinesClip = Resources.Load<AudioClip>(folder + "sfx_guardian_vines_01");
            enemyAttackClip = Resources.Load<AudioClip>(folder + "sfx_enemy_hit_01");
            dashClip = Resources.Load<AudioClip>(folder + "sfx_player_dash_01");
            hurtClip = Resources.Load<AudioClip>(folder + "sfx_player_hurt_01");
            mushroomJumpClip = Resources.Load<AudioClip>(folder + "sfx_player_mashroom_jump_01");
            landClip = Resources.Load<AudioClip>(folder + "sfx_player_barefoot_land_01");
            archerDrawClip = Resources.Load<AudioClip>(folder + "sfx_archer_draw_01");
            archerReleaseClip = Resources.Load<AudioClip>(folder + "sfx_archer_release_01");

            enemyDeathClip = Resources.Load<AudioClip>(folder + "000_sfx_enemy_death_01");
            uiConfirmClip = Resources.Load<AudioClip>(folder + "000_sfx_ui_confirm_01");

            climbLoop = gameObject.AddComponent<AudioSource>();
            climbLoop.playOnAwake = false;
            climbLoop.loop = true;
            LoadAudioSettings();
            climbLoop.clip = Resources.Load<AudioClip>(folder + "sfx_player_climb_loop");
        }

        private void LoadAudioSettings()
        {
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsVolumeKey, .86f));
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, .65f));
            ApplyAudioSettings();
        }

        private void ApplyAudioSettings()
        {
            AudioListener.volume = masterVolume;
            ForestMusic.SetVolume(musicVolume);
            forestSfx.volume = effectsVolume;
            climbLoop.volume = .25f * effectsVolume;
            if (weaponAudioSource != null) weaponAudioSource.volume = effectsVolume;
        }

        private void SaveAudioSettings()
        {
            if (!audioSettingsDirty) return;
            PlayerPrefs.Save();
            audioSettingsDirty = false;
        }

        private void PlayForestSfx(AudioClip clip, float volume)
        {
            if (forestSfx != null && clip != null && volume > 0f)
                forestSfx.PlayOneShot(clip, volume * .52f);
        }

        public void PlayArcherDrawSfx(Vector2 origin) => PlayNearbyEnemySfx(archerDrawClip, origin);
        public void PlayArcherReleaseSfx(Vector2 origin) => PlayNearbyEnemySfx(archerReleaseClip, origin);
        public void PlayEnemyAttackSfx(Vector2 origin) => PlayNearbyEnemySfx(enemyAttackClip, origin);
        public void PlayEnemyDeathSfx(Vector2 origin) => PlayNearbyEnemySfx(enemyDeathClip, origin);

        private void PlayNearbyEnemySfx(AudioClip clip, Vector2 origin)
        {
            if (player == null) return;
            float distance = Vector2.Distance(player.Position, origin);
            PlayForestSfx(clip, .76f * (1f - Mathf.InverseLerp(4f, 15f, distance)));
        }

        private void PlayUiConfirmSfx()
        {
            if (uiConfirmClip == null) return;

            // Keep the confirmation audible when its button unloads the current scene.
            var sound = new GameObject("UI confirmation sound");
            DontDestroyOnLoad(sound);
            var source = sound.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = uiConfirmClip;
            source.volume = .33f * effectsVolume;
            source.Play();
            sound.AddComponent<UiSoundLifetime>();
        }

        public void PlayPlayerDashSfx() => PlayForestSfx(dashClip, .72f);
        public void PlayPlayerLandSfx() => PlayForestSfx(landClip, .65f);

        private void SetClimbSound(bool moving)
        {
            if (climbLoop == null || climbLoop.clip == null) return;
            if (moving && !climbLoop.isPlaying) climbLoop.Play();
            else if (!moving && climbLoop.isPlaying) climbLoop.Stop();
        }

        private void SetForestAudioPaused(bool paused)
        {
            SetAudioSourcePaused(forestSfx, paused);
            SetAudioSourcePaused(climbLoop, paused);
            SetAudioSourcePaused(weaponAudioSource, paused);
        }

        private static void SetAudioSourcePaused(AudioSource source, bool paused)
        {
            if (source == null) return;
            if (paused) source.Pause();
            else source.UnPause();
        }
    }
}
