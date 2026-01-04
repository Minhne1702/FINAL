using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINAL.Models
{
    public class Event
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên sự kiện")]
        [Display(Name = "Tên sự kiện")]
        public string Title { get; set; }

        [Display(Name = "Mô tả chi tiết")]
        public string? Description { get; set; }

        [Required]
        [Display(Name = "Ngày bắt đầu")]
        public DateTime StartDate { get; set; }

        [Required]
        [Display(Name = "Ngày kết thúc")]
        public DateTime EndDate { get; set; }

        [Display(Name = "Địa điểm tổ chức")]
        public string? Location { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Giá vé (VNĐ)")]
        public decimal TicketPrice { get; set; }

        // [MỚI] Tổng chi phí tổ chức (Bắt buộc để tính Lãi/Lỗ)
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalCost { get; set; }

        [Display(Name = "Dịch vụ đi kèm")]
        public string? Services { get; set; }

        public bool IsActive { get; set; } = true;

        [Display(Name = "Email Khách hàng")]
        public string? CustomerEmail { get; set; } // Giữ lại cho tương thích code cũ

        public int NumberOfTickets { get; set; }

        public virtual List<EventTask> Schedule { get; set; } = new List<EventTask>();

        public string? OrganizerId { get; set; }
        [ForeignKey("OrganizerId")]
        public ApplicationUser? Organizer { get; set; }

        [Display(Name = "Ảnh sự kiện")]
        public string? ImageUrl { get; set; } // Lưu tên file trong DB

        [NotMapped] // Không tạo cột trong DB
        [Display(Name = "Chọn ảnh tải lên")]
        public IFormFile? ImageFile { get; set; }
        public virtual ICollection<Booking>? Bookings { get; set; }
    }
}