using UnityEngine;

/// <summary>
/// NPC 配置数据（ScriptableObject）。
/// 存在 Project 面板中的 .asset 文件，编辑时和运行时都能访问。
/// 可以在 Project 面板右键 → Create → Game → NPC Config 创建。
/// </summary>
[CreateAssetMenu(fileName = "NewNPC", menuName = "Game/NPC Config")]
public class NPCConfigSO : ScriptableObject
{
    [Header("基本信息")]
    [Tooltip("NPC 显示名称")]
    public string npcName = "新NPC";

    [Tooltip("NPC 在场景中的颜色（区分用）")]
    public Color npcColor = Color.white;

    [Header("AI 人格")]
    [TextArea(3, 8)]
    [Tooltip("System Prompt——控制 AI 的说话风格和行为")]
    public string systemPrompt = "你是一个友善的 NPC。回答简短，2-3句话。";

    [Header("数值")]
    [Range(0, 100)]
    [Tooltip("初始好感度")]
    public int initialFavorability = 50;

    [Header("交互")]
    [Tooltip("NPC 的交谈触发半径（米）")]
    public float interactionRadius = 3f;
}
