#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;

/// <summary>
/// 自动为角色立绘和怪物立绘设置Animator Controller和Animation Clip
/// 菜单项：Tools/Battle/Setup Animations for NormalStage
/// </summary>
public static class AnimationSetup
{
    private const string AnimFolder = "Assets/战斗界面/战斗系统脚本/战斗动画脚本/Animations";
    private const string AnimatorFolder = "Assets/战斗界面/战斗系统脚本/战斗动画脚本/Controllers";

    [MenuItem("Tools/Battle/Setup Animations for NormalStage")]
    public static void SetupAnimations()
    {
        // Play 模式（或正在切换）下禁止修改/保存场景，否则 MarkSceneDirty 会抛 InvalidOperationException
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[AnimationSetup] 播放模式下无法修改场景，已跳过自动设置。退出播放模式后可重新执行。");
            return;
        }

        // 确保文件夹存在
        if (!Directory.Exists(AnimFolder))
            Directory.CreateDirectory(AnimFolder);
        if (!Directory.Exists(AnimatorFolder))
            Directory.CreateDirectory(AnimatorFolder);

        // 查找场景中的立绘对象
        var characterGO = GameObject.Find("角色立绘");
        var monsterGO = GameObject.Find("敌人立绘");

        if (characterGO == null || monsterGO == null)
        {
            Debug.LogError("找不到「角色立绘」或「敌人立绘」对象，请确保NormalStage场景已加载");
            return;
        }

        Debug.Log("开始设置战斗动画...");

        // 先创建动画Clip（Controller依赖它们）
        CreateAnimationClips(characterGO.GetComponent<RectTransform>(), AnimFolder, "Character");
        CreateAnimationClips(monsterGO.GetComponent<RectTransform>(), AnimFolder, "Monster");

        // 再创建Controller
        SetupCharacterAnimation(characterGO);
        SetupMonsterAnimation(monsterGO);

