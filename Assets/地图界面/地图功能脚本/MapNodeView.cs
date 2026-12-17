using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 单个地图节点的显示与交互：
/// 未解锁时变暗、解锁后亮起黄色光晕、「当前位置」节点显示角色标记，双击才进入。
/// </summary>
[RequireComponent(typeof(Image))]
public class MapNodeView : MonoBehaviour, IPointerClickHandler
{
    public MapNodeData Node { get; private set; }
    public RectTransform RectTransform { get; private set; }
    public bool IsUnlocked { get; private set; }
    public bool IsVisited { get; private set; }
    public bool IsCurrent { get; private set; }

    /// <summary>当前节点是否允许再次进入（放弃战斗或读档后还没通过该节点）。</summary>
    public bool CanReenter { get; private set; }

    private static readonly Color GlowColor = new Color(1f, 0.82f, 0.25f, 1f);
    private const float DoubleClickWindow = 0.5f;
    private static Sprite _glowSprite;

    private Image _image;
    private Image _glow;
    private CanvasGroup _glowGroup;
    private Image _marker;
    private Action<MapNodeData> _onClick;
    private Sprite _markerSprite;
    private float _pulseTime;
    private float _lastClickTime = -1f;
    private float _readyTime;

    public void Initialize(MapNodeData node, Action<MapNodeData> onClick, Sprite markerSprite)
    {
        Node = node;
        _onClick = onClick;
        _markerSprite = markerSprite;
        RectTransform = transform as RectTransform;

        // 刚进入地图的短时间内不响应点击，避免从商店/营地返回时那一下点击穿透到节点上
        _readyTime = Time.unscaledTime + 0.25f;

        _image = GetComponent<Image>();
        _image.preserveAspect = true;
        _image.raycastTarget = true;

        BuildGlow();
        BuildMarker();
        RefreshVisual();
    }

    public void SetUnlocked(bool unlocked)
    {
        if (IsUnlocked == unlocked) return;
        IsUnlocked = unlocked;
        RefreshVisual();
    }

    public void SetVisited(bool visited)
    {
        if (IsVisited == visited) return;
        IsVisited = visited;
        RefreshVisual();
    }

    /// <summary>标记为角色当前所在的节点。</summary>
    public void SetCurrent(bool current)
    {
        if (IsCurrent == current) return;
        IsCurrent = current;
        RefreshVisual();
    }

    /// <summary>当前节点是否可再次点击进入。</summary>
    public void SetReenter(bool canReenter)
    {
        if (CanReenter == canReenter) return;
        CanReenter = canReenter;
        RefreshVisual();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Time.unscaledTime < _readyTime) return;

        // 可点击的情况：已解锁且未走过的下一个节点，或还没通过、允许重进的当前节点
        bool canClick = (IsUnlocked && !IsVisited && !IsCurrent)
            || (IsCurrent && CanReenter && !IsVisited);
        if (!canClick) return;

        // 只认本节点自己的两次点击。不能直接用 eventData.clickCount，
        // 否则商店/营地返回按钮上的双击计数会穿透进来，直接进入下一个节点。
        float now = Time.unscaledTime;
        bool isDoubleClick = _lastClickTime >= 0f && now - _lastClickTime <= DoubleClickWindow;
        _lastClickTime = now;
        if (!isDoubleClick) return;

        _lastClickTime = -1f;
        if (_onClick != null) _onClick(Node);
    }

    private void Update()
    {
        if (_glow == null || _glowGroup == null || !_glow.gameObject.activeSelf) return;

        _pulseTime += Time.unscaledDeltaTime;
        float alpha = 0.6f + 0.4f * Mathf.Sin(_pulseTime * 3.2f);
        // 用 CanvasGroup 的透明度做呼吸效果，不修改 Image.color，避免每帧标记 UI 网格重建
        _glowGroup.alpha = Mathf.Clamp01(alpha);
    }

    private void RefreshVisual()
    {
        if (_image == null) return;

        if (IsVisited && !IsCurrent)
        {
            _image.color = new Color(0.5f, 0.5f, 0.5f, 1f);
        }
        else if (IsUnlocked || IsCurrent)
        {
            _image.color = Color.white;
        }
        else
        {
            _image.color = new Color(0.62f, 0.62f, 0.62f, 0.55f);
        }

        if (_glow != null)
        {
            bool showGlow = (IsUnlocked && !IsVisited && !IsCurrent) || (IsCurrent && CanReenter);
            _glow.gameObject.SetActive(showGlow);
            if (showGlow)
            {
                _glow.color = GlowColor;
            }
        }

        if (_marker != null)
        {
            _marker.gameObject.SetActive(IsCurrent);
        }
    }

    private void BuildGlow()
    {
        var go = new GameObject("光晕", typeof(RectTransform));
        go.layer = gameObject.layer;

        var rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(-RectTransform.sizeDelta.x * 0.6f, -RectTransform.sizeDelta.y * 0.6f);
        rect.offsetMax = new Vector2(RectTransform.sizeDelta.x * 0.6f, RectTransform.sizeDelta.y * 0.6f);
        rect.SetAsFirstSibling();

        _glow = go.AddComponent<Image>();
        _glow.sprite = GetGlowSprite();
        _glow.color = GlowColor;
        _glow.preserveAspect = true;
        _glow.raycastTarget = false;

        _glowGroup = go.AddComponent<CanvasGroup>();
        _glowGroup.alpha = 1f;
        _glowGroup.blocksRaycasts = false;
        _glowGroup.interactable = false;
    }

    private void BuildMarker()
    {
        if (_markerSprite == null) return;

        float size = RectTransform.sizeDelta.x;
        var go = new GameObject("当前位置", typeof(RectTransform));
        go.layer = gameObject.layer;

        var rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size * 0.55f, size * 0.55f);
        rect.anchoredPosition = new Vector2(0f, size * 0.85f);
        rect.localEulerAngles = new Vector3(0f, 0f, 225f); // 让箭头指向下方的节点

        _marker = go.AddComponent<Image>();
        _marker.sprite = _markerSprite;
        _marker.preserveAspect = true;
        _marker.raycastTarget = false;
        _marker.color = Color.white;
        go.SetActive(false);
    }

    /// <summary>程序生成的柔和圆形光晕贴图，避免依赖额外美术资源。</summary>
    private static Sprite GetGlowSprite()
    {
        if (_glowSprite != null) return _glowSprite;

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        var pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float distance = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                float alpha = distance * distance;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        _glowSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        return _glowSprite;
    }
}
