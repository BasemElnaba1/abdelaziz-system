using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.Tests.Services;

public sealed class DashboardNavigationTests
{
    [Fact]
    public void OwnerShell_ContainsDashboardWithoutMyProjectsNavbarItem()
    {
        var navigation = DashboardNavigation.CreateOwnerShell("Owner").Navigation;

        var item = Assert.Single(navigation);
        Assert.Equal("Dashboard", item.Label);
        Assert.Equal("OwnerDashboard", item.Controller);
        Assert.Equal("Index", item.Action);
        Assert.DoesNotContain(navigation, link => link.Label == "My Projects");
    }

    [Fact]
    public void StaffNavigation_FollowsExpectedOrder()
    {
        var navigation = DashboardNavigation.Create("Dashboard");

        Assert.Equal(
            [
                "Dashboard",
                "Properties",
                "Units",
                "Owners",
                "Tenants",
                "Contracts",
                "Payments",
                "Cheques",
                "Suppliers",
                "Supplier Contracts",
                "Expenses",
                "Reports"
            ],
            navigation.Select(link => link.Label).ToArray());
    }
}
