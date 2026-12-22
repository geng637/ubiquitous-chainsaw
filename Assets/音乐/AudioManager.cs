using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 全局音频：背景音乐随场景切换（战斗场景播战斗曲，其余场景播背景曲），
/// 战斗音效由 BattleSession 在结算伤害时调用，按钮点击音由这里统一播放。
/// 各通道音量可在设置面板里单独调节，并通过 PlayerPrefs 保存。
/// </summary>
public class AudioManager : MonoBehaviour
{
    /// <summary>进入该场景时切换到战斗背景音乐。</summary>
    public const string BattleSceneName = "NormalStage";

    private const string BgmNormalPath = "Music/背景";
    private const string BgmBattlePath = "Music/战斗";
    private const string SfxHitPath = "Music/受击";
    private const string SfxAttackPath = "Music/攻击";
    private const string SfxEnemyAttackPath = "Music/怪物攻击";
    private const string SfxClickPath = "Music/点击";

    private const float DefaultBgmNormal = 0.55f;
    private const float DefaultBgmBattle = 0.55f;
    private const float DefaultAttack = 0.85f;
    private const float DefaultEnemyAttack = 0.85f;
    private const float DefaultHit = 0.85f;
    private const float DefaultClick = 0.85f;

    private const string PrefBgmNormal = "audio.bgm.normal";
    private const string PrefBgmBattle = "audio.bgm.battle";
    private const string PrefAttack = "audio.attack";
    private const string PrefEnemyAttack = "audio.enemyAttack";
    private const string PrefHit = "audio.hit";
    private const string PrefClick = "audio.click";

    /// <summary>音量设置一次性修复标记，避免旧版本留下的 0 音量让背景音乐一直没声音。</summary>
    private const string PrefBgmNormalFix = "audio.fix.bgmNormal";

    private const float BgmFadeOut = 0.35f;
    private const float BgmFadeIn = 0.45f;

    private static AudioManager _instance;
    private static readonly List<RaycastResult> RaycastBuffer = new List<RaycastResult>();

    private static float _volBgmNormal = DefaultBgmNormal;
    private static float _volBgmBattle = DefaultBgmBattle;
    private static float _volAttack = DefaultAttack;
    private static float _volEnemyAttack = DefaultEnemyAttack;
    private static float _volHit = DefaultHit;
    private static float _volClick = DefaultClick;
    private static bool _volumesLoaded;

