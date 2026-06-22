using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC 记忆系统——管理所有 NPC 的对话历史。
/// 每个 NPC 独立记忆，最多保留 N 条最近对话。
/// 挂到场景中的 MemoryManager 空物体上。
/// </summary>
public class NPCMemory : MonoBehaviour
{
    public static NPCMemory Instance;

    [Header("记忆配置")]
    [Tooltip("每个 NPC 最多记住几条对话")]
    public int maxEntriesPerNPC = 10;

    // 每个 NPC 各自的历史记录（按 NPC 名字索引）
    private Dictionary<string, Queue<MemoryEntry>> memory =
        new Dictionary<string, Queue<MemoryEntry>>();

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// 记录一条对话到指定 NPC 的记忆中。
    /// </summary>
    /// <param name="npcName">NPC 名字</param>
    /// <param name="playerSaid">玩家说的话</param>
    /// <param name="npcReplied">NPC 的回复</param>
    public void Remember(string npcName, string playerSaid, string npcReplied)
    {
        if (!memory.ContainsKey(npcName))
            memory[npcName] = new Queue<MemoryEntry>();

        memory[npcName].Enqueue(new MemoryEntry(playerSaid, npcReplied));

        // 超出容量时丢弃最早的记录
        while (memory[npcName].Count > maxEntriesPerNPC)
            memory[npcName].Dequeue();
    }

    /// <summary>
    /// 获取某个 NPC 的对话历史（用于拼接 System Prompt）。
    /// 返回紧凑的文本描述，让 AI 知道之前聊过什么。
    /// </summary>
    /// <param name="npcName">NPC 名字</param>
    /// <returns>对话历史文本（无历史时返回空字符串）</returns>
    public string GetContext(string npcName)
    {
        if (!memory.ContainsKey(npcName) || memory[npcName].Count == 0)
            return "";

        var sb = new System.Text.StringBuilder("你们的对话历史：");
        foreach (var entry in memory[npcName])
        {
            sb.Append($"\n玩家说：\"{entry.playerSaid}\" → 你回复了：\"{Truncate(entry.npcReplied, 60)}\"");
        }
        return sb.ToString();
    }

    /// <summary>
    /// 截断过长文本（用于记忆摘要，不让 System Prompt 过长）。
    /// </summary>
    string Truncate(string text, int maxLen)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (text.Length <= maxLen) return text;
        return text.Substring(0, maxLen) + "...";
    }

    /// <summary>
    /// 单条记忆记录。
    /// </summary>
    private class MemoryEntry
    {
        public string playerSaid;
        public string npcReplied;
        public float timestamp;

        public MemoryEntry(string playerSaid, string npcReplied)
        {
            this.playerSaid = playerSaid;
            this.npcReplied = npcReplied;
            this.timestamp = Time.time;
        }
    }
}
