using FINAL.Data;
using FINAL.Models;
using FINAL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace FINAL.Controllers
{
    [Authorize]
    public class BookingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EmailService _emailService;
        private readonly IConfiguration _configuration;

        public BookingsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, EmailService emailService, IConfiguration configuration)
        {
            _context = context;
            _userManager = userManager;
            _emailService = emailService;
            _configuration = configuration;
        }

        // 1. DANH SÁCH SỰ KIỆN
        public async Task<IActionResult> Index()
        {
            var events = await _context.Events
                .Where(e => e.IsActive && e.EndDate >= DateTime.Now)
                .OrderBy(e => e.StartDate)
                .ToListAsync();
            return View(events);
        }

        // ==================================================================================
        // 2. XỬ LÝ ĐẶT VÉ (POST) - ĐÃ SỬA LẠI LOGIC: CHỈ CASH LÀ PENDING
        // ==================================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int eventId, int quantity, string paymentMethod, IFormFile paymentProof)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Redirect("/Identity/Account/Login");

            var @event = await _context.Events
                .Include(e => e.Bookings)
                .Include(e => e.Schedule)
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (@event == null) return NotFound();

            // Kiểm tra vé
            int soldTickets = @event.Bookings?.Where(b => b.Status == "Paid").Sum(b => b.Quantity) ?? 0;
            int remainingTickets = @event.NumberOfTickets - soldTickets;

            if (quantity > remainingTickets)
            {
                TempData["Error"] = $"Xin lỗi, chỉ còn {remainingTickets} vé!";
                return RedirectToAction("Details", "Events", new { id = eventId });
            }

            decimal totalPrice = @event.TicketPrice * quantity;

            // >>>>>>> START: LOGIC TRẠNG THÁI (ĐÚNG YÊU CẦU CỦA BẠN) >>>>>>>
            string setStatus = "Paid"; // Mặc định là PAID (cho MomoQR và PayPal)

            if (paymentMethod == "Cash")
            {
                setStatus = "Pending"; // Chỉ Tiền mặt là Pending
            }
            // <<<<<<< END: LOGIC TRẠNG THÁI <<<<<<<

            var booking = new Booking
            {
                EventId = eventId,
                CustomerId = user.Id,
                Quantity = quantity,
                PaymentMethod = paymentMethod,
                BookingDate = DateTime.Now,
                Status = setStatus, // Gán trạng thái theo logic trên
                TotalPrice = totalPrice
            };

            try
            {
                _context.Bookings.Add(booking);
                await _context.SaveChangesAsync();
            }
            catch
            {
                TempData["Error"] = "Lỗi hệ thống, vui lòng thử lại sau.";
                return RedirectToAction("Details", "Events", new { id = eventId });
            }

            // XỬ LÝ PAYPAL (Chuyển hướng nếu chọn PayPal)
            // Lưu ý: Dù đã set Paid ở trên, vẫn phải chuyển hướng để user thực hiện thao tác
            if (paymentMethod == "PayPal")
            {
                string paypalBaseUrl = "https://www.sandbox.paypal.com/cgi-bin/webscr";
                string businessEmail = _configuration["PayPal:BusinessEmail"] ?? "sb-shop-business@business.example.com";
                string returnUrl = Url.Action("PayPalCallback", "Bookings", new { bookingId = booking.Id }, Request.Scheme);
                string cancelUrl = Url.Action("Details", "Events", new { id = eventId }, Request.Scheme);

                decimal exchangeRate = 25000;
                decimal usdAmount = totalPrice / exchangeRate;
                string amountString = usdAmount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

                var paymentUrl = $"{paypalBaseUrl}?cmd=_xclick&business={businessEmail}&item_name={@event.Title}&amount={amountString}&currency_code=USD&return={returnUrl}&cancel_return={cancelUrl}";
                return Redirect(paymentUrl);
            }

            // GỬI EMAIL (Cho QR và Cash)
            // Nếu là MomoQR (Paid) -> Gửi mail vé thành công
            // Nếu là Cash (Pending) -> Gửi mail xác nhận đặt chỗ
            await SendTicketEmail(user, booking, @event);

            if (booking.Status == "Paid")
            {
                TempData["Success"] = "Thanh toán thành công! Vé đã được gửi qua Email.";
            }
            else
            {
                TempData["Success"] = "Đặt vé thành công! Vui lòng thanh toán để hoàn tất.";
            }

            return RedirectToAction("MyTickets");
        }

        // 3. CALLBACK TỪ PAYPAL
        public async Task<IActionResult> PayPalCallback(int bookingId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Redirect("/Identity/Account/Login");

            var booking = await _context.Bookings
                .Include(b => b.Event)
                .ThenInclude(e => e.Schedule)
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null || booking.CustomerId != user.Id) return NotFound();

            // Vì ở Create đã set là Paid rồi, nên vào đây ta chỉ cần đảm bảo gửi mail thôi
            // (Hoặc cập nhật lại trạng thái cho chắc chắn nếu logic thay đổi sau này)
            booking.Status = "Paid";
            booking.PaymentMethod = "PayPal";
            await _context.SaveChangesAsync();

            // Gửi mail xác nhận PayPal
            await SendTicketEmail(user, booking, booking.Event);

            TempData["Success"] = "Thanh toán PayPal thành công!";
            return RedirectToAction("MyTickets");
        }

        // 4. VÉ CỦA TÔI
        public async Task<IActionResult> MyTickets()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Redirect("/Identity/Account/Login");

            var myBookings = await _context.Bookings
                .Where(b => b.CustomerId == user.Id)
                .Include(b => b.Event)
                .OrderByDescending(b => b.BookingDate)
                .ToListAsync();

            return View(myBookings);
        }

        // ============================================================
        // HÀM GỬI EMAIL (LẤY ĐỊA CHỈ TỪ DB)
        // ============================================================
        private async Task SendTicketEmail(ApplicationUser user, Booking booking, Event @event)
        {
            try
            {
                // 1. LẤY ĐỊA CHỈ CỤ THỂ TỪ DB
                string fullAddress = "Đang cập nhật";
                if (!string.IsNullOrEmpty(@event.Location))
                {
                    var locNames = @event.Location.Split(new[] { " & ", "," }, StringSplitOptions.RemoveEmptyEntries)
                                                  .Select(x => x.Trim()).ToList();

                    // Truy vấn bảng Locations để lấy địa chỉ
                    var addresses = await _context.Locations
                                            .Where(x => locNames.Contains(x.Name))
                                            .Select(x => x.Address)
                                            .Where(x => !string.IsNullOrEmpty(x))
                                            .ToListAsync();

                    if (addresses.Any())
                    {
                        fullAddress = string.Join(" - ", addresses);
                    }
                }

                // 2. Lịch trình
                var sbSchedule = new StringBuilder();
                if (@event.Schedule != null && @event.Schedule.Any())
                {
                    sbSchedule.Append(@"<div style='margin-top: 20px; border-top: 1px dashed #660fbd; padding-top: 15px;'>
                        <p style='color: #ad92c9; font-size: 14px; font-weight: bold; margin: 0 0 10px 0; text-transform: uppercase; letter-spacing: 1px;'>LỊCH TRÌNH CHI TIẾT</p>
                        <table border='0' cellpadding='6' cellspacing='0' width='100%' style='background-color: #191022; border-radius: 8px;'>");
                    foreach (var item in @event.Schedule)
                    {
                        sbSchedule.Append($@"<tr>
                            <td style='color: #0bda73; font-family: monospace; font-size: 13px; font-weight: bold; white-space: nowrap; border-bottom: 1px solid #362348;' width='20%' valign='top'>{item.Time}</td>
                            <td style='color: #ffffff; font-size: 13px; border-bottom: 1px solid #362348;' valign='top'>{item.Description}</td>
                        </tr>");
                    }
                    sbSchedule.Append("</table></div>");
                }
                else
                {
                    sbSchedule.Append("<div style='margin-top: 20px; text-align: center; color: #666; font-style: italic;'>Chưa có lịch trình chi tiết.</div>");
                }

                // 3. Dịch vụ
                string servicesHtml = string.IsNullOrEmpty(@event.Services)
                    ? "<span style='color: #6c587c; font-style: italic;'>Không bao gồm dịch vụ</span>"
                    : string.Join(", ", @event.Services.Split(',').Select(s => $"<span style='color: #ffffff; background-color: #362348; padding: 2px 6px; border-radius: 4px; font-size: 12px; margin-right: 4px;'>{s.Trim()}</span>"));

                // 4. TIÊU ĐỀ EMAIL DỰA TRÊN LOGIC THANH TOÁN
                string titleHeader;

                // Nếu đã PAID (PayPal HOẶC MomoQR)
                if (booking.Status == "Paid")
                {
                    titleHeader = "VÉ ĐIỆN TỬ - THANH TOÁN THÀNH CÔNG!";
                }
                else // Cash (Pending)
                {
                    titleHeader = "XÁC NHẬN ĐẶT VÉ (CHƯA THANH TOÁN)";
                }

                string subject = $"[EVENT MASTER] Thông báo vé: {@event.Title} (#{booking.Id})";

                string body = $@"
                <!DOCTYPE html>
                <html>
                <body style='margin: 0; padding: 0; background-color: #130b1b; font-family: Arial, sans-serif;'>
                    <table border='0' cellpadding='0' cellspacing='0' width='100%' style='background-color: #130b1b;'>
                        <tr>
                            <td align='center' style='padding: 40px 10px;'>
                                <table border='0' cellpadding='0' cellspacing='0' width='600' style='background-color: #1e1629; border: 1px solid #362348; border-radius: 16px; overflow: hidden; box-shadow: 0 4px 20px rgba(0,0,0,0.5);'>
                                    <tr>
                                        <td align='center' style='padding: 30px; background-color: #191022; border-bottom: 1px solid #362348;'>
                                            <h2 style='margin: 0; color: #ffffff; font-size: 24px; letter-spacing: 2px; text-transform: uppercase;'>
                                                Event <span style='color: #d946ef;'>Master</span>
                                            </h2>
                                        </td>
                                    </tr>
                                    <tr>
                                        <td style='padding: 40px 30px;'>
                                            <h1 style='color: #0bda73; margin: 0 0 20px 0; font-size: 24px; text-align: center; text-transform: uppercase; letter-spacing: 1px;'>{titleHeader}</h1>
                                            <p style='color: #ad92c9; font-size: 15px; line-height: 24px; margin: 0 0 30px 0; text-align: center;'>
                                                Xin chào <strong style='color: #ffffff;'>{user.FullName ?? user.UserName}</strong>,<br>
                                                Thông tin vé của bạn như sau:
                                            </p>

                                            <div style='background-color: #2d1f3f; border-radius: 12px; border: 1px solid #660fbd; padding: 25px;'>
                                                <table border='0' cellpadding='6' cellspacing='0' width='100%'>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;' width='30%'>Sự kiện:</td>
                                                        <td style='color: #d946ef; font-size: 18px; font-weight: bold; text-transform: uppercase;'>{@event.Title}</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;'>Thời gian:</td>
                                                        <td style='color: #ffffff; font-size: 14px;'>{@event.StartDate:HH:mm dd/MM/yyyy}</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;'>Địa điểm:</td>
                                                        <td style='color: #ffffff; font-size: 14px;'>{@event.Location}</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px; vertical-align: top;'>Địa chỉ:</td>
                                                        <td style='color: #ffffff; font-size: 14px; font-style: italic;'>{fullAddress}</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;'>Dịch vụ:</td>
                                                        <td style='color: #ffffff; font-size: 14px;'>{servicesHtml}</td>
                                                    </tr>
                                                    <tr><td colspan='2' style='padding: 10px 0;'><div style='border-top: 1px dashed #660fbd; opacity: 0.5;'></div></td></tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;'>Mã đơn:</td>
                                                        <td style='color: #ffffff; font-weight: bold;'>#{booking.Id}</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;'>Phương thức:</td>
                                                        <td style='color: #ffffff; font-weight: bold;'>{booking.PaymentMethod}</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px;'>Số lượng:</td>
                                                        <td style='color: #ffffff;'>{booking.Quantity} vé</td>
                                                    </tr>
                                                    <tr>
                                                        <td style='color: #ad92c9; font-size: 14px; font-weight: bold;'>TỔNG TIỀN:</td>
                                                        <td style='color: #0bda73; font-size: 22px; font-weight: bold;'>{booking.TotalPrice:N0} VNĐ</td>
                                                    </tr>
                                                </table>

                                                <div style='margin-top: 20px; border-top: 1px dashed #660fbd; padding-top: 15px;'>
                                                    <p style='color: #ad92c9; font-size: 14px; font-weight: bold; margin: 0 0 5px 0; text-transform: uppercase; letter-spacing: 1px;'>MÔ TẢ SỰ KIỆN</p>
                                                    <p style='color: #e0e0e0; font-size: 13px; line-height: 1.6; margin: 0; white-space: pre-line; background-color: #191022; padding: 10px; border-radius: 8px;'>{(@event.Description ?? "Không có mô tả.")}</p>
                                                </div>

                                                {sbSchedule.ToString()}
                                            </div>

                                            <p style='color: #ad92c9; font-size: 13px; text-align: center; margin-top: 30px; font-style: italic; opacity: 0.8;'>
                                                Vui lòng xuất trình mã đơn hàng <strong>#{booking.Id}</strong> tại quầy check-in.
                                            </p>
                                        </td>
                                    </tr>
                                    <tr>
                                        <td align='center' style='padding: 20px; background-color: #191022; border-top: 1px solid #362348;'>
                                            <p style='color: #6c587c; font-size: 12px; margin: 0;'>© 2024 Event Master. All rights reserved.</p>
                                        </td>
                                    </tr>
                                </table>
                            </td>
                        </tr>
                    </table>
                </body>
                </html>";

                await _emailService.SendEmailAsync(user.Email, subject, body);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi gửi mail: " + ex.Message);
            }
        }
    }
}