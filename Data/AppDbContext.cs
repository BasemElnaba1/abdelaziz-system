using System.Linq;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Data
{
    public class AppDbContext : IdentityDbContext<Users>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // TODO: Replace with dependency injection after ManagerServices migration.
        // Temporary migration compatibility layer ONLY for existing legacy call sites.
        // No new code should depend on this pattern.
        public static DbContextOptions<AppDbContext> Options { get; private set; }

        public static void InitializeOptions(DbContextOptions<AppDbContext> options)
        {
            Options = options;
        }

        public DbSet<BankAccounts> BankAccounts { get; set; }
        public DbSet<Bounce> Bounces { get; set; }
        public DbSet<CaseContract> CaseContracts { get; set; }
        public DbSet<Cash> Cash { get; set; }
        public DbSet<Cheque> Cheques { get; set; }
        public DbSet<ChequeWithOutDate> ChequeWithOutDates { get; set; }
        public DbSet<CloseContract> CloseContracts { get; set; }
        public DbSet<Configuration> Configurations { get; set; }
        public DbSet<Contract> Contracts { get; set; }
        public DbSet<Deposit> Deposits { get; set; }
        public DbSet<EmailContractHistory> EmailContractHistories { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<Expenses> Expenses { get; set; }
        public DbSet<Installment> Installments { get; set; }
        public DbSet<Investment> Investments { get; set; }
        public DbSet<MultiUnit> MultiUnits { get; set; }
        public DbSet<Owner> Owners { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Project> Projects { get; set; }
        public DbSet<ProjectOwner> ProjectOwners { get; set; }
        public DbSet<Refunds> Refunds { get; set; }
        public DbSet<Request> Requests { get; set; }
        public DbSet<Salaries> Salaries { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<SupplierContract> SupplierContracts { get; set; }
        public DbSet<SupplierServices> SupplierServices { get; set; }
        public DbSet<Tax> Taxes { get; set; }
        public DbSet<TaxPayment> TaxPayments { get; set; }
        public DbSet<Tenant> Tenants { get; set; }
        public DbSet<TenantIdentification> TenantIdentifications { get; set; }
        public DbSet<Termination> Terminations { get; set; }
        public DbSet<Transfer> Transfers { get; set; }
        public DbSet<TypeOfService> TypeOfServices { get; set; }
        public DbSet<Unit> Units { get; set; }
        public DbSet<UnitHistory> UnitHistories { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Owner>()
                .HasOne(owner => owner.ApplicationUser)
                .WithOne()
                .HasForeignKey<Owner>(owner => owner.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Owner>()
                .HasIndex(owner => owner.ApplicationUserId)
                .IsUnique();

            builder.Entity<ProjectOwner>()
                .HasKey(ownership => new { ownership.ProjectId, ownership.OwnerId });

            builder.Entity<ProjectOwner>()
                .Property(ownership => ownership.OwnershipPercentage)
                .HasPrecision(18, 2);

            builder.Entity<ProjectOwner>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_ProjectOwner_OwnershipPercentage",
                    "OwnershipPercentage > 0 AND OwnershipPercentage <= 100"));

            builder.Entity<ProjectOwner>()
                .HasOne(ownership => ownership.Project)
                .WithMany(project => project.ProjectOwners)
                .HasForeignKey(ownership => ownership.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProjectOwner>()
                .HasOne(ownership => ownership.Owner)
                .WithMany(owner => owner.ProjectOwners)
                .HasForeignKey(ownership => ownership.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                var clrType = entityType.ClrType;
                if (clrType != null && typeof(BaseModel).IsAssignableFrom(clrType))
                {
                    foreach (var foreignKey in entityType.GetForeignKeys())
                    {
                        if (foreignKey.PrincipalEntityType.ClrType == typeof(Users))
                        {
                            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
                        }
                    }
                }
            }

            foreach (var foreignKey in builder.Model.GetEntityTypes()
                .Where(t => t.ClrType?.Namespace == "HossamFullAuth.Models.Entities")
                .SelectMany(t => t.GetForeignKeys()))
            {
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
            }

            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties()
                    .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
                {
                    property.SetColumnType("decimal(18,2)");
                }
            }
        }
    }
}
