using HossamFullAuth.Options;
using HossamFullAuth.Security;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.ApplicationLog;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Deposit;
using HossamFullAuth.Services.Dashboard;
using HossamFullAuth.Services.EmailHistory;
using HossamFullAuth.Services.Employee;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.Installment;
using HossamFullAuth.Services.Investment;
using HossamFullAuth.Services.MultiUnit;
using HossamFullAuth.Services.Owner;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Project;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Services.Salary;
using HossamFullAuth.Services.SalaryBounce;
using HossamFullAuth.Services.Services;
using HossamFullAuth.Services.Supplier;
using HossamFullAuth.Services.SupplierContract;
using HossamFullAuth.Services.SupplierService;
using HossamFullAuth.Services.TaxPayment;
using HossamFullAuth.Services.TaxSetting;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.Services.TypeOfService;
using HossamFullAuth.Services.Unit;
using HossamFullAuth.Services.UnitHistory;
using ApplicationUserService = HossamFullAuth.Services.Core.ApplicationUserService;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Sqlite;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services
    .AddOptions<InitialAdminOptions>()
    .Bind(builder.Configuration.GetSection(InitialAdminOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<InitialEmployeesOptions>()
    .Bind(builder.Configuration.GetSection(InitialEmployeesOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(options =>
            !string.Equals(options.Employee1Email, options.Employee2Email, StringComparison.OrdinalIgnoreCase),
        "Initial employee email addresses must be unique.")
    .ValidateOnStart();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString) ||
    connectionString.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
{
    connectionString = "Data Source=auth.db";
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

// AddDbContext registers DbContextOptions<AppDbContext> as scoped, which cannot be
// resolved from the root provider. Register an eager singleton (built without a
// scope, so it holds no IServiceProvider reference) for the legacy static
// compatibility layer (AppDbContext.Options) and for root-level resolution below.
builder.Services.AddSingleton(new DbContextOptionsBuilder<AppDbContext>()
    .UseSqlite(connectionString)
    .Options);

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<AppDbContext>());

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<IApplicationLogManagerService, ApplicationLogManagerService>();
builder.Services.AddScoped<IBankAccountServiceManager, BankAccountServiceManager>();
builder.Services.AddScoped<IOwnerAccountActivationService, OwnerAccountActivationService>();
builder.Services.AddScoped<IContractManagerService, ContractManagerService>();
builder.Services.AddScoped<IChequeManagerService, ChequeManagerService>();
builder.Services.AddScoped<IDepositManagerService, DepositManagerService>();
builder.Services.AddScoped<IDashboardManagerService, DashboardManagerService>();
builder.Services.AddScoped<IEmailHistoryManagerService, EmailHistoryManagerService>();
builder.Services.AddScoped<IEmployeeManagerService, EmployeeManagerService>();
builder.Services.AddScoped<IExpensesManagerServices, ExpensesManagerServices>();
builder.Services.AddScoped<IInstallmentManagerService, InstallmentManagerService>();
builder.Services.AddScoped<IInvestmentManagerService, InvestmentManagerService>();
builder.Services.AddScoped<IMultiUnitManagerService, MultiUnitManagerService>();
builder.Services.AddScoped<IOwnerIncomeService, OwnerIncomeService>();
builder.Services.AddScoped<IOwnerManagerService, OwnerManagerService>();
builder.Services.AddScoped<IPaymentManagerService, PaymentManagerService>();
builder.Services.AddScoped<IProjectManagerService, ProjectManagerService>();
builder.Services.AddScoped<IRequestManagerService, RequestManagerService>();
builder.Services.AddScoped<ISalaryManagerService, SalaryManagerService>();
builder.Services.AddScoped<IBounceManagerService, BounceManagerService>();
builder.Services.AddScoped<ISupplierManagerServices, SupplierManagerServices>();
builder.Services.AddScoped<ISupplierContractManagerService, SupplierContractManagerService>();
builder.Services.AddScoped<ISupplierServiceManagerService, SupplierServiceManagerService>();
builder.Services.AddScoped<ITaxPaymentManagerService, TaxPaymentManagerService>();
builder.Services.AddScoped<ITaxSettingManagerService, TaxSettingsManagerService>();
builder.Services.AddScoped<ITenantManagerService, TenantManagerService>();
builder.Services.AddScoped<ITypeOfServiceManagerService, TypeOfServiceManagerService>();
builder.Services.AddScoped<IUnitManagerService, UnitManagerService>();
builder.Services.AddScoped<IUnitHistoryManagerService, UnitHistoryManagerService>();

builder.Services.AddIdentity<Users, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireDigit = false;
    options.SignIn.RequireConfirmedEmail = false;
    options.SignIn.RequireConfirmedPhoneNumber = false;

})

    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthorizationPolicies.AdministratorsOnly,
        policy => policy.RequireRole(ApplicationRoles.Admin));

    options.AddPolicy(AuthorizationPolicies.AdministratorsAndEmployees,
        policy => policy.RequireRole(ApplicationRoles.Admin, ApplicationRoles.Employee));

    options.AddPolicy(AuthorizationPolicies.AnyApplicationUser,
        policy => policy.RequireRole(ApplicationRoles.Admin, ApplicationRoles.Employee, ApplicationRoles.User));

    options.AddPolicy(AuthorizationPolicies.OwnersOnly,
        policy => policy.RequireRole(ApplicationRoles.Owner));
});

var app = builder.Build();

// Resolve from the root provider (never disposed) so the statics below stay usable for the
// app lifetime. A scoped resolution would capture the scope's IServiceProvider and throw
// ObjectDisposedException once the scope is disposed.
AppDbContext.InitializeOptions(
    app.Services.GetRequiredService<DbContextOptions<AppDbContext>>());

await SeedService.SeedData(app.Services);

ApplicationUserService.Initialize(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
} 

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();

// Owner accounts have a deliberately narrow surface. This guards legacy MVC
// endpoints that predate policy-based authorization, while the Owner dashboard
// still performs record-level filtering in its database queries.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true
        && context.User.IsInRole(ApplicationRoles.Owner)
        && !context.User.IsInRole(ApplicationRoles.Admin)
        && !context.User.IsInRole(ApplicationRoles.Employee))
    {
        var controller = context.Request.RouteValues["controller"]?.ToString();
        var action = context.Request.RouteValues["action"]?.ToString();
        var allowedAccountAction = string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase)
                                   && action is "Login" or "Logout" or "ChangePassword" or "ActivateOwnerAccount" or "AccessDenied";
        var allowedOwnerPortal = string.Equals(controller, "OwnerDashboard", StringComparison.OrdinalIgnoreCase);
        var allowedError = string.Equals(controller, "Error", StringComparison.OrdinalIgnoreCase)
                           || (string.Equals(controller, "Home", StringComparison.OrdinalIgnoreCase)
                               && string.Equals(action, "Error", StringComparison.OrdinalIgnoreCase));

        if (controller != null && !allowedOwnerPortal && !allowedAccountAction && !allowedError)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }

    await next();
});
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();


app.Run();
