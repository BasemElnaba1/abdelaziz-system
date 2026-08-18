using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.SupplierContractViewModel;

namespace HossamFullAuth.Services.SupplierContract
{
    public class SupplierContractManagerService : ISupplierContractManagerService
    {
       
        private readonly IUnitOfWork _unitOfWork;
        private readonly IExpensesManagerServices _expensesServices;
        
        public SupplierContractManagerService(IUnitOfWork unitOfWork, IExpensesManagerServices expensesServices)
        {
            _unitOfWork = unitOfWork;
            _expensesServices = expensesServices;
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

        public ViewSupplierContractViewModel? Details(int? id)
        {
            if (!id.HasValue)
            {
                return null;
            }

            var dbSupplierContract = _unitOfWork.SupplierContractRepository.Get(id.Value);
            if (dbSupplierContract == null)
            {
                return null;
            }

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

        public bool EditSupplierContract(ViewSupplierContractViewModel supplierContract, string serverPath)
        {
            if (!supplierContract.SupplierContractId.HasValue)
            {
                return false;
            }

            int supContractId = supplierContract.SupplierContractId.Value;
            var dbSupplierContract = _unitOfWork.SupplierContractRepository.Get(supContractId);
            if (dbSupplierContract == null)
            {
                return false;
            }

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
            return true;
        }

        public ViewSupplierContractViewModel? Get(int id)
        {
            var dbSupplierContract = _unitOfWork.SupplierContractRepository.Get(id);
            if (dbSupplierContract == null)
            {
                return null;
            }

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

        public IReadOnlyList<ViewProjectViewModel> GetProjectOptions() =>
            _unitOfWork.ProjectRepository.GetAllNotDeleted()
                .OrderBy(project => project.Name)
                .Select(project => new ViewProjectViewModel
                {
                    Id = project.Id,
                    Name = project.Name
                })
                .ToList();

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
        public bool RemoveSupplierContract(int? id)
        {
            if (!id.HasValue || !_unitOfWork.SupplierContractRepository.IsExist(id.Value))
            {
                return false;
            }

            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            _expensesServices.ChangeDeleteSatatforExpensesByContract(id);
            if (!_unitOfWork.SupplierContractRepository.RemoveSupplierContract(id.Value))
            {
                return false;
            }

            _unitOfWork.CommitChanges();
            transaction.Commit();
            return true;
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


        public bool CloseContract(int? id)
        {
            if (!id.HasValue || !_unitOfWork.SupplierContractRepository.CloseContract(id.Value))
            {
                return false;
            }

            _unitOfWork.CommitChanges();
            return true;
        }

    }
}
