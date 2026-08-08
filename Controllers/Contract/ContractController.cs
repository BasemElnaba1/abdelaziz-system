using HossamFullAuth .Models;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .ViewModels.CloseContract;
using HossamFullAuth .ViewModels.Contract;
using HossamFullAuth .ViewModels.Payment;
using HossamFullAuth .ViewModels.Termination;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Core;
using HossamFullAuth .Services.MultiUnit;
using HossamFullAuth .ViewModels.Cash;
using HossamFullAuth .ViewModels.Cheque;
using HossamFullAuth .ViewModels.ChequeWithOutDate;
using HossamFullAuth .ViewModels.Deposit;
using HossamFullAuth .ViewModels.Project;
using HossamFullAuth .ViewModels.Transfer;
using HossamFullAuth .Services.EmailHistory;
using HossamFullAuth .ViewModels.CaseContract;
//using CrystalDecisions.CrystalReports.Engine;
using Type = HossamFullAuth .Models.Enums.Type;

namespace HossamFullAuth .Controllers.Contract
{
    [Authorize]
    public class ContractController : Controller
    {
        public static IEnumerable<CustomizeViewContractViewModel> Cache { get; set; }
        private readonly IContractManagerService _contractManagerService;
        private readonly IMultiUnitManagerService _unitManagerService;
        private readonly IEmailHistoryManagerService _emailHistoryManagerService;

