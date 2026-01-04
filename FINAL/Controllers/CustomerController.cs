using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FINAL.Controllers
{
    [Authorize] // Bắt buộc đăng nhập
    public class CustomerController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}