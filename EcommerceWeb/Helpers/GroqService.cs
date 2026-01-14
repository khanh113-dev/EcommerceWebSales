using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EcommerceWeb.Helpers
{
    public class GroqService
    {
        private readonly HttpClient _httpClient;

        // model + api key AI
        private const string TEST_MODEL = "llama-3.3-70b-versatile";
        private const string TEST_API_KEY = "";

        public GroqService()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        public async Task<string> GetRecommendation(string userQuery, string productDataForAI)
        {
            var requestUrl = "https://api.groq.com/openai/v1/chat/completions";
           
            var systemMessage = "Bạn là nhân viên bán hàng thân thiện. Dưới đây là list sản phẩm của shop:\n" +
                    productDataForAI +
                    "\nNhiệm vụ: Trả lời ngắn gọn, tự nhiên, không cần nhắc lại ID sản phẩm. Nếu khách hỏi mua, hãy gợi ý nhiệt tình.";
            var requestData = new
            {
                model = TEST_MODEL, // Code sẽ lấy tên model mới từ biến bên trên
                messages = new[]
                {
                    new { role = "system", content = systemMessage },
                    new { role = "user", content = userQuery }
                },
                temperature = 0.5,
                max_tokens = 300
            };

            var jsonContent = JsonSerializer.Serialize(requestData);
            var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {TEST_API_KEY}");

            try
            {
                var response = await _httpClient.PostAsync(requestUrl, httpContent);

                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = await response.Content.ReadAsStringAsync();
                    return $"LỖI GROQ ({response.StatusCode}): {errorBody}";
                }

                var responseString = await response.Content.ReadAsStringAsync();
                var responseObject = JsonSerializer.Deserialize<GroqResponse>(responseString);

                return responseObject?.Choices?[0]?.Message?.Content ?? "AI trả về rỗng.";
            }
            catch (Exception ex)
            {
                return "Lỗi Code: " + ex.Message;
            }
        }
    }

    public class GroqResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice> Choices { get; set; }
    }
    public class Choice
    {
        [JsonPropertyName("message")]
        public Message Message { get; set; }
    }
    public class Message
    {
        [JsonPropertyName("content")]
        public string Content { get; set; }
    }
}