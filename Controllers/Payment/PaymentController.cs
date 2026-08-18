using HossamFullAuth .Services.Payment;
using HossamFullAuth .ViewModels.Contract;
using HossamFullAuth .ViewModels.Deposit;
using HossamFullAuth .ViewModels.Payment;
using System;
using System.Linq;
using System.Text;
using System.Web;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Core;

namespace HossamFullAuth .Controllers.Payment
{
    [Authorize(Roles = RoleName.All)]
    public class PaymentController : Controller
    {
        private readonly IPaymentManagerService _paymentManagerService;

        public PaymentController(IPaymentManagerService paymentManagerService)
        {
            _paymentManagerService = paymentManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View(_paymentManagerService.GetPaymentIndexPage(DateTime.Today));
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create(int? contractId)
        {
            ViewBag.ContractId = contractId;
            return View(_paymentManagerService.GetOutstandingPayments(contractId));
        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditNotes(EditContractNotesViewModel model)
        {
            if (model.Id != 0)
            {
                _paymentManagerService.EditNotes(model);
                return RedirectToAction("GetContract",
                    new
                    {
                        id = model.Id
                    });

            }

            return RedirectToAction("Index");
        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditPaymentNotes(EditPaymentNotesViewModel model)
        {
            if (model.Id != 0)
            {
                _paymentManagerService.EditPaymentNotes(model);
                return RedirectToAction("GetContract",
                    new
                    {
                        id = model.Id
                    });

            }

            return RedirectToAction("Index");
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetContract(int id)
        {

            var contract = _paymentManagerService.GetContract(id);
            if (contract != null)
            {
                return View(contract);
            }

            return RedirectToAction("Index");
        }



        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult EditPayments(int id)
        {

            var contract = _paymentManagerService.GetContract(id);
            if (contract != null)
            {
                return View(contract);
            }

            return RedirectToAction("Index");
        }


        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditPayments(EditContractViewModel contract)
        {

            if (ModelState.IsValid)
            {
                var result = _paymentManagerService.UpdatePaymentSchedule(
                    contract,
                    ReadPaymentSchedule(),
                    Server.MapPath("~/Attachments/Contract"));
                if (result.Succeeded)
                {
                    return RedirectToAction("GetContract", new {id = contract.Id});
                }

                AddOperationErrors(result);
            }

            return View(contract);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ChangeDate(int id)
        {

            var payment = _paymentManagerService.GetActiveContractPayment(id);
            if (payment != null)
            {
                return View(payment);
            }

            return RedirectToAction("Index");


        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult ChangeDate(EditPaymentViewModel payment)
        {

            if (ModelState.IsValid)
            {
                _paymentManagerService.Edit(payment);
                return RedirectToAction("GetContract", routeValues: new {id = payment.ContractId});
            }

            return View(payment);

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult BouncePayment(int id, string res, bool b)
        {
            if (id != 0)
            {
                var result = _paymentManagerService.BouncePayment(
                    id,
                    res,
                    b,
                    Server.MapPath("~/Files/Emails/4.txt"),
                    Server.MapPath("~/example-images"));
                if (result.Succeeded)
                {
                    return RedirectToAction("GetContract",
                        routeValues: new {id = result.ContractId});
                }
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(int id)
        {
            var payment = _paymentManagerService.GetPayablePayment(id);
            if (payment != null)
            {
                return View(payment);

            }

            return RedirectToAction("Index");
        }
        

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Pay(ViewPaymentViewModel payment)
        {
            if (ModelState.IsValid)
            {
                var result = _paymentManagerService.RecordPayment(
                    payment,
                    Server.MapPath("~/Attachments/Contract"));
                if (result.Succeeded)
                {
                    return RedirectToAction("GetContract", routeValues: new {id = result.ContractId});
                }

                AddOperationErrors(result);
            }

            if (!_paymentManagerService.PreparePaymentForRetry(payment))
            {
                return RedirectToAction("Index");
            }

            return View(payment);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult AddAttac(int id)
        {
            var payment = _paymentManagerService.GetPaymnetIncludeAll(id);
            if (payment != null && payment.State != State.ClearPayment)
            {
                return View(payment);

            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult AddAttac(ViewPaymentViewModel payment)
        {

            if (ModelState.IsValid)
            {
                _paymentManagerService.AddAttac(payment, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("GetContract", routeValues: new {id = payment.ContractId});
            }

            return RedirectToAction("Pay", new {id = payment.Id});

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult AddDepositInsideAccount(int id)
        {

            var deposit = _paymentManagerService.GetDeposit(id);
            if (deposit != null)
            {
                return View(deposit);
            }

            return RedirectToAction("Index");


        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult AddDepositInsideAccount(EditDepositViewModel deposit)
        {

            if (ModelState.IsValid)
            {
                int i = _paymentManagerService.EditDeposit(deposit);
                return i != 0 ? RedirectToAction("GetContract", new {id = i}) : RedirectToAction("Index");
            }

            return View(deposit);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult EditPayment(int id)
        {

            var paymnet = _paymentManagerService.GetPaymnetIncludeAll(id);
            if (paymnet != null)
            {
                return View(paymnet);
            }

            return RedirectToAction("Index");

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditPayment(EditPaymentViewModel payment)
        {
            if (ModelState.IsValid)
            {
                _paymentManagerService.EditPayment(payment, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("GetContract", routeValues: new {id = payment.ContractId});
                //return RedirectToAction("Get", routeValues: new { id = bill.Id });
            }

            return RedirectToAction("EditPayment", new {id = payment.Id});
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetPayment(int id)
        {

            var paymnet = _paymentManagerService.GetPaymnetIncludeAll(id);
            if (paymnet != null)
            {
                return View(paymnet);
            }

            return RedirectToAction("Index");

        }

        public ActionResult AddAttachment(int id, HttpPostedFileBase attachment)
        {
            var payment = _paymentManagerService.Get(id);
            if (payment != null)
            {

                _paymentManagerService.AddAttachment(id, attachment, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Get", controllerName: "Contract", routeValues: new {id = payment.ContractId});

            }

            return RedirectToAction("Index", controllerName: "Contract");
        }


        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetInRange(int id, DateTime from, DateTime to)
        {
            var list = _paymentManagerService.GetInRange(id, from, to);
            return View(list);
        }

        #endregion

        #region Return Json

        [Compress]

        public ActionResult GetAll()
        {
            return Json(_paymentManagerService.GetAllPaymentsIncludeAllDetails());
        }
        [Compress]
        public ActionResult GetAllPendingToToday()
        {
            return Json(_paymentManagerService.GetAllPendingToToday());
        }

        [Compress]

        public ActionResult GetProject(int id)
        {
            return Json(_paymentManagerService.GetProject(id));
        }


        #endregion

        #region Return PartialView

        [HttpGet]
        public ActionResult GetAllOccupiesUnit(int id)
        {
            return PartialView("_GetAllOccupiesUnitPartialView", _paymentManagerService.GetAllOccupiesUnit(id));
        }

        [HttpGet]
        public ActionResult Search(int project, int unit, DateTime form, DateTime to)
        {

            return PartialView("_SearchPaymentPartialView", _paymentManagerService.Search(project, unit, form, to));
        }

        [HttpGet]
        public ActionResult ChequePartialView()
        {
            return PartialView("_ChequePartialView");
        }

        [HttpGet]
        public ActionResult TransfarPartialView()
        {
            return PartialView("_TransfarPartialView");
        }

        [HttpGet]
        public ActionResult CashPartialView()
        {
            return PartialView("_CashPartialView");
        }

        #endregion

        private ContractPaymentScheduleSubmission ReadPaymentSchedule() => new(
            Request.Form["item.Id"].ToString().Split(','),
            Request.Form["item.Date"].ToString().Split(','),
            Request.Form["item.Amount"].ToString().Split(','),
            [],
            Request.Form["item.State"].ToString().Split(','),
            [],
            []);

        private void AddOperationErrors(PaymentOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }

    }
}
