/// <summary>
/// 双人 PVE 跨场景选人数据传递。
/// 双人PVE → CharacterSelect 时记录「要选哪个槽位」；
/// CharacterSelect → 双人PVE 时返回选中的角色名。
/// </summary>
public static class PveRunState
{
    /// <summary>当前要填充的槽位：0 = Player1, 1 = Player2</summary>
    public static int PendingSlot = -1;

    /// <summary>CharacterSelect 选完后返回的角色名</summary>
    public static string SelectedCharacterName = null;

    /// <summary>CharacterSelect 选完后返回的角色 Sprite 路径</summary>
    public static string SelectedCharacterSpritePath = null;

    /// <summary>重置状态</summary>
    public static void Reset()
    {
        PendingSlot = -1;
        SelectedCharacterName = null;
        SelectedCharacterSpritePath = null;
    }
}
