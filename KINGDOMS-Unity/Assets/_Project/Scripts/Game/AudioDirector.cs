using System;
using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    public enum Sound
    {
        Click,
        Notice,
        Coin,
        Place,
        Order,
        Page,
        Rout,
        Crash,
        Chop,
        Bow,
        Horn,
    }

    /// <summary>
    /// Music that follows peace and war, the forest around the kingdom, and the noise of work and battle
    /// near the place the player looks at.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField] private AudioClip[] calm = new AudioClip[0];
        [SerializeField] private AudioClip battle;
        [SerializeField] private AudioClip victory;
        [SerializeField] private AudioClip forest;
        [SerializeField] private AudioClip wind;
        [SerializeField] private AudioClip sea;
        [SerializeField] private AudioClip embers;
        [SerializeField] private AudioClip[] effects = new AudioClip[0];

        private readonly Dictionary<string, AudioClip> byName = new Dictionary<string, AudioClip>();
        private AudioSource music;
        private AudioSource ambience;
        private AudioSource[] voices;
        private int nextVoice;
        private int nextTune;
        private float dangerUntil;
        private float nextClash;
        private float nextShout;
        private float nextHammer;
        private float nextAnvil;
        private float fade = 1;
        private AudioClip wanted;
        private int newsSeen;
        private Vector3 focus;
        private float closeness = 0.5f;

        public static AudioDirector Instance { get; private set; }

        public float MusicVolume { get; private set; }

        public float EffectVolume { get; private set; }

        public string Playing => music != null && music.clip != null ? music.clip.name : string.Empty;

        public void Configure(AudioClip[] calmMusic, AudioClip battleMusic, AudioClip victoryMusic, AudioClip forestSound, AudioClip[] sounds)
        {
            calm = calmMusic;
            battle = battleMusic;
            victory = victoryMusic;
            forest = forestSound;
            effects = sounds;
        }

        /// <summary>What the land itself sounds like outside the forests of the south.</summary>
        public void ConfigureLands(AudioClip mountainWind, AudioClip shore, AudioClip underTheMountain)
        {
            wind = mountainWind;
            sea = shore;
            embers = underTheMountain;
        }

        public string Surroundings => ambience != null && ambience.clip != null ? ambience.clip.name : string.Empty;

        private AudioClip AmbienceOf(RegionId region)
        {
            AudioClip own = region == RegionId.Varkhen ? wind : region == RegionId.Thalmor ? sea : region == RegionId.Drakhmar ? embers : forest;
            return own != null ? own : forest;
        }

        public void SetVolumes(float musicVolume, float effectVolume)
        {
            MusicVolume = Mathf.Clamp01(musicVolume);
            EffectVolume = Mathf.Clamp01(effectVolume);
            PlayerPrefs.SetFloat("music", MusicVolume);
            PlayerPrefs.SetFloat("effects", EffectVolume);
        }

        public static void Play(Sound sound)
        {
            if (Instance == null) return;
            switch (sound)
            {
                case Sound.Click: Instance.Effect("Click", 0.35f); break;
                case Sound.Notice: Instance.Effect("Notice", 0.45f); break;
                case Sound.Coin: Instance.Effect("Coin" + UnityEngine.Random.Range(1, 4), 0.7f); break;
                case Sound.Place: Instance.Effect("Hammer", 0.9f); break;
                case Sound.Order: Instance.Effect("March" + UnityEngine.Random.Range(1, 3), 0.55f); break;
                case Sound.Page: Instance.Effect("Page", 0.4f); break;
                case Sound.Horn: Instance.Effect("Horn", 0.85f); break;
                default: Play(sound, Instance.focus); break;
            }
        }

        /// <summary>A sound at a place: quieter from afar, silent beyond the edge of the picture.</summary>
        public static void Play(Sound sound, Vector3 place)
        {
            if (Instance == null) return;
            float near = Nearness(place.x, place.z, Instance.focus) * Instance.closeness;
            switch (sound)
            {
                case Sound.Rout: Instance.Effect("Rout", near * 0.6f); break;
                case Sound.Crash: Instance.Effect("Crash", near); break;
                case Sound.Chop: Instance.Effect("Hammer", near * 0.7f); break;
                case Sound.Bow: Instance.Effect("Bow" + UnityEngine.Random.Range(1, 4), near * 0.7f); break;
            }
        }

        /// <summary>The noise of one blow of a company, at the moment it is struck.</summary>
        public static void Strike(UnitDefinition unit, Vector3 place)
        {
            if (Instance == null) return;
            float near = Nearness(place.x, place.z, Instance.focus) * Instance.closeness;
            if (near < 0.03f) return;
            if (unit.Blast > 0) Instance.Effect("Door", near * 0.8f);
            else if (unit.IsRanged) Instance.Effect("Bow" + UnityEngine.Random.Range(1, 4), near * 0.75f);
            else Instance.Effect("Swing" + UnityEngine.Random.Range(1, 4), near * 0.5f);
        }

        private void Awake()
        {
            Instance = this;
            foreach (AudioClip clip in effects) byName[clip.name] = clip;
            MusicVolume = PlayerPrefs.GetFloat("music", 0.55f);
            EffectVolume = PlayerPrefs.GetFloat("effects", 0.8f);
            music = Source(false);
            ambience = Source(true);
            ambience.clip = forest;
            ambience.Play();
            voices = new AudioSource[18];
            for (int i = 0; i < voices.Length; i += 1) voices[i] = Source(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource Source(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            return source;
        }

        private void Update()
        {
            GameSession session = GameSession.Instance;
            if (session == null || Camera.main == null) return;
            StrategyCamera view = Camera.main.GetComponent<StrategyCamera>();
            focus = view != null ? new Vector3((float)view.Rig.X, 0, (float)view.Rig.Z) : Vector3.zero;
            closeness = view != null ? Mathf.Clamp01(1.25f - (float)view.Rig.Distance / 150) : 0.5f;
            bool night = session.Kingdom.HourOfDay < 6 || session.Kingdom.HourOfDay > 20;
            AudioClip land = AmbienceOf((session.Terrain as ILandscape)?.Theme ?? session.Land);
            if (ambience.clip != land)
            {
                ambience.clip = land;
                ambience.Play();
            }
            ambience.volume = EffectVolume * Mathf.Lerp(0.18f, 0.5f, closeness) * (night ? 0.45f : 1);
            if (session.TimeScale > 0)
            {
                Battle(session);
                Labour(session);
            }
            Listen(session);
            Conduct();
        }

        private void Battle(GameSession session)
        {
            float loudest = 0;
            foreach (Company company in session.World.CompaniesIn(session.Land))
            {
                if (!company.Fighting) continue;
                if (company.OwnerId == GameSession.Player || session.World.State.Diplomacy.AtWar(company.OwnerId, GameSession.Player)) dangerUntil = Time.unscaledTime + 9;
                loudest = Mathf.Max(loudest, Nearness(company.Position.X, company.Position.Z, focus));
            }
            if (loudest < 0.05f || Time.unscaledTime < nextClash) return;
            nextClash = Time.unscaledTime + UnityEngine.Random.Range(0.07f, 0.24f);
            string[] choice = { "Clash1", "Clash2", "Clash3", "Clash4", "Clash5", "Clash6" };
            Effect(choice[UnityEngine.Random.Range(0, choice.Length)], loudest * closeness * 0.7f);
            if (Time.unscaledTime < nextShout) return;
            nextShout = Time.unscaledTime + UnityEngine.Random.Range(13f, 22f);
            Effect("Shout", loudest * closeness * 0.4f);
        }

        private void Labour(GameSession session)
        {
            if (!Population.PopulationSystem.IsWorkHour(session.Kingdom.HourOfDay)) return;
            float site = 0;
            float smithy = 0;
            foreach (Building building in session.Kingdom.Buildings)
            {
                float near = Nearness(building.X, building.Z, focus);
                if (building.Phase != BuildingPhase.Active || building.RepairOrdered) site = Mathf.Max(site, near);
                else if (building.Definition.Id == "blacksmith" && building.BatchProgress > 0) smithy = Mathf.Max(smithy, near);
            }
            if (site > 0.05f && Time.unscaledTime > nextHammer)
            {
                nextHammer = Time.unscaledTime + UnityEngine.Random.Range(0.35f, 0.9f);
                Effect("Hammer", site * closeness * 0.5f);
            }
            if (smithy > 0.05f && Time.unscaledTime > nextAnvil)
            {
                nextAnvil = Time.unscaledTime + UnityEngine.Random.Range(1.2f, 2.6f);
                Effect("Anvil", smithy * closeness * 0.3f);
            }
        }

        // Fresh news ring once; a victory gets its own fanfare.
        private void Listen(GameSession session)
        {
            List<WorldNews> news = session.World.State.News;
            if (news.Count == newsSeen) return;
            bool more = news.Count > newsSeen;
            newsSeen = news.Count;
            if (!more || news.Count == 0) return;
            WorldNews last = news[news.Count - 1];
            string own = session.Realm.Name;
            bool won = session.Match != null && session.Match.Over && session.Match.Winners.Contains(GameSession.Player);
            if ((won || last.Text.EndsWith($"submits to {own} and pays tribute.")) && victory != null)
            {
                music.Stop();
                music.clip = victory;
                wanted = victory;
                fade = 1;
                music.Play();
            }
            else if (last.Text.Contains(own) || last.RealmId == GameSession.Player)
            {
                Play(Sound.Notice);
            }
        }

        private void Conduct()
        {
            bool danger = Time.unscaledTime < dangerUntil;
            if (!(wanted == victory && music.isPlaying))
            {
                if (danger) wanted = battle;
                else if (wanted == battle || wanted == null || (!music.isPlaying && fade >= 1)) wanted = calm.Length == 0 ? null : calm[nextTune++ % calm.Length];
            }
            if (music.clip == wanted)
            {
                fade = Mathf.MoveTowards(fade, 1, Time.unscaledDeltaTime * 0.5f);
                if (wanted != null && !music.isPlaying) music.Play();
            }
            else
            {
                fade = Mathf.MoveTowards(fade, 0, Time.unscaledDeltaTime * 0.7f);
                if (fade <= 0 || !music.isPlaying)
                {
                    music.clip = wanted;
                    fade = 0;
                    if (wanted != null) music.Play();
                }
            }
            music.volume = MusicVolume * fade * 0.6f;
        }

        private static float Nearness(double x, double z, Vector3 focus)
        {
            float distance = new Vector2((float)x - focus.x, (float)z - focus.z).magnitude;
            return Mathf.Clamp01(1 - distance / 60);
        }

        private void Effect(string name, float volume)
        {
            if (!byName.TryGetValue(name, out AudioClip clip) || volume <= 0.01f) return;
            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            voice.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
            voice.volume = volume * EffectVolume;
            voice.clip = clip;
            voice.Play();
        }
    }
}
