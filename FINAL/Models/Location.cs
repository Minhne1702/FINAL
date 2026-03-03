using System.ComponentModel.DataAnnotations;

namespace FINAL.Models
{
    public class Location
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên địa điểm")]
        [Display(Name = "Tên địa điểm")]
        public string Name { get; set; }
        [Required(ErrorMessage = "Vui lòng nhập địa chỉ cụ thể")]
        [Display(Name = "Địa chỉ cụ thể")]
        public string Address { get; set; }

        [Required]
        [Display(Name = "Loại khu vực")]
        public string Type { get; set; }

        [Required]
        [Range(0, double.MaxValue, ErrorMessage = "Giá phải lớn hơn 0")]
        [Display(Name = "Giá thuê (VNĐ/Ngày)")]
        public decimal PricePerDay { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
