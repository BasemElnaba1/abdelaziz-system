# HossamFullAuth

## Tailwind UI foundation

The application shell is built on a reusable Tailwind CSS foundation with a responsive top navbar as the primary navigation (no permanent sidebar).

- **Source styles**: `src/styles/` — `globals.css` (theme/base), `components.css` (reusable classes via `@apply`), `utilities.css` (custom utilities). Entry point is `src/styles/app.css`.
- **Build output**: `wwwroot/css/app.css` (gitignored, generated).
- **Reusable Razor components**: `Views/Shared/Components/` split into `Layout/` (AppShell, MainContent, Footer), `Navigation/` (TopNavbar, NavLink, NavGroup, UserMenu), `UI/` (Button, Input, Card, Badge, Modal, Dropdown, Container), and `Feedback/` (Alert, Toast, Spinner, EmptyState).
- **Component models**: `ViewModels/UI/`.
- **Interactions** (dropdowns, mobile menu, modals, toasts): vanilla JS in `wwwroot/js/site.js`, driven by `data-app-*` attributes.

The shell is wired through `Views/Shared/_Layout.cshtml` → `Components/Layout/_MainContent` → `Components/Layout/_AppShell`. Pages can supply their own navigation by setting `ViewData["TopNavbarModel"]`.

### Building Tailwind CSS

Requires Node.js 20+ (an `.nvmrc` is provided):

```bash
nvm use            # selects the Node version from .nvmrc
npm install        # first time only
npm run tailwind:build   # one-off production build
npm run tailwind:watch   # rebuild on change during development
```

## Initial administrator configuration

The initial administrator is intentionally not stored in `appsettings.json`. For local development, configure it with .NET user secrets:

```powershell
dotnet user-secrets set "InitialAdmin:Email" "admin@example.com"
dotnet user-secrets set "InitialAdmin:UserName" "admin"
dotnet user-secrets set "InitialAdmin:FullName" "Administrator"
dotnet user-secrets set "InitialAdmin:Password" "use-a-unique-strong-password"
```

For hosted environments, provide the same values through protected configuration, such as environment variables named `InitialAdmin__Email`, `InitialAdmin__UserName`, `InitialAdmin__FullName`, and `InitialAdmin__Password`.

## Initial employee configuration

The `Employee` role is intended for internal read/write access. It can access operational routes alongside administrators, but not administrator-only routes. Store the two initial employee accounts in user secrets for local development:

```powershell
dotnet user-secrets set "InitialEmployees:Employee1Email" "employee1@yourdomain.com"
dotnet user-secrets set "InitialEmployees:Employee1Password" "EmpPass123!"
dotnet user-secrets set "InitialEmployees:Employee2Email" "employee2@yourdomain.com"
dotnet user-secrets set "InitialEmployees:Employee2Password" "EmpPass123!"
```

For hosted environments, use the protected environment-variable equivalents: `InitialEmployees__Employee1Email`, `InitialEmployees__Employee1Password`, `InitialEmployees__Employee2Email`, and `InitialEmployees__Employee2Password`.

The seed routine checks each email before creation, uses ASP.NET Core Identity's password hashing, and assigns `Employee` only when the account does not already have that role.

## Route authorization

ASP.NET Core policies provide the equivalent of route guards:

```csharp
[Authorize(Policy = AuthorizationPolicies.AdministratorsOnly)]
// Equivalent to: requireRole(["Admin"])

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
// Equivalent to: requireRole(["Admin", "Employee"])

[Authorize(Policy = AuthorizationPolicies.AnyApplicationUser)]
// Equivalent to: requireRole(["Admin", "Employee", "User"])
```

At startup, the application applies pending EF Core migrations, creates the `Admin`, `Employee`, and `User` roles, then creates the configured initial accounts when they do not already exist. If either step fails, startup stops and the failure is logged.
