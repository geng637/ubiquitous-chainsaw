using System;
using UnityEngine;

[Serializable]
public class ShopItemData
{
    public string itemId;
    public string itemName;
    public int price;
    public bool isLocked;
    public Sprite icon;

    [Tooltip("非空时替代价格显示，例如牌组入口卡")]
    public string subtitle;

    [Tooltip("基本牌只用于牌组展示，不进入商店随机池")]
    public bool isBasic;
}
