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

        [HttpGet]
        public async Task<IActionResult> ExportExcel([FromServices] PaymentWorkspaceQuery workspace,
            string? stage, CancellationToken cancellationToken)
        {
            var page = await workspace.GetAsync(stage, false, cancellationToken, paginate: false);
            return File(HossamFullAuth.Services.Export.ListExcelExport.Payments(page),
                HossamFullAuth.Services.Export.ListExcelExport.ContentType, $"Payments-{page.Stage}.xlsx");
        }

        #region Actions

        [HttpGet("/Payments")]
        [Authorize(Roles = RoleName.All)]
        public IActionResult PaymentsAlias() =>
            Redirect("/Payment" + Request.QueryString);

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Index(CancellationToken cancellationToken,
            [FromServices] PaymentWorkspaceQuery workspace, string? stage = null, bool partial = false)
        {
            var model = await workspace.GetAsync(stage, !partial, cancellationToken);
            return partial ? PartialView("Components/_PaymentWorkflow", model) : View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Summary(
            [FromServices] PaymentWorkspaceQuery workspace,
            CancellationToken cancellationToken)
        {
            return PartialView("Components/_PaymentSummaryCards", await workspace.SummaryAsync(cancellationToken));
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> TransferCashToBank(
            [FromForm] int[]? paymentIds,
            [FromServices] IPaymentRecordingService recordingService,
            CancellationToken cancellationToken)
        {
            var result = await recordingService.TransferCashToBankAsync(paymentIds ?? [], cancellationToken);
            var isAjax = string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase);
            if (!isAjax)
            {
                TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(Index));
            }

            return StatusCode(result.Succeeded ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest, new
            {
                succeeded = result.Succeeded,
                message = result.Message,
                transferredCount = result.TransferredCount,
                transferredAmount = result.TransferredAmount
            });
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Create(int? contractId, CancellationToken cancellationToken)
        {
            ViewBag.ContractId = contractId;
            return View(await _paymentManagerService.GetOutstandingPaymentsAsync(contractId, cancellationToken));
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ReceiveSelectedCheques(
            BulkChequeReceiptViewModel receipt,
            int? contractId,
            CancellationToken cancellationToken)
        {
            var result = ModelState.IsValid
                ? _paymentManagerService.RecordSelectedCheques(receipt)
                : PaymentOperationResult.Failure(string.Empty,
                    "Check the selected cheque details and try again.");
            var isAjax = string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase);
            var message = result.Succeeded
                ? $"{receipt.Cheques.Count(cheque => cheque.Selected)} selected cheque(s) received successfully."
                : result.Errors.FirstOrDefault()?.Message ?? "The selected cheques could not be received.";

            if (!isAjax)
            {
                TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = message;
                return RedirectToAction(nameof(Create), new { contractId });
            }

            ViewData[result.Succeeded ? "BulkSuccessMessage" : "BulkErrorMessage"] = message;
            ViewData["ContractId"] = contractId;
            var payments = await _paymentManagerService.GetOutstandingPaymentsAsync(
                contractId, cancellationToken);
            Response.StatusCode = result.Succeeded ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest;
            return PartialView("Components/_CollectionChequeReceiptContent", payments);
        }
        [NonAction]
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
        [NonAction]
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
        public async Task<ActionResult> GetContract(int id, CancellationToken cancellationToken)
        {

            var contract = await _paymentManagerService.GetContractPageAsync(
                id,
                DateTime.Today,
                cancellationToken);
            return contract == null ? NotFound() : View(contract);
        }



        [NonAction]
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


        [NonAction]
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

        [NonAction]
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

        [NonAction]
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

                TempData["ErrorMessage"] = result.Errors.FirstOrDefault()?.Message
                                           ?? "The payment could not be marked as bounced.";
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Pay(int id, bool switchMethod = false, CancellationToken cancellationToken = default)
        {
            var payment = await _paymentManagerService.GetPayablePaymentAsync(id, cancellationToken, allowChequeSwitch: switchMethod);
            return payment == null ? NotFound() : View(payment);
        }
        

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Pay(ViewPaymentViewModel payment)
        {
            if (ModelState.IsValid)
            {
                var result = _paymentManagerService.RecordPayment(payment);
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

        [NonAction]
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

        [NonAction]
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

        [NonAction]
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

        [NonAction]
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
            if (paymnet == null)
            {
                return NotFound();
            }
            if (paymnet.TypeOfPayment == TypeOfPayment.Cheque)
            {
                TempData["ErrorMessage"] = "Cheque details can be edited from Payments before bank submission.";
                return paymnet.ChqeueId.HasValue
                    ? RedirectToAction("Details", "Cheque", new { id = paymnet.ChqeueId.Value })
                    : RedirectToAction(nameof(GetPayment), new { id });
            }
            return View(paymnet);

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditPayment(EditPaymentViewModel payment)
        {
            if (ModelState.IsValid)
            {
                var result = _paymentManagerService.EditPayment(payment);
                if (result.Succeeded)
                {
                    return RedirectToAction("GetContract", routeValues: new {id = payment.ContractId});
                }

                AddOperationErrors(result);
                //return RedirectToAction("Get", routeValues: new { id = bill.Id });
            }

            var current = _paymentManagerService.GetPaymnetIncludeAll(payment.Id);
            if (current?.TypeOfPayment == TypeOfPayment.Cheque)
            {
                TempData["ErrorMessage"] = "Cheque details are managed through the cheque actions in Payments.";
                return current.ChqeueId.HasValue
                    ? RedirectToAction("Details", "Cheque", new { id = current.ChqeueId.Value })
                    : RedirectToAction(nameof(GetPayment), new { id = payment.Id });
            }
            return current == null ? NotFound() : View(current);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> GetPayment(int id, CancellationToken cancellationToken)
        {

            var paymnet = await _paymentManagerService.GetPaymentDetailsAsync(
                id,
                DateTime.Today,
                cancellationToken);
            return paymnet == null ? NotFound() : View(paymnet);

        }

        [NonAction]
        [HttpPost]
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


        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetInRange(int id, DateTime from, DateTime to)
        {
            var list = _paymentManagerService.GetInRange(id, from, to);
            return View(list);
        }

        #endregion

        #region Return Json

        [HttpGet]
        [Compress]

        public ActionResult GetAll()
        {
            return Json(_paymentManagerService.GetAllPaymentsIncludeAllDetails());
        }
        [HttpGet]
        [Compress]
        public ActionResult GetAllPendingToToday()
        {
            return Json(_paymentManagerService.GetAllPendingToToday());
        }

        [HttpGet]
        [Compress]

        public ActionResult GetProject(int id)
        {
            return Json(_paymentManagerService.GetProject(id));
        }


        #endregion

        #region Return PartialView

        [NonAction]
        [HttpGet]
        public ActionResult GetAllOccupiesUnit(int id)
        {
            return PartialView("_GetAllOccupiesUnitPartialView", _paymentManagerService.GetAllOccupiesUnit(id));
        }

        [NonAction]
        [HttpGet]
        public ActionResult Search(int project, int unit, DateTime form, DateTime to)
        {

            return PartialView("_SearchPaymentPartialView", _paymentManagerService.Search(project, unit, form, to));
        }

        [NonAction]
        [HttpGet]
        public ActionResult ChequePartialView()
        {
            return PartialView("_ChequePartialView");
        }

        [NonAction]
        [HttpGet]
        public ActionResult TransfarPartialView()
        {
            return PartialView("_TransfarPartialView");
        }

        [NonAction]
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
