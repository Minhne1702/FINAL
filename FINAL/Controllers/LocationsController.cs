using FINAL.Data;
using FINAL.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FINAL.Controllers
{
    [Authorize(Roles = "Admin")] // Chỉ Admin mới vào được
    public class LocationsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LocationsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Hiển thị danh sách
        public async Task<IActionResult> Index()
        {
            return View(await _context.Locations.ToListAsync());
        }

        // 2. Trang thêm mới
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Location location)
        {
            if (ModelState.IsValid)
            {
                // --- LOGIC CHECK TRÙNG BẮT ĐẦU ---

                // B1: Chuẩn hóa địa chỉ người dùng vừa nhập
                string inputAddress = NormalizeAddress(location.Address);

                // B2: Lấy danh sách địa điểm ra và so sánh (Check phía Client để dùng được hàm Normalize C#)
                // Lưu ý: Nếu dữ liệu quá lớn (hàng triệu dòng) thì cách này hơi chậm, nhưng với bảng Location vài ngàn dòng thì OK.
                var allLocations = await _context.Locations.ToListAsync();

                bool isDuplicate = allLocations.Any(x => NormalizeAddress(x.Address) == inputAddress);

                if (isDuplicate)
                {
                    // Báo lỗi vào trường Address
                    ModelState.AddModelError("Address", "Địa chỉ này (hoặc tương tự) đã được tạo rồi.");
                    return View(location);
                }
                // --- LOGIC CHECK TRÙNG KẾT THÚC ---

                // (Tuỳ chọn) Lưu luôn chuỗi đẹp vào DB nếu muốn:
                // location.Address = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(inputAddress); 

                _context.Add(location);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(location);
        }

        // 3. Trang chỉnh sửa
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var location = await _context.Locations.FindAsync(id);
            if (location == null) return NotFound();
            return View(location);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Location location)
        {
            if (id != location.Id) return NotFound();

            if (ModelState.IsValid)
            {
                // --- LOGIC CHECK TRÙNG ---
                string inputAddress = NormalizeAddress(location.Address);

                // SỬA DÒNG NÀY: Thêm .AsNoTracking()
                var allLocations = await _context.Locations.AsNoTracking().ToListAsync();

                // Check trùng nhưng KHÁC ID hiện tại
                bool isDuplicate = allLocations.Any(x => x.Id != id && NormalizeAddress(x.Address) == inputAddress);

                if (isDuplicate)
                {
                    ModelState.AddModelError("Address", "Địa chỉ này đã tồn tại ở một địa điểm khác.");
                    return View(location);
                }
                // -------------------------

                try
                {
                    _context.Update(location);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!LocationExists(location.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(location);
        }

        // Hàm hỗ trợ kiểm tra tồn tại ID (thường có sẵn ở cuối file)
        private bool LocationExists(int id)
        {
            return _context.Locations.Any(e => e.Id == id);
        }

        // 4. Xóa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var location = await _context.Locations.FindAsync(id);
            if (location != null)
            {
                _context.Locations.Remove(location); // Xóa khỏi DB
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }
        private string NormalizeAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address)) return string.Empty;

            // 1. Chuyển hết về chữ thường
            string norm = address.Trim().ToLower();

            // 2. [QUAN TRỌNG] Thay thế các từ viết tắt phổ biến TRƯỚC
            // \b là ranh giới từ (để không bắt nhầm chữ 'qua' hay 'tpo')
            // \.? nghĩa là có dấu chấm hoặc không (vd: "q" hoặc "q.")
            norm = System.Text.RegularExpressions.Regex.Replace(norm, @"\bq\b\.?", "quận");
            norm = System.Text.RegularExpressions.Regex.Replace(norm, @"\btp\b\.?", "thành phố");
            norm = System.Text.RegularExpressions.Regex.Replace(norm, @"\bp\b\.?", "phường"); // Thêm cái này cho chắc

            // 3. [LOGIC MỚI] Thay thế dấu phẩy (,) và các ký tự đặc biệt khác thành khoảng trắng
            // Ví dụ: "Điện Biên Phủ, Q.1" -> "điện biên phủ  quận 1"
            norm = norm.Replace(",", " ").Replace(".", " ").Replace("-", " ");

            // 4. Xóa khoảng trắng thừa (Do bước 3 có thể tạo ra 2 dấu cách liền nhau)
            // Ví dụ: "a  b" -> "a b"
            norm = System.Text.RegularExpressions.Regex.Replace(norm, @"\s+", " ");

            return norm.Trim();
        }
    }
}