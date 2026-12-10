using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 全场景 UI 分辨率自适应。
/// 每个场景加载后统一所有 Screen Space 画布的 CanvasScaler：
/// 设计分辨率统一为 1920x1080，并按当前屏幕宽高比切换匹配方式——
/// 窄屏按宽度缩放、宽屏按高度缩放，保证设计区域永远完整可见、不会被裁切。
/// </summary>
public class ScreenAdaptation : MonoBehaviour
{
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    /// <summary>运行中新建面板的检查间隔（秒）。</summary>
    private const float RecheckInterval = 1f;

    private static ScreenAdaptation _instance;

    private int _lastWidth;
    private int _lastHeight;
    private float _recheckTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        GameObject host = new GameObject("[ScreenAdaptation]");
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<ScreenAdaptation>();
        _instance.ApplyToAllCanvases();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToAllCanvases();
    }

    private void Update()
    {
        // 窗口大小/分辨率变化时立即重算
        if (Screen.width != _lastWidth || Screen.height != _lastHeight)
        {
            ApplyToAllCanvases();
            return;
        }

        // 运行中新建的画布或面板也要纳入自适应
        _recheckTimer += Time.unscaledDeltaTime;
        if (_recheckTimer < RecheckInterval) return;
        _recheckTimer = 0f;

        if (HasCanvasNeedAdjust()) ApplyToAllCanvases();
    }

    /// <summary>
    /// 计算 CanvasScaler 的匹配值：宽屏匹配高度（1），窄屏匹配宽度（0）。
    /// 与设计分辨率同比例时两种方式结果相同，画面不会跳变。
    /// </summary>
    public static float CalculateMatch(int width, int height)
    {
        if (width <= 0 || height <= 0) return 0.5f;

        // 比较宽高各自的缩放比例，避免直接比较宽高比带来的浮点误差
        float widthScale = width / ReferenceWidth;
        float heightScale = height / ReferenceHeight;
        return heightScale <= widthScale ? 1f : 0f;
    }

    private void ApplyToAllCanvases()
    {
        _lastWidth = Screen.width;
        _lastHeight = Screen.height;
        float match = CalculateMatch(Screen.width, Screen.height);

        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) continue;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                // 只有根画布才需要自己的 CanvasScaler，嵌套画布跟随根画布缩放
                if (!canvas.isRootCanvas) continue;
                scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = match;
        }
    }

    /// <summary>检查是否有画布缺少 CanvasScaler 或匹配值不是当前分辨率应有的值。</summary>
    private bool HasCanvasNeedAdjust()
    {
        float match = CalculateMatch(Screen.width, Screen.height);

        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) continue;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                if (canvas.isRootCanvas) return true;
                continue;
            }

            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return true;
            if (scaler.screenMatchMode != CanvasScaler.ScreenMatchMode.MatchWidthOrHeight) return true;
            if (!Mathf.Approximately(scaler.matchWidthOrHeight, match)) return true;

            Vector2 reference = scaler.referenceResolution;
            if (!Mathf.Approximately(reference.x, ReferenceWidth) || !Mathf.Approximately(reference.y, ReferenceHeight)) return true;
        }
        return false;
    }
}
