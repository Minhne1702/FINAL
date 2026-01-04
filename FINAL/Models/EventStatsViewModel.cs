namespace FINAL.Models
{
    public class EventStatsViewModel
    {
        public int EventId { get; set; }
        public string Title { get; set; }
        public DateTime StartDate { get; set; }
        public int TotalTickets { get; set; }
        public int TicketsSold { get; set; }
        public int TicketsRemaining => TotalTickets - TicketsSold;
        public decimal OriginalCost { get; set; }
        public decimal TicketPrice { get; set; }

        public decimal Revenue { get; set; } // Tổng cộng

        // >>> THÊM 2 DÒNG NÀY <<<
        public decimal PaidRevenue { get; set; }   // Đã thanh toán (Online)
        public decimal UnpaidRevenue { get; set; } // Chưa thanh toán (Tiền mặt)

        public decimal ProfitLoss => Revenue - OriginalCost;
        public bool IsActive { get; set; }
    }
}
