using UnityEngine;

namespace tmkoc.butterfly
{
    /// <summary>
    /// Every voice key below is a "voiceover_title" row in AudioXL/Sonu's Little Butterfly - Audio Script.xlsx;
    /// RuntimeAudioLoader looks clips up by that exact string.
    /// Voice lines are addressed by string key through RuntimeAudioLoader (downloaded per language);
    /// every Play* method returns the clip length so callers can pace the game, or -1 when missing.
    /// Local SFX use scene AudioSources. All calls are safe when RuntimeAudioLoader is absent
    /// (e.g. when the gameplay scene is opened directly in the editor).
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        [SerializeField] private ButterflyAudioMapper audioMapper;
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private SFXData[] sfxData;

        public enum SfxType { None, Merge, Move, Wrong, Deliver, StageComplete, Celebrate }

        /// <summary>Narrated moments of the end-of-level animations in the garden (the caption pill shows the same line).</summary>
        public enum GardenMoment { EggLaid, EggHatched, CaterpillarToBranch, ChrysalisForms, ChrysalisRests, ChrysalisMoving, ButterflyEmerges, ButterflyNectar }

        [System.Serializable]
        public class SFXData
        {
            public SfxType type;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }

        public void PlayBGM()
        {
            if (bgmSource == null || bgmSource.clip == null || bgmSource.isPlaying) return;
            bgmSource.Play();
        }
        public void StopBGM() { if (bgmSource != null) bgmSource.Stop(); }

        /// <summary>
        /// Plays one clip of this type. A type may have several sfxData entries (e.g. 3 "correct" sounds):
        /// one is picked at random, never the same one twice in a row, so repeated feedback doesn't sound mechanical.
        /// </summary>
        public void PlaySFX(SfxType type)
        {
            if (sfxSource == null || sfxData == null) return;
            sfxMatches.Clear();
            for (int i = 0; i < sfxData.Length; i++)
                if (sfxData[i] != null && sfxData[i].type == type && sfxData[i].clip != null) sfxMatches.Add(i);
            if (sfxMatches.Count == 0) return;
            lastSfx.TryGetValue(type, out int last);
            int pick = sfxMatches[Random.Range(0, sfxMatches.Count)];
            if (sfxMatches.Count > 1 && pick == last)
                pick = sfxMatches[(sfxMatches.IndexOf(pick) + 1 + Random.Range(0, sfxMatches.Count - 1)) % sfxMatches.Count];
            lastSfx[type] = pick;
            sfxSource.PlayOneShot(sfxData[pick].clip, sfxData[pick].volume);
        }
        private readonly System.Collections.Generic.List<int> sfxMatches = new System.Collections.Generic.List<int>();
        private readonly System.Collections.Generic.Dictionary<SfxType, int> lastSfx = new System.Collections.Generic.Dictionary<SfxType, int>();

        [Header("Voice throttling (repeated feedback)")]
        [Tooltip("Goal delivered: the praise line plays on the first goal, then only every Nth goal and never within the cooldown.")]
        [SerializeField, Min(1)] private int goalVoiceEvery = 3;
        [SerializeField] private float goalVoiceCooldown = 12f;
        [Tooltip("Wrong move: the 'find two that match' line plays on the first mistake, then only every Nth mistake and never within the cooldown.")]
        [SerializeField, Min(1)] private int wrongVoiceEvery = 3;
        [SerializeField] private float wrongVoiceCooldown = 10f;
        private int goalCount, wrongCount;
        private float lastGoalVoice = -100f, lastWrongVoice = -100f;

        /// <summary>Praise line, throttled: SFX carry every delivery, the voice only some of them.</summary>
        public float PlayGoalDeliveredThrottled()
        {
            bool due = goalCount++ % goalVoiceEvery == 0 && Time.time - lastGoalVoice >= goalVoiceCooldown;
            if (!due) return -1f;
            lastGoalVoice = Time.time;
            return PlayGoalDelivered();
        }

        /// <summary>Wrong-move hint line, throttled the same way.</summary>
        public float PlayWrongMoveThrottled()
        {
            bool due = wrongCount++ % wrongVoiceEvery == 0 && Time.time - lastWrongVoice >= wrongVoiceCooldown;
            if (!due) return -1f;
            lastWrongVoice = Time.time;
            return PlayWrongMove();
        }

