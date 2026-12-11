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
using HossamFullAuth.Services.Report;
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
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Email;
using HossamFullAuth.Services.FinancialReconciliation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Sqlite;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);
var maximumAttachmentSize = builder.Configuration.GetValue<long?>(
                                $"{FileStorageOptions.SectionName}:MaxFileSizeBytes")
                            ?? 10 * 1024 * 1024;
var maximumUploadRequestSize = checked(maximumAttachmentSize * 4 + 1024 * 1024);

builder.WebHost.ConfigureKestrel(options =>
    options.Limits.MaxRequestBodySize = maximumUploadRequestSize);
builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = maximumUploadRequestSize);

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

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
            string.IsNullOrWhiteSpace(options.Employee1Email)
            || string.IsNullOrWhiteSpace(options.Employee2Email)
            || !string.Equals(options.Employee1Email, options.Employee2Email, StringComparison.OrdinalIgnoreCase),
        "Initial employee email addresses must be unique.")
    .ValidateOnStart();

builder.Services
    .AddOptions<FileStorageOptions>()
    .Bind(builder.Configuration.GetSection(FileStorageOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(options => options.AllowedExtensions.Length > 0,
        "At least one attachment extension must be allowed.")
    .ValidateOnStart();

builder.Services.AddOptions<EmailOptions>()
    .Bind(builder.Configuration.GetSection(EmailOptions.SectionName));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString) ||
    connectionString.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
{
    connectionString = "Data Source=auth.db";
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<AppDbContext>());

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<IApplicationLogManagerService, ApplicationLogManagerService>();
builder.Services.AddScoped<IBankAccountServiceManager, BankAccountServiceManager>();
builder.Services.AddScoped<IBankAccountSelectionService, BankAccountSelectionService>();
builder.Services.AddScoped<IPropertyBankAccountResolver, PropertyBankAccountResolver>();
builder.Services.AddScoped<IPaymentRoutingService, PaymentRoutingService>();
builder.Services.AddScoped<IPropertyBankAccountService, PropertyBankAccountService>();
builder.Services.AddScoped<IAccountTransferService, AccountTransferService>();
builder.Services.AddScoped<ICollectionsService, CollectionsService>();
builder.Services.AddScoped<IBankAccountLedgerIntegrityService, BankAccountLedgerIntegrityService>();
builder.Services.AddScoped<IBankAccountLedgerQueryService, BankAccountLedgerQueryService>();
builder.Services.AddScoped<IOwnerAccountActivationService, OwnerAccountActivationService>();
builder.Services.AddScoped<IContractManagerService, ContractManagerService>();
builder.Services.AddScoped<IContractLifecycleService, ContractLifecycleService>();
builder.Services.AddScoped<IContractScheduleService, ContractScheduleService>();
builder.Services.AddScoped<IChequeManagerService, ChequeManagerService>();
builder.Services.AddScoped<IDepositManagerService, DepositManagerService>();
builder.Services.AddScoped<IDashboardManagerService, DashboardManagerService>();
builder.Services.AddScoped<IEmailHistoryManagerService, EmailHistoryManagerService>();
builder.Services.AddScoped<IEmployeeManagerService, EmployeeManagerService>();
builder.Services.AddScoped<IExpensesManagerServices, ExpensesManagerServices>();
builder.Services.AddScoped<IExpenseScheduleService, ExpenseScheduleService>();
builder.Services.AddScoped<IExpenseOperationsService, ExpenseOperationsService>();
builder.Services.AddScoped<IExpenseQueryService, ExpenseQueryService>();
builder.Services.AddScoped<IInstallmentManagerService, InstallmentManagerService>();
builder.Services.AddScoped<IInvestmentManagerService, InvestmentManagerService>();
builder.Services.AddScoped<IMultiUnitManagerService, MultiUnitManagerService>();
builder.Services.AddScoped<IOwnerIncomeService, OwnerIncomeService>();
builder.Services.AddScoped<IOwnerManagerService, OwnerManagerService>();
builder.Services.AddScoped<IPaymentManagerService, PaymentManagerService>();
builder.Services.AddScoped<IPaymentRecordingService, PaymentRecordingService>();
builder.Services.AddScoped<IPaymentFinancialCollectionEvaluator, PaymentFinancialCollectionEvaluator>();
builder.Services.AddScoped<IFinancialReconciliationService, FinancialReconciliationService>();
builder.Services.AddScoped<IFinancialReconciliationCaseService, FinancialReconciliationCaseService>();
builder.Services.AddScoped<IFinancialReconciliationExecutionService, FinancialReconciliationExecutionService>();
builder.Services.AddScoped<IFinancialReconciliationIntegrityEvaluator, FinancialReconciliationIntegrityEvaluator>();
builder.Services.AddScoped<IFinancialReconciliationIntegrityService, FinancialReconciliationIntegrityService>();
builder.Services.AddScoped<IProjectManagerService, ProjectManagerService>();
builder.Services.AddScoped<IRequestManagerService, RequestManagerService>();
builder.Services.AddScoped<IMaintenanceRoutingService, MaintenanceRoutingService>();
builder.Services.AddScoped<IServiceRequestWorkflowService, ServiceRequestWorkflowService>();
builder.Services.AddScoped<IMainReportService, MainReportService>();
builder.Services.AddScoped<ISalaryManagerService, SalaryManagerService>();
builder.Services.AddScoped<IBounceManagerService, BounceManagerService>();
builder.Services.AddScoped<ISupplierManagerServices, SupplierManagerServices>();
builder.Services.AddScoped<ISupplierQueryService, SupplierQueryService>();
builder.Services.AddScoped<ISupplierContractManagerService, SupplierContractManagerService>();
builder.Services.AddScoped<ISupplierContractQueryService, SupplierContractQueryService>();
builder.Services.AddScoped<ISupplierServiceManagerService, SupplierServiceManagerService>();
builder.Services.AddScoped<ITaxPaymentManagerService, TaxPaymentManagerService>();
builder.Services.AddScoped<ITaxSettingManagerService, TaxSettingsManagerService>();
builder.Services.AddScoped<ITenantManagerService, TenantManagerService>();
builder.Services.AddScoped<ITenantIdentityLinkService, TenantIdentityLinkService>();
builder.Services.AddScoped<ICurrentTenantService, CurrentTenantService>();
builder.Services.AddScoped<HossamFullAuth.Services.Supplier.SupplierPortalService>();
builder.Services.AddScoped<ITenantPortalDashboardService, TenantPortalDashboardService>();
builder.Services.AddScoped<ITypeOfServiceManagerService, TypeOfServiceManagerService>();
builder.Services.AddScoped<IUnitManagerService, UnitManagerService>();
builder.Services.AddScoped<IUnitHistoryManagerService, UnitHistoryManagerService>();
builder.Services.AddScoped<IUnitOccupancySyncService, UnitOccupancySyncService>();
builder.Services.AddHostedService<UnitOccupancySyncHostedService>();
builder.Services.AddSingleton<IFileStorageService, LocalFileStorageService>();
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<ITenantEmailService, TenantEmailService>();
builder.Services.AddScoped<IContractReminderService, ContractReminderService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<ContractReminderHostedService>();
builder.Services.AddScoped<MaintenanceNotificationQueue>();
builder.Services.AddSingleton<MaintenanceNotificationSignal>();
builder.Services.AddScoped<IMaintenanceNotificationSender, MaintenanceNotificationSender>();
builder.Services.AddScoped<MaintenanceNotificationProcessor>();
builder.Services.AddHostedService<MaintenanceNotificationWorker>();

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
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy(AuthorizationPolicies.AdministratorsOnly,
        policy => policy.RequireRole(ApplicationRoles.Admin));

    options.AddPolicy(AuthorizationPolicies.AdministratorsAndEmployees,
        policy => policy.RequireRole(ApplicationRoles.Admin, ApplicationRoles.Employee));

    options.AddPolicy(AuthorizationPolicies.AnyApplicationUser,
        policy => policy.RequireRole(ApplicationRoles.Admin, ApplicationRoles.Employee, ApplicationRoles.User));

    options.AddPolicy(AuthorizationPolicies.OwnersOnly,
        policy => policy.RequireRole(ApplicationRoles.Owner));

    options.AddPolicy(AuthorizationPolicies.SupplierPortalUsersOnly, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole(ApplicationRoles.Supplier);
        policy.RequireAssertion(c => !c.User.IsInRole(ApplicationRoles.User)
            && !c.User.IsInRole(ApplicationRoles.Admin) && !c.User.IsInRole(ApplicationRoles.Employee)
            && !c.User.IsInRole(ApplicationRoles.Owner));
    });

    options.AddPolicy(AuthorizationPolicies.TenantPortalUsersOnly, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
            context.User.IsInRole(ApplicationRoles.User)
            && !context.User.IsInRole(ApplicationRoles.Supplier)
            && !context.User.IsInRole(ApplicationRoles.Admin)
            && !context.User.IsInRole(ApplicationRoles.Employee)
            && !context.User.IsInRole(ApplicationRoles.Owner));
    });
});

