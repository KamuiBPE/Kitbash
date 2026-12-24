// Sfx.cs
// 作用：全局 2D 音效播放器。所有音效从 Resources/Audio 懒加载；多路一次性音效使用小型驻留声部池，
//       支持同时播放脚步、挥砍、命中、多个哥布林叫声等；Boss 入场吼叫用独立声部做 5 秒渐弱。
// 技巧：仅暴露语义化的静态播放入口，游戏逻辑不直接操作 AudioSource；缺失素材只警告一次、不抛异常。
// 素材出处与 CC0 许可记录见 Resources/Audio/AUDIO_LICENSE.md。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash
{
    /// <summary>全局音效管理器（挂在 Bootstrap 下的常驻子物体）。</summary>
    public class Sfx : MonoBehaviour
    {
        private const int VoiceCount = 24;
        private static Sfx _instance;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, int> _playCounts = new Dictionary<string, int>();
        private readonly HashSet<string> _warned = new HashSet<string>();
        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioSource _bossRoarSource;
        private float _bossRoarDuration;
        private float _bossRoarRemaining;
        private float _bossRoarBaseVolume;
        private float _bossRoarPeakVolume;
        public const float DefaultVolumeSetting = 0.75f;
        private const string VolumePrefKey = "kitbash.sfx_volume";
        /// <summary>设置页滑块值0..1，默认0.75；0.75时增益=1，即保持前几轮听到的原始大小。</summary>
        public static float VolumeSetting { get; private set; } = DefaultVolumeSetting;
        public static float MasterGain => Mathf.Clamp01(VolumeSetting) / DefaultVolumeSetting;
        public static float ScaledPlaybackVolume(float baseVolume) => Mathf.Clamp01(baseVolume * MasterGain);

        public static Sfx Instance => _instance;
        public bool BossRoarActive => _bossRoarRemaining > 0f;
        public float BossRoarRemaining => Mathf.Max(0f, _bossRoarRemaining);
        public float BossRoarVolume => _bossRoarSource != null && _bossRoarSource.isPlaying ? _bossRoarSource.volume : 0f;
        /// <summary>入场吼叫期内的峰值音量，测试用。</summary>
        public float BossRoarPeakVolume => _bossRoarPeakVolume;

        /// <summary>在 Bootstrap.Awake 最早调用，保证任何界面/战斗逻辑发出声音时实例已就绪。</summary>
        public static void Ensure(GameObject host)
        {
            if (_instance != null) return;
            var go = new GameObject("Audio");
            if (host != null) go.transform.SetParent(host.transform, false);
            go.AddComponent<Sfx>();
        }

        private void Awake()
        {
            _instance = this;
            VolumeSetting = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, DefaultVolumeSetting));
            if (Object.FindObjectOfType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            _voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++) _voices[i] = MakeSource("Voice" + i);
            _bossRoarSource = MakeSource("BossEntranceRoar");
        }

        private AudioSource MakeSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;   // 2D 游戏，全部非空间化
            source.volume = 1f;
            return source;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private AudioClip Clip(string key)
        {
            if (_clips.TryGetValue(key, out AudioClip clip)) return clip;
            clip = Resources.Load<AudioClip>("Audio/" + key);
            if (clip == null && _warned.Add(key)) Debug.LogWarning("[Sfx] 缺少音效 Resources/Audio/" + key);
            _clips[key] = clip;
            return clip;
        }

        private void Count(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _playCounts.TryGetValue(key, out int n);
            _playCounts[key] = n + 1;
        }

        private void PlayClip(string key, AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _voices == null || _voices.Length == 0) return;
            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.Stop();
            voice.clip = clip;
            voice.loop = false;
            voice.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            voice.volume = ScaledPlaybackVolume(volume);
            voice.Play();
            Count(key);
        }

        private void Play(string key, float volume = 1f, float pitch = 1f)
        {
            PlayClip(key, Clip(key), volume, pitch);
        }

        public static void SetVolume(float slider01)
        {
            VolumeSetting = Mathf.Clamp01(slider01);
            PlayerPrefs.SetFloat(VolumePrefKey, VolumeSetting);
            PlayerPrefs.Save();
        }

        /// <summary>已实际播放某逻辑音效的次数（验证音频接线用）。</summary>
        public int GetPlayCount(string key)
        {
            return _playCounts.TryGetValue(key, out int n) ? n : 0;
        }

        /// <summary>返回一份可读的播放统计，用于自检日志。</summary>
        public string CountsReport()
        {
            var keys = new List<string>(_playCounts.Keys);
            keys.Sort();
            var parts = new List<string>();
            for (int i = 0; i < keys.Count; i++) parts.Add(keys[i] + "=" + _playCounts[keys[i]]);
            return string.Join(", ", parts);
        }

        // ---------------- 语义化播放入口 ----------------

        public static void PlayUiClick()
        {
            // 第三轮：有机点击瞬态 + 短木击“咔哒”，响度比旧版更明显。
            if (_instance != null) _instance.Play("ui_click", 1f, 1f);
        }

        /// <summary>四把武器普通攻击/重击挥空共用：带木棒重量感的沉闷游戏破空声。</summary>
        public static void PlayWeaponSwing(bool heavy = false)
        {
            if (_instance != null) _instance.Play("weapon_swing", heavy ? 0.92f : 0.84f, heavy ? 0.84f : 0.94f);
        }

        /// <summary>任意武器命中时：厚重的血肉剑砍 + 挤压爆汁 + 低频受击，带游戏打击感。</summary>
        public static void PlayFleshHit()
        {
            if (_instance != null) _instance.Play("flesh_hit", 0.92f, Random.Range(0.90f, 1.0f));
        }

        /// <summary>四把武器的 Q 共用 buff 生效声；长枪 E 开启圣枪形态也共用它。</summary>
        public static void PlayBuff()
        {
            // 第三轮：柔和治愈法术叠音替代先前尖亮的合成音。
            if (_instance != null) _instance.Play("buff_q", 0.92f, 1f);
        }

        public static void PlayHolySwordLand()
        {
            if (_instance != null) _instance.Play("holy_sword_land", 0.95f, 1f);
        }

        public static void PlaySpearThrust()
        {
            if (_instance != null) _instance.Play("spear_thrust", 0.9f, Random.Range(1.14f, 1.32f));
        }

        public static void PlayAxeCrack()
        {
            if (_instance != null) _instance.Play("axe_e_crack", 1f, 1f);
        }

        /// <summary>太刀一闪与 E 的每一次斩击共用同一个拔刀斩素材。</summary>
        public static void PlayKatanaIai(bool asSkillHit = false)
        {
            // 第三轮：更长、更锐利的游戏化刀光破空；E 四刀以略高音高保持利落但不再截短成一小撮。
            if (_instance != null) _instance.Play("katana_iai", asSkillHit ? 0.90f : 0.98f, asSkillHit ? 1.08f : 1f);
        }

        public static void PlayGuardDull()
        {
            if (_instance != null) _instance.Play("guard_dull", 0.86f, 0.94f);
        }

        public static void PlayGuardPerfect()
        {
            if (_instance != null) _instance.Play("guard_perfect", 0.95f, 1.08f);
        }

        public static void PlayDodge()
        {
            if (_instance != null) _instance.Play("dodge_wind", 0.9f, Random.Range(0.98f, 1.08f));
        }

        /// <summary>脚步播放基量：第十四轮 1.0 → 0.5（小一半）；第十五轮再减小四分之一 → 0.5 × 0.75 = 0.375。</summary>
        public const float FootstepVolume = 0.375f;

        public static void PlayFootstep()
        {
            if (_instance == null) return;
            int variant = Random.Range(0, 5);
            // 第十三轮：单次真实鞋底落地（干净、干硬）；第十四轮 1.0 → 0.5；第十五轮再减小四分之一 → 0.375。
            // 素材峰值≤0.95，播放不会削波。
            _instance.PlayClip("footstep", _instance.Clip("footstep_" + variant), FootstepVolume, Random.Range(0.95f, 1.04f));
        }

        /// <summary>四种小怪各用不同素材：0 近战、1 持盾、2 投弹、3 弓箭。</summary>
        public static void PlayGoblinCall(int kind)
        {
            if (_instance == null) return;
            kind = Mathf.Clamp(kind, 0, 3);
            _instance.Play("goblin_" + kind, 0.48f, Random.Range(0.96f, 1.07f));
        }

        public static void PlayBossHitGrowl()
        {
            if (_instance != null) _instance.PlayClip("boss_growl_hit", _instance.Clip("boss_growl"), 0.62f, Random.Range(0.92f, 1.04f));
        }

        public static void PlayBossDeathGrowl()
        {
            if (_instance != null) _instance.PlayClip("boss_growl_death", _instance.Clip("boss_growl"), 0.9f, 0.82f);
        }

        /// <summary>
        /// Boss 入场吼叫：开始整段播放，峰值音量在 68% 时长前保持，之后用 SmoothStep 渐弱到 0；
        /// 到 duration 时强硬归零的只是已经平滑到 0 的音量，并停声部。Boss 落地时由 BossBrain 调用 Finish 收尾。
        /// </summary>
        public static void PlayBossEntranceRoar(float duration)
        {
            if (_instance == null) return;
            var inst = _instance;
            var clip = inst.Clip("boss_roar");
            if (clip == null || inst._bossRoarSource == null) return;
            inst._bossRoarDuration = Mathf.Max(0.1f, duration);
            inst._bossRoarRemaining = inst._bossRoarDuration;
            inst._bossRoarBaseVolume = 0.95f;
            inst._bossRoarPeakVolume = 0f;
            inst._bossRoarSource.Stop();
            inst._bossRoarSource.clip = clip;
            inst._bossRoarSource.loop = false;
            inst._bossRoarSource.pitch = 0.82f;   // 比原始素材更低沉
            inst._bossRoarSource.volume = 0f;
            inst._bossRoarSource.Play();
            inst.Count("boss_roar");
        }

        public static void FinishBossEntranceRoar()
        {
            if (_instance == null) return;
            var inst = _instance;
            inst._bossRoarRemaining = 0f;
            if (inst._bossRoarSource != null)
            {
                inst._bossRoarSource.Stop();
                inst._bossRoarSource.volume = 0f;
            }
        }

        private void Update()
        {
            if (_bossRoarSource == null || _bossRoarRemaining <= 0f) return;
            _bossRoarRemaining -= Time.unscaledDeltaTime;
            float elapsed = _bossRoarDuration - Mathf.Max(0f, _bossRoarRemaining);
            float progress = Mathf.Clamp01(elapsed / _bossRoarDuration);
            const float sustain = 0.68f;
            float envelope = progress <= sustain ? 1f : Mathf.SmoothStep(1f, 0f, (progress - sustain) / (1f - sustain));
            float attack = Mathf.Clamp01(elapsed / 0.06f);   // 极短起音防爆音
            float volume = Mathf.Clamp01(_bossRoarBaseVolume * envelope * attack * MasterGain);
            _bossRoarSource.volume = volume;
            if (volume > _bossRoarPeakVolume) _bossRoarPeakVolume = volume;
            if (_bossRoarRemaining <= 0f) FinishBossEntranceRoar();
        }
    }
}
