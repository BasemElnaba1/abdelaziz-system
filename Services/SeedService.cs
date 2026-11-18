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
        string fullName, string password, string roleName)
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

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to create the initial {roleName} user: {FormatErrors(createResult)}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, roleName))
        {
            var roleResult = await userManager.AddToRoleAsync(user, roleName);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to assign the {roleName} role: {FormatErrors(roleResult)}");
            }
        }
    }

    private static string FormatErrors(IdentityResult result) =>
        string.Join(", ", result.Errors.Select(error => error.Description));
}
