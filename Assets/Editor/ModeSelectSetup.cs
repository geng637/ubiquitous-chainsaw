using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 一键把「开始界面 / 模式选择」重构为用户要求的流程：
/// 开始→模式；模式界面含娱乐/排位入口；背景贴合游戏；排行榜默认小入口、点击后展开大面板。
/// 菜单：Tools &gt; 轮回牌局 &gt; 重构模式选择界面
/// </summary>
public static class ModeSelectSetup
{
    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/SourceHanSansSC-Regular (1) SDF.asset";
    private const string BgPath = "Assets/Resources/TitleBackground.png";

    private static readonly Color Gold = new Color32(244, 199, 108, 255);
    private static readonly Color GoldDim = new Color32(198, 157, 84, 255);
    private static readonly Color Grey = new Color32(143, 166, 181, 255);
    private static readonly Color PanelBg = new Color32(12, 25, 36, 225);
    private static readonly Color TabBg = new Color32(38, 52, 63, 255);
    private static readonly Color BtnNormal = new Color32(20, 40, 56, 235);
    private static readonly Color BtnHover = new Color32(32, 60, 78, 245);

    [MenuItem("Tools/轮回牌局/重构模式选择界面")]
    public static void Run()
    {
        Canvas startCanvas = null, modeCanvas = null;
        foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>(true))
        {
            if (c.name == "开始界面") startCanvas = c;
            else if (c.name == "模式选择") modeCanvas = c;
        }
        if (startCanvas == null || modeCanvas == null)
        {
            Debug.LogError("[ModeSelect] 找不到「开始界面」或「模式选择」Canvas。" + startCanvas + " / " + modeCanvas);
            return;
        }

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;
        Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgPath);

        // ---------- 控制器 ----------
        GameObject ctrlGo = GameObject.Find("界面控制器");
        if (ctrlGo == null) ctrlGo = new GameObject("界面控制器");
        ModeSelectController ctrl = ctrlGo.GetComponent<ModeSelectController>();
        if (ctrl == null) ctrl = ctrlGo.AddComponent<ModeSelectController>();
        AudioSource src = ctrlGo.GetComponent<AudioSource>();
        if (src == null) src = ctrlGo.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = false;
        ctrl.audioSource = src;
        ctrl.clickClip = Resources.Load<AudioClip>("Music/点击");
        ctrl.startScreen = startCanvas.gameObject;
        ctrl.modeSelectScreen = modeCanvas.gameObject;

        // ---------- 开始 → 模式 ----------
        Transform menu = startCanvas.transform.Find("文字菜单");
        if (menu != null)
        {
            Transform t = menu.Find("开始");
            if (t != null)
            {
                t.name = "模式";
                TMP_Text label = t.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "模式";

                Button btn = t.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick = new Button.ButtonClickedEvent();
                    UnityEventTools.AddVoidPersistentListener(btn.onClick, new UnityAction(ctrl.OpenModeSelect));
                }

                // 不再跳场景，移除旧的跳转脚本
                SceneJumpController jump = t.GetComponent<SceneJumpController>();
                if (jump != null) Object.DestroyImmediate(jump);
            }
            else Debug.LogWarning("[ModeSelect] 未找到「开始」按钮");
        }

        // ---------- 重建模式选择界面 ----------
        modeCanvas.gameObject.SetActive(false);
        modeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        modeCanvas.sortingOrder = startCanvas.sortingOrder + 10;
        RectTransform mrt = modeCanvas.GetComponent<RectTransform>();
        mrt.anchorMin = Vector2.zero;
        mrt.anchorMax = Vector2.one;
        mrt.offsetMin = Vector2.zero;
        mrt.offsetMax = Vector2.zero;

        GameObject leaderboard = null;
        for (int i = modeCanvas.transform.childCount - 1; i >= 0; i--)
        {
            Transform ch = modeCanvas.transform.GetChild(i);
            if (ch.name == "排行榜面板") leaderboard = ch.gameObject;
            else Object.DestroyImmediate(ch.gameObject);
        }

        // 背景：与开始界面同一张 TitleBackground，铺满
        GameObject bg = CreateImage(modeCanvas.transform, "背景", Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bgImg = bg.GetComponent<Image>();
        bgImg.sprite = bgSprite;
        bgImg.type = bgSprite != null ? Image.Type.Simple : Image.Type.Simple;
        bgImg.raycastTarget = false;
        bg.transform.SetAsFirstSibling();

        // 暗化，让按钮文字更清楚
        CreateImage(modeCanvas.transform, "暗化层", new Color(0f, 0f, 0f, 0.32f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 标题
        CreateText(modeCanvas.transform, "标题", "选择模式", font, 52, Gold, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(460, 80));
        CreateText(modeCanvas.transform, "副标题", "MODE SELECT", font, 16, Grey, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 205), new Vector2(460, 30));

        // 娱乐 / 排位按钮
        GameObject casual = CreateBigButton(modeCanvas.transform, "娱乐", "娱乐", font, new Vector2(-215, 30));
        GameObject ranked = CreateBigButton(modeCanvas.transform, "排位", "排位", font, new Vector2(215, 30));
        // 按「轮回牌局」标题字位对齐：娱乐对「轮」、排位对「局」
        SetButtonAnchor(casual.transform, 0.324f);
        SetButtonAnchor(ranked.transform, 0.692f);
        UnityEventTools.AddVoidPersistentListener(casual.GetComponent<Button>().onClick, new UnityAction(ctrl.SelectCasual));
        UnityEventTools.AddVoidPersistentListener(ranked.GetComponent<Button>().onClick, new UnityAction(ctrl.SelectRanked));

        // 小排行榜入口（右上角）
        GameObject entry = CreateSmallButton(modeCanvas.transform, "排行榜入口", "排行榜", font,
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36, -36), new Vector2(170, 52));
        UnityEventTools.AddVoidPersistentListener(entry.GetComponent<Button>().onClick, new UnityAction(ctrl.OpenLeaderboard));
        ctrl.leaderboardEntry = entry;

        // 返回（左上角）
        GameObject back = CreateSmallButton(modeCanvas.transform, "返回", "返 回", font,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(120, 52));
        UnityEventTools.AddVoidPersistentListener(back.GetComponent<Button>().onClick, new UnityAction(ctrl.CloseModeSelect));

        // 排行榜大面板：默认隐藏，展开时居中
        if (leaderboard != null)
        {
            RectTransform lrt = leaderboard.GetComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = new Vector2(0, -10);
            lrt.sizeDelta = new Vector2(470, 780);
            leaderboard.SetActive(false);
            leaderboard.transform.SetAsLastSibling();
            ctrl.leaderboardPanel = leaderboard;

            Transform closeBtn = leaderboard.transform.Find("关闭按钮");
            if (closeBtn != null)
            {
                Button cb = closeBtn.GetComponent<Button>();
                if (cb != null)
                {
                    cb.onClick = new Button.ButtonClickedEvent();
                    UnityEventTools.AddVoidPersistentListener(cb.onClick, new UnityAction(ctrl.CloseLeaderboard));
                }
            }

            // 展开时给面板加一个半透明遮罩底板（在面板之前，模式界面之内）
            GameObject mask = CreateImage(modeCanvas.transform, "榜单遮罩", new Color(0f, 0f, 0f, 0.45f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            mask.SetActive(false);
            ctrl.leaderboardMask = mask;
        }
        else Debug.LogWarning("[ModeSelect] 未找到排行榜面板，请先用 Tools > 轮回牌局 > 添加排行榜面板");

        EditorUtility.SetDirty(ctrlGo);
        EditorUtility.SetDirty(startCanvas.gameObject);
        EditorUtility.SetDirty(modeCanvas.gameObject);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log("[ModeSelect] 完成：开始→模式；模式界面含娱乐/排位；背景贴合；排行榜默认小入口、点击展开大面板。");
    }

    private static void SetButtonAnchor(Transform t, float anchorX)
    {
        RectTransform rt = t as RectTransform;
        if (rt == null) return;
        rt.anchorMin = new Vector2(anchorX, 0.5f);
        rt.anchorMax = new Vector2(anchorX, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -75f);
    }

    private static GameObject CreateBigButton(Transform parent, string name, string label, TMP_FontAsset font, Vector2 pos)
    {
        GameObject go = CreateImage(parent, name, BtnNormal,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(260, 120));
        go.GetComponent<Image>().raycastTarget = true;
        Outline o = go.AddComponent<Outline>();
        o.effectColor = Gold;
        o.effectDistance = new Vector2(2f, -2f);

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.15f, 1.08f, 0.92f, 1f);
        cb.pressedColor = new Color(0.85f, 0.82f, 0.75f, 1f);
        btn.colors = cb;

        CreateText(go.transform, "文本", label, font, 46, Gold, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        return go;
    }

    private static GameObject CreateSmallButton(Transform parent, string name, string label, TMP_FontAsset font,
        Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateImage(parent, name, TabBg, aMin, aMax, pivot, pos, size);
        go.GetComponent<Image>().raycastTarget = true;
        Outline o = go.AddComponent<Outline>();
        o.effectColor = GoldDim;
        o.effectDistance = new Vector2(1.5f, -1.5f);
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();
        CreateText(go.transform, "文本", label, font, 21, Gold, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        return go;
    }

    private static GameObject CreateImage(Transform parent, string name, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private static TMP_Text CreateText(Transform parent, string name, string content, TMP_FontAsset font,
        float fontSize, Color color, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool raycastTarget = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = raycastTarget;
        text.enableWordWrapping = false;
        return text;
    }
}
