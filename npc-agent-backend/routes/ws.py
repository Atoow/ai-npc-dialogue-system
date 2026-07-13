"""WebSocket 路由 —— Unity 和后端的双向通信管道。"""
import json
import asyncio
from fastapi import APIRouter, WebSocket, WebSocketDisconnect
from agent.graph import get_graph
from agent.state import AgentState
from models.npc_state import get_npc, get_npc_states, log_event
from config import SOCIAL_CHECK_INTERVAL

router = APIRouter()

_connections: list[WebSocket] = []


@router.websocket("/ws")
async def websocket_endpoint(ws: WebSocket):
    await ws.accept()
    _connections.append(ws)

    await _send_json(ws, {"type": "init", "npcs": get_npc_states()})

    asyncio.create_task(_social_loop(ws))

    try:
        while True:
            raw = await ws.receive_text()
            data = json.loads(raw)
            await _handle_unity_message(ws, data)
    except WebSocketDisconnect:
        pass
    finally:
        if ws in _connections:
            _connections.remove(ws)


async def _social_loop(ws: WebSocket):
    graph = get_graph()
    while True:
        await asyncio.sleep(SOCIAL_CHECK_INTERVAL)
        try:
            # === 第一步：评估 + 决策 + 指令生成（同步，很快） ===
            initial: AgentState = {
                "npc_summaries": [], "highest_motivation": 0.0,
                "should_act": False, "motivated_npc": None,
                "actor": None, "target": None, "topic": "",
                "decision_reason": "", "actions": [],
                "dialogue_turns": [], "round_count": 0,
            }

            result = _spawn_sync(initial, graph)

            # === 第二步：只发 emote 指令，不发 move（由 NPC 自主决定） ===
            actions = result.get("actions", [])
            for action in actions:
                if action.get("type") == "emote":
                    await _send_json(ws, action)

            # === 第三步：如果无人需要社交，跳过 LLM 调用 ===
            actor_name = result.get("actor")
            target_name = result.get("target")

            if not actor_name or not target_name or not result.get("should_act"):
                _reset_talking_states()
                continue

            # === 第四步：只发 1 句对话，不等待后续 ===
            from llm.provider import get_provider
            from llm.prompts import NPC_PERSONAS, build_favorability_tone, NPC_TALK_PROMPT

            provider = get_provider()
            persona = NPC_PERSONAS.get(actor_name, "")
            tone = build_favorability_tone(get_npc(actor_name).favorability)

            prompt = NPC_TALK_PROMPT.format(
                persona=persona, emotion_tone=tone, target_name=target_name,
                topic=result.get("topic", "闲聊"),
                last_said="（这是你们的第一次对话）", target_last_said="（还没说话）",
            )
            text = await provider.generate([{"role": "user", "content": prompt}])
            await _send_json(ws, {"type": "speak", "npc": actor_name, "text": text})
            log_event({"type": "social_dialogue", "speaker": actor_name, "text": text[:60]})

            _reset_talking_states()

                await asyncio.sleep(3.0)

            _reset_talking_states()

        except Exception as e:
            log_event({"type": "error", "detail": str(e)})


def _spawn_sync(initial, graph):
    """在同步上下文中运行 LangGraph 但跳过 dialogue 节点。

    LangGraph invoke 是同步的。我们只走 evaluate→decide→dispatch，
    dialogue 节点因为 async LLM 调用在事件循环中会冲