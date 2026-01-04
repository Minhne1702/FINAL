using FINAL.Models;
using Microsoft.AspNetCore.Identity;

namespace FINAL.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAndAdminAsync(IServiceProvider service)
        {

            var userManager = service.GetService<UserManager<ApplicationUser>>();
            var roleManager = service.GetService<RoleManager<IdentityRole>>();


            await roleManager.CreateAsync(new IdentityRole("Admin"));
            await roleManager.CreateAsync(new IdentityRole("Stakeholder"));
            await roleManager.CreateAsync(new IdentityRole("Customer"));


            var adminUser = await userManager.FindByEmailAsync("admin@gmail.com");
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = "admin@gmail.com",
                    Email = "admin@gmail.com",
                    EmailConfirmed = true,
                    FullName = "System Administrator",
                    IsStakeholder = false
                };

                await userManager.CreateAsync(adminUser, "Admin@123");

                await userManager.AddToRoleAsync(adminUser, "Admin");
            }


            var managerUser = await userManager.FindByEmailAsync("manager@gmail.com");
            if (managerUser == null)
            {
                managerUser = new ApplicationUser
                {
                    UserName = "manager@gmail.com",
                    Email = "manager@gmail.com",
                    EmailConfirmed = true,
                    FullName = "Event Manager",
                    IsStakeholder = true
                };
                await userManager.CreateAsync(managerUser, "Manager@123");
                await userManager.AddToRoleAsync(managerUser, "Stakeholder");
            }
        }
    }
}