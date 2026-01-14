using EcommerceWeb.Data;
using EcommerceWeb.Helpers; // SessionExtensions
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EcommerceWeb.Controllers
{
    public class ChatMessage
    {
        public string Role { get; set; } = "";      // "user" hoặc "assistant"
        public string Content { get; set; } = "";
    }

    public class ChatProduct
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
        public string CategoryName { get; set; } = "";
    }

    public class ChatController : Controller
    {
        private readonly GroqService _groqService;
        private readonly AppDbContext _context;

        private const int MAX_PRODUCTS_FOR_AI = 60;
        private const int MAX_HISTORY = 12;

        private const string KEY_HISTORY = "ChatHistory";
        private const string KEY_BUDGET = "ChatBudgetVnd";
        private const string KEY_INTENT = "ChatIntent";

        public ChatController(GroqService groqService, AppDbContext context)
        {
            _groqService = groqService;
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return Json(new { success = false });

            // 1) History
            var chatHistory = HttpContext.Session.GetObjectFromJson<List<ChatMessage>>(KEY_HISTORY) ?? new List<ChatMessage>();
            chatHistory.Add(new ChatMessage { Role = "user", Content = message });

            if (chatHistory.Count > MAX_HISTORY)
                chatHistory = chatHistory.Skip(chatHistory.Count - MAX_HISTORY).ToList();

            // 2) Budget: parse từ message -> nếu không có thì lấy từ Session
            var budget = ParseBudgetVnd(message);

            if (!budget.HasValue)
            {
                var savedBudget = HttpContext.Session.GetString(KEY_BUDGET);
                if (decimal.TryParse(savedBudget, NumberStyles.Any, CultureInfo.InvariantCulture, out var b))
                    budget = b;
            }
            else
            {
                HttpContext.Session.SetString(KEY_BUDGET, budget.Value.ToString(CultureInfo.InvariantCulture));
            }

            // 3) Intent: detect từ message -> nếu không có thì lấy từ Session
            // IMPORTANT: đừng “mất intent” khi user hỏi câu khác (vd "bền không?")
            var intentFromMsg = DetectIntent(message);
            var savedIntent = HttpContext.Session.GetString(KEY_INTENT);

            string intentNow;
            if (!string.IsNullOrWhiteSpace(intentFromMsg) && intentFromMsg != "Chưa rõ")
            {
                intentNow = intentFromMsg;
                HttpContext.Session.SetString(KEY_INTENT, intentNow);
            }
            else if (!string.IsNullOrWhiteSpace(savedIntent))
            {
                intentNow = savedIntent;
            }
            else
            {
                // thử detect từ toàn bộ history để “nhớ”
                intentNow = DetectIntent(string.Join(" ", chatHistory.Where(x => x.Role == "user").Select(x => x.Content)));
                if (intentNow != "Chưa rõ") HttpContext.Session.SetString(KEY_INTENT, intentNow);
            }

            // 4) Nếu khách có ý định CHỐT/MUA -> ưu tiên hướng dẫn checkout
            bool isCheckoutIntent = LooksLikeCheckoutIntent(message);

            // 5) Load products (lọc theo budget nếu có)
            var baseQuery = _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .Select(p => new ChatProduct
                {
                    Id = p.Id,
                    Name = p.Name,
                    Price = p.Price,
                    CategoryName = p.Category != null ? p.Category.Name : ""
                });

            var productsForAi = await (budget.HasValue
                    ? baseQuery.Where(p => p.Price <= budget.Value)
                    : baseQuery)
                .OrderBy(p => p.Price)
                .Take(MAX_PRODUCTS_FOR_AI)
                .ToListAsync();

            if (budget.HasValue && productsForAi.Count == 0)
            {
                // không có món nào <= budget, lấy rẻ nhất để báo khách tăng budget
                productsForAi = await baseQuery
                    .OrderBy(p => p.Price)
                    .Take(MAX_PRODUCTS_FOR_AI)
                    .ToListAsync();
            }

            var productDataString = string.Join("\n", productsForAi.Select(p =>
                $"- {p.Id} | {p.Name} ({p.CategoryName}) | {p.Price:N0}đ"));

            // 6) Prompt: không hỏi lại thứ đã biết + có luật “chốt đơn”
            var historyText = string.Join("\n", chatHistory.Select(x => $"{x.Role}: {x.Content}"));
            var budgetText = budget.HasValue ? $"{budget.Value:N0}đ" : "CHƯA CÓ";
            var missing = new List<string>();
            if (!budget.HasValue) missing.Add("ngân sách");
            if (string.IsNullOrWhiteSpace(intentNow) || intentNow == "Chưa rõ") missing.Add("nhu cầu sử dụng");

            string finalPrompt = $@"
Bạn là nhân viên tư vấn bán hàng của DKT Shop. Trả lời tiếng Việt tự nhiên, NGẮN GỌN, dễ hiểu.

=== TRẠNG THÁI HIỆN TẠI ===
- Ngân sách: {budgetText}
- Nhu cầu: {intentNow}
- Thông tin còn thiếu: {(missing.Count == 0 ? "không" : string.Join(", ", missing))}
- Nếu khách đã nói nhu cầu/budget rồi thì TUYỆT ĐỐI KHÔNG hỏi lại.

=== LUẬT BẮT BUỘC ===
1) Nếu có ngân sách: KHÔNG đề xuất vượt ngân sách.
2) Chỉ được đề xuất từ DANH SÁCH SẢN PHẨM, không bịa tên/giá.
3) Nếu khách nói 'mua/chốt/đặt hàng/thanh toán' -> chuyển sang hướng dẫn mua hàng/checkout (không hỏi vòng vo).
4) Chỉ hỏi tối đa 1 câu duy nhất nếu thiếu thông tin (budget hoặc nhu cầu). Nếu đủ rồi thì không hỏi lại.

