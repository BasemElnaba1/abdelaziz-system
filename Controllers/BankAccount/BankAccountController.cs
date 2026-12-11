using HossamFullAuth .Services.Accounts;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .ViewModels.Account;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;

namespace HossamFullAuth .Controllers.BankAccount
{
    [Authorize(Roles = RoleName.All)]
    public class BankAccountController : Controller
    {
        private readonly IBankAccountServiceManager _bankAccountManagerService;
        private readonly IBankAccountLedgerQueryService _ledgerQueryService;
        private readonly IBankAccountLedgerIntegrityService _ledgerIntegrityService;

        public BankAccountController(
            IBankAccountServiceManager bankAccountManagerService,
            IBankAccountLedgerQueryService ledgerQueryService,
            IBankAccountLedgerIntegrityService ledgerIntegrityService)
        {
            _bankAccountManagerService = bankAccountManagerService;
            _ledgerQueryService = ledgerQueryService;
            _ledgerIntegrityService = ledgerIntegrityService;
        }


        #region Actions

        [HttpGet]
        public ActionResult Index()
        {
            return View(_bankAccountManagerService.GetIndexPage());
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetAll(int id)
        {
            // Keep the legacy route shape, but account listing is no longer owner-scoped.
            _ = id;
            return View(_bankAccountManagerService.GetAccountsPage());
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create(int id = 0, int? projectId = null, bool modal = false)
        {
            // Keep /BankAccount/Create/{id} reachable for existing bookmarks; id no longer identifies an owner.
            _ = id;
            var model = projectId.HasValue
                ? _bankAccountManagerService.BuildCreateViewModelForProject(projectId.Value)
                : _bankAccountManagerService.BuildCreateViewModel();
            if (model == null) return NotFound();
            model.Modal = modal;
            return modal
                ? PartialView("~/Views/BankAccount/Components/_BankAccountCreateModal.cshtml", model)
                : View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateBankAccountViewModel viewModel)
        {
            if (ModelState.IsValid)
            {

                if (_bankAccountManagerService.Create(viewModel))
                {
                    if (viewModel.Modal)
                    {
                        var account = _bankAccountManagerService.Get(viewModel.Id);
                        return Json(new
                        {
                            succeeded = true,
                            account = new
                            {
                                account!.Id,
                                account.AccountName,
                                accountType = (int)account.AccountType
                            }
                        });
                    }
                    if (viewModel.ProjectId.HasValue)
                        return RedirectToAction("Get", "Project", new { id = viewModel.ProjectId.Value });
                    return RedirectToAction("Index");
                }

                ModelState.AddModelError(nameof(viewModel.AccountName), "The bank account could not be created. Check the Property context and use a unique account name.");
            }

            if (viewModel.ProjectId.HasValue)
            {
                var context = _bankAccountManagerService.BuildCreateViewModelForProject(viewModel.ProjectId.Value);
                if (context == null) return NotFound();
                viewModel.ProjectName = context.ProjectName;
            }
            return viewModel.Modal
                ? PartialView("~/Views/BankAccount/Components/_BankAccountCreateModal.cshtml", viewModel)
                : View(viewModel);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult AutoCreateCashBox(string? propertyName, int? projectId)
        {
            var baseLabel = string.IsNullOrWhiteSpace(propertyName)
                ? "Property Cash Box"
                : $"{propertyName.Trim()} Cash Box";

            var candidateName = baseLabel;
            var allNames = _bankAccountManagerService.GetAllAccounts()
                .Select(a => a.AccountName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var suffix = 2;
            while (allNames.Contains(candidateName))
            {
                candidateName = $"{baseLabel} #{suffix++}";
            }

            var model = new CreateBankAccountViewModel
            {
                AccountName = candidateName,
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m,
                ProjectId = projectId,
                Modal = true
            };

            if (!_bankAccountManagerService.Create(model))
            {
                return BadRequest(new { succeeded = false, message = "Could not create the Cash Box account. Please sign in and try again." });
            }

            var created = _bankAccountManagerService.Get(model.Id);
            return Json(new
            {
                succeeded = true,
                account = new
                {
                    created!.Id,
                    created.AccountName,
                    accountType = (int)created.AccountType
                }
            });
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id, int? projectId)
        {
            var bankAccount = projectId.HasValue
                ? _bankAccountManagerService.BuildEditViewModelForProject(id, projectId.Value)
                : _bankAccountManagerService.BuildEditViewModel(id);
            return bankAccount == null ? NotFound() : View(bankAccount);

        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditBankAccountViewModel viewModel)
        {
            if (viewModel.ProjectId.HasValue
                && !_bankAccountManagerService.IsLinkedToProject(viewModel.Id, viewModel.ProjectId.Value))
                return NotFound();

            if (!ModelState.IsValid)
            {
                PopulateEditDisplayValues(viewModel);
                return View(viewModel);
            }

            var result = _bankAccountManagerService.Edit(viewModel);
            if (result.Succeeded)
            {
                if (viewModel.ProjectId.HasValue)
                    return RedirectToAction("Get", "Project", new { id = viewModel.ProjectId.Value });
                return RedirectToAction("Get", new { id = viewModel.Id });
            }
            if (result.Status == BankAccountEditStatus.NotFound)
                return NotFound();
            if (result.Status == BankAccountEditStatus.ConcurrencyConflict)
                return Conflict(result.Error);

            ModelState.AddModelError(nameof(viewModel.AccountName), result.Error ?? "The account could not be updated.");
            PopulateEditDisplayValues(viewModel);
            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Get(int id, int? projectId, CancellationToken cancellationToken)
        {
            if (projectId.HasValue && !_bankAccountManagerService.IsLinkedToProject(id, projectId.Value))
                return NotFound();
            var bankAccount = _bankAccountManagerService.GetDetails(id);
            if (bankAccount == null) return NotFound();
            ViewBag.ProjectId = projectId;
            return View(bankAccount with
            {
                LedgerIntegrity = await _ledgerIntegrityService.EvaluateAsync(id, cancellationToken)
            });

        }

        [HttpGet]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsOnly)]
        public async Task<ActionResult> Transactions(
            int id,
            BankAccountTransactionType? type,
            BankAccountTransactionDirection? direction,
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken cancellationToken)
        {
            var model = await _ledgerQueryService.GetAsync(
                id, type, direction, fromDate, toDate, cancellationToken);
            return model == null ? NotFound() : View(model);
        }

        [HttpGet]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsOnly)]
        public async Task<ActionResult> LedgerIntegrity(CancellationToken cancellationToken) =>
            View(new BankAccountLedgerIntegrityPageViewModel(
                await _ledgerIntegrityService.EvaluateAllAsync(cancellationToken)));

        #endregion

        private void PopulateEditDisplayValues(EditBankAccountViewModel viewModel)
        {
            var current = viewModel.ProjectId.HasValue
                ? _bankAccountManagerService.BuildEditViewModelForProject(viewModel.Id, viewModel.ProjectId.Value)
                : _bankAccountManagerService.BuildEditViewModel(viewModel.Id);
            if (current == null) return;
            viewModel.AccountValue = current.AccountValue;
            viewModel.Version = current.Version;
            viewModel.ProjectName = current.ProjectName;
        }

        #region PartialView

        #endregion

        #region Return Json

        [HttpGet]
        public JsonResult GetAllAccounts()
        {
            return Json(_bankAccountManagerService.GetAllAccounts());
        }

        [HttpGet]
        public JsonResult GetAllAccountsWithSelectedProject(int id)
        {
            return Json(_bankAccountManagerService.GetAllAccountsWithSelectedProject(id));
        }
        #endregion


    }
}
