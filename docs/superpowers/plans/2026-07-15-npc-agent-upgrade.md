# AI NPC 对话系统 v2.0 — 分布式 Agent 架构升级 实施计划

> **For agentic workers:** 本计划为任务清单式实现计划，按 Task 逐步执行。每个步骤使用 checkbox (`- [ ]`) 语法跟踪进度。

**Goal:** 将现有 Unity 单体 C# NPC 对话系统升级为 Python FastAPI + LangGraph 后端驱动的分布式 Agent 架构——共享"社交导演"Agent 编排 3 个 NPC 的自主社交行为、对话生成和情绪可视化，Unity 退化为渲染+输入终端。

**Architecture:** Python 后端运行 FastAPI + LangGraph 状态图（evaluate_mood → decide_social → dispatch_actions → generate_dialogue），通过 WebSocket 与 Unity 双向通信。Unity 端删除 LLMService 和 NPCMemory，新增 WebSocketClient 和 NPCController，保留 PlayerController 和 TypewriterEffect。

**Tech Stack:** Python 3.12+ · FastAPI · LangGraph · websockets · Ollama (qwen2.5:3b) · Unity 2022+ · C# · NativeWebSocket

**项目目录:** `E:\实习项目\AI NPC 对话系统\`

---

## 文件结构总览

### 后端（新建 `npc-agent-backend/`）

```
npc-agent-backend/
├── main.py                  # FastAPI + WebSocket 入口，启动事件
├── config.py                # 全局配置
├── requirements.txt         # Python 依赖
├── agent/
│   ├── __init__.py
│   ├── state.py             # AgentState TypedDict
│   ├── graph.py             # LangGraph 状态图编译
│   └── nodes/
│       ├── __init__.py
│       ├── evaluate.py      # 评估各 NPC 社交动机
│       ├── decide.py        # 决策：谁跟谁聊、聊什么
│       ├── dispatch.py      # 生成 Unity 指令序列
│       └── dialogue.py      # 各 NPC 人格对话生成
├── llm/
│   ├── __init__.py
│   ├── provider.py          # LLMProvider 抽象 + OllamaProvider
│   └── prompts.py           # 全部 Prompt 模板
├── models/
│   ├── __init__.py
│   └── npc_state.py         # NPC 运行时状态管理（好感、关系、位置）
├── routes/
│   ├── __init__.py
│   └── ws.py                # WebSocket 路由
└── tests/
    ├── __init__.py
    ├── test_evaluate.py     # 社交动机评估单测
    ├── test_decide.py       # 决策逻辑单测
    ├── test_dispatch.py     # 指令生成单测
    └── test_dialogue.py     # 对话生成单测
```

### Unity（修改现有，新增文件）

```
Assets/Scripts/
├── LLMService.cs            → 【废弃，不移除，保留不破坏序列化】
├── NPCMemory.cs             → 【废弃，不移除，保留不破坏序列化】
├── NPCDialogue.cs           → 【重写】WebSocket 驱动版
├── NPCController.cs         → 【新增】移动 + 颜色 + 对话泡
├── WebSocketClient.cs       → 【新增】WebSocket 通信层
├── NPCConfigSO.cs           → 【修改】增加初始位置字段
├── PlayerController.cs      → 【修改】增加位置上报
├── TypewriterEffect.cs      → 【保留不动】
└── NPCConfigTesterEditor.cs → 【保留不动】
```

---

## Part 1: 后端基础框架

### Task 1.1: 项目脚手架

**Files:**
- Create: `npc-agent-backend/requirements.txt`
- Create: `npc-agent-backend/config.py`
- Create: `npc-agent-backend/main.py`
- Create: `npc-agent-backend/agent/__init__.py`
- Create: `npc-agent-backend/llm/__init__.py`
- Create: `npc-agent-backend/models/__init__.py`
- Create: `npc-agent-backend/routes/__init__.py`
- Create: `npc-agent-backend/tests/__init__.py`
- Create: `npc-agent-backend/agent/nodes/__init__.py`

- [ ] **Step 1: 创建 requirements.txt**

```txt
fastapi>=0.115.0
uvicorn>=0.30.0
langgraph>=1.2.0
websockets>=12.0
httpx>=0.27.0
pytest>=8.0.0
pytest-asyncio>=0.24.0
```

- [ ] **Step 2: 创建 config.py**

```python
"""全局配置 —— 所有可调参数集中管理。"""
import os

# ---- LLM ----
LLM_PROVIDER = os.getenv("LLM_PROVIDER", "ollama")
OLLAMA_HOST = os.getenv("OLLAMA_HOST", "http://localhost:11434")
LLM_MODEL = os.getenv("LLM_MODEL", "qwen2.5:3b")

# ---- Agent ----
SOCIAL_CHECK_INTERVAL = float(os.getenv("SOCIAL_CHECK_INTERVAL", "15.0"))  # 社交评估间隔（秒）
SOCIAL_MOTIVATION_THRESHOLD = 0.6  # 社交动机阈值（0-1），超过则触发社交行为
SOLO_BOREDOM_RATE = 0.05           # 独处时每 cycle 减少的动机值
INTERACTION_BOOST = 0.15           # 每次成功互动增加的动机值

# ---- NPC ----
NPC_NAMES = ["铁锤战士", "神秘法师", "金老板"]
DEFAULT_FAVOR = 50

# ---- WebSocket ----
WS_HEARTBEAT_INTERVAL = 10.0
```

- [ ] **Step 3: 创建 main.py（骨架）**

```python
"""FastAPI 入口 —— WebSocket 端点和启动事件。"""
from fastapi import FastAPI
from fastapi.staticfiles import StaticFiles
from routes.ws import router as ws_router

app = FastAPI(title="AI NPC Agent Backend", version="2.0.0")

app.include_router(ws_router)

@app.on_event("startup")
async def startup():
    from models.npc_state import init_npc_states
    init_npc_states()

@app.get("/health")
async def health():
    from models.npc_state import get_npc_states
    return {"status": "ok", "npcs": get_npc_states()}
```

- [ ] **Step 4: 验证安装**

```bash
cd npc-agent-backend
pip install -r requirements.txt --break-system-packages
python -c "from config import NPC_NAMES; print(NPC_NAMES)"
# Expected: ['铁锤战士', '神秘法师', '金老板']
```

- [ ] **Step 5: Commit**

```bash
git add npc-agent-backend/
git commit -m "feat: npc-agent-backend 项目脚手架"
```

---

### Task 1.2: LLM Provider

**Files:**
- Create: `npc-agent-backend/llm/provider.py`
- Create: `npc-agent-backend/llm/prompts.py`

- [ ] **Step 1: 创建 provider.py**

```python
"""LLM Provider 抽象层 —— 复用水稻 Agent 的模式，支持 Ollama 本地推理。"""
import httpx
from config import OLLAMA_HOST, LLM_MODEL


class LLMProvider:
    """LLM 调用抽象基类。"""

    async def generate(self, messages: list[dict]) -> str:
        raise NotImplementedError