        // 挂载运行时管理器
        SetupBattleAnimationManager();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // ★ 关键：保存场景的改动（AddComponent 必须写回 .unity 文件）
        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("战斗动画设置完成！场景已保存。");
    }

    private static void SetupCharacterAnimation(GameObject go)
    {
        var animator = go.GetComponent<Animator>();
        if (animator == null)
            animator = go.AddComponent<Animator>();

        string controllerPath = Path.Combine(AnimatorFolder, "CharacterController.controller");
        var controller = CreateAnimatorController(controllerPath, "Character");
        animator.runtimeAnimatorController = controller;

        // 挂载运行时动画控制器
        var anim = go.GetComponent<BattleCharacterAnimator>();
        if (anim == null)
            anim = go.AddComponent<BattleCharacterAnimator>();
        anim.animator = animator;

        Debug.Log("角色立绘动画设置完成");
    }

    private static void SetupMonsterAnimation(GameObject go)
    {
        var animator = go.GetComponent<Animator>();
        if (animator == null)
            animator = go.AddComponent<Animator>();

        string controllerPath = Path.Combine(AnimatorFolder, "MonsterController.controller");
        var controller = CreateAnimatorController(controllerPath, "Monster");
        animator.runtimeAnimatorController = controller;

        // 挂载运行时动画控制器
        var anim = go.GetComponent<BattleCharacterAnimator>();
        if (anim == null)
            anim = go.AddComponent<BattleCharacterAnimator>();
        anim.animator = animator;

        Debug.Log("敌人立绘动画设置完成");
    }

    private static void SetupBattleAnimationManager()
    {
        var controller = GameObject.Find("BattleController");
        if (controller == null)
        {
            controller = new GameObject("BattleController");
        }

        var mgr = controller.GetComponent<BattleAnimationManager>();
        if (mgr == null)
            mgr = controller.AddComponent<BattleAnimationManager>();

        var feedback = controller.GetComponent<BattleHitFeedback>();
        if (feedback == null)
            feedback = controller.AddComponent<BattleHitFeedback>();

        Debug.Log("BattleAnimationManager + BattleHitFeedback 挂载完成");
    }

    private static AnimatorController CreateAnimatorController(string path, string prefix)
    {
        // 如果已存在则删除重建（确保状态机正确）
        if (File.Exists(path))
        {
            AssetDatabase.DeleteAsset(path);
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        // 添加参数
        controller.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("HurtTrigger", AnimatorControllerParameterType.Trigger);

        var stateMachine = controller.layers[0].stateMachine;

        // 加载动画Clip
        string idlePath = Path.Combine(AnimFolder, $"{prefix}_Idle.anim");
        string attackPath = Path.Combine(AnimFolder, $"{prefix}_Attack.anim");
        string hurtPath = Path.Combine(AnimFolder, $"{prefix}_Hurt.anim");

        var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(idlePath);
        var attackClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(attackPath);
        var hurtClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(hurtPath);

        // 创建状态
        var idleState = stateMachine.AddState("Idle");
        idleState.motion = idleClip;
        idleState.speed = 1f;

        var attackState = stateMachine.AddState("Attack");
        attackState.motion = attackClip;
        attackState.speed = 1f;

        var hurtState = stateMachine.AddState("Hurt");
        hurtState.motion = hurtClip;
        hurtState.speed = 1f;

        // 将Idle设为默认状态
        stateMachine.defaultState = idleState;

        // 添加过渡：Idle -> Attack（触发AttackTrigger）
        var idleToAttack = idleState.AddTransition(attackState);
        idleToAttack.AddCondition(AnimatorConditionMode.If, 0f, "AttackTrigger");
        idleToAttack.hasExitTime = false;
        idleToAttack.duration = 0.1f;

        // 添加过渡：Attack -> Idle（自动返回）
        var attackToIdle = attackState.AddTransition(idleState);
        attackToIdle.hasExitTime = true;
        attackToIdle.exitTime = 1.0f;
        attackToIdle.duration = 0.1f;

        // 添加过渡：Idle -> Hurt（触发HurtTrigger）
        var idleToHurt = idleState.AddTransition(hurtState);
        idleToHurt.AddCondition(AnimatorConditionMode.If, 0f, "HurtTrigger");
        idleToHurt.hasExitTime = false;
        idleToHurt.duration = 0.1f;

        // 添加过渡：Hurt -> Idle（自动返回）
        var hurtToIdle = hurtState.AddTransition(idleState);
        hurtToIdle.hasExitTime = true;
        hurtToIdle.exitTime = 1.0f;
        hurtToIdle.duration = 0.1f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        return controller;
    }

    private static void CreateAnimationClips(RectTransform target, string folder, string prefix)
    {
        var basePos = target.anchoredPosition;
        var baseScale = target.localScale;

        CreateIdleClip(folder, prefix, basePos, baseScale);
        CreateAttackClip(folder, prefix, basePos, baseScale);
        CreateHurtClip(folder, prefix, basePos, baseScale);
    }

    private static void CreateIdleClip(string folder, string prefix, Vector2 basePos, Vector3 baseScale)
    {
        string path = Path.Combine(folder, $"{prefix}_Idle.anim");
        if (File.Exists(path)) return;

        var clip = new AnimationClip();
        clip.name = $"{prefix}_Idle";
        clip.legacy = false;
        clip.wrapMode = WrapMode.Loop;
        clip.frameRate = 60f;

        float duration = 2f;

        var posX = new AnimationCurve();
        var posY = new AnimationCurve();
        var scaleX = new AnimationCurve();
        var scaleY = new AnimationCurve();
        var scaleZ = new AnimationCurve();

        // 呼吸：Y轴±2px + 缩放1%
        posX.AddKey(0f, basePos.x);
        posX.AddKey(duration, basePos.x);
        posY.AddKey(0f, basePos.y);
        posY.AddKey(duration * 0.25f, basePos.y + 2f);
        posY.AddKey(duration * 0.5f, basePos.y);
        posY.AddKey(duration * 0.75f, basePos.y - 1.5f);
        posY.AddKey(duration, basePos.y);

        scaleX.AddKey(0f, baseScale.x);
        scaleX.AddKey(duration, baseScale.x);
        scaleY.AddKey(0f, baseScale.y);
        scaleY.AddKey(duration * 0.25f, baseScale.y * 1.01f);
        scaleY.AddKey(duration * 0.5f, baseScale.y);
        scaleY.AddKey(duration * 0.75f, baseScale.y * 0.99f);
        scaleY.AddKey(duration, baseScale.y);
        scaleZ.AddKey(0f, baseScale.z);
        scaleZ.AddKey(duration, baseScale.z);

        SetSmoothTangents(posY);
        SetSmoothTangents(scaleY);

        clip.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.x", posX);
        clip.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.y", posY);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scaleX);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scaleY);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.z", scaleZ);

        AssetDatabase.CreateAsset(clip, path);
    }

    private static void CreateAttackClip(string folder, string prefix, Vector2 basePos, Vector3 baseScale)
    {
        string path = Path.Combine(folder, $"{prefix}_Attack.anim");
        if (File.Exists(path)) return;

        var clip = new AnimationClip();
        clip.name = $"{prefix}_Attack";
        clip.legacy = false;
        clip.wrapMode = WrapMode.Once;
        clip.frameRate = 60f;

        float forwardDist = (prefix == "Character") ? 80f : -80f;

        var posX = new AnimationCurve();
        var posY = new AnimationCurve();
        var scaleX = new AnimationCurve();
        var scaleY = new AnimationCurve();
        var scaleZ = new AnimationCurve();

        // 0s: 原位
        posX.AddKey(0f, basePos.x);
        posY.AddKey(0f, basePos.y);
        scaleX.AddKey(0f, baseScale.x);
        scaleY.AddKey(0f, baseScale.y);
        scaleZ.AddKey(0f, baseScale.z);

        // 0.15s: 蓄力前冲
        posX.AddKey(0.15f, basePos.x + forwardDist * 0.6f);
        posY.AddKey(0.15f, basePos.y + 5f);
        scaleX.AddKey(0.15f, baseScale.x * 1.05f);
        scaleY.AddKey(0.15f, baseScale.y * 1.05f);
        scaleZ.AddKey(0.15f, baseScale.z);

        // 0.25s: 打击帧
        posX.AddKey(0.25f, basePos.x + forwardDist);
        posY.AddKey(0.25f, basePos.y + 8f);
        scaleX.AddKey(0.25f, baseScale.x * 1.12f);
        scaleY.AddKey(0.25f, baseScale.y * 1.12f);
        scaleZ.AddKey(0.25f, baseScale.z);

        // 顿帧：0.25s~0.32s 保持位置
        posX.AddKey(0.32f, basePos.x + forwardDist);
        posY.AddKey(0.32f, basePos.y + 8f);
        scaleX.AddKey(0.32f, baseScale.x * 1.12f);
        scaleY.AddKey(0.32f, baseScale.y * 1.12f);
        scaleZ.AddKey(0.32f, baseScale.z);

        // 0.4s: 快速回弹
        posX.AddKey(0.4f, basePos.x - forwardDist * 0.2f);
        posY.AddKey(0.4f, basePos.y - 3f);
        scaleX.AddKey(0.4f, baseScale.x * 0.95f);
        scaleY.AddKey(0.4f, baseScale.y * 0.95f);
        scaleZ.AddKey(0.4f, baseScale.z);

        // 0.55s: 回到初始位置
        posX.AddKey(0.55f, basePos.x);
        posY.AddKey(0.55f, basePos.y);
        scaleX.AddKey(0.55f, baseScale.x);
        scaleY.AddKey(0.55f, baseScale.y);
        scaleZ.AddKey(0.55f, baseScale.z);

        SetSmoothTangents(posX);
        SetSmoothTangents(posY);
        SetSmoothTangents(scaleX);
        SetSmoothTangents(scaleY);

        clip.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.x", posX);
        clip.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.y", posY);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scaleX);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scaleY);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.z", scaleZ);

        AssetDatabase.CreateAsset(clip, path);
    }

    private static void CreateHurtClip(string folder, string prefix, Vector2 basePos, Vector3 baseScale)
    {
        string path = Path.Combine(folder, $"{prefix}_Hurt.anim");
        if (File.Exists(path)) return;

        var clip = new AnimationClip();
        clip.name = $"{prefix}_Hurt";
        clip.legacy = false;
        clip.wrapMode = WrapMode.Once;
        clip.frameRate = 60f;

        float knockbackDir = (prefix == "Character") ? -50f : 50f;

        var posX = new AnimationCurve();
        var posY = new AnimationCurve();
        var scaleX = new AnimationCurve();
        var scaleY = new AnimationCurve();
        var scaleZ = new AnimationCurve();

        // 0s: 原位
        posX.AddKey(0f, basePos.x);
        posY.AddKey(0f, basePos.y);
        scaleX.AddKey(0f, baseScale.x);
        scaleY.AddKey(0f, baseScale.y);
        scaleZ.AddKey(0f, baseScale.z);

        // 0.05s: 弹开（击退+Y轴压缩）
        posX.AddKey(0.05f, basePos.x + knockbackDir);
        posY.AddKey(0.05f, basePos.y + 10f);
        scaleX.AddKey(0.05f, baseScale.x * 1.05f);
        scaleY.AddKey(0.05f, baseScale.y * 0.95f);
        scaleZ.AddKey(0.05f, baseScale.z);

        // 0.12s: 弹回
        posX.AddKey(0.12f, basePos.x - knockbackDir * 0.5f);
        posY.AddKey(0.12f, basePos.y - 2f);
        scaleX.AddKey(0.12f, baseScale.x * 0.98f);
        scaleY.AddKey(0.12f, baseScale.y * 1.02f);
        scaleZ.AddKey(0.12f, baseScale.z);

        // 0.2s: 小抖动
        posX.AddKey(0.2f, basePos.x + knockbackDir * 0.2f);
        posY.AddKey(0.2f, basePos.y);
        scaleX.AddKey(0.2f, baseScale.x);
        scaleY.AddKey(0.2f, baseScale.y);
        scaleZ.AddKey(0.2f, baseScale.z);

        // 0.3s: 回到原位
        posX.AddKey(0.3f, basePos.x);
        posY.AddKey(0.3f, basePos.y);
        scaleX.AddKey(0.3f, baseScale.x);
        scaleY.AddKey(0.3f, baseScale.y);
        scaleZ.AddKey(0.3f, baseScale.z);

        SetSmoothTangents(posX);
        SetSmoothTangents(posY);
        SetSmoothTangents(scaleX);
        SetSmoothTangents(scaleY);

        clip.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.x", posX);
        clip.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.y", posY);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scaleX);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scaleY);
        clip.SetCurve("", typeof(RectTransform), "m_LocalScale.z", scaleZ);

        AssetDatabase.CreateAsset(clip, path);
    }

    /// <summary>
    /// 统一设置曲线的平滑缓动
    /// </summary>
    private static void SetSmoothTangents(AnimationCurve curve)
    {
        for (int i = 0; i < curve.keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
        }
    }
}

