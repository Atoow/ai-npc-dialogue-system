# AI NPC 对话系统

一个基于 Unity 的 AI 驱动 NPC 对话系统。玩家走近 NPC 后按 E 键开始对话，输入文字发送到 LLM API，AI 根据每个 NPC 的不同人格生成个性化回复。

## 功能清单

- **多人格 NPC**：3 个不同人格的 NPC（战士、法师、商人），各自有独立的 System Prompt
- **走近对话**：走进 NPC 3 米范围 → 提示按 E → 弹出对话面板
- **LLM API 集成**：通过 UnityWebRequest 调用 DeepSeek/OpenAI 等 LLM API
- **重试与容错**：自动重试（网络抖动）、超时控制（15 秒）、错误分类处理
- **打字机效果**：AI 回复逐字显示，模拟打字过程
- **对话记忆**：NPC 记住和玩家说过的对话，多轮对话保持上下文
- **好感度系统**：好感度影响 AI 回复的语气（冷淡 / 中等 / 热情）
- **编辑器工具**：无需运行游戏，在编辑器中预览 NPC 对话行为

## 系统架构

```
玩家移动 → 进入 Trigger 范围 → 按 E
  → NPCDialogue 弹出对话 UI
    → 玩家输入文字 → 点击发送
      → LLMService 发 HTTP 请求到 LLM API
        → 协程等待（不卡主线程）+ 自动重试
          → 收到回复 → TypewriterEffect 逐字显示
            → NPCMemory 记录对话历史
```

## 目录结构

```
Assets/
├── Scripts/
│   ├── LLMService.cs           # 全局 API 调用服务（单例）
│   ├── NPCDialogue.cs          # 单个 NPC 的对话逻辑
│   ├── TypewriterEffect.cs     # 打字机逐字显示效果
│   ├── NPCMemory.cs            # 对话历史记忆管理
│   ├── NPCConfigSO.cs          # NPC 配置 ScriptableObject
│   └── PlayerController.cs     # 玩家移动控制
├── Editor/
│   └── NPCDialogueTesterEditor.cs  # 编辑器对话测试窗口
├── NPCConfigs/                 # NPC 配置文件（.asset）
└── Scenes/
    └── MainScene.unity
```

## 快速开始

### 1. 配置 API Key

在 Unity 编辑器中：
1. 选中场景中的 `LLM_Service` GameObject
2. Inspector 中填入：
   - **API Key**：你的 LLM API Key
   - **Base URL**：API 地址（例如 `https://api.deepseek.com/v1/chat/completions`）
   - **Model**：模型名称（例如 `deepseek-chat`）

### 2. 场景搭建

运行前需要在场景中创建以下物体（或打开已搭建好的 MainScene）：

**必需要创建的游戏物体：**

| 物体 | 说明 |
|------|------|
| `LLM_Service` | 空物体，挂 LLMService 脚本 |
| `MemoryManager` | 空物体，挂 NPCMemory 脚本 |
| `Player` | Cube，Tag=Player，Rigidbody，挂 PlayerController |
| `Ground` | Plane，Tag=Ground |
| `NPC_Warrior` | Cube（红色），Tag=NPC，SphereCollider(IsTrigger)，挂 NPCDialogue |
| `NPC_Mage` | Cube（蓝色），Tag=NPC，SphereCollider(IsTrigger)，挂 NPCDialogue |
| `NPC_Merchant` | Cube（金色），Tag=NPC，SphereCollider(IsTrigger)，挂 NPCDialogue |

**UI 层级（Canvas 下）：**

```
Canvas/
└── DialoguePanel/              # 半透明黑底面板，默认隐藏
    ├── DialogueText            # TextMeshProUGUI，显示对话历史
    ├── NPCNameLabel            # TextMeshProUGUI，显示 NPC 名字
    ├── InputField              # TMP_InputField，玩家输入框
    └── SendButton              # Button，发送按钮
```

**DialoguePanel 挂 TypewriterEffect 组件。**

**每个 NPC 的 NPCDialogue 组件需要连线：**
- dialoguePanel → Canvas/DialoguePanel
- dialogueText → DialogueText
- npcNameLabel → NPCNameLabel
- inputField → InputField
- sendButton → SendButton
- typewriter → DialoguePanel（TypewriterEffect）

### 3. 运行测试

1. 点 ▶ Play
2. WASD 移动玩家走近红色 NPC（战士）
3. 看到 Console 提示 "按 E 与 铁锤战士 对话"
4. 按 E → 对话面板弹出
5. 输入 "你是谁？" → 点发送或按回车
6. 看到 AI 用战士人格回复（直接粗暴的语气）
7. 走到蓝色 NPC → 问同样的问题 → 回复风格变为神秘法师

### 4. 添加新 NPC

1. Project 面板右键 → Create → Game → NPC Config
2. 填入名称、人格 Prompt、初始好感度
3. 场景中复制一个 NPC Cube → 改色 → 修改 Tag → 挂 NPCDialogue
4. 连线 UI 引用 → 填入人格设定 → 完成

## 3 个预设 NPC 人设

| NPC | 名字 | 人格 |
|-----|------|------|
| 战士（红色） | 铁锤战士 | 身经百战的战士，说话直接粗暴，抱怨怪物太弱。1-2 句话。 |
| 法师（蓝色） | 神秘法师 | 活了 500 年的老法师，说话充满谜语，喜欢用比喻。保留神秘感。 |
| 商人（金色） | 金老板 | 精明的商人，三句不离钱。热情但目的性强。2-3 句话。 |

## 技术要点

- **单例模式**：LLMService 和 NPCMemory 使用单例，全局唯一
- **协程异步**：HTTP 请求不阻塞主线程，游戏不卡顿
- **LRU 记忆**：每个 NPC 最多保留 10 条对话历史
- **错误分类**：4xx 不重试，5xx/429/0 自动重试
- **Editor Tooling**：`[MenuItem]` + `EditorWindow` 完整的编辑器工具

## 依赖

- Unity 2022.3 LTS 或更新版本
- TextMeshPro（Unity 内置）
- 可用的 LLM API Key（DeepSeek / OpenAI / 通义千问 等）
