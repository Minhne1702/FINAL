using FINAL.Data;
using FINAL.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FINAL.Controllers
{
    [Authorize(Roles = "Stakeholder")]
    public class ManagerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ManagerController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // =========================================================
        // 1. INDEX (DASHBOARD) - ĐÃ SỬA LOGIC TÍNH TIỀN
        // =========================================================
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Redirect("/Identity/Account/Login");

            var eventsQuery = _context.Events.Include(e => e.Bookings).AsQueryable();

            if (!User.IsInRole("Admin"))
            {
                eventsQuery = eventsQuery.Where(e => e.OrganizerId == user.Id);
            }

            var events = await eventsQuery.OrderByDescending(e => e.StartDate).ToListAsync();

            var stats = events.Select(e => {
                // Tính toán riêng lẻ trước cho gọn
                decimal paid = e.Bookings?.Where(b => b.Status == "Paid").Sum(b => b.TotalPrice) ?? 0;
                decimal unpaid = e.Bookings?.Where(b => b.Status == "Pending").Sum(b => b.TotalPrice) ?? 0;

                return new EventStatsViewModel
                {
                    EventId = e.Id,
                    Title = e.Title,
                    StartDate = e.StartDate,
                    TotalTickets = e.NumberOfTickets,

                    // Vé đã bán (tính cả Paid và Pending vì Pending là khách đã đặt chỗ rồi)
                    TicketsSold = e.Bookings?.Where(b => b.Status == "Paid" || b.Status == "Pending").Sum(b => b.Quantity) ?? 0,

                    OriginalCost = e.TotalCost,
                    TicketPrice = e.TicketPrice,

                    // >>>>> 3 DÒNG QUAN TRỌNG MỚI THÊM <<<<<
                    PaidRevenue = paid,      // Tiền đã về túi (PayPal, QR)
                    UnpaidRevenue = unpaid,  // Tiền mặt chờ thu (Pending)
                    Revenue = paid + unpaid, // Tổng doanh thu dự kiến
                    // >>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>

                    IsActive = e.IsActive
                };
            }).ToList();

            return View(stats);
        }


        // =========================================================
        // 3. BILLLIST
        // =========================================================
        public async Task<IActionResult> BillList()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Redirect("/Identity/Account/Login");

            var eventsQuery = _context.Events
                .Include(e => e.Bookings)
                .AsQueryable();

            if (!User.IsInRole("Admin"))
            {
                eventsQuery = eventsQuery.Where(e => e.OrganizerId == user.Id);
            }

            var myEvents = await eventsQuery.OrderByDescending(e => e.StartDate).ToListAsync();

            return View(myEvents);
        }

        // =========================================================
        // 4. CUSTOMERS
        // =========================================================
        public async Task<IActionResult> Customers()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Redirect("/Identity/Account/Login");

            var bookingsQuery = _context.Bookings
                .Include(b => b.Customer)
                .Include(b => b.Event)
                .AsQueryable();

            if (!User.IsInRole("Admin"))
            {
                bookingsQuery = bookingsQuery.Where(b => b.Event.OrganizerId == user.Id);
            }

            var bookings = await bookingsQuery.OrderByDescending(b => b.BookingDate).ToListAsync();
            return View(bookings);
        }
    }
}