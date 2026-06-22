using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Text;

/// <summary>
/// LLM API 调用服务——项目中所有 AI 对话都通过这个类。
/// 单例模式，全局唯一。支持重试、超时、错误分类。
/// </summary>
public class LLMService : MonoBehaviour
{
    public static LLMService Instance;

    [Header("API 配置")]
    [Tooltip("LLM API Key（DeepSeek / OpenAI / 通义千问 等）")]
    public string apiKey = "sk-替换成你的Key";

    [Tooltip("API 地址（默认 DeepSeek）")]
    public string baseUrl = "https://api.deepseek.com/v1/chat/completions";

    [Tooltip("模型名称")]
    public string model = "deepseek-chat";

    [Header("重试配置")]
    public int maxRetries = 3;
    public float retryDelay = 2f;
    public float timeout = 15f;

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
    /// 发送消息给 AI 并获取回复。
    /// </summary>
    /// <param name="systemPrompt">System Prompt——设定 AI 的人设</param>
    /// <param name="userMessage">玩家说的话</param>
    /// <param name="onReply">回调——收到 AI 回复后执行</param>
    /// <param name="onError">回调——出错时执行（可选）</param>
    public void SendMessage(string systemPrompt, string userMessage,
                            System.Action<string> onReply,
                            System.Action<string> onError = null)
    {
        StartCoroutine(SendWithRetry(systemPrompt, userMessage, 0, onReply, onError));
    }

    IEnumerator SendWithRetry(string systemPrompt, string userMessage,
                              int attempt, System.Action<string> onReply,
                              System.Action<string> onError)
    {
        while (attempt <= maxRetries)
        {
            string json = BuildRequestBody(systemPrompt, userMessage);

            using (UnityWebRequest request = CreateRequest(json))
            {
                request.timeout = (int)timeout;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    string reply = ParseResponse(request.downloadHandler?.text ?? "");
                    onReply?.Invoke(reply);
                    yield break;
                }

                long statusCode = request.responseCode;

                if (CanRetry(statusCode) && attempt < maxRetries)
                {
                    float delay = retryDelay * (attempt + 1);
                    Debug.LogWarning($"API 调用失败 [{statusCode}]，第 {attempt + 1}/{maxRetries} 次重试，{delay}秒后...");
                    attempt++;
                    yield return new WaitForSeconds(delay);
                    // 继续 while 循环，下次迭代重试
                }
                else
                {
                    string errorMsg = GetFriendlyError(statusCode, request.error);
                    Debug.LogError($"API 调用最终失败：{errorMsg}");
                    onError?.Invoke(errorMsg);
                    yield break;
                }
            }
        }
    }

    /// <summary>
    /// 构建 JSON 请求体。
    /// </summary>
    string BuildRequestBody(string systemPrompt, string userMessage)
    {
        var request = new ChatRequest
        {
            model = model,
            messages = new[] {
                new ChatMessage { role = "system", content = systemPrompt },
                new ChatMessage { role = "user", content = userMessage }
            }
        };
        return JsonUtility.ToJson(request);
    }

    [System.Serializable]
    private class ChatRequest
    {
        public string model;
        public ChatMessage[] messages;
    }

    [System.Serializable]
    private class ChatMessage
    {
        public string role;
        public string content;
    }

    /// <summary>
    /// 创建带认证头的 UnityWebRequest。
    /// </summary>
    UnityWebRequest CreateRequest(string json)
    {
        UnityWebRequest request = new UnityWebRequest(baseUrl, "POST");
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Authorization", "Bearer " + apiKey);
        return request;
    }

    /// <summary>
    /// 从 API 返回的 JSON 中提取 message.content 字段。
    /// </summary>
    string ParseResponse(string json)
    {
        // 找 "content":" 的位置
        int start = json.IndexOf("\"content\":\"") + 11;
        if (start < 11)
        {
            Debug.LogError("无法解析 API 响应（未找到 content 字段）：" +
                (json.Length > 300 ? json.Substring(0, 300) : json));
            return "[解析错误]";
        }

        // 找对应的结束引号（处理转义）
        int end = start;
        while (end < json.Length)
        {
            if (json[end] == '"' && (end == 0 || json[end - 1] != '\\'))
                break;
            end++;
        }

        string content;
        if (end >= json.Length)
            content = json.Substring(start);
        else
            content = json.Substring(start, end - start);

        // 反转义（注意顺序：双反斜杠必须最先处理）
        content = content.Replace("\\\\", "\\")
                         .Replace("\\\"", "\"")
                         .Replace("\\n", "\n");
        return content;
    }

    /// <summary>
    /// 判断 HTTP 状态码是否可以重试。
    /// </summary>
    bool CanRetry(long statusCode)
    {
        if (statusCode >= 500 && statusCode < 600) return true; // 服务器错误
        if (statusCode == 429) return true;                      // 限流
        if (statusCode == 0) return true;                        // 网络错误（请求没发出去）
        return false; // 4xx 客户端错误不重试（401/400等）
    }

    /// <summary>
    /// 把错误码转成用户能看懂的话。
    /// </summary>
    string GetFriendlyError(long statusCode, string error)
    {
        if (statusCode == 401)
            return "认证失败，请检查 API Key";
        if (statusCode == 429)
            return "请求太频繁，请稍后再试";
        if (statusCode >= 500 && statusCode < 600)
            return "AI 服务暂时不可用，请稍后再试";
        return $"网络错误 [{statusCode}]：{error}";
    }
}
