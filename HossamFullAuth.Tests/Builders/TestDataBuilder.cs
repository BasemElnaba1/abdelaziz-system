using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using Type = HossamFullAuth.Models.Enums.Type;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Builders;

public static class TestDataBuilder
{
    public const string AuditUserId = "phase7-audit-user";

    public static Users User(string id, string email) => new()
    {
        Id = id,
        FullName = id,
        UserName = email,
        NormalizedUserName = email.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        EmailConfirmed = true,
        SecurityStamp = Guid.NewGuid().ToString("N")
    };

    public static Project Project(string name = "Test Project") => Audit(new Project
    {
        Name = name,
        Address = "Test address",
        Emirates = Emirate.AbuDhabi,
        PrpNo = $"PRP-{Guid.NewGuid():N}",
        LandNo = string.Empty,
        PlotNo = string.Empty,
        ElectricityAndWaterAcoount = string.Empty,
        TypeOfProject = TypeOfProject.Building,
        NoofUnits = 20,
        UnitsCount = 0
    });

    public static Unit Unit(int projectId, string name = "U-1", UnitState state = UnitState.Vacant) =>
        Audit(new Unit
        {
            ProjectId = projectId,
            Name = name,
            NumberOfRooms = 1,
            TawtheeqNo = string.Empty,
            PremiseNo = string.Empty,
            FloorNo = string.Empty,
            State = state,
            TypeOfUnit = TypeOfUnit.Flat
        });

    public static Tenant Tenant(string suffix = "1", Type type = Type.Person) => Audit(new Tenant
    {
        FirstName = "Tenant",
        LastName = suffix,
        Type = type,
        PhoneNo = "000",
        OfficeNumber = string.Empty,
        Email = $"tenant-{suffix}@example.test"
    });

    public static Deposit Deposit(decimal amount = 1_000) => Audit(new Deposit
    {
        DepositType = DepositType.ChequeWithOutDate,
        ChequeWithOutDate = Audit(new ChequeWithOutDate { Amount = amount })
    });

    public static Contract Contract(
        int unitId,
        int tenantId,
        int depositId,
        DateTime start,
        DateTime end,
        decimal amount = 12_000) => Audit(new Contract
    {
        UnitId = unitId,
        TenantId = tenantId,
        DepositId = depositId,
        CreateContractDate = start.AddDays(-10),
        StartDate = start,
        EndDate = end,
        ContractAmount = amount,
        Notes = string.Empty,
        TawtheeqNo = "T-1",
        NoOfPayments = 1,
        TypeOfPayment = TypeOfPayment.Cash,
        HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
        ContractState = ContractState.New,
        SignAtt = string.Empty,
        TawtheeqAtt = string.Empty,
        InvoiceNo = $"INV/{start.Year}/001"
    });

    public static Payment Payment(
        int contractId,
        decimal amount,
        DateTime date,
        State state = State.ClearPayment,
        PaymentType type = PaymentType.RentPayment) => Audit(new Payment
    {
        ContractId = contractId,
        Amount = amount,
        Date = date,
        State = state,
        Type = type,
        TypeOfPayment = TypeOfPayment.Cash,
        ObligationPeriodStart = date.Date,
        ObligationPeriodEnd = date.Date,
        Cash = Audit(new Cash
        {
            Amount = amount,
            ReceivedDate = date,
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        }),
        Notes = string.Empty
    });

    public static Supplier Supplier() => Audit(new Supplier
    {
        Name = "Supplier",
        AccNO = string.Empty,
        PhoneNumber = "000",
        PhoneNumber2 = string.Empty,
        Email = "supplier@example.test",
        Address = string.Empty,
        BankName = string.Empty
    });

    public static TypeOfService ServiceType() => Audit(new TypeOfService { Name = "Maintenance" });

    public static Request Request(
        int projectId,
        int? unitId,
        int supplierId,
        int serviceTypeId,
        int paymentCount = 1) => Audit(new Request
    {
        ProjectId = projectId,
        UnitId = unitId,
        SupplierId = supplierId,
        TypeOfServiceId = serviceTypeId,
        Type = unitId.HasValue ? "unit" : "project",
        Description = string.Empty,
        Date = new DateTime(2026, 4, 1),
        Amount = 1_000,
        NOOfPayment = paymentCount,
        State = StateOfRequest.inprogress
    });

    public static Expenses Expense(int requestId, decimal amount, bool isDone = true) => Audit(new Expenses
    {
        RequestId = requestId,
        Amount = amount,
        Date = new DateTime(2026, 4, 15),
        IsDone = isDone,
        ReceiptAtt = string.Empty,
        ApprovalAtt = string.Empty,
        Description = string.Empty
    });

    public static Owner Owner(string applicationUserId, string name = "Owner") => Audit(new Owner
    {
        ApplicationUserId = applicationUserId,
        Name = name,
        PhoneNo = "000",
        OfficeNumber = string.Empty,
        Address = string.Empty,
        TrnNo = string.Empty,
        PortalAccessEnabled = true
    });

    public static async Task SeedAuditUserAsync(AppDbContext context)
    {
        if (!await context.Users.AnyAsync(user => user.Id == AuditUserId))
        {
            context.Users.Add(User(AuditUserId, "audit@example.test"));
            await context.SaveChangesAsync();
        }
    }

    public static T Audit<T>(T entity) where T : BaseModel
    {
        entity.CreatedByUser = AuditUserId;
        entity.UpdatedByUser = AuditUserId;
        return entity;
    }
}
