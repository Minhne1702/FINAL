namespace FINAL.Models
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }      
        public int TotalEvents { get; set; }     
        public decimal TotalRevenue { get; set; }
        public decimal PaidRevenue { get; set; }
        public decimal UnpaidRevenue { get; set; }
    }
}