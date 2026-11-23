using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Options;
using HossamFullAuth.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HossamFullAuth.Services.Services;

public class SeedService
{
    private static readonly (string Email, string UserName, string FullName, string Password)[] DefaultAdmins =
    [
        ("Hossamelnaba@realstate.com", "Hossamelnaba@realstate.com", "Hossam Elnaba", "Hossam@2026!"),
        ("Ahmed@realstate.com", "Ahmed@realstate.com", "Ahmed", "Ahmed@2026!")
    ];

    public static async Task SeedData(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var initialAdmin = scope.ServiceProvider.GetRequiredService<IOptions<InitialAdminOptions>>().Value;
        var initialEmployees = scope.ServiceProvider.GetRequiredService<IOptions<InitialEmployeesOptions>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<SeedService>>();

        try
        {
            await context.Database.MigrateAsync();

            await AddRoleAsync(roleManager, ApplicationRoles.Admin);
            await AddRoleAsync(roleManager, ApplicationRoles.Employee);
            await AddRoleAsync(roleManager, ApplicationRoles.User);
            await AddRoleAsync(roleManager, ApplicationRoles.Owner);
            await AddRoleAsync(roleManager, ApplicationRoles.Supplier);

            if (HasInitialAdmin(initialAdmin))
            {
                await EnsureUserInRoleAsync(userManager, initialAdmin.Email, initialAdmin.UserName,
                    initialAdmin.FullName, initialAdmin.Password, ApplicationRoles.Admin);
            }
            else
            {
                logger.LogInformation(
                    "Initial administrator seeding skipped because protected InitialAdmin configuration is incomplete.");
            }

            foreach (var admin in DefaultAdmins)
            {
                await EnsureUserInRoleAsync(
                    userManager,
                    admin.Email,
                    admin.UserName,
                    admin.FullName,
                    admin.Password,
                    ApplicationRoles.Admin,
                    syncDefaultPassword: true);
            }

            await SeedEmployeeIfConfigured(userManager, logger, initialEmployees.Employee1Email,
                initialEmployees.Employee1Password, "employee1", "Employee 1");
            await SeedEmployeeIfConfigured(userManager, logger, initialEmployees.Employee2Email,
                initialEmployees.Employee2Password, "employee2", "Employee 2");
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "Database migration or initial account seeding failed.");
            throw;
        }
    }

    private static bool HasInitialAdmin(InitialAdminOptions options) =>
        !string.IsNullOrWhiteSpace(options.Email)
        && !string.IsNullOrWhiteSpace(options.UserName)
        && !string.IsNullOrWhiteSpace(options.FullName)
        && !string.IsNullOrWhiteSpace(options.Password);

    private static async Task SeedEmployeeIfConfigured(
        UserManager<Users> userManager,
        ILogger logger,
        string email,
        string password,
        string userName,
        string fullName)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation(
                "Initial employee {InitialEmployeeName} seeding skipped because protected configuration is incomplete.",
                fullName);
            return;
        }

        await EnsureUserInRoleAsync(userManager, email, userName, fullName, password, ApplicationRoles.Employee);
    }

    private static async Task AddRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
    {
        if (await roleManager.RoleExistsAsync(roleName))
        {
            return;
        }

        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Unable to create the {roleName} role: {FormatErrors(result)}");
        }
    }

    private static async Task EnsureUserInRoleAsync(UserManager<Users> userManager, string email, string userName,
        string fullName, string password, string roleName, bool syncDefaultPassword = false)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new Users
            {
                UserName = userName,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString()
            };

            EnsureSucceeded(await userManager.CreateAsync(user, password), $"Unable to create the initial {roleName} user");
        }
        else if (syncDefaultPassword)
        {
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                EnsureSucceeded(await userManager.UpdateAsync(user), $"Unable to confirm {email}");
            }

            if ((user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow) || user.AccessFailedCount > 0)
            {
                EnsureSucceeded(await userManager.SetLockoutEndDateAsync(user, null), $"Unable to unlock {email}");
                EnsureSucceeded(await userManager.ResetAccessFailedCountAsync(user), $"Unable to reset failed attempts for {email}");
            }

            if (!await userManager.HasPasswordAsync(user))
            {
                EnsureSucceeded(await userManager.AddPasswordAsync(user, password), $"Unable to set default password for {email}");
            }
            else if (!await userManager.CheckPasswordAsync(user, password))
            {
                EnsureSucceeded(await userManager.RemovePasswordAsync(user), $"Unable to clear previous password for {email}");
                EnsureSucceeded(await userManager.AddPasswordAsync(user, password), $"Unable to set default password for {email}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, roleName))
        {
            EnsureSucceeded(await userManager.AddToRoleAsync(user, roleName), $"Unable to assign the {roleName} role");
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string context)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{context}: {FormatErrors(result)}");
        }
    }

    private static string FormatErrors(IdentityResult result) =>
        string.Join(", ", result.Errors.Select(error => error.Description));
}
