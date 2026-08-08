using HossamFullAuth.Options;
using HossamFullAuth.Security;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.ApplicationLog;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Deposit;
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

builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
});

// AddDbContext registers DbContextOptions<AppDbContext> as scoped, which cannot be
// resolved from the root provider. Register an eager singleton (built without a
// scope, so it holds no IServiceProvider reference) for the legacy static
// compatibility layer (AppDbContext.Options) and for root-level resolution below.
builder.Services.AddSingleton(new DbContextOptionsBuilder<AppDbContext>()
    .UseSqlServer(builder.Configuration.GetConnectionString("Default"))
    .Options);

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<AppDbContext>());

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<IApplicationLogManagerService, ApplicationLogManagerService>();
builder.Services.AddScoped<IBankAccountServiceManager, BankAccountServiceManager>();
builder.Services.AddScoped<IContractManagerService, ContractManagerService>();
builder.Services.AddScoped<IDepositManagerService, DepositManagerService>();
builder.Services.AddScoped<IEmailHistoryManagerService, EmailHistoryManagerService>();
builder.Services.AddScoped<IEmployeeManagerService, EmployeeManagerService>();
builder.Services.AddScoped<IExpensesManagerServices, ExpensesManagerServices>();
builder.Services.AddScoped<IInstallmentManagerService, InstallmentManagerService>();
builder.Services.AddScoped<IInvestmentManagerService, InvestmentManagerService>();
builder.Services.AddScoped<IMultiUnitManagerService, MultiUnitManagerService>();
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
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();


app.Run();
