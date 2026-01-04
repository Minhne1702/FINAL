using Microsoft.AspNetCore.Identity;

namespace FINAL.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FullName { get; set; }
        public string? Address { get; set; }
        public bool IsStakeholder { get; set; } = false;
    }
}