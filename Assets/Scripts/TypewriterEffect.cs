using UnityEngine;
using TMPro;
using System.Collections;

/// <summary>
/// 打字机效果——把文字逐字显示出来。
/// 挂到 DialoguePanel 上，由 NPCDialogue 调用。
/// </summary>
public class TypewriterEffect : MonoBehaviour
{
    [Header("显示速度")]
    [Tooltip("每个字的显示间隔（秒），越小越快")]
    public float speed = 0.03f;

    private Coroutine currentCoroutine;

    /// <summary>
    /// 开始打字机效果。会先停止正在进行的打字动画。
    /// </summary>
    /// <param name="textUI">显示文本的 TextMeshProUGUI 组件</param>
    /// <param name="fullText">要显示的完整文本</param>
    /// <param name="onComplete">打字完成后的回调（可选）</param>
    public void StartTyping(TextMeshProUGUI textUI, string fullText,
                            System.Action onComplete = null)
    {
        if (currentCoroutine != null)
            StopCoroutine(currentCoroutine);

        currentCoroutine = StartCoroutine(TypeText(textUI, fullText, onComplete));
    }

    /// <summary>
    /// 跳过当前打字动画，直接显示全部文字。
    /// </summary>
    public void SkipToEnd()
    {
        if (currentCoroutine != null)
        {
            StopCoroutine(currentCoroutine);
            currentCoroutine = null;
        }
    }

    /// <summary>
    /// 重置 maxVisibleCharacters，让被打字机隐藏的文字完全显示。
    /// 在打字机效果被停止后调用。
    /// </summary>
    public void ResetVisibility(TextMeshProUGUI textUI)
    {
        textUI.maxVisibleCharacters = -1;  // -1 = 显示全部，TMP 默认值
    }

    /// <summary>
    /// 从已有文本后面追加打字机效果。不清除当前文本。
    /// </summary>
    public void AppendTyping(TextMeshProUGUI textUI, string appendText, System.Action onComplete = null)
    {
        if (currentCoroutine != null)
            StopCoroutine(currentCoroutine);

        // 先把完整结果设上去，然后用 maxVisibleCharacters 控制可见数量
        string fullText = textUI.text + appendText;
        textUI.text = fullText;
        int startVisible = fullText.Length - appendText.Length;
        textUI.maxVisibleCharacters = startVisible;

        currentCoroutine = StartCoroutine(RevealChars(textUI, fullText.Length, startVisible, onComplete));
    }

    IEnumerator RevealChars(TextMeshProUGUI textUI, int totalLen, int start, System.Action onComplete)
    {
        for (int i = start; i <= totalLen; i++)
        {
            textUI.maxVisibleCharacters = i;
            yield return new WaitForSeconds(speed);
        }
        currentCoroutine = null;
        onComplete?.Invoke();
    }

    IEnumerator TypeText(TextMeshProUGUI textUI, string fullText,
                         System.Action onComplete)
    {
        textUI.text = "";
        foreach (char c in fullText)
        {
            textUI.text += c;
            yield return new WaitForSeconds(speed);
        }
        currentCoroutine = null;
        onComplete?.Invoke();
    }
}
