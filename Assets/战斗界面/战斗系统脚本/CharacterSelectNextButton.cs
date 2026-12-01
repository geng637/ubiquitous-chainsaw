using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 选人界面「下一步」按钮：保存所选角色并进入地图。
/// 女生(下标 0)=钥鸦，男生(下标 1)=缇亚，未知(下标 2)不可进入。
/// </summary>
public class CharacterSelectNextButton : MonoBehaviour
{
    [Header("选人切换器（留空则自动查找）")]
    public CharacterSelectSwitcher switcher;

    [Header("目标场景")]
    public string nextSceneName = "MapScreen";

    public void GoNext()
    {
        if (switcher == null)
        {
            switcher = FindObjectOfType<CharacterSelectSwitcher>();
        }

        if (switcher == null)
        {
            Debug.LogError("[CharacterSelectNextButton] 找不到 CharacterSelectSwitcher。");
            return;
        }

        switch (switcher.CurrentIndex)
        {
            case 0:
                BattleRunState.StartRun(BattleCharacter.YaYa);
                break;
            case 1:
                BattleRunState.StartRun(BattleCharacter.Tia);
                break;
            default:
                Debug.LogWarning("[CharacterSelectNextButton] 该角色尚未开放。");
                return;
        }

        Debug.Log("[CharacterSelectNextButton] 选择 " + BattleRunState.Character
                  + "，进入 " + nextSceneName);
        SceneManager.LoadScene(nextSceneName);
    }
}