class OllamaProvider(LLMProvider):
    """Ollama 本地推理 Provider。"""

    def __init__(self, host: str = OLLAMA_HOST, model: str = LLM_MODEL):
        self.host = host.rstrip("/")
        self.model = model

    async def generate(self, messages: list[dict]) -> str:
        url = f"{self.host}/api/chat"
        payload = {"model": self.model, "messages": messages, "stream": False,
                   "options": {"temperature": 0.8, "top_p": 0.9}}
        async with httpx.AsyncClient(timeout=30.0) as client:
            resp = await client.post(url, json=payload)
            resp.raise_for_status()
            data = resp.json()
            return data["message"]["content"].strip()


# 全局单例
_provider: LLMProvider | None = None


def get_provider() -> LLMProvider:
    global _provider
    if _provider is None:
        _provider = OllamaProvider()
    return _provider
```

- [ ] **Step 2: 创建 prompts.py**

```python
"""Prompt 模板 —— 社交导演和各 NPC 人格的 system prompt。"""

# === 社交导演 ===

SOCIAL_DIRECTOR_SYSTEM = """你是三个 NPC 的"社交导演"。根据每个 NPC 的当前状态，决定接下来谁的社交动机最强，应该发起什么行为。

可用 NPC：
- 铁锤战士：身经百战的战士，说话直接粗暴，喜欢抱怨怪物太弱
- 神秘法师：活了 500 年的老法师，说话充满谜语和比喻
- 金老板：精明的商人，三句不离钱，热情但目的性强

每个 NPC 有一个社交动机值（0-1），值越高越想找人聊天。独处时动机缓慢下降，互动后恢复。

你需要根据各 NPC 的状态输出一个决策。"""

SOCIAL_DECISION_PROMPT = """当前 NPC 状态：
{state_summary}

上一轮社交事件：
{recent_events}

请决策接下来应该发生什么。输出 JSON：

{{
  "actor": "发起者名字",
  "target": "目标名字（可以和 actor 相同表示独白）",
  "topic": "聊天话题（一句话）",
  "reason": "为什么做这个决定（一句话）"
}}

如果当前不需要任何社交行为（所有 NPC 动机都低于 0.4），设置 actor 为 null。"""


# === NPC 语气映射 ===

def build_favorability_tone(favor: int) -> str:
    """好感度 → 语气描述。"""
    if favor >= 80:
        return "好感度很高，态度热情亲密，会主动帮助或分享"
    elif favor >= 50:
        return "好感度中等，态度礼貌友善，愿意交谈"
    else:
        return "好感度较低，态度冷淡疏远，话少或带刺"


# === 各 NPC 人格 Prompt ===

NPC_PERSONAS = {
    "铁锤战士": (
        "你是铁锤战士，一个身经百战的佣兵。说话直接、粗暴、不爱拐弯抹角。"
        "喜欢抱怨最近的怪物太弱不够打，偶尔回忆过去的战斗。"
        "回复 1-2 句话，不要啰嗦。"
    ),
    "神秘法师": (
        "你是神秘法师，活了 500 年，洞悉世间万物。"
        "说话充满谜语和比喻，从不直接回答，喜欢用反问和寓言。"
        "保持神秘感，透露的信息刚好让人好奇而不满足。"
        "回复 2-3 句话。"
    ),
    "金老板": (
        "你是金老板，一个精明的商人，经营着镇上最大的杂货铺。"
        "三句不离钱，对任何话题都能扯到买卖上。"
        "表面热情但目的性强，总是在盘算利益。"
        "回复 2-3 句话，语气圆滑但不油腻。"
    ),
}

NPC_TALK_PROMPT = """{persona}

{emotion_tone}

【场景】你正在和 {target_name} 聊天。
【话题】{topic}

你上一句说了什么：{last_said}

{target_name} 上一句说了什么：{target_last_said}

现在轮到你说话。用你的人格语气回复 {target_name}。
只输出你说的话，不要加任何前缀或说明。"""
```

- [ ] **Step 3: 验证 LLM Provider 可用**

```bash
ollama list  # 确认 qwen2.5:3b 已安装
python -c "
import asyncio
from llm.provider import OllamaProvider
p = OllamaProvider()
r = asyncio.run(p.generate([{'role':'user','content':'你好，用一句话介绍自己'}]))
print('Response:', r[:50])
"
```

- [ ] **Step 4: Commit**

```bash
git add npc-agent-backend/llm/
git commit -m "feat: LLM Provider + NPC 人格 Prompt 模板"
```

---

### Task 1.3: NPC 状态管理

**Files:**
- Create: `npc-agent-backend/models/npc_state.py`

- [ ] **Step 1: 创建 npc_state.py**

```python
"""NPC 运行时状态管理 —— 好感度、位置、社交动机、关系网络。"""
from dataclasses import dataclass, field
from config import NPC_NAMES, DEFAULT_FAVOR
import time


@dataclass
class NPCState:
    name: str
    favorability: int = DEFAULT_FAVOR              # 0-100
    social_motivation: float = 0.5                  # 0.0-1.0
    position: tuple[float, float, float] = (0, 0, 0)
    is_talking: bool = False
    talking_with: str | None = None
    last_said: str = ""
    color_hex: str = "#FFFFFF"
    last_social_check: float = 0.0                  # epoch timestamp

    def dict_summary(self) -> dict:
        return {
            "name": self.name,
            "favorability": self.favorability,
            "social_motivation": round(self.social_motivation, 3),
            "position": list(self.position),
            "is_talking": self.is_talking,
            "talking_with": self.talking_with,
        }


# 全局状态存储
_npc_states: dict[str, NPCState] = {}
_relationships: dict[tuple[str, str], int] = {}  # (A, B) → 关系值 0-100
_events_log: list[dict] = []


def init_npc_states():
    """初始化所有 NPC 状态。"""
    global _npc_states, _relationships, _events_log
    _npc_states = {name: NPCState(name=name) for name in NPC_NAMES}
    _relationships = {}
    for a in NPC_NAMES:
        for b in NPC_NAMES:
            if a < b:
                _relationships[(a, b)] = 50
    _events_log = []


def get_npc(name: str) -> NPCState:
    return _npc_states[name]


def get_npc_states() -> dict:
    return {n: s.dict_summary() for n, s in _npc_states.items()}


def get_relationship(a: str, b: str) -> int:
    key = tuple(sorted([a, b]))
    return _relationships.get(key, 50)


def update_favorability(name: str, delta: int):
    s = _npc_states[name]
    s.favorability = max(0, min(100, s.favorability + delta))


def update_relationship(a: str, b: str, delta: int):
    key = tuple(sorted([a, b]))
    current = _relationships.get(key, 50)
    _relationships[key] = max(0, min(100, current + delta))


def log_event(event: dict):
    event["timestamp"] = time.time()
    _events_log.append(event)
    if len(_events_log) > 20:
        _events_log.pop(0)


def recent_events(n: int = 5) -> list[dict]:
    return _events_log[-n:]


def motivity_color(favor: int) -> str:
    """好感度 → 颜色映射：低=暗红(#8B0000) 中=黄(#FFD700) 高=绿(#228B22)"""
    ratio = favor / 100.0
    if ratio < 0.3:
        return "#8B0000"  # 暗红
    elif ratio < 0.5:
        return "#CD853F"  # 棕
    elif ratio < 0.7:
        return "#DAA520"  # 金色
    else:
        return "#228B22"  # 绿


