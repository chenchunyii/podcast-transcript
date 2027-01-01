using System.Text.Json;

namespace Podcast.Services.Responses
{
    /// <summary>
    /// Gemini Interactions API 的外層回應，只宣告會用到的欄位。
    /// 反序列化時要搭配 JsonNamingPolicy.SnakeCaseLower。
    /// </summary>
    internal class GeminiInteractionResponse
    {
        /// <summary>completed 才是完整結果。</summary>
        public string? Status { get; set; }
        public string? Model { get; set; }
        public List<GeminiStep>? Steps { get; set; }
        public GeminiUsage? Usage { get; set; }
        public string? Id { get; set; }

        /// <summary>failed 時的原因，格式未確認，所以保留原始 JSON。</summary>
        public JsonElement? Errors { get; set; }
    }

    internal class GeminiStep
    {
        /// <summary>thought 是思考過程，model_output 才是輸出。</summary>
        public string? Type { get; set; }

        /// <summary>thought 沒有這個欄位，會是 null。</summary>
        public List<GeminiContent>? Content { get; set; }
    }

    internal class GeminiContent
    {
        public string? Type { get; set; }
        public string? Text { get; set; }
    }

    internal class GeminiUsage
    {
        public int? TotalInputTokens { get; set; }
        public int? TotalOutputTokens { get; set; }
        public int? TotalThoughtTokens { get; set; }
    }
}
