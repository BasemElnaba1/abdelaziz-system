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
using HossamFullAuth .Services.EmailHistory;
using HossamFullAuth .Services.MultiUnit;

namespace HossamFullAuth .Controllers.Payment
{
    [Authorize]
    public class PaymentController : Controller
    {
        private readonly IMultiUnitManagerService _unitManagerService;
        private readonly IPaymentManagerService _paymentManagerService;
        private readonly IEmailHistoryManagerService _emailHistoryManagerService;

        public PaymentController()
        {
            _unitManagerService= new MultiUnitManagerService();
            _paymentManagerService = new PaymentManagerService();
            _emailHistoryManagerService=new EmailHistoryManagerService();
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View();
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
            if (model.Id != 0|| model.Id != 0)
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
                ViewBag.mutliunits = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit).ToList();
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

            var tempId = Request.Form["item.Id"].ToString().Split(',');
            var tempDate = Request.Form["item.Date"].ToString().Split(',');
            var tempAmount = Request.Form["item.Amount"].ToString().Split(',');
            var tempState = Request.Form["item.State"].ToString().Split(',');
            for (int i = 0; i < contract.NoOfPayments; i++)
            {
                Enum.TryParse(tempState[i], out Models.Enums.State result);
                contract.Payments.Add(new ViewPaymentViewModel
                {
                    Id = int.Parse(tempId[i]),
                    Amount = decimal.Parse(tempAmount[i]),
                    ContractId = contract.Id,
                    Date = DateTime.Parse(tempDate[i]),
                    State = result
                });
            }

            if (ModelState.IsValid)
            {
                _paymentManagerService.EditPayments(contract, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("GetContract", new {id = contract.Id});
            }

            return View(contract);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ChangeDate(int id)
        {

            var payment = _paymentManagerService.Get(id);
            if (payment != null && payment.Contract.ContractState == Models.Enums.ContractState.New)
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
                var payment = _paymentManagerService.GetPaymnetIncludeAll(id);
                if (payment != null)
                {
                    var result = _paymentManagerService.ChangeToBouncePayment(id);
                    if (b)
                    {
                        var body =
                            $"{MailService.HandleFour(FileService.ReadFile(Server.MapPath("~/Files/Emails/4.txt")), payment, res)}";
                        var mailResult = MailService.SendMailWithAttachments(payment.Contract.Tenant.Email,
                            "Return Cheque", Server.MapPath("~/example-images"), body);
                        if (mailResult)
                        {
                            _emailHistoryManagerService.Add(payment.ContractId, "Return Cheque", body,
                                payment.Contract.TenantId);
                        }
                    }

                    return RedirectToAction("GetContract",
                        routeValues: new {id = result});
                }
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(int id)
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
        public ActionResult Pay(ViewPaymentViewModel payment)
        {

            if (ModelState.IsValid)
            {
                var resultPayment = _paymentManagerService.GetPaymnetIncludeAll(payment.Id);
                bool flage = false;
                switch (payment.TypeOfPayment)
                {
                    case TypeOfPayment.Cheque:
                        flage = resultPayment.Amount <= payment.Chqeue.Amount;
                        break;
                    case TypeOfPayment.BankTransfer:
                        flage = resultPayment.Amount <= payment.Transfer.Amount;
                        break;
                    case TypeOfPayment.Cash:
                        flage = resultPayment.Amount <= payment.Cash.Amount;
                        break;
                }

                if (flage)
                {
                    _paymentManagerService.Pay(payment, Server.MapPath("~/Attachments/Contract"));
                    return RedirectToAction("GetContract", routeValues: new {id = payment.ContractId});
                }
            }

            return RedirectToAction("Pay", new {id = payment.Id});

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

       
    }
}