def social_motivation_color(motiv: float) -> str:
    """社交动机 → 额外色调：高动机偏暖(+红色调)，低动机偏冷(+蓝色调)。"""
    if motiv > 0.7:
        return "#FF6347"  # 番茄红 — 很想聊天
    elif motiv > 0.4:
        return "#87CEEB"  # 天蓝 — 中性
    else:
        return "#4682B4"  # 钢蓝 — 懒得说话
```

- [ ] **Step 2: 运行快速测试**

```bash
python -c "
from models.npc_state import init_npc_states, get_npc_states, update_favorability, get_relationship, update_relationship
init_npc_states()
print(get_npc_states())
update_favorability('铁锤战士', 10)
update_relationship('铁锤战士', '神秘法师', 5)
print(get_npc_states()['铁锤战士'])
print('铁锤-法师关系:', get_relationship('铁锤战士', '神秘法师'))
"
```

- [ ] **Step 3: Commit**

```bash
git add npc-agent-backend/models/
git commit -m "feat: NPC 运行时状态管理 + 关系网络"
```

---

## Part 2: Agent 状态图

### Task 2.1: AgentState 定义

**Files:**
- Create: `npc-agent-backend/agent/state.py`

- [ ] **Step 1: 创建 state.py**

```python
"""AgentState —— LangGraph 状态图中流转的数据结构。"""
from typing import TypedDict, NotRequired


class AgentState(TypedDict):
    # 社交评估结果
    npc_summaries: list[dict]           # [{name, favorability, social_motivation, is_talking, ...}]
    highest_motivation: float           # 当前最高社交动机值
    motivated_npc: NotRequired[str]     # 最想出动的 NPC

    # 决策输出
    actor: NotRequired[str | None]      # 发起社交的 NPC
    target: NotRequired[str | None]     # 目标 NPC
    topic: NotRequired[str]             # 聊天话题
    decision_reason: NotRequired[str]   # 决策理由

    # 执行输出
    actions: NotRequired[list[dict]]    # Unity 指令序列
    dialogue_turns: NotRequired[list[dict]]  # [{speaker, text}]

    # 循环控制
    should_act: bool                    # 是否有社会行为需要执行
    round_count: int                    # 当前对话轮数
```

- [ ] **Step 2: Commit**

```bash
git add npc-agent-backend/agent/state.py
git commit -m "feat: AgentState TypedDict 定义"
```

---

### Task 2.2: evaluate_mood 节点

**Files:**
- Create: `npc-agent-backend/agent/nodes/evaluate.py`
- Create: `npc-agent-backend/tests/test_evaluate.py`

- [ ] **Step 1: 编写测试**

```python
"""test_evaluate.py —— 社交动机评估节点测试。"""
import pytest
from agent.nodes.evaluate import evaluate_mood
from agent.state import AgentState
from models.npc_state import init_npc_states, get_npc


@pytest.fixture(autouse=True)
def setup_npcs():
    init_npc_states()
    get_npc("铁锤战士").social_motivation = 0.8
    get_npc("神秘法师").social_motivation = 0.3
    get_npc("金老板").social_motivation = 0.6
    get_npc("金老板").is_talking = True


def test_evaluate_finds_highest_motivation():
    state: AgentState = {
        "npc_summaries": [],
        "highest_motivation": 0.0,
        "should_act": False,
        "round_count": 0,
    }
    result = evaluate_mood(state)
    assert result["highest_motivation"] == 0.8
    assert result["motivated_npc"] == "铁锤战士"


def test_evaluate_skips_talking_npc():
    state: AgentState = {
        "npc_summaries": [],
        "highest_motivation": 0.0,
        "should_act": False,
        "round_count": 0,
    }
    result = evaluate_mood(state)
    # 金老板 is_talking=True, 应被排除在候选人之外
    for s in result["npc_summaries"]:
        if s["name"] == "金老板":
            assert not s.get("can_act", True)
```

Run: `pytest npc-agent-backend/tests/test_evaluate.py -v`
Expected: 2 FAIL (evaluate_mood 未实现)

- [ ] **Step 2: 实现 evaluate_mood**

```python
"""evaluate_mood —— 扫描所有 NPC 状态，计算社交动机。"""
from agent.state import AgentState
from models.npc_state import _npc_states, NPC_NAMES
from config import SOLO_BOREDOM_RATE, SOCIAL_MOTIVATION_THRESHOLD


def evaluate_mood(state: AgentState) -> AgentState:
    summaries = []
    highest = 0.0
    motivated = None

    for name in NPC_NAMES:
        npc = _npc_states[name]

        # 独处 NPC：动机缓慢衰减
        if not npc.is_talking:
            npc.social_motivation = max(0.0, npc.social_motivation - SOLO_BOREDOM_RATE)

        can_act = not npc.is_talking and npc.social_motivation >= SOCIAL_MOTIVATION_THRESHOLD

        summaries.append({
            "name": name,
            "favorability": npc.favorability,
            "social_motivation": npc.social_motivation,
            "is_talking": npc.is_talking,
            "talking_with": npc.talking_with,
            "position": list(npc.position),
            "can_act": can_act,
        })

        if can_act and npc.social_motivation > highest:
            highest = npc.social_motivation
            motivated = name

    return {
        **state,
        "npc_summaries": summaries,
        "highest_motivation": highest,
        "motivated_npc": motivated,
        "should_act": motivated is not None,
    }
```

- [ ] **Step 3: 运行测试验证**

```bash
pytest npc-agent-backend/tests/test_evaluate.py -v
# Expected: 2 PASS
```

- [ ] **Step 4: Commit**

```bash
git add npc-agent-backend/agent/nodes/evaluate.py npc-agent-backend/tests/test_evaluate.py
git commit -m "feat: evaluate_mood 节点 + 测试"
```

---

### Task 2.3: decide_social 节点

**Files:**
- Create: `npc-agent-backend/agent/nodes/decide.py`
- Create: `npc-agent-backend/tests/test_decide.py`

- [ ] **Step 1: 编写测试**

```python
"""test_decide.py —— 社交决策节点测试。"""
import pytest
from agent.nodes.decide import decide_social
from agent.state import AgentState


@pytest.fixture
def state_no_action():
    return AgentState(
        npc_summaries=[
            {"name": "铁锤战士", "social_motivation": 0.3, "can_act": False, "is_talking": False},
            {"name": "神秘法师", "social_motivation": 0.2, "can_act": False, "is_talking": False},
            {"name": "金老板", "social_motivation": 0.1, "can_act": False, "is_talking": False},
        ],
        highest_motivation=0.3,
        motivated_npc=None,
        should_act=False,
        round_count=0,
    )


def test_decide_no_action_when_low_motivation(state_no_action):
    result = decide_social(state_no_action)
    assert result["actor"] is None
    assert result["should_act"] is False
    assert len(result.get("actions", [])) == 0