/// <summary>
/// Unity编译完成后自动尝试设置动画（只在NormalStage场景打开时生效）
/// 如果场景还没打开则跳过，等待用户手动点菜单
/// </summary>
[InitializeOnLoad]
public static class AnimationSetupAuto
{
    private const string RunKey = "AnimationSetupAuto_RunOnce_v1";

    static AnimationSetupAuto()
    {
        // 延迟一帧执行，确保场景已加载
        EditorApplication.delayCall += () =>
        {
            // 播放模式下不做任何编辑器场景修改（MarkSceneDirty/SaveScene 在 Play 模式非法）
            // 退出播放后由下一次脚本刷新或手动菜单再执行
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // 只跑一次，避免每次重编译都重设
            if (EditorPrefs.GetBool(RunKey, false)) return;

            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (sceneName == "NormalStage")
            {
                Debug.Log("[AnimationSetup] 检测到NormalStage场景，自动设置战斗动画...");
                AnimationSetup.SetupAnimations();
                EditorPrefs.SetBool(RunKey, true);
            }
        };
    }

    /// <summary>
    /// 重置标记（如果需要重新生成动画资源）
    /// </summary>
    [MenuItem("Tools/Battle/Reset Auto-Set Flag")]
    public static void ResetFlag()
    {
        EditorPrefs.DeleteKey(RunKey);
        Debug.Log("[AnimationSetup] 已重置自动设置标记，下次打开NormalStage会重新生成");
    }
}
#endif