        public ContractController()
        {
            _contractManagerService = new ContractManagerService();
            _unitManagerService = new MultiUnitManagerService();
            _emailHistoryManagerService = new EmailHistoryManagerService();
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {
            if (_contractManagerService.NoVacantsUnits() > 0)
            {

                if (_contractManagerService.NoOfTenants() > 0)
                {
                    var projectHavingEmptyUnits = _contractManagerService.GetAllProjectHavingEmptyUnits().ToList();

                    ViewBag.projects = new SelectList(projectHavingEmptyUnits, "Id", "Name",
                        // ReSharper disable once PossibleNullReferenceException
                        projectHavingEmptyUnits.FirstOrDefault().Id);
                    ViewBag.units =
                        new SelectList(
                            // ReSharper disable once PossibleNullReferenceException
                            _contractManagerService.GetAllEmptyUnit(projectHavingEmptyUnits.FirstOrDefault().Id),
                            "Id", "Name");
                    ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name");
                    return View(new CreateContractViewModel()
                    {
                        CreateDate = DateTime.Now,
                        StartDate = DateTime.Now,
                        EndDate = DateTime.Now.AddYears(1).AddDays(-1),
                        ContractState = ContractState.New,
                        HossamFullAuthTaxes = HossamFullAuthTaxes.WithTaxes,
                        Deposit = new ViewDepositViewModel()
                        {
                            DepositType = DepositType.ChequeWithOutDate,
                            ChequeWithOutDate = new ViewChequeWithOutDateViewModel()

                        }
                    });

                }
                else
                {
                    return RedirectToRoute(new {controller = "Tenant", action = "Create"});
                }
            }
            else
            {
                return RedirectToRoute(new {controller = "Unit", action = "Create"});
            }

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateContractViewModel contract)
        {
            var tempId = Request.Form["item.Id"].ToString().Split(',');
            var tempDate = Request.Form["item.Date"].ToString().Split(',');
            var tempAmount = Request.Form["item.Amount"].ToString().Split(',');
            var tempType = Request.Form["item.Type"].ToString().Split(',');
            var tempState = Request.Form["item.State"].ToString().Split(',');
            string[] tempChequeNo = { };
            string[] tempBankName = { };
            if (contract.TypeOfPayment == TypeOfPayment.Cheque)
            {
                tempBankName = Request.Form["item.Chqeue.BankName"].ToString().Split(',');
                tempChequeNo = Request.Form["item.Chqeue.ChequeNo"].ToString().Split(',');
            }

            for (int i = 0; i < contract.NoOfPayments; i++)
            {
                Enum.TryParse(tempState[i], out State result);
                contract.Payments.Add(new ViewPaymentViewModel
                {
                    Id = int.Parse(tempId[i]),
                    Amount = decimal.Parse(tempAmount[i]),
                    ContractId = contract.Id,
                    Date = DateTime.Parse(tempDate[i]),
                    State = result,
                    TypeOfPayment = contract.TypeOfPayment,
                    Type = tempType[i] == "0" ? PaymentType.VatPayment : PaymentType.RentPayment,
                    Chqeue = contract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new ViewChequeViewModel()
                        {
                            ReceivedDate = DateTime.Parse(tempDate[i]), Id = 0,
                            Amount = decimal.Parse(tempAmount[i]),
                            BankName = tempBankName[i],
                            ChequeNo = tempChequeNo[i]
                        }
                        : null,
                    Cash = contract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new ViewCashViewModel()
                        {
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i]),
                            ReceivedDate = DateTime.Parse(tempDate[i]),
                        }
                        : null,
                    Transfer = contract.TypeOfPayment == TypeOfPayment.BankTransfer
                        ? new ViewTransferViewModel()
                        {
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i])
                        }
                        : null,
                    CashId = contract.TypeOfPayment == TypeOfPayment.Cash ? 0 : (int?) null,
                    ChqeueId = contract.TypeOfPayment == TypeOfPayment.Cheque ? 0 : (int?) null,
                    TransferId = contract.TypeOfPayment == TypeOfPayment.BankTransfer ? 0 : (int?) null



                });
            }

            decimal amount = 00.00M;
            decimal tax = 00.00M;
            foreach (var p in contract.Payments)
            {
                if (p.Type == PaymentType.RentPayment)
                {
                    amount += p.Amount;
                }

                if (p.Type == PaymentType.VatPayment)
                {
                    tax += p.Amount;
                }
            }

            var amountFlag = true;
            var tenant = _contractManagerService.GetTenant(contract.TenantId);
            if (tenant.Type == Type.HossamFullAuth )
            {
                amountFlag = (amount * (contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes ? 0.05M : 0.0M)) == tax;
            }
            else if (tenant.Type == Type.Person)
            {
                contract.HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes;
            }

            if (ModelState.IsValid && amount == contract.ContractAmount && amountFlag &&
                contract.StartDate < contract.EndDate)
            {

                var result = _contractManagerService.CreateNew(contract, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Get",
                    new
                    {
                        id = result.Id
                    });
            }

            var projectHavingEmptyUnits = _contractManagerService.GetAllProjectHavingEmptyUnits().ToList();
            ViewBag.projects = new SelectList(projectHavingEmptyUnits, "Id", "Name",
                // ReSharper disable once PossibleNullReferenceException
                projectHavingEmptyUnits.FirstOrDefault().Id);
            ViewBag.units =
                // ReSharper disable once PossibleNullReferenceException
                new SelectList(_contractManagerService.GetAllEmptyUnit(projectHavingEmptyUnits.FirstOrDefault().Id),
                    "Id", "Name");
            ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name");
            return View(contract);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {

            var contract = _contractManagerService.Get(id);
            if (contract != null)
            {
                ViewBag.units = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit).ToList();
                return View(contract);
            }
            else
            {
                return RedirectToAction("Create");
            }

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {

            var temp = _contractManagerService.Get(id);
            if (temp != null)
            {
                var projectHavingEmptyUnits = _contractManagerService.GetAllProjectHavingEmptyUnits().ToList();
                ViewBag.projects = new SelectList(projectHavingEmptyUnits, "Id", "Name",
                    // ReSharper disable once PossibleNullReferenceException
                    temp.Unit.Project);
                var listOfUnits = _contractManagerService.GetAllEmptyUnit(projectHavingEmptyUnits.FirstOrDefault().Id);
                listOfUnits.Add(temp.Unit);
                ViewBag.units =
                    new SelectList(listOfUnits
                        // ReSharper disable once PossibleNullReferenceException
                        , "Id",
                        "Name", temp.Unit);
                ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name", temp.Tenant);
                ViewBag.mutliunits = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit).ToList();
                return View(temp);
            }
            else
            {
                return RedirectToAction("Create");
            }

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditContractViewModel contract)
        {

            var tempId = Request.Form["item.Id"].ToString().Split(',');
            var tempDate = Request.Form["item.Date"].ToString().Split(',');
            var tempAmount = Request.Form["item.Amount"].ToString().Split(',');
            var tempType = Request.Form["item.Type"].ToString().Split(',');
            var tempState = Request.Form["item.State"].ToString().Split(',');
            string[] tempChequeNo = { };
            string[] tempBankName = { };
            if (contract.TypeOfPayment == TypeOfPayment.Cheque)
            {
                tempBankName = Request.Form["item.Chqeue.BankName"].ToString().Split(',');
                tempChequeNo = Request.Form["item.Chqeue.ChequeNo"].ToString().Split(',');
            }

            for (int i = 0; i < contract.NoOfPayments; i++)
            {
                Enum.TryParse(tempState[i], out State result);
                contract.Payments.Add(new ViewPaymentViewModel
                {
                    Id = int.Parse(tempId[i]),
                    Amount = decimal.Parse(tempAmount[i]),
                    ContractId = contract.Id,
                    Date = DateTime.Parse(tempDate[i]),
                    State = result,
                    TypeOfPayment = contract.TypeOfPayment,
                    Type = tempType[i] == "0" ? PaymentType.VatPayment : PaymentType.RentPayment,
                    Chqeue = contract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new ViewChequeViewModel()
                        {
                            ReceivedDate = DateTime.Parse(tempDate[i]),
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i]),
                            BankName = tempBankName[i],
                            ChequeNo = tempChequeNo[i]
                        }
                        : null,
                    Cash = contract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new ViewCashViewModel()
                        {
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i]),
                            ReceivedDate = DateTime.Parse(tempDate[i]),
                        }
                        : null,
                    Transfer = contract.TypeOfPayment == TypeOfPayment.BankTransfer
                        ? new ViewTransferViewModel()
                        {
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i])
                        }
                        : null,
                    CashId = contract.TypeOfPayment == TypeOfPayment.Cash ? 0 : (int?) null,
                    ChqeueId = contract.TypeOfPayment == TypeOfPayment.Cheque ? 0 : (int?) null,
                    TransferId = contract.TypeOfPayment == TypeOfPayment.BankTransfer ? 0 : (int?) null



                });
            }

            decimal amount = 0;
            decimal tax = 0;
            foreach (var p in contract.Payments)
            {
                if (p.Type == PaymentType.RentPayment)
                {
                    amount += p.Amount;
                }

                if (p.Type == PaymentType.VatPayment)
                {
                    tax += p.Amount;
                }
            }

            var amountFlag = true;
            var tenant = _contractManagerService.GetTenant(contract.TenantId);
            if (tenant.Type == Type.HossamFullAuth )
            {
                amountFlag = (amount * (contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes ? 0.05M : 0.0M)) ==
                             Math.Round(tax, 2);
            }
            else if (tenant.Type == Type.Person)
            {
                contract.HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes;
            }

            if (ModelState.IsValid && amount == contract.ContractAmount && amountFlag &&
                contract.StartDate < contract.EndDate)
            {

                _contractManagerService.Edit(contract, true, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Get",
                    new
                    {
                        id = contract.Id
                    });
            }

            return RedirectToAction("Edit", new {id = contract.Id});
        }


        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditNotes(EditContractNotesViewModel model)
        {
            if (model.Id != 0)
            {
                _contractManagerService.EditNotes(model);
                return RedirectToAction("Get",
                    new
                    {
                        id = model.Id
                    });

            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ChangeDeposit(int id)
        {

            var temp = _contractManagerService.Get(id);
            if (temp != null)
            {
                return View(temp);
            }
            else
            {
                return RedirectToAction("Create");
            }

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ChangeDeposit(EditContractViewModel editContract)
        {

            if (ModelState.IsValid)
            {
                _contractManagerService.EditDeposit(editContract, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Index");
            }

            return View(editContract);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult MailHistory(int? id)
        {
            if (id != null && id != 0)
            {
                ViewBag.contractId = id;
                return View(_emailHistoryManagerService.GetListByContractId((int) id));
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult MailBody(int? id)
        {
            if (id != null && id != 0)
            {
                ViewBag.contractId = id;
                return View(_emailHistoryManagerService.Get((int) id));
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ContractMultiUnit(int id)
        {
            var list = _unitManagerService.GetAllUnitsByContractId(id);
            ViewBag.contractId = id;
            return View(list);
        }

        #region ReNew Contract

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult NewContract(int id)
        {

            var contract = _contractManagerService.Get(id);
            if (contract != null /*&& contract.Payments.All(l => l.State == State.ClearPayment)*/ &&
                contract.ContractState == ContractState.New)
            {
                //    ViewBag.projects = new SelectList(new List<ViewProjectViewModel>()
                //    {
                //        contract.Unit.Project
                //    }, "Id", "Name");
                //    ViewBag.units = new SelectList(new List<ViewUnitViewModel>()
                //    {
                //        contract.Unit
                //    }, "Id", "Name", contract.UnitId);
                //    ViewBag.tenants = new SelectList(new List<ViewTenantViewModel>()
                //        {
                //            contract.Tenant
                //        }, "Id", "Name",
                //        contract.TenantId);
                contract.CreateDate = DateTime.Now;
                contract.StartDate = contract.EndDate;
                contract.EndDate = contract.EndDate.AddYears(1).AddDays(-1);
                contract.ContractState = ContractState.New;
                contract.SignAtt = "";
                ViewBag.units = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit);

                return View(contract);
            }

            else
            {
                return RedirectToAction("RenewContract");
            }

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult NewContract(CreateContractViewModel contract)
        {

            var tempId = Request.Form["item.Id"].ToString().Split(',');
            var tempDate = Request.Form["item.Date"].ToString().Split(',');
            var tempAmount = Request.Form["item.Amount"].ToString().Split(',');
            var tempType = Request.Form["item.Type"].ToString().Split(',');
            var tempState = Request.Form["item.State"].ToString().Split(',');
            string[] tempChequeNo = { };
            string[] tempBankName = { };
            if (contract.TypeOfPayment == TypeOfPayment.Cheque)
            {
                tempBankName = Request.Form["item.Chqeue.BankName"].ToString().Split(',');
                tempChequeNo = Request.Form["item.Chqeue.ChequeNo"].ToString().Split(',');
            }

            for (int i = 0; i < contract.NoOfPayments; i++)
            {
                Enum.TryParse(tempState[i], out State result);
                contract.Payments.Add(new ViewPaymentViewModel
                {
                    Id = int.Parse(tempId[i]),
                    Amount = decimal.Parse(tempAmount[i]),
                    ContractId = contract.Id,
                    Date = DateTime.Parse(tempDate[i]),
                    State = result,
                    TypeOfPayment = contract.TypeOfPayment,
                    Type = tempType[i] == "0" ? PaymentType.VatPayment : PaymentType.RentPayment,
                    Chqeue = contract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new ViewChequeViewModel()
                        {
                            ReceivedDate = DateTime.Parse(tempDate[i]),
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i]),
                            BankName = tempBankName[i],
                            ChequeNo = tempChequeNo[i]
                        }
                        : null,
                    Cash = contract.TypeOfPayment == TypeOfPayment.Cheque
                        ? new ViewCashViewModel()
                        {
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i]),
                            ReceivedDate = DateTime.Parse(tempDate[i]),
                        }
                        : null,
                    Transfer = contract.TypeOfPayment == TypeOfPayment.BankTransfer
                        ? new ViewTransferViewModel()
                        {
                            Id = 0,
                            Amount = decimal.Parse(tempAmount[i])
                        }
                        : null,
                    CashId = contract.TypeOfPayment == TypeOfPayment.Cash ? 0 : (int?) null,
                    ChqeueId = contract.TypeOfPayment == TypeOfPayment.Cheque ? 0 : (int?) null,
                    TransferId = contract.TypeOfPayment == TypeOfPayment.BankTransfer ? 0 : (int?) null



                });
            }

            decimal amount = 00.00M;
            decimal tax = 00.00M;
            foreach (var p in contract.Payments)
            {
                if (p.Type == PaymentType.RentPayment)
                {
                    amount += p.Amount;
                }

                if (p.Type == PaymentType.VatPayment)
                {
                    tax += p.Amount;
                }
            }

            var amountFlag = true;
            var tenant = _contractManagerService.GetTenant(contract.TenantId);
            if (tenant.Type == Type.HossamFullAuth )
            {
                amountFlag = (amount * (contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes ? 0.05M : 0.0M)) == tax;
            }
            else if (tenant.Type == Type.Person)
            {
                contract.HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes;
            }

            if (ModelState.IsValid && amount == contract.ContractAmount && amountFlag)
            {
                var result = _contractManagerService.ReNewContract(contract, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Get",
                    new
                    {
                        id = result.Id
                    });
            }

            return RedirectToAction("NewContract", new {id = contract.Id});
        }


        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult RenewContract()
        {
            var allProjects = _contractManagerService.GetAllProject();
            ViewBag.projects = new SelectList(allProjects, "Id", "Name",
                // ReSharper disable once PossibleNullReferenceException
                allProjects.FirstOrDefault().Id);
            ViewBag.units =
                // ReSharper disable once PossibleNullReferenceException
                new SelectList(_contractManagerService.GetAllUnitByProjectId(allProjects.FirstOrDefault().Id), "Id",
                    "Name");
            ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name");
            return View();

        }

        #endregion

        #region Close Contract

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CloseContract()
        {

            var allProjects = _contractManagerService.GetAllProject();
            ViewProjectViewModel first = null;
            foreach (var project in allProjects)
            {
                first = project;
                break;
            }

            ViewBag.projects = new SelectList(allProjects, "Id", "Name",
                first?.Id);
            if (first != null)
                ViewBag.units =
                    new SelectList(_contractManagerService.GetAllOccupiesUnitsByProject(first.Id),
                        "Id",
                        "Name");
            ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name");
            //
            return View();

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CloseContractConfirm(int id)
        {

            return View(new CreateCloseContractViewModel()
                {ContractId = id, Date = DateTime.Now, Contract = null, Id = 0});

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CloseContractConfirm(CreateCloseContractViewModel closeContract)
        {

            if (ModelState.IsValid)
            {
                _contractManagerService.Close(closeContract, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Index");
            }

            return View(closeContract);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Close(int id)
        {

            var temp = _contractManagerService.Get(id);
            if (temp != null && temp.ContractState == ContractState.New &&
                _contractManagerService.CheckAllPayments(temp.Id))
            {
                ViewBag.units = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit);
                return View(temp);
            }

            return RedirectToAction("CloseContract");
        }


        public ActionResult GetClose(int id)
        {
            var close = _contractManagerService.GetClose(id);
            if (close == null)
            {
                RedirectToAction("Index");
            }

            return View(close);
        }

        #endregion


        #region Case Contract

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CaseContract()
        {

            var allProjects = _contractManagerService.GetAllProject();
            ViewProjectViewModel first = null;
            foreach (var project in allProjects)
            {
                first = project;
                break;
            }

            ViewBag.projects = new SelectList(allProjects, "Id", "Name",
                first?.Id);
            if (first != null)
                ViewBag.units =
                    new SelectList(_contractManagerService.GetAllOccupiesUnitsByProject(first.Id),
                        "Id",
                        "Name");
            ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name");
            //
            return View();

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CaseContractConfirm(int id)
        {

            return View(new CreateCaseContractViewModel()
                {ContractId = id, Date = DateTime.Now, Contract = null, Id = 0});

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CaseContractConfirm(CreateCaseContractViewModel model)
        {

            if (ModelState.IsValid)
            {
                _contractManagerService.Case(model, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Index");
            }

            return View(model);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Case(int id)
        {

            var temp = _contractManagerService.Get(id);
            if (temp != null && temp.ContractState == ContractState.New )
            {
                ViewBag.units = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit);
                return View(temp);
            }

            return RedirectToAction("CloseContract");
        }


        public ActionResult GetCase(int id)
        {
            var caseContract = _contractManagerService.GetCase(id);
            if (caseContract == null)
            {
                RedirectToAction("Index");
            }

            return View(caseContract);
        }

        #endregion

        #region Terminate Contract

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult TerminateContract()
        {
            var allProjects = _contractManagerService.GetAllProject();
            ViewBag.projects = new SelectList(allProjects, "Id", "Name",
                // ReSharper disable once PossibleNullReferenceException
                allProjects.FirstOrDefault().Id);
            ViewBag.units =
                // ReSharper disable once PossibleNullReferenceException
                new SelectList(_contractManagerService.GetAllOccupiesUnitsByProject(allProjects.FirstOrDefault().Id),
                    "Id",
                    "Name");
            ViewBag.tenants = new SelectList(_contractManagerService.GetAllTenants(), "Id", "Name");
            //
            return View();

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Terminate(int id)
        {

            var temp = _contractManagerService.Get(id);
            if (temp != null && temp.ContractState == ContractState.New)
            {
                ViewBag.units = _unitManagerService.GetAllUnitsByContractId(id).Select(l => l.Unit);
                return View(new ViewTerminationViewModel()
                    {Id = 0, Date = DateTime.Now, ContractId = temp.Id, Contract = temp});
            }

            return RedirectToAction("TerminateContract");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Terminate(CreateTerminationViewModel terminationViewModel)
        {

            if (ModelState.IsValid)
            {
                _contractManagerService.Terminate(terminationViewModel, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Get", new {id = terminationViewModel.ContractId});
            }

            return RedirectToAction("Terminate", new {id = terminationViewModel.ContractId});

        }

        public ActionResult GetTerminate(int id)
        {
            var ter = _contractManagerService.GetTerminate(id);
            if (ter == null)
            {
                RedirectToAction("Index");
            }

            return View(ter);
        }

        #endregion

        #endregion

        #region ExportFiles

        //[HttpGet]
        //public ActionResult ExportContract(int id)
        //{
        //    ReportDocument rd = new ReportDocument();
        //    rd.Load(Path.Combine(Server.MapPath("~/Reports/Contract.rpt")));
        //    rd.SetDataSource(new List<ReportContractViewModel>()
        //        {(_contractManagerService.Get(id).ContractViewModelToReportContractViewModel())});
        //    Response.Buffer = false;
        //    Response.ClearContent();
        //    Response.ClearHeaders();
        //    Stream str = rd.ExportToStream(CrystalDecisions.Shared.ExportFormatType.PortableDocFormat);
        //    str.Seek(0, SeekOrigin.Begin);
        //    string savedFileName =
        //        string.Format(
        //            $"Contract{DateTime.Now.ToShortDateString()}{DateTime.Now.Hour}{DateTime.Now.Minute}{DateTime.Now.Second}");
        //    return File(str, "application/pdf", savedFileName);
        //}

        /* TODO: ExportExcel disabled until Excel migration (HossamFullAuth.Services.Core.ExcelService excluded from build).
        public ActionResult ExportExcel(int id)
        {
            var contract = _contractManagerService.Get(id);
            if (contract != null)
            {
                Response.Buffer = false;
                Response.ClearContent();
                Response.ClearHeaders();
                string savedFileName =
                    string.Format(
                        $"Invoice Template{DateTime.Now.ToShortDateString()}{DateTime.Now.Hour}{DateTime.Now.Minute}{DateTime.Now.Second}.xlsx");
                return File(
                    ExcelService.ContractExcel(contract,
                        contract.TypeOfPayment == TypeOfPayment.Cheque
                            ? Server.MapPath("~/Files/file2.xlsx")
                            : Server.MapPath("~/Files/file1.xlsx")),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    savedFileName);
            }
            else
            {
                return null;

            }
        }
        */

        #endregion

        #region Return Json

        public ActionResult GetUnit(int? id)
        {
            if (id == null || id == 0)
            {

                return Json("Try Again Later");
            }

            return Json(_contractManagerService.GetUnit((int) id));
        }

        public ActionResult GetTenant(int? id)
        {
            if (id == null || id == 0)
            {

                return Json("Try Again Later");
            }

            return Json(_contractManagerService.GetTenant((int) id));

        }

        [Compress]
        public ActionResult GetAll()
        {
            /*
            if (Cache == null)
            {
                Cache = _contractManagerService.GetAllContracts();
            }
            */

            return Json(_contractManagerService.GetAllContracts());
        }

        public ActionResult GetProject(int? id)
        {
            if (id == null || id == 0)
            {

                return Json("Try Again Later");
            }

            return Json(_contractManagerService.GetProject((int) id));

        }

        #endregion

        #region Return PartialView

        public ActionResult GetAllEmptyUnit(int id)
        {
            return PartialView("_GetAllVacantsUnitPartialView", _contractManagerService.GetAllEmptyUnit(id));
        }

        public ActionResult GetAllOccupiesUnitsByProject(int id)
        {
            return PartialView("_GetAllVacantsUnitPartialView",
                _contractManagerService.GetAllOccupiesUnitsByProject(id));
        }

        public ActionResult GetAllUnit(int id)
        {
            return PartialView("_GetAllVacantsUnitPartialView", _contractManagerService.GetAllUnitByProjectId(id));
        }

        [HttpGet]
        public ActionResult GetContract(int tenant, int unit, string tawtheeqNo, string status)
        {
            if (tawtheeqNo != "0")
            {
                return PartialView("_GetContractPartialView",
                    _contractManagerService.Search(tawtheeqNo.Trim(), status));
            }

            return PartialView("_GetContractPartialView", _contractManagerService.Search(tenant, unit, status));

        }

        public ActionResult GetDepositChequeView()
        {
            return PartialView("GetDepositChequeView");

        }

        public ActionResult GetDepositChequeWithOutDateView()
        {

            return PartialView("GetDepositChequeWithOutDateView");

        }

        public ActionResult GetDepositCashView()
        {
            return PartialView("GetDepositCashView");
        }

        #endregion



    }
}