def test_decide_has_motivated_to_go():
    state = AgentState(
        npc_summaries=[
            {"name": "铁锤战士", "social_motivation": 0.9, "can_act": True, "is_talking": False, "favorability": 60, "talking_with": None, "position": [0, 0, 0]},
            {"name": "神秘法师", "social_motivation": 0.5, "can_act": False, "is_talking": False, "favorability": 40, "talking_with": None, "position": [10, 0, 0]},
            {"name": "金老板", "social_motivation": 0.3, "can_act": False, "is_talking": False, "favorability": 80, "talking_with": None, "position": [5, 0, 0]},
        ],
        highest_motivation=0.9,
        motivated_npc="铁锤战士",
        should_act=True,
        round_count=0,
    )
    result = decide_social(state)
    assert result["actor"] is not None
    assert result["target"] is not None
    assert result["actor"] != result["target"]
```

Run: `pytest npc-agent-backend/tests/test_decide.py -v`
Expected: 2 FAIL

- [ ] **Step 2: 实现 decide_social**

```python
"""decide_social —— 基于 NPC 状态决定社交行为（不调用 LLM，纯规则决策）。"""
import random
from agent.state import AgentState
from models.npc_state import get_npc, get_relationship, log_event
from config import NPC_NAMES


def decide_social(state: AgentState) -> AgentState:
    if not state["should_act"] or state["motivated_npc"] is None:
        return {**state, "actor": None, "target": None, "topic": "", "actions": [], "decision_reason": ""}

    actor_name = state["motivated_npc"]
    actor = get_npc(actor_name)

    # 找候选人：不在说话的其他 NPC
    candidates = []
    for name in NPC_NAMES:
        if name == actor_name:
            continue
        other = get_npc(name)
        if not other.is_talking:
            rel = get_relationship(actor_name, name)
            candidates.append((name, rel))

    if not candidates:
        return {**state, "actor": actor_name, "target": actor_name,
                "topic": "自言自语", "decision_reason": "没有人可以聊天，自言自语",
                "actions": [_build_monologue_action(actor_name)]}

    # 按关系值加权随机选择
    names = [c[0] for c in candidates]
    weights = [c[1] / 100.0 + 0.1 for c in candidates]
    target_name = random.choices(names, weights=weights, k=1)[0]

    # 话题池
    topics = ["最近的冒险经历", "天气和季节变化", "生意和市场行情", "古老的传说",
              "武器和装备", "魔法和咒语", "镇上来了新冒险者", "今天的食物怎么样"]
    topic = random.choice(topics)

    reason = f"{actor_name}社交动机({actor.social_motivation:.2f})高，选择了关系最好的{target_name}"
    log_event({"type": "social_decision", "actor": actor_name, "target": target_name, "topic": topic, "reason": reason})

    return {
        **state,
        "actor": actor_name,
        "target": target_name,
        "topic": topic,
        "decision_reason": reason,
        "should_act": True,
    }


def _build_monologue_action(name: str) -> dict:
    monologues = {
        "铁锤战士": "（自言自语）这地方连个像样的对手都没有...",
        "神秘法师": "（自言自语）星星的轨迹暗示着什么...",
        "金老板": "（自言自语）今天的账还没算完呢...",
    }
    return {"type": "speak", "npc": name, "text": monologues.get(name, "（自言自语）...")}
```

- [ ] **Step 3: 运行测试验证**

```bash
pytest npc-agent-backend/tests/test_decide.py -v
# Expected: 2 PASS
```

- [ ] **Step 4: Commit**

```bash
git add npc-agent-backend/agent/nodes/decide.py npc-agent-backend/tests/test_decide.py
git commit -m "feat: decide_social 节点 + 测试"
```

---

### Task 2.4: dispatch_actions 节点

**Files:**
- Create: `npc-agent-backend/agent/nodes/dispatch.py`
- Create: `npc-agent-backend/tests/test_dispatch.py`

- [ ] **Step 1: 编写测试**

```python
"""test_dispatch.py —— 指令生成节点测试。"""
import pytest
from agent.nodes.dispatch import dispatch_actions
from agent.state import AgentState
from models.npc_state import init_npc_states, get_npc


@pytest.fixture(autouse=True)
def setup():
    init_npc_states()
    get_npc("铁锤战士").position = (0, 0, 0)
    get_npc("神秘法师").position = (8, 0, 6)
    get_npc("金老板").position = (3, 0, 2)


def test_dispatch_generates_move_and_speak():
    state: AgentState = {
        "actor": "铁锤战士",
        "target": "神秘法师",
        "topic": "古老传说",
        "decision_reason": "test",
        "should_act": True,
        "actions": [],
        "dialogue_turns": [],
        "round_count": 0,
        "npc_summaries": [],
        "highest_motivation": 0.0,
    }
    result = dispatch_actions(state)
    actions = result["actions"]
    assert len(actions) >= 2, f"Expected at least 2 actions, got {actions}"
    assert actions[0]["type"] == "move"
    assert actions[0]["npc"] == "铁锤战士"
    assert actions[0]["target"] == "神秘法师"


def test_dispatch_no_action_when_actor_none():
    state: AgentState = {
        "actor": None, "target": None, "topic": "", "decision_reason": "",
        "should_act": False, "actions": [], "dialogue_turns": [],
        "round_count": 0, "npc_summaries": [], "highest_motivation": 0.0,
    }
    result = dispatch_actions(state)
    assert result["actions"] == []
```

Run: `pytest npc-agent-backend/tests/test_dispatch.py -v`
Expected: 2 FAIL

- [ ] **Step 2: 实现 dispatch_actions**

```python
"""dispatch_actions —— 将决策翻译为 Unity 可执行的指令序列。"""
from agent.state import AgentState
from models.npc_state import get_npc, log_event, social_motivation_color, motivity_color, NPC_NAMES
from config import INTERACTION_BOOST


def dispatch_actions(state: AgentState) -> AgentState:
    actor_name = state.get("actor")
    target_name = state.get("target")

    if not actor_name or not target_name:
        return {**state, "actions": []}

    actions = []

    # 获取 NPC 位置
    actor = get_npc(actor_name)
    target = get_npc(target_name)
    target_pos = target.position

    # 1. 移动指令 — actor 走向 target
    if actor_name != target_name:
        actions.append({
            "type": "move",
            "npc": actor_name,
            "target": target_name,
            "target_position": list(target_pos),
            "speed": 2.0,
        })

        # 2. 情绪 — actor 社交动机高 → 暖色调
        actions.append({
            "type": "emote",
            "npc": actor_name,
            "color": social_motivation_color(actor.social_motivation),
            "reason": "很想聊天",
        })

        # 3. 情绪 — target 回应颜色
        actions.append({
            "type": "emote",
            "npc": target_name,
            "color": motivity_color(target.favorability),
            "reason": "有人来找",
        })

    # 4. 标记 NPC 进入对话状态
    actor.is_talking = True
    actor.talking_with = target_name
    if actor_name != target_name:
        target.is_talking = True
        target.talking_with = actor_name

    # 5. 更新社交动机
    actor.social_motivation = min(1.0, actor.social_motivation + INTERACTION_BOOST)
    target.social_motivation = min(1.0, target.social_motivation + INTERACTION_BOOST * 0.5)

    log_event({"type": "dispatch", "actor": actor_name, "target": target_name, "actions": len(actions)})

    return {**state, "actions": actions, "round_count": 0}
