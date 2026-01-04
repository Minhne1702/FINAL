using FINAL.Data;
using FINAL.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FINAL.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var viewModel = new AdminDashboardViewModel
            {
                TotalUsers = await _context.Users.CountAsync(),
                TotalEvents = await _context.Events.CountAsync(),

                // Tính tổng doanh thu (Đã trả + Chưa trả)
                TotalRevenue = await _context.Bookings.SumAsync(b => b.TotalPrice),

                // 1. Đã thanh toán (Status = 'Paid') -> Bao gồm PayPal, MomoQR
                PaidRevenue = await _context.Bookings
                    .Where(b => b.Status == "Paid")
                    .SumAsync(b => b.TotalPrice),

                // 2. Chưa thanh toán (Status = 'Pending') -> Bao gồm Tiền mặt
                UnpaidRevenue = await _context.Bookings
                    .Where(b => b.Status == "Pending")
                    .SumAsync(b => b.TotalPrice)
            };

            return View(viewModel);
        }

        public async Task<IActionResult> AllEvents()
        {
            var events = await _context.Events
                .Include(e => e.Organizer)
                .Include(e => e.Schedule)
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();

            return View(events);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEvent(int id)
        {
            var @event = await _context.Events.FindAsync(id);
            if (@event != null)
            {
                _context.Events.Remove(@event);
                await _context.SaveChangesAsync();
                TempData["Message"] = "Đã xóa sự kiện thành công!";
            }
            return RedirectToAction(nameof(AllEvents));
        }
    }
}