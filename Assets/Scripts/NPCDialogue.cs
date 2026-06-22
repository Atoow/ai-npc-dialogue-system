using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

/// <summary>
/// 挂到每个 NPC 上，管理对话交互。
/// </summary>
public class NPCDialogue : MonoBehaviour
{
    [Header("UI 引用")]
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueText;
    public TextMeshProUGUI npcNameLabel;
    public TMP_InputField inputField;
    public Button sendButton;
    [Tooltip("保留兼容——删掉后 scene 序列化会崩")]
    public TypewriterEffect typewriter;

    [Header("NPC 设定")]
    public string npcName = "老村长";
    [TextArea(3, 5)]
    public string systemPrompt = "你是一个游戏中的老村长，说话慢悠悠的。回答简短，2-3句话。";
    [Range(0, 100)]
    public int favorability = 50;

    private const int MAX_HISTORY_LINES = 6;

    private bool playerNearby = false;
    private string history = "";
    private string lastPlayerMsg = "";
    private NPCMemory memorySystem;
    private bool isWaitingReply = false;  // 防止重复发送

    void Start()
    {
        dialoguePanel.SetActive(false);
        sendButton.onClick.AddListener(OnSendMessage);
        memorySystem = FindAnyObjectByType<NPCMemory>();
    }

    void Update()
    {
        if (playerNearby && Input.GetKeyDown(KeyCode.E))
            ToggleDialogue();

        if (dialoguePanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            dialoguePanel.SetActive(false);

        if (dialoguePanel.activeSelf && Input.GetKeyDown(KeyCode.Return))
            OnSendMessage();
    }

    void ToggleDialogue()
    {
        bool active = !dialoguePanel.activeSelf;
        dialoguePanel.SetActive(active);

        if (active)
        {
            npcNameLabel.text = npcName;
            if (string.IsNullOrEmpty(history))
            {
                history = "[" + npcName + "] 来啦？有什么想问的？\n";
            }
            dialogueText.text = history;
            inputField.ActivateInputField();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerNearby = true;
            Debug.Log("按 E 与 " + npcName + " 对话");
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerNearby = false;
            isWaitingReply = false;  // 防止协程回调锁死
            StartCoroutine(CloseNextFrame());
        }
    }

    IEnumerator CloseNextFrame()
    {
        yield return null;
        dialoguePanel.SetActive(false);
    }

    void OnSendMessage()
    {
        if (!playerNearby || isWaitingReply) return;

        string msg = inputField.text.Trim();
        if (string.IsNullOrEmpty(msg)) return;

        isWaitingReply = true;
        lastPlayerMsg = msg;
        inputField.text = "";
        inputField.DeactivateInputField();

        history += "[你] " + msg + "\n";
        history = TrimLines(history, MAX_HISTORY_LINES);
        dialogueText.text = history + "[" + npcName + "] 思考中...\n";

        if (LLMService.Instance == null)
        {
            history += "[系统错误] LLM 服务未就绪\n";
            history = TrimLines(history, MAX_HISTORY_LINES);
            dialogueText.text = history;
            isWaitingReply = false;
            inputField.ActivateInputField();
            return;
        }

        LLMService.Instance.SendMessage(
            BuildFullSystemPrompt(),
            msg,
            (reply) => { StartCoroutine(OnReply(reply)); },
            (err)  => { StartCoroutine(OnError(err)); }
        );
    }

    IEnumerator OnReply(string reply)
    {
        // 协程生命周期保护：玩家可能已经离开或对象已销毁
        if (this == null || dialoguePanel == null || !dialoguePanel.activeSelf)
        {
            isWaitingReply = false;
            yield break;
        }

        if (memorySystem != null)
            memorySystem.Remember(npcName, lastPlayerMsg, reply);
        favorability = Mathf.Clamp(favorability + 1, 0, 100);

        history += "[" + npcName + "] " + reply + "\n";
        history = TrimLines(history, MAX_HISTORY_LINES);

        if (typewriter != null)
            typewriter.StartTyping(dialogueText, history);
        else
            dialogueText.text = history;

        isWaitingReply = false;
        inputField.ActivateInputField();
        yield return null;
    }

    IEnumerator OnError(string err)
    {
        if (this == null || dialoguePanel == null || !dialoguePanel.activeSelf)
        {
            isWaitingReply = false;
            yield break;
        }

        history += "[系统错误]\n";
        history = TrimLines(history, MAX_HISTORY_LINES);
        dialogueText.text = history;

        isWaitingReply = false;
        inputField.ActivateInputField();
        yield return null;
    }

    string BuildFullSystemPrompt()
    {
        string p = systemPrompt;
        p += "\n\n[好感度:" + favorability + "/100] ";
        if (favorability >= 80) p += "你对玩家好感度很高，态度热情。";
        else if (favorability >= 50) p += "你对玩家态度中等。";
        else p += "你对玩家好感度很低，态度冷淡。";

        if (memorySystem != null)
        {
            string ctx = memorySystem.GetContext(npcName);
            if (!string.IsNullOrEmpty(ctx)) p += "\n\n" + ctx;
        }
        return p;
    }

    /// <summary>
    /// 无分配裁剪——只保留最后 maxLines 行。
    /// </summary>
    string TrimLines(string text, int maxLines)
    {
        // 统一换行符，避免 \r\n 残留 \r
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        int count = 0;
        for (int i = text.Length - 1; i >= 0; i--)
        {
            if (text[i] == '\n')
            {
                count++;
                if (count >= maxLines) return text.Substring(i + 1);
            }
        }
        return text;
    }
}