builder.Services.AddScoped<HossamFullAuth.Services.Pagination.ListPagination>();
builder.Services.AddScoped<HossamFullAuth.Services.Payment.PaymentWorkspaceQuery>();
builder.Services.AddScoped<HossamFullAuth.Services.Pagination.CatalogIndexQuery>();
var app = builder.Build();

await SeedService.SeedData(app.Services);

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
        var allowedNonOperationalPage = string.Equals(controller, "Error", StringComparison.OrdinalIgnoreCase)
                                        || (string.Equals(controller, "Home", StringComparison.OrdinalIgnoreCase)
                                            && action is "Error" or "Privacy");

        if (controller != null && !allowedOwnerPortal && !allowedAccountAction && !allowedNonOperationalPage)
        {
            var isBrowserNavigation = HttpMethods.IsGet(context.Request.Method)
                                      && string.Equals(
                                          context.Request.Headers["Sec-Fetch-Mode"].ToString(),
                                          "navigate",
                                          StringComparison.OrdinalIgnoreCase);
            if (isBrowserNavigation)
            {
                context.Response.Redirect("/OwnerDashboard");
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }

    await next();
});
app.UseAuthorization();

app.MapStaticAssets()
    .AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

// Exposes the top-level application entry point to WebApplicationFactory without
// changing runtime behavior.
public partial class Program;