=== LỊCH SỬ ===
{historyText}

=== DANH SÁCH SẢN PHẨM (chỉ dùng list này) ===
{productDataString}

=== CÁCH TRẢ LỜI ===
- Nếu thiếu budget hoặc thiếu nhu cầu: hỏi đúng 1 câu để lấy thiếu.
- Nếu đủ budget + nhu cầu: đưa 3 gợi ý (rẻ nhất / cân bằng / mạnh nhất trong ngân sách), mỗi gợi ý: Tên + Giá + 1-2 câu lý do.
- Nếu khách muốn mua/chốt: hướng dẫn các bước mua hàng trên website + hỏi 1 câu chốt cực ngắn.

Bây giờ trả lời tin nhắn user mới nhất.
";
            string aiResponse;

            try
            {
                aiResponse = await _groqService.GetRecommendation(finalPrompt, productDataString);
            }
            catch
            {
                aiResponse = ""; // để fallback chung bên dưới
            }

            // ✅ Nếu GroqService trả về CHUỖI lỗi (không throw) -> cũng fallback
            if (IsGroqError(aiResponse))
            {
                aiResponse = BuildFallbackWhenAiDown(budget, intentNow, productsForAi);
            }


            // 8) Guardrail budget (AI lỡ nói vượt)
            if (budget.HasValue && LooksOverBudget(aiResponse, budget.Value))
            {
                aiResponse = BuildSafeBudgetReply(budget.Value, intentNow, productsForAi);
            }

            // 9) Nếu khách đang muốn CHỐT/MUA -> ép trả lời dạng checkout (để khỏi hỏi lại)
            if (isCheckoutIntent)
            {
                aiResponse = BuildCheckoutReply(budget, intentNow, productsForAi);
            }

            // Save history
            chatHistory.Add(new ChatMessage { Role = "assistant", Content = aiResponse });
            HttpContext.Session.SetObjectAsJson(KEY_HISTORY, chatHistory);

            return Json(new { success = true, answer = aiResponse });
        }

        [HttpPost]
        public IActionResult ClearHistory()
        {
            HttpContext.Session.Remove(KEY_HISTORY);
            HttpContext.Session.Remove(KEY_BUDGET);
            HttpContext.Session.Remove(KEY_INTENT);
            return Json(new { success = true });
        }

        // ======================
        // Helpers
        // ======================

        private static decimal? ParseBudgetVnd(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;

            var s = input.ToLowerInvariant()
                         .Replace("vnđ", "")
                         .Replace("vnd", "")
                         .Replace("đ", "")
                         .Trim();

            // 10tr / 10 triệu / 10m / 10.5tr
            var m = Regex.Match(s, @"(\d+([.,]\d+)?)\s*(tr|triệu|m|million)\b");
            if (m.Success)
            {
                var num = m.Groups[1].Value.Replace(",", ".");
                if (decimal.TryParse(num, NumberStyles.Any, CultureInfo.InvariantCulture, out var n))
                    return n * 1_000_000m;
            }

            // 10.000.000 hoặc 10,000,000
            var m2 = Regex.Match(s, @"(\d{1,3}([.,]\d{3})+)");
            if (m2.Success)
            {
                var raw = m2.Groups[1].Value.Replace(".", "").Replace(",", "");
                if (decimal.TryParse(raw, out var v)) return v;
            }

            return null;
        }

        private static string DetectIntent(string input)
        {
            var s = (input ?? "").ToLowerInvariant();

            if (s.Contains("đọc báo") || s.Contains("lướt web") || s.Contains("facebook") || s.Contains("youtube"))
                return "Đọc báo / lướt web";

            if (s.Contains("học") || s.Contains("văn phòng") || s.Contains("word") || s.Contains("excel") || s.Contains("powerpoint"))
                return "Học tập / Văn phòng";

            if (s.Contains("đồ hoạ") || s.Contains("photoshop") || s.Contains("premiere") || s.Contains("render"))
                return "Đồ hoạ / dựng video";

            if (s.Contains("game") || s.Contains("fps") || s.Contains("valorant") || s.Contains("cs2"))
                return "Chơi game";

            return "Chưa rõ";
        }

        private static bool LooksLikeCheckoutIntent(string message)
        {
            var s = (message ?? "").ToLowerInvariant();
            return s.Contains("tôi mua") || s.Contains("mua luôn") || s.Contains("chốt") ||
                   s.Contains("đặt hàng") || s.Contains("thanh toán") || s.Contains("mua bộ") ||
                   s.Contains("mua cái này") || s.Contains("lấy cái này");
        }

        private static bool LooksOverBudget(string answer, decimal budget)
        {
            if (string.IsNullOrWhiteSpace(answer)) return false;

            var text = answer.ToLowerInvariant()
                .Replace("vnđ", "")
                .Replace("vnd", "")
                .Replace("đ", "");

            // bắt số: 15,6 / 15.600.000 / 15600000
            var matches = Regex.Matches(text, @"(\d{1,3}([.,]\d{3})+|\d+([.,]\d+)?)");

            foreach (Match mm in matches)
            {
                var raw = mm.Value;

                // 15,6 -> 15.6
                raw = raw.Replace(",", ".");
                // 15.600.000 -> 15600000
                if (Regex.IsMatch(raw, @"\d{1,3}(\.\d{3})+"))
                    raw = raw.Replace(".", "");

                if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                    continue;

                var money = v < 1000 ? v * 1_000_000m : v;
                if (money > budget) return true;
            }

            return false;
        }

        private static string BuildSafeBudgetReply(decimal budget, string intent, List<ChatProduct> products)
        {
            var inBudget = products.Where(p => p.Price <= budget).OrderBy(p => p.Price).Take(10).ToList();

            if (inBudget.Count == 0)
            {
                return $"Ngân sách **{budget:N0}đ** hiện chưa có sản phẩm phù hợp trong danh sách shop.\n" +
                       $"Bạn muốn mình tư vấn theo hướng:\n" +
                       $"1) Tăng ngân sách thêm một chút?\n" +
                       $"2) Hoặc build linh kiện rời để tối ưu giá?";
            }

            return
                $"Ngân sách của bạn là **{budget:N0}đ**, mình sẽ chỉ tư vấn trong mức này.\n" +
                $"Nhu cầu: **{intent}**.\n\n" +
                "Gợi ý từ **rẻ → đắt**:\n" +
                string.Join("\n", inBudget.Select(p => $"- {p.Name} | {p.Price:N0}đ")) +
                "\n\nBạn ưu tiên **rẻ nhất** hay **mượt/ổn định hơn** trong tầm tiền?";
        }

        private static string BuildCheckoutReply(decimal? budget, string intent, List<ChatProduct> productsForAi)
        {
            // Gợi ý 1-2 món gần budget nhất (nếu có budget)
            ChatProduct? best = null;
            if (budget.HasValue)
                best = productsForAi.Where(p => p.Price <= budget.Value).OrderByDescending(p => p.Price).FirstOrDefault();

            var hint = best != null
                ? $"Gợi ý trong tầm bạn: **{best.Name} – {best.Price:N0}đ**.\n"
                : "";

            return
                $"{hint}" +
                "Để **đặt hàng/ thanh toán**, bạn làm nhanh theo các bước sau:\n" +
                "1) Mở sản phẩm bạn chọn → bấm **Thêm vào giỏ**.\n" +
                "2) Vào **Giỏ hàng** → bấm **Thanh toán**.\n" +
                "3) Điền thông tin nhận hàng → chọn **COD** hoặc **chuyển khoản/online** (tuỳ web bạn đang làm).\n" +
                "4) Bấm **Đặt hàng** để hoàn tất.\n\n" +
                "Bạn muốn mình **gợi ý đúng 1 lựa chọn chốt** (rẻ nhất / cân bằng / mạnh nhất) trong ngân sách của bạn không?";
        }
        private static string BuildFallbackWhenAiDown(decimal? budget, string intent, List<ChatProduct> products)
        {
            var intentText = string.IsNullOrWhiteSpace(intent) ? "chưa rõ nhu cầu" : intent;

            if (!budget.HasValue)
            {
                return "Hiện hệ thống AI đang quá tải nên phản hồi chậm. Bạn cho mình xin **ngân sách dự kiến** để mình lọc sản phẩm phù hợp ngay nhé?";
            }

            var inBudget = products.Where(p => p.Price <= budget.Value)
                                   .OrderBy(p => p.Price)
                                   .Take(6)
                                   .ToList();

            if (inBudget.Count == 0)
            {
                return $"Mình ghi nhận ngân sách **{budget.Value:N0}đ**.\n" +
                       "Hiện danh sách sản phẩm đang không có lựa chọn <= ngân sách này.\n" +
                       "Bạn muốn mình tư vấn theo hướng **tăng ngân sách** hay **build linh kiện rời** để tối ưu giá?";
            }

            return
                $"Mình ghi nhận ngân sách **{budget.Value:N0}đ** (nhu cầu: **{intentText}**).\n" +
                "Hiện AI đang quá tải nên mình gửi nhanh các lựa chọn **từ rẻ → đắt** trong ngân sách:\n" +
                string.Join("\n", inBudget.Select(p => $"- {p.Name} | {p.Price:N0}đ")) +
                "\n\nBạn thích mình chốt giúp **1 lựa chọn** theo tiêu chí: *rẻ nhất / cân bằng / mạnh nhất*?";
        }
        private static bool IsGroqError(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;

            var s = text.ToLowerInvariant();

            // Các dấu hiệu lỗi hay gặp (Groq / HTTP / rate limit)
            return s.Contains("toomanyrequests")
                || s.Contains("rate limit")
                || s.Contains("429")
                || s.Contains("lỗi groq")
                || s.Contains("error")
                || s.Contains("exception")
                || s.Contains("service tier")
                || s.Contains("tokens per day")
                || s.Contains("tpd")
                || s.Contains("timeout")
                || s.Contains("failed");
        }


    }
}
