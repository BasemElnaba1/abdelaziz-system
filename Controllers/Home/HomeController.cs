using System;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .Services.Core;
using HossamFullAuth .Services.Expenses;
using HossamFullAuth .Services.Payment;
using HossamFullAuth .Services.Salary;
using HossamFullAuth .Services.SupplierContract;
using HossamFullAuth .ViewModels.Expenses;
using HossamFullAuth .Services.TaxPayment;
using HossamFullAuth.Services.Email;

namespace HossamFullAuth .Controllers.Home
{
    // Legacy operational dashboard retained for later workflow migration.
    [NonController]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    public class OperationsController : Controller
    {
        private readonly IContractManagerService _contractManagerService;
        private readonly IPaymentManagerService _paymentManagerService;
        private readonly ISupplierContractManagerService _supplierManagerService;
        private readonly IExpensesManagerServices _expensesManagerService;
        private readonly IExpenseOperationsService _expenseOperationsService;
        private readonly ISalaryManagerService _salaryManagerService;
        private readonly ITaxPaymentManagerService _taxPaymentManagerService;
        private readonly IEmailService _emailService;
        public OperationsController(
            IContractManagerService contractManagerService,
            IPaymentManagerService paymentManagerService,
            ISupplierContractManagerService supplierManagerService,
            IExpensesManagerServices expensesManagerService,
            IExpenseOperationsService expenseOperationsService,
            ISalaryManagerService salaryManagerService,
            ITaxPaymentManagerService taxPaymentManagerService,
            IEmailService emailService)
        {
            _contractManagerService = contractManagerService;
            _paymentManagerService = paymentManagerService;
            _supplierManagerService = supplierManagerService;
            _expensesManagerService = expensesManagerService;
            _expenseOperationsService = expenseOperationsService;
            _salaryManagerService = salaryManagerService;
            _taxPaymentManagerService = taxPaymentManagerService;
            _emailService = emailService;
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            var list = _paymentManagerService.GetAllPendingAndBouncePaymnets();
            ViewBag.contracts =
                _contractManagerService.GetAllContractsWillClose(DateTime.Now, DateTime.Now.AddMonths(1));
            return View(list);
        }

        #region Emails

        [HttpPost]
        public ActionResult SendNumberOne(int id, decimal amount)
        {
            return Json(_contractManagerService.SendRenewalNotice(
                id,
                amount,
                Server.MapPath("~/Files/Emails/1.txt")));
        }

        [HttpPost]
        public ActionResult SendNumberTwo(int id, string evacuation, DateTime date)
        {
            return Json(_contractManagerService.SendEvacuationNotice(
                id,
                evacuation,
                date,
                Server.MapPath("~/Files/Emails/2.txt")));
        }

        [HttpPost]
        public bool TestEmail()
        {
            //https://accounts.google.com/DisplayUnlockCaptcha
            //https://g.co/allowaccess
            return _emailService.Send("abanob.samir1240@gmail.com", "Test", "Check If Ready");
        }

        [HttpPost]
        public ActionResult SendNumberThree(int id, string announcing)
        {
            return Json(_contractManagerService.SendAnnouncementNotice(
                id,
                announcing,
                Server.MapPath("~/Files/Emails/3.txt")));
        }

        //[HttpGet]
        //public ActionResult SendNumberFour(int id, string reason)
        //{
        //    var payment = _paymentManagerService.GetPaymnetIncludeAll(id);
        //    if (payment != null)
        //    {

        //        return Json(MailService.SendMailWithAttachments(payment.Contract.Tenant.Email, "Return Cheque",
        //                Server.MapPath("~/example-images"),
        //                $"{MailService.HandleFour(FileService.ReadFile(Server.MapPath("~/Files/Emails/4.txt")), payment, reason)}"),
        //            JsonRequestBehavior.AllowGet);
        //    }

        //    return Json(false);
        //}


        #endregion

        public ActionResult SupplierContractToClose()
        {
            var list = _supplierManagerService.GetSupplierContractToClose(DateTime.Now, DateTime.Now.AddMonths(1));
            return PartialView("_SupplierContractToClose", list);
        }

        public ActionResult ExpensesToPay()
        {
            var list = _expensesManagerService.GetExpensesToPay(DateTime.Now, DateTime.Now.AddMonths(1));
            return PartialView("_ExpensesToPay", list);
        }

        public ActionResult SalariesToPay()
        {
            var list = _salaryManagerService.GetSalariesToPay(DateTime.Now, DateTime.Now.AddDays(7));

            return PartialView("_SalariesToPay", list);
        }

        [HttpGet]
        public ActionResult ClearExpenses(int id, string path)
        {
            var model = _expensesManagerService.GetExpensesToClear(id);
            model.Path = path;
            return PartialView(viewName: "_ClearExpenses", model: model);
        }

        [HttpPost]
        public ActionResult ClearExpenses(ClearExpenseOperationViewModel model)
        {
            var result = _expenseOperationsService.Clear(model);
            if (!result.Succeeded)
                return BadRequest(result.Error);

            var type = result.SourceType == ExpenseSourceType.SupplierContract ? "contract" : "request";
            return RedirectToAction(
                actionName: "GetExpensesForContractOrRequest",
                controllerName: "Expenses",
                routeValues: new { id = result.SourceId, type });
        }

        public ActionResult TaxesMustPay()
        {
            var list = _taxPaymentManagerService.GetAllTaxPaymentsNotPay();
            return PartialView("TaxesMustPay", list);
        }
    }
}
