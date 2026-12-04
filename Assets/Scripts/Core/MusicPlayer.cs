using System.Collections.Generic;
using UnityEngine;

namespace MonsterMindClone
{
    /// <summary>
    /// Background music. Home (and the map) plays the ambience tracks, attacks play the attack tracks.
    /// Tracks within a playlist alternate; switching playlists crossfades.
    /// Files live in Assets/Resources/MonsterMindAudio. Volume/mute is saved in PlayerPrefs.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        static readonly string[] HomeTracks = { "MUSIC_AMBIENCE", "MUSIC_AMBIENCE_2" };
        static readonly string[] AttackTracks = { "MUSIC_ATTACK", "MUSIC_ATTACK_2" };
        const float Fade = 1.5f;

        AudioSource a, b;          // two sources so we can crossfade
        AudioSource current;
        string[] playlist;
        int trackIndex;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public float Volume
        {
            get { return PlayerPrefs.GetFloat("mm_music_volume", 0.6f); }
            set { PlayerPrefs.SetFloat("mm_music_volume", Mathf.Clamp01(value)); }
        }

        public bool Muted
        {
            get { return PlayerPrefs.GetInt("mm_music_muted", 0) == 1; }
            set { PlayerPrefs.SetInt("mm_music_muted", value ? 1 : 0); }
        }

        float Target { get { return Muted ? 0f : Volume * startGain; } }

        // Gentle start: the music swells in over a few seconds when the game opens instead of blasting in.
        // Browsers keep a page silent until you first click or press a key, so in a web build the swell waits
        // for that first input (and the song restarts from the top) - otherwise it would jump in mid-song.
        const float StartSwell = 4f;
        float startGain;
        bool swelling;

        void Awake()
        {
            a = MakeSource();
            b = MakeSource();
        }

        AudioSource MakeSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        AudioClip Clip(string name)
        {
            AudioClip c;
            if (!clips.TryGetValue(name, out c))
            {
                c = Resources.Load<AudioClip>("MonsterMindAudio/" + name);
                clips[name] = c;
            }
            return c;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;

            if (!swelling)
            {
                bool web = Application.platform == RuntimePlatform.WebGLPlayer;
                if (!web || InputShim.AnyDown)
                {
                    swelling = true;
                    if (web && current != null && current.clip != null) { current.time = 0f; if (!current.isPlaying) current.Play(); }
                }
            }
            if (swelling) startGain = Mathf.MoveTowards(startGain, 1f, Time.unscaledDeltaTime / StartSwell);

            var want = UnderAttack(gm) ? AttackTracks : HomeTracks;
            if (want != playlist)
            {
                playlist = want;
                trackIndex = Random.Range(0, playlist.Length);
                PlayNext();
            }
            else if (current != null && current.clip != null && !current.isPlaying)
            {
                PlayNext(); // track ended: next one in the playlist
            }

            // crossfade: current source towards the target volume, the other towards silence
            float step = Time.unscaledDeltaTime / Fade;
            foreach (var s in new[] { a, b })
            {
                float goal = s == current ? Target : 0f;
                s.volume = Mathf.MoveTowards(s.volume, goal, step * Mathf.Max(Mathf.Max(Target, s.volume), 0.05f));   // fade speed follows the louder end, so turning it down is quick too
                if (s != current && s.volume <= 0.001f && s.isPlaying) s.Stop();
            }
        }

        /// <summary>
        /// Attack music while you attack someone, during the intro cut-scene (your town is being smashed),
        /// and whenever enemy monsters are loose in your town (raids, the tutorial's incoming ape).
        /// </summary>
        static bool UnderAttack(GameManager gm)
        {
            // in someone's town: just looking around keeps the normal music; it kicks in once you release a monster
            if (gm.mode == GameMode.Attack) return gm.attack == null || gm.attack.def == null || gm.attack.def.snapshot == null || gm.attack.started;
            if (Tutorial.Active && Tutorial.I.inIntro) return true;
            if (gm.raidActive) return true;
            if (gm.mode == GameMode.Home)
                foreach (var m in gm.monsters) if (m != null && !m.Dead && !m.playerOwned) return true;
            return false;
        }

        void PlayNext()
        {
            var clip = Clip(playlist[trackIndex % playlist.Length]);
            trackIndex++;
            if (clip == null) return;
            var next = current == a ? b : a;
            next.clip = clip;
            next.volume = 0f;
            next.Play();
            current = next;
        }
    }
}