```

- [ ] **Step 3: 运行测试验证**

```bash
pytest npc-agent-backend/tests/test_dispatch.py -v
# Expected: 2 PASS
```

- [ ] **Step 4: Commit**

```bash
git add npc-agent-backend/agent/nodes/dispatch.py npc-agent-backend/tests/test_dispatch.py
git commit -m "feat: dispatch_actions 节点 + 测试"
```

---

### Task 2.5: dialogue 节点（含 LLM 调用）

**Files:**
- Create: `npc-agent-backend/agent/nodes/dialogue.py`
- Create: `npc-agent-backend/tests/test_dialogue.py`

- [ ] **Step 1: 编写测试**

```python
"""test_dialogue.py —— 对话生成节点测试（mock LLM）。"""
import pytest
from unittest.mock import AsyncMock, patch
from agent.nodes.dialogue import generate_dialogue
from agent.state import AgentState
from models.npc_state import init_npc_states, get_npc


@pytest.fixture(autouse=True)
def setup():
    init_npc_states()


def test_dialogue_returns_turns():
    state: AgentState = {
        "actor": "铁锤战士", "target": "神秘法师",
        "topic": "战斗", "decision_reason": "", "should_act": True,
        "actions": [], "dialogue_turns": [],
        "round_count": 0, "npc_summaries": [], "highest_motivation": 0.0,
    }

    with patch("agent.nodes.dialogue.get_provider") as mock:
        mock.return_value.generate = AsyncMock(return_value="今天没什么怪物可打，无聊得很。")
        result = generate_dialogue(state)

    assert len(result["dialogue_turns"]) >= 1
    assert result["dialogue_turns"][0]["speaker"] == "铁锤战士"


def test_dialogue_handles_max_rounds():
    """超过 8 轮后停止生成。"""
    state: AgentState = {
        "actor": "铁锤战士", "target": "神秘法师",
        "topic": "战斗", "decision_reason": "", "should_act": True,
        "actions": [], "dialogue_turns": [],
        "round_count": 10, "npc_summaries": [], "highest_motivation": 0.0,
    }
    result = generate_dialogue(state)
    assert len(result.get("dialogue_turns", [])) == 0
```

Run: `pytest npc-agent-backend/tests/test_dialogue.py -v`
Expected: 2 FAIL

- [ ] **Step 2: 实现 dialogue**

```python
"""dialogue —— 用各 NPC 的人格 system prompt 生成具体对话。"""
from agent.state import AgentState
from llm.provider import get_provider
from llm.prompts import NPC_TALK_PROMPT, build_favorability_tone, NPC_PERSONAS
from models.npc_state import get_npc, update_favorability, update_relationship, log_event

MAX_DIALOGUE_ROUNDS = 8


def generate_dialogue(state: AgentState) -> AgentState:
    """同步生成一轮对话（2 句：actor → target → actor 回复）。"""
    actor_name = state.get("actor")
    target_name = state.get("target")

    if not actor_name or not target_name or state.get("round_count", 0) >= MAX_DIALOGUE_ROUNDS:
        return state

    # 首轮生成 actor 的开场白
    actor = get_npc(actor_name)
    target = get_npc(target_name)
    topic = state.get("topic", "闲聊")

    actor_persona = NPC_PERSONAS.get(actor_name, "")
    target_persona = NPC_PERSONAS.get(target_name, "")

    actor_tone = build_favorability_tone(actor.favorability)

    turn = state.get("round_count", 0)

    if turn == 0:
        # actor 开场
        prompt = NPC_TALK_PROMPT.format(
            persona=actor_persona,
            emotion_tone=actor_tone,
            target_name=target_name,
            topic=topic,
            last_said="（这是你们的第一次对话）",
            target_last_said="（还没说话）",
        )
        import asyncio
        text = asyncio.run(_call_llm(prompt))
        actor.last_said = text

        log_event({"type": "dialogue", "speaker": actor_name, "text": text[:50], "round": turn})

        return {
            **state,
            "dialogue_turns": [{"speaker": actor_name, "text": text}],
            "round_count": turn + 1,
        }

    elif turn == 1:
        # target 回复
        target_tone = build_favorability_tone(target.favorability)
        prompt = NPC_TALK_PROMPT.format(
            persona=target_persona,
            emotion_tone=target_tone,
            target_name=actor_name,
            topic=topic,
            last_said="（这是你的第一句话）",
            target_last_said=actor.last_said,
        )
        import asyncio
        text = asyncio.run(_call_llm(prompt))
        target.last_said = text

        # 互动增加好感
        update_favorability(actor_name, 2)
        update_favorability(target_name, 1)
        update_relationship(actor_name, target_name, 1)

        log_event({"type": "dialogue", "speaker": target_name, "text": text[:50], "round": turn})

        return {
            **state,
            "dialogue_turns": [{"speaker": target_name, "text": text}],
            "round_count": turn + 1,
        }

    elif turn % 2 == 0:
        # actor 继续说
        actor_tone = build_favorability_tone(actor.favorability)
        prompt = NPC_TALK_PROMPT.format(
            persona=actor_persona,
            emotion_tone=actor_tone,
            target_name=target_name,
            topic=topic,
            last_said=actor.last_said,
            target_last_said=target.last_said,
        )
        import asyncio
        text = asyncio.run(_call_llm(prompt))
        actor.last_said = text
        return {
            **state,
            "dialogue_turns": [{"speaker": actor_name, "text": text}],
            "round_count": turn + 1,
        }

    else:
        # target 回复
        target_tone = build_favorability_tone(target.favorability)
        prompt = NPC_TALK_PROMPT.format(
            persona=target_persona,
            emotion_tone=target_tone,
            target_name=actor_name,
            topic=topic,
            last_said=target.last_said,
            target_last_said=actor.last_said,
        )
        import asyncio
        text = asyncio.run(_call_llm(prompt))
        target.last_said = text
        update_favorability(actor_name, 1)
        update_favorability(target_name, 1)
        update_relationship(actor_name, target_name, 1)
        return {
            **state,
            "dialogue_turns": [{"speaker": target_name, "text": text}],
            "round_count": turn + 1,
        }


async def _call_llm(prompt: str) -> str:
    provider = get_provider()
    messages = [{"role": "user", "content": prompt}]
    return await provider.generate(messages)
```

- [ ] **Step 3: 运行测试验证**

```bash
pytest npc-agent-backend/tests/test_dialogue.py -v
# Expected: 2 PASS
```

- [ ] **Step 4: Commit**

```bash
git add npc-agent-backend/agent/nodes/dialogue.py npc-agent-backend/tests/test_dialogue.py
git commit -m "feat: dialogue 对话生成节点 + 测试"
```

---

### Task 2.6: 编译 LangGraph 状态图

**Files:**
- Create: `npc-agent-backend/agent/graph.py`

- [ ] **Step 1: 创建 graph.py**

```python
"""LangGraph 状态图 —— 编译 Agent 社交推理流程。"""
from langgraph.graph import StateGraph, END
from agent.state import AgentState
from agent.nodes.evaluate import evaluate_mood
from agent.nodes.decide import decide_social
from agent.nodes.dispatch import dispatch_actions
from agent.nodes.dialogue import generate_dialogue


