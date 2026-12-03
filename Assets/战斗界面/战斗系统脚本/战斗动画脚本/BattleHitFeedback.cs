using UnityEngine;
using System.Collections;

/// <summary>
/// 打击反馈系统：相机震动、伤害数字弹出等
/// 挂在场景中的任意GameObject上（建议挂在Canvas或BattleController上）
/// </summary>
public class BattleHitFeedback : MonoBehaviour
{
    public static BattleHitFeedback Instance { get; private set; }

    [Header("相机震动设置")]
    [Tooltip("要震动的相机（留空则自动查找Main Camera）")]
    public Camera targetCamera;

    [Tooltip("相机震动持续时间（秒）")]
    public float shakeDuration = 0.15f;

    [Tooltip("相机震动强度（越大震得越厉害）")]
    public float shakeMagnitude = 0.1f;

    [Tooltip("相机震动衰减速度")]
    public float shakeDecay = 5f;

    [Header("屏幕闪光设置（可选，不需要可留空）")]
    [Tooltip("全屏闪光遮罩（Image组件），可选")]
    public UnityEngine.UI.Image screenFlashOverlay;

    [Tooltip("闪光颜色")]
    public Color flashColor = new Color(1f, 0.8f, 0.8f, 0.5f);

    [Tooltip("闪光持续时间")]
    public float flashDuration = 0.1f;

    [Header("内部状态")]
    private Vector3 originalCameraPos;
    private bool isShaking;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera != null)
        {
            originalCameraPos = targetCamera.transform.position;
        }

        // 初始化闪光遮罩
        if (screenFlashOverlay != null)
        {
            screenFlashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0f);
        }
    }

    /// <summary>
    /// 触发打击反馈（相机震动 + 可选闪光）
    /// </summary>
    public void PlayHitFeedback()
    {
        if (targetCamera != null)
        {
            StartCoroutine(CameraShake());
        }

        if (screenFlashOverlay != null)
        {
            StartCoroutine(ScreenFlash());
        }
    }

    /// <summary>
    /// 触发相机震动
    /// </summary>
    public void PlayShake()
    {
        if (targetCamera == null) return;
        StartCoroutine(CameraShake());
    }

    /// <summary>
    /// 触发屏幕闪光
    /// </summary>
    public void PlayFlash()
    {
        if (screenFlashOverlay == null) return;
        StartCoroutine(ScreenFlash());
    }

    private IEnumerator CameraShake()
    {
        if (isShaking) yield break;
        isShaking = true;

        originalCameraPos = targetCamera.transform.position;
        float elapsed = 0f;

        while (elapsed < shakeDuration)
        {
            elapsed += Time.deltaTime;
            float intensity = Mathf.Lerp(shakeMagnitude, 0f, elapsed / shakeDuration);

            Vector3 offset = Random.insideUnitSphere * intensity;
            offset.z = 0f; // 2D不需要Z方向抖动

            targetCamera.transform.position = originalCameraPos + offset;

            yield return null;
        }

        targetCamera.transform.position = originalCameraPos;
        isShaking = false;
    }

    private IEnumerator ScreenFlash()
    {
        // 快速淡入
        float flashElapsed = 0f;
        while (flashElapsed < flashDuration * 0.3f)
        {
            flashElapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(0f, flashColor.a, flashElapsed / (flashDuration * 0.3f));
            screenFlashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, alpha);
            yield return null;
        }

        // 停留
        yield return new WaitForSeconds(flashDuration * 0.3f);

        // 淡出
        flashElapsed = 0f;
        while (flashElapsed < flashDuration * 0.4f)
        {
            flashElapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(flashColor.a, 0f, flashElapsed / (flashDuration * 0.4f));
            screenFlashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, alpha);
            yield return null;
        }

        screenFlashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0f);
    }
}
