using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// NPC 对话交互 —— 玩家走近后按 E 打开对话面板，通过 WebSocket 发给后端。
/// </summary>
public class NPCDialogue : MonoBehaviour
{
    [Header("UI 引用")]
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueText;
    public TextMeshProUGUI npcNameLabel;
    public TMP_InputField inputField;
    public Button sendButton;
    public TypewriterEffect typewriter;

    [Header("NPC 设定")]
    public string npcName = "铁血战士";

    private bool _playerNearby = false;
    private string _history = "";
    private bool _isWaitingReply = false;
    private bool _pendingClose = false;

    void Start()
    {
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (sendButton != null) sendButton.onClick.AddListener(OnSendMessage);
        if (WebSocketClient.Instance != null)
            WebSocketClient.Instance.OnActionReceived += OnServerMessage;
    }

    void Update()
    {
        if (_playerNearby && Input.GetKeyDown(KeyCode.E))
            ToggleDialogue();
        if (dialoguePanel != null && dialoguePanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            ClosePanel();

        if (_pendingClose)
        {
            _pendingClose = false;
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
        }

        if (dialoguePanel != null && dialoguePanel.activeSelf && Input.GetKeyDown(KeyCode.Return))
            OnSendMessage();
    }

    void ToggleDialogue()
    {
        if (dialoguePanel == null) return;
        bool active = !dialoguePanel.activeSelf;
        dialoguePanel.SetActive(active);
        if (active)
        {
            if (npcNameLabel != null) npcNameLabel.text = npcName;
            if (string.IsNullOrEmpty(_history))
                _history = $"[{npcName}] 嗯？\n";
            if (dialogueText != null) dialogueText.text = _history;
            inputField?.ActivateInputField();
        }
    }

    void ClosePanel()
    {
        if (dialoguePanel != null && dialoguePanel.activeSelf)
            _pendingClose = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _playerNearby = true;
            WebSocketClient.Instance?.SendToServer(new NPCAction
            {
                type = "player_proximity",
                near = new string[] { npcName }
            });
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _playerNearby = false;
            ClosePanel();
        }
    }

    void OnSendMessage()
    {
        if (!_playerNearby || _isWaitingReply) return;
        string msg = inputField != null ? inputField.text.Trim() : "";
        if (string.IsNullOrEmpty(msg)) return;

        _isWaitingReply = true;
        if (inputField != null) inputField.text = "";
        _history += $"[你] {msg}\n";
        if (dialogueText != null) dialogueText.text = _history + $"[{npcName}] 思考中...\n";

        WebSocketClient.Instance?.SendToServer(new NPCAction
        {
            type = "player_talk",
            target = npcName,
            text = msg,
        });
    }

    void OnServerMessage(NPCAction action)
    {
        if (action.type != "speak" || action.npc != npcName) return;
        if (!_isWaitingReply) return;

        _isWaitingReply = false;
        _history += $"[{npcName}] {action.text}\n";

        if (typewriter != null)
            typewriter.StartTyping(dialogueText, _history);
        else if (dialogueText != null)
            dialogueText.te