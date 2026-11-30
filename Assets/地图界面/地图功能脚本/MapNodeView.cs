using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>单个地图节点的显示与点击响应。</summary>
[RequireComponent(typeof(Image))]
public class MapNodeView : MonoBehaviour
{
    public MapNodeData Node { get; private set; }
    public RectTransform RectTransform { get; private set; }
    public bool IsUnlocked { get; private set; }
    public bool IsVisited { get; private set; }

    private Image _image;
    private Button _button;
    private Action<MapNodeData> _onClick;

    public void Initialize(MapNodeData node, Action<MapNodeData> onClick)
    {
        Node = node;
        _onClick = onClick;
        RectTransform = transform as RectTransform;

        _image = GetComponent<Image>();
        _image.preserveAspect = true;

        _button = GetComponent<Button>();
        if (_button == null)
        {
            _button = gameObject.AddComponent<Button>();
        }
        _button.targetGraphic = _image;
        _button.transition = Selectable.Transition.None;
        _button.onClick.AddListener(HandleClick);

        RefreshVisual();
    }

    public void SetUnlocked(bool unlocked)
    {
        IsUnlocked = unlocked;
        RefreshVisual();
    }

    public void SetVisited(bool visited)
    {
        IsVisited = visited;
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (_image == null) return;

        Color tint = IsVisited ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
        if (!IsUnlocked) tint.a = 0.5f;
        _image.color = tint;

        if (_button != null)
        {
            _button.interactable = IsUnlocked && !IsVisited;
        }
    }

    private void HandleClick()
    {
        if (!IsUnlocked || IsVisited) return;
        if (_onClick != null) _onClick(Node);
    }
}
