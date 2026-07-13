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
        payload = {
            "model": self.model,
            "messages": messages,
            "stream": False,
            "options": {"temperature": 0.8, "top_p": 0.9},
        }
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
