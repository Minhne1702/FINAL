using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINAL.Models
{
    public class Booking
    {
        [Key]
        public int Id { get; set; }
        public DateTime BookingDate { get; set; } = DateTime.Now;

        // [MỚI] Số lượng vé
        public int Quantity { get; set; }

        // [MỚI] Tổng tiền (Sửa tên TotalAmount thành TotalPrice cho khớp Controller)
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalPrice { get; set; }

        // [MỚI] Phương thức thanh toán (Momo, Banking...)
        public string PaymentMethod { get; set; } = "Cash";

        // [MỚI] Trạng thái (Paid/Pending) - Thay cho PaymentStatus cũ
        public string Status { get; set; } = "Paid";

        public string? SelectedServices { get; set; }

        // [QUAN TRỌNG] Đổi UserId/User thành CustomerId/Customer để khớp với Controller
        public string CustomerId { get; set; }
        [ForeignKey("CustomerId")]
        public ApplicationUser Customer { get; set; }

        public int EventId { get; set; }
        [ForeignKey("EventId")]
        public Event Event { get; set; }
    }
}