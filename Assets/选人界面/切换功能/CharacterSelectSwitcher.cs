using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 选人界面切换控制器。
/// 点击「女生 / 男生 / 未知」卡片时：对应背景与信息面板显示，卡片放大一点点；
/// 其余卡片恢复原始大小、背景和信息面板隐藏。
/// 使用方式：挂在 Canvas 上，在 Inspector 的「Categories」里按顺序配置
/// 背景、信息面板、卡片 RectTransform 和对应 Button。
/// </summary>
public class CharacterSelectSwitcher : MonoBehaviour
{
    [System.Serializable]
    public class Category
    {
        [Tooltip("分类名称，仅用于 Inspector 辨识")]
        public string categoryName;

        [Tooltip("该分类对应的背景 GameObject")]
        public GameObject background;

        [Tooltip("该分类对应的信息面板 GameObject")]
        public GameObject infoPanel;

        [Tooltip("选人框中对应的卡片（用于放大/还原）")]
        public RectTransform card;

        [Tooltip("卡片上的按钮（用于绑定点击）")]
        public Button selectButton;
    }

    [Header("分类配置（顺序：女生、男生、未知）")]
    public Category[] categories;

    [Header("默认选中")]
    [Tooltip("进入界面时默认选中的分类下标，0 = 第一个")]
    public int defaultIndex = 0;

    [Header("放大效果")]
    [Tooltip("被选中卡片的缩放倍数，1.06 表示放大 6%")]
    public float selectedScale = 1.06f;

    [Tooltip("缩放过渡时长（秒），0 表示瞬间切换")]
    public float scaleDuration = 0.12f;

    /// <summary>当前选中的分类下标（0=女生，1=男生，2=未知）。</summary>
    public int CurrentIndex { get; private set; }

    private Coroutine _scaleRoutine;

    void Start()
    {
        if (categories == null || categories.Length == 0) return;

        for (int i = 0; i < categories.Length; i++)
        {
            if (categories[i] == null || categories[i].selectButton == null) continue;
            int index = i;
            categories[i].selectButton.onClick.AddListener(() => Select(index));
        }

        Select(Mathf.Clamp(defaultIndex, 0, categories.Length - 1));
    }

    /// <summary>选中指定分类（供按钮点击或外部调用）。</summary>
    public void Select(int index)
    {
        if (categories == null || index < 0 || index >= categories.Length) return;

        CurrentIndex = index;

        for (int i = 0; i < categories.Length; i++)
        {
            var c = categories[i];
            if (c == null) continue;

            bool selected = i == index;
            if (c.background != null) c.background.SetActive(selected);
            if (c.infoPanel != null) c.infoPanel.SetActive(selected);
        }

        if (_scaleRoutine != null)
        {
            StopCoroutine(_scaleRoutine);
            _scaleRoutine = null;
        }

        if (scaleDuration <= 0f)
        {
            ApplyScale(index);
        }
        else
        {
            _scaleRoutine = StartCoroutine(AnimateScale(index));
        }
    }

    private void ApplyScale(int index)
    {
        for (int i = 0; i < categories.Length; i++)
        {
            if (categories[i] == null || categories[i].card == null) continue;
            categories[i].card.localScale = i == index ? Vector3.one * selectedScale : Vector3.one;
        }
    }

    private IEnumerator AnimateScale(int index)
    {
        float[] from = new float[categories.Length];
        float[] to = new float[categories.Length];

        for (int i = 0; i < categories.Length; i++)
        {
            if (categories[i] == null || categories[i].card == null) continue;
            from[i] = categories[i].card.localScale.x;
            to[i] = i == index ? selectedScale : 1f;
        }

        float elapsed = 0f;
        while (elapsed < scaleDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / scaleDuration);
            t = t * t * (3f - 2f * t); // SmoothStep

            for (int i = 0; i < categories.Length; i++)
            {
                if (categories[i] == null || categories[i].card == null) continue;
                float s = Mathf.Lerp(from[i], to[i], t);
                categories[i].card.localScale = new Vector3(s, s, 1f);
            }

            yield return null;
        }

        ApplyScale(index);
        _scaleRoutine = null;
    }
}
