using System;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .Services.Core;
using HossamFullAuth .Services.EmailHistory;
using HossamFullAuth .Services.Expenses;
using HossamFullAuth .Services.Payment;
using HossamFullAuth .Services.Salary;
using HossamFullAuth .Services.SupplierContract;
using HossamFullAuth .ViewModels.Expenses;
using HossamFullAuth .Services.TaxPayment;
using HossamFullAuth .Services.Request;

namespace HossamFullAuth .Controllers.Home
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IContractManagerService _contractManagerService;
        private readonly IPaymentManagerService _paymentManagerService;
        private readonly ISupplierContractManagerService _supplierManagerService;
        private readonly IExpensesManagerServices _expensesManagerService;
        private readonly ISalaryManagerService _salaryManagerService;
        private readonly ITaxPaymentManagerService _taxPaymentManagerService;
        private readonly IRequestManagerService _requestServices;
        private readonly IEmailHistoryManagerService _emailHistoryManagerService;


        public HomeController()
        {
            _contractManagerService = new ContractManagerService();
            _paymentManagerService = new PaymentManagerService();
            _supplierManagerService = new SupplierContractManagerService();
            _expensesManagerService = new ExpensesManagerServices();
            _salaryManagerService = new SalaryManagerService();
            _taxPaymentManagerService = new TaxPaymentManagerService();
            _requestServices = new RequestManagerService();
            _emailHistoryManagerService = new EmailHistoryManagerService();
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

        [HttpGet]
        public ActionResult SendNumberOne(int id, decimal amount)
        {
            var contract = _contractManagerService.Get(id);
            if (contract != null)
            {
                var body =
                    $"{MailService.HandleOne(FileService.ReadFile(Server.MapPath("~/Files/Emails/1.txt")), contract)}";
                var title = $"Renewal Flat Unit {contract.Unit.Name} {contract.Unit.Project.Name}";
                contract.ContractAmount = amount;
                var result = MailService.SendMail(contract.Tenant.Email, title, body);
                if (result)
                {
                    _contractManagerService.SendMail(id);
                    _emailHistoryManagerService.Add(contract.Id, title, body, contract.TenantId);
                }

                return Json(result);
            }

            return Json(false);
        }

        [HttpGet]
        public ActionResult SendNumberTwo(int id, string evacuation, DateTime date)
        {
            var contract = _contractManagerService.Get(id);
            if (contract != null)
            {
                var body =
                    $"{MailService.HandleTwo(FileService.ReadFile(Server.MapPath("~/Files/Emails/2.txt")), contract, evacuation, date)}";
                var result = MailService.SendMail(contract.Tenant.Email, "Evacuation Notes", body);
                if (result)
                {
                    _emailHistoryManagerService.Add(contract.Id, "Evacuation Notes", body, contract.TenantId);
                }

                return Json(result);
            }

            return Json(false);
        }

        [HttpGet]
        public bool TestEmail()
        {
            //https://accounts.google.com/DisplayUnlockCaptcha
            //https://g.co/allowaccess
            return MailService.SendMail("abanob.samir1240@gmail.com", "Test", "Check If Ready");
        }

        [HttpGet]
        public ActionResult SendNumberThree(int id, string announcing)
        {
            var contract = _contractManagerService.Get(id);

            if (contract != null)
            {
                var body =
                    $"{MailService.HandleThree(FileService.ReadFile(Server.MapPath("~/Files/Emails/3.txt")), contract, announcing)}";
                var result = MailService.SendMail(contract.Tenant.Email, "Announcement", body);
                if (result)
                {
                    _emailHistoryManagerService.Add(contract.Id, "Announcement", body, contract.TenantId);
                }

                return Json(result);
            }

            return Json(false);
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
        public ActionResult ClearExpenses(ClearExpensesViewModel model)
        {

            var expenses = _expensesManagerService.ClearExpenses(model, Server.MapPath("~/Attachments/Expenses"));

            if (model.Path == "home")
            {
                return RedirectToAction(actionName: "ExpensesToPay");
            }
            else
            {
                int? id;
                if (expenses.SupplierContract != null)
                {
                    id = expenses.SupplierContract.SupplierContractId;
                    return RedirectToAction(actionName: "GetExpensesForContractOrRequest", controllerName: "Expenses",
                        routeValues: new {id = id, type = "contract"});
                }
                else
                {
                    id = expenses.Request.Id;
                    _requestServices.CheckState((int) id);
                    return RedirectToAction(actionName: "GetExpensesForContractOrRequest", controllerName: "Expenses",
                        routeValues: new {id = id, type = "request"});

                }
            }
        }

        public ActionResult TaxesMustPay()
        {
            var list = _taxPaymentManagerService.GetAllTaxPaymentsNotPay();
            return PartialView("TaxesMustPay", list);
        }
    }
}