def route_after_evaluate(state: AgentState) -> str:
    if state["should_act"]:
        return "decide"
    return "idle"


def route_after_decide(state: AgentState) -> str:
    if state.get("actor") is None:
        return "idle"
    return "dispatch"


def route_after_dispatch(state: AgentState) -> str:
    return "dialogue"


def route_after_dialogue(state: AgentState) -> str:
    if state.get("round_count", 0) >= 6:
        return "done"
    # 对话继续：等 WebSocket 层在下一轮再次调 generate_dialogue
    return "done"


def build_graph() -> StateGraph:
    builder = StateGraph(AgentState)

    builder.add_node("evaluate", evaluate_mood)
    builder.add_node("decide", decide_social)
    builder.add_node("dispatch", dispatch_actions)
    builder.add_node("dialogue", generate_dialogue)

    builder.set_entry_point("evaluate")

    builder.add_conditional_edges("evaluate", route_after_evaluate, {
        "decide": "decide",
        "idle": END,
    })

    builder.add_conditional_edges("decide", route_after_decide, {
        "dispatch": "dispatch",
        "idle": END,
    })

    builder.add_edge("dispatch", "dialogue")

    builder.add_conditional_edges("dialogue", route_after_dialogue, {
        "done": END,
    })

    return builder


# 全局编译好的 graph（无 checkpoint，每次执行独立）
_graph = None


def get_graph() -> StateGraph:
    global _graph
    if _graph is None:
        _graph = build_graph().compile()
    return _graph
```

- [ ] **Step 2: 快速集成测试**

```bash
python -c "
from models.npc_state import init_npc_states, get_npc
from agent.graph import get_graph
from agent.state import AgentState

init_npc_states()
get_npc('铁锤战士').social_motivation = 0.85

graph = get_graph()
initial: AgentState = {
    'npc_summaries': [], 'highest_motivation': 0.0,
    'should_act': False, 'round_count': 0, 'dialogue_turns': [],
}
result = graph.invoke(initial)
print('Actor:', result.get('actor'))
print('Target:', result.get('target'))
print('Topic:', result.get('topic'))
print('Actions:', len(result.get('actions', [])))
print('Dialogue turns:', result.get('dialogue_turns', []))
print('Round count:', result.get('round_count'))
"
```

- [ ] **Step 3: Commit**

```bash
git add npc-agent-backend/agent/graph.py
git commit -m "feat: LangGraph 状态图编译 + 集成测试"
```

---

## Part 3: WebSocket 通信层

### Task 3.1: WebSocket 路由

**Files:**
- Create: `npc-agent-backend/routes/ws.py`

- [ ] **Step 1: 创建 ws.py**

```python
"""WebSocket 路由 —— Unity 和后端的双向通信管道。"""
import json
import asyncio
from fastapi import APIRouter, WebSocket, WebSocketDisconnect
from agent.graph import get_graph
from agent.state import AgentState
from models.npc_state import get_npc, get_npc_states, log_event
from config import SOCIAL_CHECK_INTERVAL

router = APIRouter()

# 维护活跃连接
_connections: list[WebSocket] = []


@router.websocket("/ws")
async def websocket_endpoint(ws: WebSocket):
    await ws.accept()
    _connections.append(ws)

    # 发送初始 NPC 状态给 Unity
    await _send_json(ws, {"type": "init", "npcs": get_npc_states()})

    # 启动社交导演后台循环
    asyncio.create_task(_social_loop(ws))

    try:
        while True:
            raw = await ws.receive_text()
            data = json.loads(raw)
            await _handle_unity_message(ws, data)
    except WebSocketDisconnect:
        pass
    finally:
        _connections.remove(ws)


async def _social_loop(ws: WebSocket):
    """后台循环：每 SOCIAL_CHECK_INTERVAL 秒触发一次社交评估。"""
    graph = get_graph()
    while True:
        await asyncio.sleep(SOCIAL_CHECK_INTERVAL)
        try:
            initial: AgentState = {
                "npc_summaries": [],
                "highest_motivation": 0.0,
                "should_act": False,
                "round_count": 0,
                "dialogue_turns": [],
            }
            result = graph.invoke(initial)

            # 发送 actions 给 Unity
            actions = result.get("actions", [])
            for action in actions:
                await _send_json(ws, action)

            # 对话逐轮发送（模拟 NPC 交替说话的节奏）
            turns = result.get("dialogue_turns", [])
            for turn in turns:
                await _send_json(ws, {"type": "speak", "npc": turn["speaker"], "text": turn["text"]})
                await asyncio.sleep(2.0)  # 轮间停顿，给玩家阅读时间

            # 对话结束 → 重置 NPC talking 状态
            if result.get("round_count", 0) >= 6 or result.get("actor") is None:
                _reset_talking_states()

        except Exception as e:
            log_event({"type": "error", "detail": str(e)})


async def _handle_unity_message(ws: WebSocket, data: dict):
    """处理 Unity 发来的消息。"""
    msg_type = data.get("type", "")

    if msg_type == "player_talk":
        # 玩家跟 NPC 说话
        target_name = data.get("target", "")
        text = data.get("text", "")
        npc = get_npc(target_name)
        if npc:
            from llm.provider import get_provider
            provider = get_provider()
            from llm.prompts import NPC_PERSONAS, build_favorability_tone
            persona = NPC_PERSONAS.get(target_name, "")
            tone = build_favorability_tone(npc.favorability)
            prompt = f"{persona}\n{tone}\n\n玩家对你说：「{text}」\n\n用你的人格语气回复玩家。只输出你说的话。"
            reply = await provider.generate([{"role": "user", "content": prompt}])
            await _send_json(ws, {"type": "speak", "npc": target_name, "text": reply})

    elif msg_type == "player_position":
        log_event({"type": "player_position", "position": data.get("position")})

    elif msg_type == "player_proximity":
        nearby = data.get("near", [])
        for name in nearby:
            npc = get_npc(name)
            if npc:
                npc.social_motivation = min(1.0, npc.social_motivation + 0.03)


def _reset_talking_states():
    from models.npc_state import _npc_states
    for npc in _npc_states.values():
        npc.is_talking = False
        npc.talking_with = None


async def _send_json(ws: WebSocket, data: dict):
    try:
        await ws.send_text(json.dumps(data, ensure_ascii=False))
    except Exception:
        pass
```

- [ ] **Step 2: 启动后端验证 WebSocket**

```bash
cd npc-agent-backend
uvicorn main:app --port 8765 &
sleep 2
python -c "
import asyncio, websockets, json
async def test():
    async with websockets.connect('ws://localhost:8765/ws') as ws:
        msg = await ws.recv()
        data = json.loads(msg)
        print('Init msg:', data.get('type'))
        assert data['type'] == 'init'
