"""FastAPI 入口 —— WebSocket 端点和启动事件。"""
from fastapi import FastAPI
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
