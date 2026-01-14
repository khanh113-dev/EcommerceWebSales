using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcommerceWeb.Models
{
    public class CouponUsage
    {
        public int Id { get; set; }

        public string UserId { get; set; }
        public int CouponId { get; set; }
        public DateTime UsedAt { get; set; } = DateTime.Now;
    }
}