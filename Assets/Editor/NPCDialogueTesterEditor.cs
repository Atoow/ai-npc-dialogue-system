using UnityEngine;
using UnityEditor;

/// <summary>
/// AI 对话测试器——Editor Window。
/// 策划不用运行游戏就能测试 NPC 对话的行为。
/// 从顶部菜单 "AI Tools → 对话测试器" 打开。
/// </summary>
public class NPCDialogueTesterEditor : EditorWindow
{
    [MenuItem("AI Tools/对话测试器")]
    public static void ShowWindow()
    {
        GetWindow<NPCDialogueTesterEditor>("AI 对话测试器");
    }

    private NPCConfigSO selectedNPC;
    private string testInput = "";
    private string lastResponse = "";
    private Vector2 scrollPosition;

    void OnGUI()
    {
        EditorGUILayout.LabelField("AI 对话测试器", EditorStyles.boldLabel);
        EditorGUILayout.Space(10);

        // === 选择 NPC 配置 ===
        selectedNPC = (NPCConfigSO)EditorGUILayout.ObjectField(
            "NPC 配置", selectedNPC, typeof(NPCConfigSO), false);

        if (selectedNPC == null)
        {
            EditorGUILayout.HelpBox(
                "请先选择一个 NPC 配置文件（.asset）。\n" +
                "如果没有，在 Project 面板右键 → Create → Game → NPC Config 创建一个。",
                MessageType.Warning);
            return;
        }

        // === 显示 NPC 信息 ===
        EditorGUILayout.LabelField("NPC 名称", selectedNPC.npcName);
        EditorGUILayout.LabelField("初始好感度", selectedNPC.initialFavorability.ToString());

        EditorGUILayout.LabelField("System Prompt：");
        EditorGUI.indentLevel++;
        EditorGUILayout.HelpBox(selectedNPC.systemPrompt, MessageType.None);
        EditorGUI.indentLevel--;
        EditorGUI.DrawRect(GUILayoutUtility.GetRect(100, 1), Color.gray);

        EditorGUILayout.Space(10);

        // === 测试输入 ===
        EditorGUILayout.LabelField("测试玩家输入：", EditorStyles.boldLabel);
        testInput = EditorGUILayout.TextArea(testInput, GUILayout.Height(40));

        // === 发送按钮 ===
        GUI.enabled = !string.IsNullOrEmpty(testInput);
        if (GUILayout.Button("模拟发送", GUILayout.Height(30)))
        {
            SimulateResponse();
        }
        GUI.enabled = true;

        // === 回复显示 ===
        if (!string.IsNullOrEmpty(lastResponse))
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("预期行为：", EditorStyles.boldLabel);
            scrollPosition = EditorGUILayout.BeginScrollView(
                scrollPosition, GUILayout.Height(120));
            EditorGUILayout.HelpBox(lastResponse, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        EditorGUILayout.Space(20);

        // === 使用说明 ===
        EditorGUILayout.LabelField("使用说明：", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "此窗口用于预览 NPC 对话行为。\n" +
            "在编辑器中不实际调用 API，只展示预期效果。\n" +
            "要测试真实对话，请在 Play Mode 中走近 NPC 按 E。",
            MessageType.None);
    }

    void SimulateResponse()
    {
        // 编辑器模式下的模拟（不实际调 API）
        lastResponse =
            $"NPC \"{selectedNPC.npcName}\" 的人格设定：\n" +
            $"\"{selectedNPC.systemPrompt}\"\n\n" +
            $"玩家输入：\"{testInput}\"\n\n" +
            $"在 Play Mode 下，NPC 会根据以上人设和玩家输入，\n" +
            $"通过 LLM API 生成符合人格的回复。\n\n" +
            $"预期行为检查：\n" +
            $"• 回复风格应符合上述人格设定\n" +
            $"• 回复长度控制在 2-3 句话（由 System Prompt 约束）\n" +
            $"• 好感度 {selectedNPC.initialFavorability}/100 会影响语气";

        Repaint();
    }
}
