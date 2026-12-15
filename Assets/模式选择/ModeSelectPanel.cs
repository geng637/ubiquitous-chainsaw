using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>本局玩法模式：只有排位模式才写排行榜。</summary>
public static class GameModeState
{
    public static bool IsRanked;
}

/// <summary>主菜单「模式」按钮打开的模式选择界面，背景沿用标题图并压暗。</summary>
public class ModeSelectPanel : MonoBehaviour
{
    private const string FontResource = "SourceHanSansSC-Regular (1) SDF";

    /// <summary>显示模式选择界面；已存在时忽略。</summary>
    public static void Show()
    {
        if (FindObjectOfType<ModeSelectPanel>() != null) return;
        var go = new GameObject("[ModeSelect]");
        go.AddComponent<ModeSelectPanel>();
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        CreateBackground();
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(FontResource);

        CreateText(transform, "标题", "选择模式", font, 54, new Color(0.96f, 0.8f, 0.45f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -110f), new Vector2(800f, 80f));
        CreateText(transform, "副标题", "M O D E   S E L E C T", font, 18, new Color(0.7f, 0.72f, 0.75f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -180f), new Vector2(800f, 30f));

        CreateCard(font, "排位模式", "记录最高分\n进入排行榜", new Vector2(-230f, -20f), true);
        CreateCard(font, "娱乐模式", "轻松体验\n不计入排行榜", new Vector2(230f, -20f), false);

        Button back = CreatePlainButton("返回", font, new Vector2(0f, -380f), new Vector2(220f, 58f));
        back.onClick.AddListener(() => Destroy(gameObject));
    }

    private void CreateBackground()
    {
        var bgGo = new GameObject("背景", typeof(RectTransform));
        bgGo.transform.SetParent(transform, false);
        var bgRect = (RectTransform)bgGo.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var bg = bgGo.AddComponent<Image>();
        Texture2D tex = Resources.Load<Texture2D>("TitleBackground");
        if (tex != null)
        {
            bg.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        bg.raycastTarget = true;

        var veilGo = new GameObject("暗色遮罩", typeof(RectTransform));
        veilGo.transform.SetParent(transform, false);
        var veilRect = (RectTransform)veilGo.transform;
        veilRect.anchorMin = Vector2.zero;
        veilRect.anchorMax = Vector2.one;
        veilRect.offsetMin = Vector2.zero;
        veilRect.offsetMax = Vector2.zero;

        var veil = veilGo.AddComponent<Image>();
        veil.color = new Color(0.02f, 0.03f, 0.05f, 0.72f);
        veil.raycastTarget = true;
    }

    private void CreateCard(TMP_FontAsset font, string title, string desc, Vector2 pos, bool ranked)
    {
        var go = new GameObject("模式_" + title, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(400f, 250f);

        var img = go.GetComponent<Image>();
        img.color = ranked ? new Color(0.16f, 0.12f, 0.1f, 0.96f) : new Color(0.1f, 0.11f, 0.13f, 0.96f);
        img.raycastTarget = true;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = ranked ? new Color(0.83f, 0.64f, 0.28f, 1f) : new Color(0.35f, 0.38f, 0.42f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        var button = go.GetComponent<Button>();
        button.targetGraphic = img;
        button.onClick.AddListener(() => Select(ranked));

        CreateText(go.transform, "标题", title, font, 34,
            ranked ? new Color(0.96f, 0.8f, 0.45f) : new Color(0.85f, 0.87f, 0.9f),
            new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(360f, 50f));
        CreateText(go.transform, "说明", desc, font, 18, new Color(0.75f, 0.75f, 0.75f),
            new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(360f, 80f));
    }

    private Button CreatePlainButton(string label, TMP_FontAsset font, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("按钮_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.color = new Color(0.16f, 0.12f, 0.1f, 0.95f);
        img.raycastTarget = true;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.83f, 0.64f, 0.28f, 1f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        var button = go.GetComponent<Button>();
        button.targetGraphic = img;

        CreateText(go.transform, "文本", label, font, 24, new Color(0.93f, 0.84f, 0.66f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        return button;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string content, TMP_FontAsset font,
        float size, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;

        var text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private void Select(bool ranked)
    {
        GameModeState.IsRanked = ranked;
        SceneManager.LoadScene("CharacterSelect");
    }
}
