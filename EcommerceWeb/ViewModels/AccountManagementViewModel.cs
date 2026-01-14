namespace EcommerceWeb.ViewModels
{
    public class AccountManagementViewModel
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string UserName { get; set; }
        public string Role { get; set; } // Admin hoặc Customer
        public DateTime? CreatedDate { get; set; }
    }
}