        public float PlayStorySlide(int slideIndex) => PlayKey(audioMapper.storySlides, slideIndex);
        public float PlayStageStory(LifeStage stage, int slideIndex)
        {
            string[] keys = stage switch
            {
                LifeStage.Egg => audioMapper.stage1EndSlides,
                LifeStage.Caterpillar => audioMapper.stage2EndSlides,
                LifeStage.Chrysalis => audioMapper.stage3EndSlides,
                _ => audioMapper.stage4EndSlides,
            };
            return PlayKey(keys, slideIndex);
        }
        public float PlayLevelIntro(MergeTheme theme)
        {
            string[] keys = theme switch
            {
                MergeTheme.Water => audioMapper.waterIntros,
                MergeTheme.Leaf => audioMapper.leafIntros,
                MergeTheme.Twig => audioMapper.twigIntros,
                _ => audioMapper.flowerIntros,
            };
            return PlayRandom(keys);
        }
        public float PlayLevelOutro() => PlayRandom(audioMapper.levelOutros);
        public float PlayGoalDelivered() => PlayRandom(audioMapper.goalDelivered);
        public float PlayWrongMove() => PlayRandom(audioMapper.wrongMove);
        public float PlayIdle() => PlayRandom(audioMapper.idle);
        public float PlayGardenMoment(GardenMoment moment)
        {
            string key = moment switch
            {
                GardenMoment.EggLaid => audioMapper.eggLaid,
                GardenMoment.EggHatched => audioMapper.eggHatched,
                GardenMoment.CaterpillarToBranch => audioMapper.caterpillarToBranch,
                GardenMoment.ChrysalisForms => audioMapper.chrysalisForms,
                GardenMoment.ChrysalisRests => audioMapper.chrysalisRests,
                GardenMoment.ChrysalisMoving => audioMapper.chrysalisMoving,
                GardenMoment.ButterflyEmerges => audioMapper.butterflyEmerges,
                _ => audioMapper.butterflyNectar,
            };
            return PlayKey(new[] { key }, 0);
        }

        public void StopVoice() => RuntimeAudioLoader.Instance?.StopCommonAudioSource();

        private float PlayKey(string[] keys, int index)
        {
            if (keys == null || index < 0 || index >= keys.Length || string.IsNullOrEmpty(keys[index])) return -1f;
            if (RuntimeAudioLoader.Instance == null) return -1f;
            return RuntimeAudioLoader.Instance.PlayRuntimeAudio(keys[index]);
        }
        private float PlayRandom(string[] keys)
        {
            if (keys == null || keys.Length == 0) return -1f;
            return PlayKey(keys, Random.Range(0, keys.Length));
        }
    }

    [System.Serializable]
    public class ButterflyAudioMapper
    {
        [Header("Intro story (one key per slide)")]
        public string[] storySlides = { "story1", "story2" };
        [Header("Stage-end stories")]
        public string[] stage1EndSlides = { "stage1_end1", "stage1_end2" };
        public string[] stage2EndSlides = { "stage2_end1", "stage2_end2" };
        public string[] stage3EndSlides = { "stage3_end1", "stage3_end2" };
        public string[] stage4EndSlides = { "stage4_end1", "stage4_end2" };
        [Header("Level intros per merge theme (random pick)")]
        public string[] waterIntros = { "water_intro1" };
        public string[] leafIntros = { "leaf_intro1" };
        public string[] twigIntros = { "twig_intro1" };
        public string[] flowerIntros = { "flower_intro1" };
        [Header("Feedback")]
        public string[] levelOutros = { "outro1", "outro2" };
        public string[] goalDelivered = { "goal1", "goal2" };
        public string[] wrongMove = { "wrong1", "wrong2" };
        public string[] idle = { "idle1", "idle2" };
        [Header("End-of-level garden moments (narrate the caption pill)")]
        public string eggLaid = "egg_laid";
        public string eggHatched = "egg_hatch";
        public string caterpillarToBranch = "caterpillar_branch";
        public string chrysalisForms = "chrysalis_form";
        public string chrysalisRests = "chrysalis_rest";
        public string chrysalisMoving = "chrysalis_move";
        public string butterflyEmerges = "butterfly_emerge";
        public string butterflyNectar = "butterfly_nectar";
    }
}
