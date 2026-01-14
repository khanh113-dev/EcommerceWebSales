using Microsoft.AspNetCore.Http;
using Newtonsoft.Json; // Cần cài gói NuGet: Newtonsoft.Json

namespace EcommerceWeb.Helpers
{
    public static class SessionExtensions
    {
        // 1. Lưu object vào Session (Chuyển Object -> Chuỗi JSON)
        public static void SetObjectAsJson(this ISession session, string key, object value)
        {
            session.SetString(key, JsonConvert.SerializeObject(value));
        }

        // 2. Lấy object từ Session (Chuyển Chuỗi JSON -> Object)
        public static T GetObjectFromJson<T>(this ISession session, string key)
        {
            var value = session.GetString(key);

            // Nếu không tìm thấy dữ liệu trong session, trả về null/default
            if (string.IsNullOrEmpty(value))
            {
                return default(T);
            }

            return JsonConvert.DeserializeObject<T>(value);
        }
    }
}