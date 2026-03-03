using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FINAL.Data;
using FINAL.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
namespace FINAL.Controllers
{
    public class EventsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public EventsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _userManager = userManager;
            _webHostEnvironment = webHostEnvironment;
        }

        // GET: Events
        [AllowAnonymous] // Cho phép khách vãng lai xem
        public async Task<IActionResult> Index()
        {
            // Chỉ lấy sự kiện ĐANG HOẠT ĐỘNG (IsActive = true) và chưa kết thúc
            var events = await _context.Events
                .Where(e => e.IsActive && e.EndDate >= DateTime.Now)
                .OrderBy(e => e.StartDate)
                .ToListAsync();

            return View(events);
        }
        [AllowAnonymous]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var @event = await _context.Events
                .Include(e => e.Organizer) // Lấy thông tin người tổ chức
                .Include(e => e.Schedule)  // Lấy lịch trình
                .Include(e => e.Bookings)  // Lấy thông tin booking để tính số vé còn lại
                .FirstOrDefaultAsync(m => m.Id == id);

            if (@event == null) return NotFound();

            return View(@event);
        }

        // GET: Events/Create
        [Authorize(Roles = "Admin, Stakeholder")]
        public async Task<IActionResult> Create()
        {
            await LoadFormData();
            return View();
        }

        // POST: Events/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin, Stakeholder")]
        public async Task<IActionResult> Create([Bind("Id,Title,Description,StartDate,EndDate,IsActive,ImageFile")] Event @event,
                                                List<string> selectedServices,
                                                string? indoorLocation,
                                                string? outdoorLocation,
                                                int numberOfTickets,
                                                List<string> taskTime,
                                                List<string> taskDesc)
        {
            // 1. VALIDATION
            if (@event.EndDate <= @event.StartDate)
                ModelState.AddModelError("EndDate", "Ngày kết thúc phải sau ngày bắt đầu.");

            if (string.IsNullOrWhiteSpace(indoorLocation) && string.IsNullOrWhiteSpace(outdoorLocation))
                ModelState.AddModelError("Location", "Vui lòng chọn ít nhất một địa điểm.");

            if (numberOfTickets <= 0)
                ModelState.AddModelError("NumberOfTickets", "Số lượng vé phải lớn hơn 0.");

            // 2. CHECK TRÙNG LỊCH
            var targetLocations = new List<string>();
            if (!string.IsNullOrWhiteSpace(indoorLocation)) targetLocations.Add(indoorLocation.Trim());
            if (!string.IsNullOrWhiteSpace(outdoorLocation)) targetLocations.Add(outdoorLocation.Trim());

            if (targetLocations.Any())
            {
                var conflictingEvents = await _context.Events
                    .AsNoTracking()
                    .Where(e => e.IsActive)
                    .Where(e => e.StartDate < @event.EndDate && e.EndDate > @event.StartDate)
                    .Select(e => new { e.Title, e.Location })
                    .ToListAsync();

                foreach (var conflict in conflictingEvents)
                {
                    if (string.IsNullOrEmpty(conflict.Location)) continue;
                    var occupiedLocs = conflict.Location.Split(new[] { "&", ",", "+", " và ", " and " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
                    foreach (var target in targetLocations)
                    {
                        if (occupiedLocs.Any(x => x.Equals(target, StringComparison.OrdinalIgnoreCase)))
                            ModelState.AddModelError("Location", $"❌ LỖI: Địa điểm '{target}' đã bị trùng với sự kiện '{conflict.Title}'.");
                    }
                }
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null) @event.OrganizerId = currentUser.Id;
            @event.CustomerEmail = currentUser?.Email ?? "system@admin.com";

            @event.Location = string.Join(" & ", targetLocations);
            @event.Services = (selectedServices != null && selectedServices.Any()) ? string.Join(", ", selectedServices) : "Không có";
            @event.NumberOfTickets = numberOfTickets;

            // --- TÍNH GIÁ VÉ ---
            decimal locationCost = 0;
            if (!string.IsNullOrEmpty(indoorLocation)) locationCost += await _context.Locations.Where(l => l.Name == indoorLocation).Select(l => l.PricePerDay).FirstOrDefaultAsync();
            if (!string.IsNullOrEmpty(outdoorLocation)) locationCost += await _context.Locations.Where(l => l.Name == outdoorLocation).Select(l => l.PricePerDay).FirstOrDefaultAsync();

            var days = (int)Math.Ceiling((@event.EndDate - @event.StartDate).TotalDays);
            if (days < 1) days = 1;

            decimal rentalCost = locationCost * days;
            decimal serviceCost = (selectedServices?.Count ?? 0) * 2000000m;
            decimal totalCost = rentalCost + serviceCost;
            @event.TotalCost = totalCost;
            // [FIX BUG] SỬA CÔNG THỨC ĐÚNG
            // Lấy Tổng chi phí nhân 1.1 (lãi 10%), sau đó mới chia cho số vé
            decimal pricePerTicket = (totalCost * 1.10m) / numberOfTickets;

            @event.TicketPrice = pricePerTicket;

            // Xử lý Schedule
            if (taskTime != null && taskDesc != null)
            {
                @event.Schedule = new List<EventTask>();
                for (int i = 0; i < taskTime.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(taskTime[i])) @event.Schedule.Add(new EventTask { Time = taskTime[i], Description = taskDesc.Count > i ? taskDesc[i] : "" });
                }
            }

            ModelState.Remove("OrganizerId"); ModelState.Remove("Organizer"); ModelState.Remove("Schedule"); ModelState.Remove("Location"); ModelState.Remove("CustomerEmail"); ModelState.Remove("ImageFile");
            if (ModelState.IsValid)
            {
                try
                {
                    // =========================================================
                    // >>> BẮT ĐẦU: XỬ LÝ UPLOAD ẢNH >>>
                    // =========================================================
                    if (@event.ImageFile != null && @event.ImageFile.Length > 0)
                    {
                        // 1. Tạo tên file duy nhất (Guid + Đuôi file gốc)
                        string fileName = Guid.NewGuid().ToString() + Path.GetExtension(@event.ImageFile.FileName);

                        // 2. Xác định thư mục lưu: wwwroot/images/events
                        string uploadPath = Path.Combine(_webHostEnvironment.WebRootPath, "images", "events");

                        // 3. Tạo thư mục nếu chưa tồn tại
                        if (!Directory.Exists(uploadPath))
                        {
                            Directory.CreateDirectory(uploadPath);
                        }

                        // 4. Copy file vào thư mục đó
                        string filePath = Path.Combine(uploadPath, fileName);
                        using (var fileStream = new FileStream(filePath, FileMode.Create))
                        {
                            await @event.ImageFile.CopyToAsync(fileStream);
                        }

                        // 5. Lưu tên file vào Database
                        @event.ImageUrl = fileName;
                    }
                    // =========================================================
                    // <<< KẾT THÚC: XỬ LÝ UPLOAD ẢNH <<<
                    // =========================================================

                    _context.Add(@event);
                    await _context.SaveChangesAsync();
                    return RedirectToAction("Index", "Manager");
                }
                catch (Exception ex) { ModelState.AddModelError("", "Lỗi: " + ex.Message); }
            }
            await LoadFormData();
            return View(@event);
        }

        // GET: Events/Edit/5
        // =========================================================
        // HÀM EDIT (GET) - QUAN TRỌNG: GỬI GIÁ PHÒNG SANG VIEW
        // =========================================================
        [Authorize(Roles = "Admin, Stakeholder")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var @event = await _context.Events
                .Include(e => e.Schedule)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (@event == null) return NotFound();

            await LoadFormData(id); // Load Dropdown

            // --- TÍNH GIÁ PHÒNG HIỆN TẠI ĐỂ GỬI SANG VIEW (HỖ TRỢ JS) ---
            decimal currentRoomPrice = 0;
            if (!string.IsNullOrEmpty(@event.Location))
            {
                var locNames = @event.Location.Split(new[] { " & " }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var name in locNames)
                {
                    var loc = await _context.Locations.FirstOrDefaultAsync(l => l.Name == name.Trim());
                    if (loc != null) currentRoomPrice += loc.PricePerDay;
                }
            }
            // Lưu vào ViewBag để View dùng (dạng số nguyên thủy)
            ViewBag.CurrentRoomPrice = currentRoomPrice;

            return View(@event);
        }

        // =========================================================
        // HÀM EDIT (POST) - CHUẨN HÓA LOGIC TÍNH TIỀN
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id,
                              // 👇 THÊM ImageFile và ImageUrl VÀO BIND
                              [Bind("Id,Title,Description,StartDate,EndDate,IsActive,OrganizerId,NumberOfTickets,ImageFile,ImageUrl")] Event @event,
                              List<string> selectedServices,
                              string? indoorLocation,
                              string? outdoorLocation,
                              List<string> taskTime,
                              List<string> taskDesc)
        {
            if (id != @event.Id) return NotFound();

            // Dùng AsNoTracking để lấy dữ liệu cũ mà không bị lock bởi EF Core
            var existingEvent = await _context.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
            if (existingEvent == null) return NotFound();

            // =========================================================
            // >>> BẮT ĐẦU: XỬ LÝ ẢNH (LOGIC MỚI THÊM) >>>
            // =========================================================
            if (@event.ImageFile != null && @event.ImageFile.Length > 0)
            {
                // TRƯỜNG HỢP 1: NGƯỜI DÙNG CHỌN ẢNH MỚI

                // A. Xóa ảnh cũ khỏi server (nếu có) để tránh rác bộ nhớ
                if (!string.IsNullOrEmpty(existingEvent.ImageUrl))
                {
                    string oldPath = Path.Combine(_webHostEnvironment.WebRootPath, "images", "events", existingEvent.ImageUrl);
                    if (System.IO.File.Exists(oldPath))
                    {
                        System.IO.File.Delete(oldPath);
                    }
                }

                // B. Lưu ảnh mới
                string fileName = Guid.NewGuid().ToString() + Path.GetExtension(@event.ImageFile.FileName);
                string uploadFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images", "events");

                if (!Directory.Exists(uploadFolder)) Directory.CreateDirectory(uploadFolder);

                string filePath = Path.Combine(uploadFolder, fileName);
                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await @event.ImageFile.CopyToAsync(fileStream);
                }

                // C. Cập nhật tên ảnh mới vào Model
                @event.ImageUrl = fileName;
            }
            else
            {
                // TRƯỜNG HỢP 2: KHÔNG CHỌN ẢNH MỚI -> GIỮ NGUYÊN ẢNH CŨ
                @event.ImageUrl = existingEvent.ImageUrl;

                // Xóa lỗi validation của ImageFile (vì field này bắt buộc trong form nhưng ở đây được phép null)
                ModelState.Remove("ImageFile");
            }
            // =========================================================
            // <<< KẾT THÚC XỬ LÝ ẢNH <<<
            // =========================================================


            // 1. VALIDATE
            if (@event.NumberOfTickets <= 0)
                ModelState.AddModelError("NumberOfTickets", "Số lượng vé phải lớn hơn 0.");

            if (@event.EndDate <= @event.StartDate)
                ModelState.AddModelError("EndDate", "Ngày kết thúc phải sau ngày bắt đầu.");

            // 2. XỬ LÝ DỊCH VỤ
            @event.Services = (selectedServices != null && selectedServices.Any())
                              ? string.Join(", ", selectedServices) : "Không có";

            // 3. XỬ LÝ ĐỊA ĐIỂM
            List<string> targetLocations = new List<string>();
            if (!string.IsNullOrEmpty(indoorLocation) || !string.IsNullOrEmpty(outdoorLocation))
            {
                if (!string.IsNullOrEmpty(indoorLocation)) targetLocations.Add(indoorLocation);
                if (!string.IsNullOrEmpty(outdoorLocation)) targetLocations.Add(outdoorLocation);
                @event.Location = string.Join(" & ", targetLocations);
            }
            else
            {
                // Nếu không chọn lại địa điểm, giữ nguyên địa điểm cũ
                @event.Location = existingEvent.Location;
                if (!string.IsNullOrEmpty(existingEvent.Location))
                {
                    targetLocations = existingEvent.Location.Split(new[] { " & " }, StringSplitOptions.RemoveEmptyEntries).ToList();
                }
            }

            // 4. TÍNH TIỀN
            decimal locationCost = 0;
            foreach (var locName in targetLocations)
            {
                var locPrice = await _context.Locations.Where(l => l.Name == locName.Trim()).Select(l => l.PricePerDay).FirstOrDefaultAsync();
                locationCost += locPrice;
            }

            var days = (int)Math.Ceiling((@event.EndDate - @event.StartDate).TotalDays);
            if (days < 1) days = 1;

            decimal totalCost = (locationCost * days) + ((selectedServices?.Count ?? 0) * 2000000m);

            // Cập nhật TotalCost (quan trọng để tính doanh thu sau này)
            @event.TotalCost = totalCost;

            // Tính giá vé
            @event.TicketPrice = (@event.NumberOfTickets > 0) ? (totalCost * 1.10m) / @event.NumberOfTickets : 0;

            // Giữ lại các thông tin không có trong Form Edit nhưng cần thiết
            @event.CustomerEmail = existingEvent.CustomerEmail;
            // OrganizerId đã được Bind ở trên, nhưng gán lại cho chắc chắn nếu form bị hack
            @event.OrganizerId = existingEvent.OrganizerId;


            // 5. XỬ LÝ LỊCH TRÌNH
            // Bước A: Xóa hết lịch trình cũ
            var oldTasks = _context.EventTasks.Where(t => t.EventId == id);
            _context.EventTasks.RemoveRange(oldTasks);

            // Bước B: Thêm lịch trình mới
            if (taskTime != null && taskDesc != null)
            {
                @event.Schedule = new List<EventTask>();
                for (int i = 0; i < taskTime.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(taskTime[i]))
                    {
                        @event.Schedule.Add(new EventTask
                        {
                            Time = taskTime[i],
                            Description = taskDesc.Count > i ? taskDesc[i] : ""
                        });
                    }
                }
            }

            // Bỏ qua validate các trường không nhập từ form
            ModelState.Remove("CustomerEmail");
            ModelState.Remove("Organizer");
            ModelState.Remove("Location");
            ModelState.Remove("Schedule");
            ModelState.Remove("ImageFile"); // Remove lại lần nữa cho chắc

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(@event);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Cập nhật sự kiện thành công!";
                    return RedirectToAction("Index", "Manager");
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!EventExists(@event.Id)) return NotFound();
                    else throw;
                }
            }

            await LoadFormData(id);
            // Gửi lại giá phòng cũ để JS tính toán nếu validate fail
            ViewBag.CurrentRoomPrice = locationCost;
            return View(@event);
        }

        private async Task LoadFormData(int? excludeEventId = null)
        {
            // 1. Lấy danh sách địa điểm
            var locations = await _context.Locations.Where(l => l.IsActive).ToListAsync();
            ViewBag.IndoorList = locations.Where(x => x.Type == "Indoor").OrderBy(x => x.PricePerDay).ToList();
            ViewBag.OutdoorList = locations.Where(x => x.Type == "Outdoor").OrderBy(x => x.PricePerDay).ToList();

            // 2. Lấy các sự kiện đang diễn ra ngay lúc này (Active Events)
            var now = DateTime.Now;
            var activeEventsQuery = _context.Events.AsNoTracking()
                .Where(e => e.IsActive)
                .Where(e => e.StartDate <= now && e.EndDate >= now);

            // [QUAN TRỌNG] Nếu đang Edit (có excludeEventId), loại bỏ sự kiện đó ra khỏi danh sách check
            if (excludeEventId.HasValue)
            {
                activeEventsQuery = activeEventsQuery.Where(e => e.Id != excludeEventId.Value);
            }

            var activeEvents = await activeEventsQuery.ToListAsync();

            // 3. Xây dựng dữ liệu Monitor
            var monitor = new ManagerDashboardViewModel();
            foreach (var loc in locations)
            {
                // Check xem địa điểm này có nằm trong sự kiện nào đang chạy không
                var busyEvent = activeEvents.FirstOrDefault(e => e.Location.Contains(loc.Name));

                var status = new LocationStatus
                {
                    Name = loc.Name,
                    IsBusy = busyEvent != null,
                    CurrentEvent = busyEvent?.Title
                };

                if (loc.Type == "Indoor") monitor.IndoorLocations.Add(status);
                else monitor.OutdoorLocations.Add(status);
            }
            ViewBag.MonitorData = monitor;
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var @event = await _context.Events.Include(e => e.Organizer).Include(e => e.Schedule).FirstOrDefaultAsync(m => m.Id == id);
            if (@event == null) return NotFound();
            return View(@event);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var @event = await _context.Events.FindAsync(id);
            if (@event != null)
            {
                // =========================================================
                // >>> BẮT ĐẦU: XÓA ẢNH KHỎI SERVER (LOGIC MỚI) >>>
                // =========================================================
                if (!string.IsNullOrEmpty(@event.ImageUrl))
                {
                    // 1. Xác định đường dẫn file ảnh
                    string imagePath = Path.Combine(_webHostEnvironment.WebRootPath, "images", "events", @event.ImageUrl);

                    // 2. Kiểm tra nếu file tồn tại thì xóa
                    if (System.IO.File.Exists(imagePath))
                    {
                        System.IO.File.Delete(imagePath);
                    }
                }
                // =========================================================
                // <<< KẾT THÚC: XÓA ẢNH KHỎI SERVER <<<
                // =========================================================

                _context.Events.Remove(@event);
                await _context.SaveChangesAsync(); // Lưu thay đổi sau khi xóa
            }

            return RedirectToAction("Index", "Manager");
        }

        private bool EventExists(int id) { return _context.Events.Any(e => e.Id == id); }

        [HttpGet]
        public async Task<IActionResult> CheckAvailability(DateTime start, DateTime end, int? excludeEventId) // <--- Thêm tham số này
        {
            var query = _context.Events.AsNoTracking()
                .Where(e => e.IsActive)
                .Where(e => e.StartDate < end && e.EndDate > start); // Logic check giao nhau thời gian

            // NẾU LÀ EDIT (có ID) -> TRỪ SỰ KIỆN ĐÓ RA
            if (excludeEventId.HasValue)
            {
                query = query.Where(e => e.Id != excludeEventId.Value);
            }

            var conflicts = await query.Select(e => new { Location = e.Location }).ToListAsync();
            return Json(conflicts);
        }
    }
}