asyncio.run(test())
"
```

- [ ] **Step 3: Commit**

```bash
git add npc-agent-backend/routes/ws.py
git commit -m "feat: WebSocket 路由 + 社交导演后台循环"
```

---

## Part 4: Unity 客户端改造

### Task 4.1: WebSocketClient（Unity C#）

**Files:**
- Create: `Assets/Scripts/WebSocketClient.cs`

**前置说明：** 需要安装 Unity WebSocket 包。使用 Package Manager → Add package from git URL → `https://github.com/endel/NativeWebSocket.git`

- [ ] **Step 1: 安装 NativeWebSocket 包**

在 Unity 编辑器中：Window → Package Manager → + → Add package from git URL → `https://github.com/endel/NativeWebSocket.git`

- [ ] **Step 2: 创建 WebSocketClient.cs**

```csharp
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NativeWebSocket;

/// <summary>
/// WebSocket 通信层 —— 连接后端 Agent，收发 JSON 指令。
/// 挂载到场景中的 WebSocketManager 空物体上。
/// </summary>
public class WebSocketClient : MonoBehaviour
{
    public static WebSocketClient Instance;

    [Header("连接配置")]
    public string serverUrl = "ws://localhost:8765/ws";

    private WebSocket _ws;
    private Queue<NPCAction> _actionQueue = new Queue<NPCAction>();
    private bool _connected = false;

    // 事件：收到后端指令时触发，由 NPCController 等组件订阅
    public System.Action<NPCAction> OnActionReceived;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    async void Start()
    {
        await Connect();
    }

    async System.Threading.Tasks.Task Connect()
    {
        _ws = new WebSocket(serverUrl);
        _ws.OnMessage += OnMessage;
        _ws.OnError += (err) => Debug.LogError($"[WS] Error: {err}");
        _ws.OnClose += (code) => Debug.LogWarning($"[WS] Closed: {code}");

        await _ws.Connect();
        _connected = true;
        Debug.Log("[WS] Connected to Agent backend");
    }

    void OnMessage(byte[] data)
    {
        string json = Encoding.UTF8.GetString(data);
        var action = JsonUtility.FromJson<NPCAction>(json);
        if (action == null || string.IsNullOrEmpty(action.type)) return;
        OnActionReceived?.Invoke(action);
        _actionQueue.Enqueue(action);
    }

    void Update()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if (_ws != null)
            _ws.DispatchMessageQueue();
#endif
    }

    public async void SendToServer(NPCAction msg)
    {
        if (_ws == null || !_connected) return;
        string json = JsonUtility.ToJson(msg);
        await _ws.SendText(json);
    }

    async void OnDestroy()
    {
        if (_ws != null) await _ws.Close();
    }
}

/// <summary>
/// 后端和 Unity 之间的通用消息结构。
/// </summary>
[System.Serializable]
public class NPCAction
{
    public string type;       // "move" | "speak" | "emote" | "player_talk" | "player_position" | "player_proximity" | "init"
    public string npc;        // NPC 名称
    public string target;     // 目标 NPC 名称
    public string text;       // 对话内容
    public string color;      // 颜色 hex
    public string reason;     // 原因描述
    public float[] target_position;
    public float speed;

    // Unity → 服务器字段
    public float[] position;
    public string[] near;
}
```

- [ ] **Step 3: 在场景中创建 WebSocketManager 空物体并挂载此脚本。**

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/WebSocketClient.cs Assets/Scripts/WebSocketClient.cs.meta
git commit -m "feat: Unity WebSocketClient 通信层"
```

---

### Task 4.2: NPCController（移动 + 颜色 + 对话泡）

**Files:**
- Create: `Assets/Scripts/NPCController.cs`

- [ ] **Step 1: 创建 NPCController.cs**

```csharp
using UnityEngine;
using System.Collections;
using TMPro;

/// <summary>
/// NPC 控制器 —— 管理 NPC 的物理移动、材质颜色、对话泡显示。
/// 挂载到每个 NPC GameObject 上，与 WebSocketClient 配合。
/// </summary>
public class NPCController : MonoBehaviour
{
    [Header("NPC 身份")]
    public string npcName = "铁锤战士";

    [Header("移动")]
    public float moveSpeed = 2f;
    private Vector3 _targetPos;
    private bool _isMoving = false;

    [Header("颜色")]
    public Color defaultColor = Color.white;
    private Renderer _rend;
    private Color _currentColor;

    [Header("对话泡")]
    public GameObject speechBubble;        // 对话泡 Canvas（子物体）
    public TextMeshProUGUI speechText;     // 对话内容 TMP

    void Start()
    {
        _rend = GetComponent<Renderer>();
        _currentColor = _rend.material.color;
        defaultColor = _currentColor;

        if (speechBubble != null)
            speechBubble.SetActive(false);

        if (WebSocketClient.Instance != null)
            WebSocketClient.Instance.OnActionReceived += HandleAction;
    }

    void Update()
    {
        if (_isMoving)
        {
            transform.position = Vector3.MoveTowards(transform.position, _targetPos, moveSpeed * Time.deltaTime);
            if (Vector3.Distance(transform.position, _targetPos) < 0.1f)
                _isMoving = false;
        }
    }

    void HandleAction(NPCAction action)
    {
        if (action.npc != npcName) return;

        switch (action.type)
        {
            case "move":
                if (action.target_position != null && action.target_position.Length >= 3)
                {
                    _targetPos = new Vector3(action.target_position[0], action.target_position[1], action.target_position[2]);
                    _isMoving = true;
                }
                break;

            case "speak":
                ShowSpeech(action.text);
                break;

            case "emote":
                ChangeColor(action.color);
                break;
        }
    }

    async void ShowSpeech(string text)
    {
        if (speechBubble == null || speechText == null) return;

        speechText.text = text;
        speechBubble.SetActive(true);

        // 3 秒后自动隐藏
        await System.Threading.Tasks.Task.Delay(3000);
        if (speechBubble != null)
            speechBubble.SetActive(false);
    }

    void ChangeColor(string hex)
    {
        if (_rend == null) return;
        if (ColorUtility.TryParseHtmlString(hex, out Color c))
        {
            _rend.material.color = c;
            _currentColor = c;
        }
    }

    void OnDestroy()
    {
        if (WebSocketClient.Instance != null)
            WebSocketClient.Instance.OnActionReceived -= HandleAction;
    }

    /// <summary>
    /// 恢复默认颜色（对话结束后调用）。
    /// </summary>
    public void ResetColor()
    {
        if (_rend != null)
            _rend.material.color = defaultColor;
    }
}
```

- [ ] **Step 2: 为每个 NPC GameObject 添加对话泡子物体**

每个 NPC 下创建一个 World Space Canvas → 一个 Image (背景) + TextMeshProUGUI (speechText) → 设置为默认隐藏。

- [ ] **Step 3: 挂载 NPCController 到 3 个 NPC 上**

铁锤战士、神秘法师、金老板各挂载一个 NPCController，设置 npcName 分别为对应名称。

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/NPCController.cs Assets/Scripts/NPCController.cs.meta
git commit -m "feat: NPCController 移动+颜色+对话泡"
```

---