    /// <summary>背景音乐（主菜单/选人/地图/商店/营地）音量，0~1。</summary>
    public static float BgmNormalVolume
    {
        get { EnsureVolumes(); return _volBgmNormal; }
        set { EnsureVolumes(); _volBgmNormal = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefBgmNormal, _volBgmNormal); if (_instance != null) _instance.ApplyBgmVolume(); }
    }

    /// <summary>战斗音乐音量，0~1。</summary>
    public static float BgmBattleVolume
    {
        get { EnsureVolumes(); return _volBgmBattle; }
        set { EnsureVolumes(); _volBgmBattle = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefBgmBattle, _volBgmBattle); if (_instance != null) _instance.ApplyBgmVolume(); }
    }

    /// <summary>角色攻击音效音量，0~1。</summary>
    public static float AttackVolume
    {
        get { EnsureVolumes(); return _volAttack; }
        set { EnsureVolumes(); _volAttack = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefAttack, _volAttack); if (_instance != null) _instance._attackSource.volume = _volAttack; }
    }

    /// <summary>怪物攻击音效音量，0~1。</summary>
    public static float EnemyAttackVolume
    {
        get { EnsureVolumes(); return _volEnemyAttack; }
        set { EnsureVolumes(); _volEnemyAttack = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefEnemyAttack, _volEnemyAttack); if (_instance != null) _instance._enemyAttackSource.volume = _volEnemyAttack; }
    }

    /// <summary>受击音效音量，0~1。</summary>
    public static float HitVolume
    {
        get { EnsureVolumes(); return _volHit; }
        set { EnsureVolumes(); _volHit = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefHit, _volHit); if (_instance != null) _instance._hitSource.volume = _volHit; }
    }

    /// <summary>按钮点击音效音量，0~1。</summary>
    public static float ClickVolume
    {
        get { EnsureVolumes(); return _volClick; }
        set { EnsureVolumes(); _volClick = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefClick, _volClick); if (_instance != null) _instance._clickSource.volume = _volClick; }
    }

    private AudioSource _bgmSource;
    private AudioSource _attackSource;
    private AudioSource _enemyAttackSource;
    private AudioSource _hitSource;
    private AudioSource _clickSource;

    private AudioClip _bgmNormal;
    private AudioClip _bgmBattle;
    private AudioClip _sfxHit;
    private AudioClip _sfxAttack;
    private AudioClip _sfxEnemyAttack;
    private AudioClip _sfxClick;

    private string _currentBgmKey;
    private bool _bgmIsBattle;
    private float _bgmLevel = 1f;
    private Coroutine _bgmFade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (_instance != null) return;

        var go = new GameObject("[AudioManager]");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureVolumes();

        _bgmSource = CreateSource(true, 0f);
        _attackSource = CreateSource(false, _volAttack);
        _enemyAttackSource = CreateSource(false, _volEnemyAttack);
        _hitSource = CreateSource(false, _volHit);
        _clickSource = CreateSource(false, _volClick);

        _bgmNormal = Resources.Load<AudioClip>(BgmNormalPath);
        _bgmBattle = Resources.Load<AudioClip>(BgmBattlePath);
        _sfxHit = Resources.Load<AudioClip>(SfxHitPath);
        _sfxAttack = Resources.Load<AudioClip>(SfxAttackPath);
        _sfxEnemyAttack = Resources.Load<AudioClip>(SfxEnemyAttackPath);
        _sfxClick = Resources.Load<AudioClip>(SfxClickPath);

        SceneManager.sceneLoaded += HandleSceneLoaded;
        ApplySceneBgm(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (_instance != this) return;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        _instance = null;
    }

    private AudioSource CreateSource(bool loop, float volume)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.volume = volume;
        return source;
    }

    private static void EnsureVolumes()
    {
        if (_volumesLoaded) return;
        _volumesLoaded = true;

        // 旧版本测试时可能把背景音乐音量写成 0，导致非战斗场景完全没有音乐，这里做一次性修复
        if (!PlayerPrefs.HasKey(PrefBgmNormalFix))
        {
            if (PlayerPrefs.HasKey(PrefBgmNormal) && PlayerPrefs.GetFloat(PrefBgmNormal) <= 0.001f)
            {
                PlayerPrefs.SetFloat(PrefBgmNormal, DefaultBgmNormal);
                PlayerPrefs.Save();
            }
            PlayerPrefs.SetInt(PrefBgmNormalFix, 1);
        }

        _volBgmNormal = PlayerPrefs.GetFloat(PrefBgmNormal, DefaultBgmNormal);
        _volBgmBattle = PlayerPrefs.GetFloat(PrefBgmBattle, DefaultBgmBattle);
        _volAttack = PlayerPrefs.GetFloat(PrefAttack, DefaultAttack);
        _volEnemyAttack = PlayerPrefs.GetFloat(PrefEnemyAttack, DefaultEnemyAttack);
        _volHit = PlayerPrefs.GetFloat(PrefHit, DefaultHit);
        _volClick = PlayerPrefs.GetFloat(PrefClick, DefaultClick);
    }

    private void Update()
    {
        // 鼠标按下时若命中可交互按钮就播放点击音，动态创建的按钮同样有效
        if (_sfxClick == null || _volClick <= 0.001f) return;
        if (!Input.GetMouseButtonDown(0)) return;
        if (!PointerOverButton()) return;

        _clickSource.PlayOneShot(_sfxClick);
    }

    private static PointerEventData _clickPointerData;
    private static EventSystem _clickPointerDataOwner;

    /// <summary>检测鼠标位置是否落在可交互的按钮上。</summary>
    private static bool PointerOverButton()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;

        // 复用事件数据对象，避免每次点击都分配一个新的 PointerEventData
        if (_clickPointerData == null || _clickPointerDataOwner != es)
        {
            _clickPointerData = new PointerEventData(es);
            _clickPointerDataOwner = es;
        }
        _clickPointerData.position = Input.mousePosition;

        RaycastBuffer.Clear();
        es.RaycastAll(_clickPointerData, RaycastBuffer);

        if (RaycastBuffer.Count == 0) return false;
        // 只有最上层的可点击对象才算按钮点击；遮罩后面的按钮不应在点击空白处时发声。
        Button button = RaycastBuffer[0].gameObject.GetComponentInParent<Button>();
        return button != null && button.IsInteractable();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplySceneBgm(scene.name);
    }

    /// <summary>按场景切换背景音乐：战斗场景用战斗曲，其它场景（主菜单/选人/地图/商店/营地）用背景曲。</summary>
    private void ApplySceneBgm(string sceneName)
    {
        bool inBattle = sceneName == BattleSceneName;
        string key = inBattle ? "battle" : "normal";
        AudioClip clip = inBattle ? _bgmBattle : _bgmNormal;

        if (clip == null) return;

        // 同类场景之间切换时保持当前播放，不打断、不重新淡入
        if (_currentBgmKey == key && (_bgmSource.isPlaying || _bgmFade != null)) return;

        _currentBgmKey = key;

        if (_bgmFade != null) StopCoroutine(_bgmFade);
        _bgmFade = StartCoroutine(FadeToBgm(clip, inBattle));
    }

    /// <summary>先淡出当前曲目，再换成目标曲目淡入，避免切场景时音乐硬切。</summary>
    private IEnumerator FadeToBgm(AudioClip clip, bool inBattle)
    {
        if (_bgmSource.isPlaying)
        {
            float startLevel = _bgmLevel;
            float elapsed = 0f;
            while (elapsed < BgmFadeOut)
            {
                elapsed += Time.unscaledDeltaTime;
                _bgmLevel = Mathf.Lerp(startLevel, 0f, elapsed / BgmFadeOut);
                ApplyBgmVolume();
                yield return null;
            }
        }

        _bgmLevel = 0f;
        // 旧曲淡出仍使用旧场景的通道音量，切换新曲时再启用新场景的音量通道。
        _bgmIsBattle = inBattle;
        _bgmSource.Stop();
        _bgmSource.clip = clip;
        // 播完自动从头重复，中间不留停顿，保证音乐连贯
        _bgmSource.loop = true;
        _bgmSource.Play();

        float fadeIn = 0f;
        while (fadeIn < BgmFadeIn)
        {
            fadeIn += Time.unscaledDeltaTime;
            _bgmLevel = Mathf.Lerp(0f, 1f, fadeIn / BgmFadeIn);
            ApplyBgmVolume();
            yield return null;
        }

        _bgmLevel = 1f;
        ApplyBgmVolume();
        _bgmFade = null;
    }

    private void ApplyBgmVolume()
    {
        if (_bgmSource == null) return;
        float channel = _bgmIsBattle ? _volBgmBattle : _volBgmNormal;
        _bgmSource.volume = channel * _bgmLevel;
    }

    /// <summary>角色对怪物发动攻击。</summary>
    public static void PlayPlayerAttack()
    {
        if (_instance != null) _instance._attackSource.PlayOneShot(_instance._sfxAttack);
    }

    /// <summary>怪物对角色发动攻击。</summary>
    public static void PlayEnemyAttack()
    {
        if (_instance != null) _instance._enemyAttackSource.PlayOneShot(_instance._sfxEnemyAttack);
    }

    /// <summary>角色或怪物被攻击命中并真正掉血时播放。</summary>
    public static void PlayHit()
    {
        if (_instance != null) _instance._hitSource.PlayOneShot(_instance._sfxHit);
    }

    /// <summary>按钮点击音。</summary>
    public static void PlayClick()
    {
        if (_instance != null) _instance._clickSource.PlayOneShot(_instance._sfxClick);
    }
}
