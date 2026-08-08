using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.ViewModels.SupplierContractViewModel;

namespace HossamFullAuth.Services.SupplierContract
{
    public class SupplierContractManagerService : ISupplierContractManagerService
    {
       
        private readonly IUnitOfWork _unitOfWork;
        private readonly ExpensesManagerServices _expensesServices;
        
        public SupplierContractManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
            _expensesServices = new ExpensesManagerServices();
        }

        public Models.Entities.SupplierContract CreateContractForSupplier(CreateSupplierContractViewModel supplierContract , string serverPath)
        {
            var newSupplierContract = new Models.Entities.SupplierContract
            {
                Amount = supplierContract.Amount,
                CopyAtt = AttachmentService.CheckFileAbleToSave(supplierContract.CreateCopyAtt) ? AttachmentService.SaveImg(supplierContract.CreateCopyAtt, serverPath, "SupplierContract") : null,
                EndDate = supplierContract.EndDate,
                StartDate = supplierContract.StartDate,
                NOOfPayment = supplierContract.NOOfPayment,
                SupplierId = supplierContract.SupplierId,
                ProjectId = supplierContract.ProjectId
            };

            var dbNewSupplierContract = _unitOfWork.SupplierContractRepository.Add(newSupplierContract);
            _unitOfWork.CommitChanges();
            _expensesServices.CreateExpensesForContract(dbNewSupplierContract.Id);

            return dbNewSupplierContract;
        }

        public ViewSupplierContractViewModel Details(int? id)
        {
            var dbSupplierContract = _unitOfWork.SupplierContractRepository.Get((int)id);
            return new ViewSupplierContractViewModel
            {
                Amount = dbSupplierContract.Amount,
                CopyAtt = dbSupplierContract.CopyAtt,
                EndDate = dbSupplierContract.EndDate,
                Expenses = dbSupplierContract.Expensess,
                NOOfPayment = dbSupplierContract.NOOfPayment,
                SupplierContractId = dbSupplierContract.Id,

            };
        }

        public void EditNoOfPayment(int? id, int noOfPayment)
        {
            _unitOfWork.SupplierContractRepository.EditNoOfPayment(id, noOfPayment);
            _unitOfWork.CommitChanges();
        }

        public void EditSupplierContract(ViewSupplierContractViewModel supplierContract, string serverPath)
        {
            int supContractId = (int)supplierContract.SupplierContractId;
            var dbSupplierContract = _unitOfWork.SupplierContractRepository.Get(supContractId);
            dbSupplierContract.Amount = supplierContract.Amount;
            if (supplierContract.CreateCopyAtt != null)
            {
                dbSupplierContract.CopyAtt = AttachmentService.CheckFileAbleToSave(supplierContract.CreateCopyAtt) ? AttachmentService.SaveImg(supplierContract.CreateCopyAtt, serverPath, "SupplierContract") : null;
            }
            dbSupplierContract.EndDate = supplierContract.EndDate;
            dbSupplierContract.StartDate = supplierContract.StartDate;
            dbSupplierContract.ProjectId = supplierContract.ProjectId;
            dbSupplierContract.IsClosed = supplierContract.IsClosed;

            _unitOfWork.CommitChanges();
        }

        public ViewSupplierContractViewModel Get(int id)
        {
            var dbSupplierContract = _unitOfWork.SupplierContractRepository.Get(id);

            return new ViewSupplierContractViewModel
            {
                Amount = dbSupplierContract.Amount,
                CopyAtt = dbSupplierContract.CopyAtt,
                EndDate = dbSupplierContract.EndDate,
                Expenses = dbSupplierContract.Expensess,
                NOOfPayment = dbSupplierContract.NOOfPayment,
                StartDate = dbSupplierContract.StartDate,
                SupplierContractId = dbSupplierContract.Id,
                SupplierId = dbSupplierContract.SupplierId,
                ProjectId = dbSupplierContract.ProjectId,
                IsClosed = dbSupplierContract.IsClosed

            }
            ;
        }

        public List<ViewSupplierContractViewModel> GetAllContractForSupplier(int id)
        {
            var dbSupplierContract = _unitOfWork.SupplierContractRepository.GetAllForSupplier(id).ToList();
            var vmSupplierContract = new List<ViewSupplierContractViewModel>();
            foreach (var item in dbSupplierContract)
            {
                vmSupplierContract.Add(new ViewSupplierContractViewModel
                {
                    IsClosed = item.IsClosed,
                    Amount = item.Amount,
                    CopyAtt = item.CopyAtt,
                    EndDate = item.EndDate,
                    NOOfPayment = item.NOOfPayment,
                    StartDate = item.StartDate,
                    SupplierContractId = item.Id,
                    Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = item.Supplier.Name/*, Service = item.Supplier.TypeOfService.Name*/ },
                    SupplierId = item.SupplierId,
                    Project = new ViewModels.Project.ViewProjectViewModel { Name = item.Project.Name}
                });
            }
            return vmSupplierContract;
        }
        public void RemoveSupplierContract(int? id)
        {
            _expensesServices.ChangeDeleteSatatforExpensesByContract(id);
            _unitOfWork.SupplierContractRepository.RemoveSupplierContract((int)id);
        }

        public List<ViewSupplierContractViewModel> GetSupplierContractToClose(DateTime now, DateTime addMonths)
        {
            var dbContracts = _unitOfWork.SupplierContractRepository.GetSupplierContractToClose(now,addMonths);

            List<ViewSupplierContractViewModel> vmList = new List<ViewSupplierContractViewModel>();

            foreach (var item in dbContracts)
            {
                vmList.Add(new ViewSupplierContractViewModel {
                    SupplierContractId = item.Id,
                    StartDate = item.StartDate,
                    EndDate = item.EndDate,
                    Amount = item.Amount,
                    SupplierId =item.SupplierId,
                    Supplier = new ViewModels.Supplier.ViewSupplierViewModel { Name = item.Supplier.Name ,
                        PhoneNumber = item.Supplier.PhoneNumber ,
                        PhoneNumber2 = item.Supplier.PhoneNumber2 }
                });
            };

            return vmList;

        }


        public void CloseContract(int? id)
        {
            _unitOfWork.SupplierContractRepository.CloseContract((int)id);
        }

    }
}