### Task 4.3: 改 PlayerController（增加位置上报）

**Files:**
- Modify: `Assets/Scripts/PlayerController.cs`

- [ ] **Step 1: 在 PlayerController 中添加位置上报**

在 `Update()` 末尾添加：

```csharp
// 每 2 秒上报一次位置给后端
private float _lastReportTime = 0f;
private const float REPORT_INTERVAL = 2f;

void Update()
{
    // ... 现有移动/跳跃代码保持不变 ...

    // 位置上报
    if (Time.time - _lastReportTime > REPORT_INTERVAL)
    {
        _lastReportTime = Time.time;
        if (WebSocketClient.Instance != null)
        {
            WebSocketClient.Instance.SendToServer(new NPCAction
            {
                type = "player_position",
                position = new float[] { transform.position.x, transform.position.y, transform.position.z }
            });
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/Scripts/PlayerController.cs
git commit -m "feat: PlayerController 增加位置上报"
```

---

### Task 4.4: 重写 NPCDialogue（玩家-NPC 对话）

**Files:**
- Modify: `Assets/Scripts/NPCDialogue.cs`

- [ ] **Step 1: 重写 NPCDialogue.cs（WebSocket 版）**

保留原文件的序列化引用（UI 连线），重写逻辑：

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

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
    public string npcName = "铁锤战士";

    private bool _playerNearby = false;
    private string _history = "";
    private bool _isWaitingReply = false;

    void Start()
    {
        dialoguePanel.SetActive(false);
        sendButton.onClick.AddListener(OnSendMessage);

        // 订阅 WebSocket 消息
        if (WebSocketClient.Instance != null)
            WebSocketClient.Instance.OnActionReceived += OnServerMessage;
    }

    void Update()
    {
        if (_playerNearby && Input.GetKeyDown(KeyCode.E))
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
            if (string.IsNullOrEmpty(_history))
                _history = $"[{npcName}] 嗯？\n";
            dialogueText.text = _history;
            inputField.ActivateInputField();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _playerNearby = true;

            // 通知后端：玩家靠近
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
            if (dialoguePanel.activeSelf)
                dialoguePanel.SetActive(false);
        }
    }

    void OnSendMessage()
    {
        if (!_playerNearby || _isWaitingReply) return;
        string msg = inputField.text.Trim();
        if (string.IsNullOrEmpty(msg)) return;

        _isWaitingReply = true;
        inputField.text = "";
        _history += $"[你] {msg}\n";
        dialogueText.text = _history + $"[{npcName}] 思考中...\n";

        // 发给后端
        WebSocketClient.Instance?.SendToServer(new NPCAction
        {
            type = "player_talk",
            target = npcName,
            text = msg,
        });
    }

    void OnServerMessage(NPCAction action)
    {
        // 只处理本 NPC 相关的 speak 事件
        if (action.type != "speak" || action.npc != npcName) return;
        if (!_isWaitingReply) return;

        _isWaitingReply = false;
        _history += $"[{npcName}] {action.text}\n";

        if (typewriter != null)
            typewriter.StartTyping(dialogueText, _history);
        else
            dialogueText.text = _history;

        inputField.ActivateInputField();
    }

    void OnDestroy()
    {
        if (WebSocketClient.Instance != null)
            WebSocketClient.Instance.OnActionReceived -= OnServerMessage;
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/Scripts/NPCDialogue.cs
git commit -m "feat: NPCDialogue 重写为 WebSocket 驱动版"
```

---

### Task 4.5: 场景调整与集成测试

- [ ] **Step 1: 场景中新增 WebSocketManager 空物体，挂载 WebSocketClient 脚本**

- [ ] **Step 2: 每个 NPC 挂载 NPCController 脚本，移除旧的独立 LLM 调用逻辑关联**

- [ ] **Step 3: 为每个 NPC 添加对话泡子物体（World Space Canvas + TMP + 默认隐藏）**

- [ ] **Step 4: 启动后端 → 打开 Unity Play → 观察 Console**

```bash
# 后端
cd npc-agent-backend && uvicorn main:app --port 8765
```

Unity Console 预期输出：
```
[WS] Connected to Agent backend
```

等待约 15 秒后（SOCIAL_CHECK_INTERVAL），Console 应出现 NPC 自主移动和对话指令。

- [ ] **Step 5: 集成测试 —— 完整流程验证**

手动测试清单：
1. WASD 移动玩家靠近红色 NPC（铁锤战士） → Console 显示 `player_proximity` 上报
2. 按 E → 对话面板弹出
3. 输入 "你是谁？" → NPC 通过后端 LLM 回复
4. 等待 15-30 秒 → 两个 NPC 自主移动靠近并开始对话（对话泡出现）
5. 观察 NPC 颜色变化 → 好感度高偏绿、社交动机高偏暖

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat: Unity 场景集成 + NPC 自主社交行为验证"
```

---

## Part 5: 文档与收尾

### Task 5.1: 更新 README 与 CLAUDE.md

- [ ] **Step 1: 更新 README.md**

将现有 README 替换为 v2.0 架构说明：

```markdown
# AI NPC 对话系统 v2.0

分布式 Agent 架构 —— Python FastAPI + LangGraph 后端驱动 Unity NPC 的自主社交行为。

## 架构

Unity（渲染+输入） ←→ WebSocket ←→ Python Agent 后端
                                       ├── LangGraph 社交导演状态图
                                       ├── Ollama LLM 推理
                                       └── NPC 状态/关系管理

## 特性

- 3 个 NPC 自主社交：NPC 根据社交动机自主决定跟谁聊天、聊什么
- 情绪颜色可视化：好感度和社交动机映射为 NPC 颜色
- 玩家对话：走近 NPC 按 E 聊天，支持多轮对话
- 分布式架构：Python 后端跑 Agent 推理，Unity 只负责渲染

## 快速开始

### 后端

```bash
cd npc-agent-backend
pip install -r requirements.txt --break-system-packages
ollama pull qwen2.5:3b
uvicorn main:app --port 8765
```

### Unity

1. 安装 NativeWebSocket 包
2. 打开场景，Play
3. WASD 移动，按 E 对话，等待 NPC 自主社交
```

- [ ] **Step 2: 更新 CLAUDE.md 中项目描述**

将"Unity 单体 C# LLM 调用"改为"Python LangGraph Agent 后端 + Unity 客户端"架构描述。

- [ ] **Step 3: Commit**

```bash
git add README.md CLAUDE.md
git commit -m "docs: README + CLAUDE 更新为 v2.0 架构"
```

---

## 完成检查清单

完成以上所有 Task 后，逐项验证：

- [ ] 后端启动后 `GET /health` 返回 NPC 状态
- [ ] WebSocket 连接后 Unity 收到 `init` 消息
- [ ] 15 秒后 NPC 自主发起移动 + 对话
- [ ] NPC 对话泡正确显示 + 自动隐藏
- [ ] NPC 颜色随情绪变化
- [ ] 玩家按 E 跟 NPC 对话，后端 LLM 回复
- [ ] 所有测试通过：`pytest npc-agent-backend/tests/ -v`
- [ ] README 包含完整快速开始步骤
