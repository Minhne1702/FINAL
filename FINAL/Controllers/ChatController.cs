using FINAL.Data;
using FINAL.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FINAL.Controllers
{
    [Authorize]
    public class ChatController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ChatController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            var messages = await _context.ChatMessages
                .Where(m => m.SenderId == user.Id || m.ReceiverId == user.Id)
                .OrderBy(m => m.Timestamp)
                .ToListAsync();

            ViewBag.CurrentUserId = user.Id;
            return View(messages);
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromBody] ChatMessage model)
        {
            var user = await _userManager.GetUserAsync(User);
            model.SenderId = user.Id;
            model.Timestamp = DateTime.Now;
            if (string.IsNullOrEmpty(model.ReceiverId))
            {
                model.ReceiverId = null;
            }

            _context.ChatMessages.Add(model);
            await _context.SaveChangesAsync();

            return Ok();
        }
        [Authorize(Roles = "Stakeholder")]
        public async Task<IActionResult> Manager()
        {

            var senderIds = await _context.ChatMessages
                .Select(m => m.SenderId)
                .Distinct()
                .ToListAsync();

            var currentUserId = _userManager.GetUserId(User);
            var customers = await _context.Users
                .Where(u => senderIds.Contains(u.Id) && u.Id != currentUserId)
                .ToListAsync();

            return View(customers);
        }


        [Authorize(Roles = "Stakeholder")]
        public async Task<IActionResult> Conversation(string customerId)
        {
            if (string.IsNullOrEmpty(customerId)) return NotFound();

            var currentManagerId = _userManager.GetUserId(User);

            var messages = await _context.ChatMessages
                .Where(m => (m.SenderId == customerId && m.ReceiverId == null) ||
                            (m.SenderId == customerId && m.ReceiverId == currentManagerId) ||
                            (m.SenderId == currentManagerId && m.ReceiverId == customerId))
                .OrderBy(m => m.Timestamp)
                .ToListAsync();

            var customer = await _context.Users.FindAsync(customerId);
            ViewBag.CustomerName = customer.FullName ?? customer.UserName;
            ViewBag.CustomerId = customerId;
            ViewBag.CurrentUserId = currentManagerId;

            return View(messages);
        }
    }
}