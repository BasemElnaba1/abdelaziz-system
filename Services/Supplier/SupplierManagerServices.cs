using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.Services.Supplier
{
    public class SupplierManagerServices : ISupplierManagerServices
    {
        private   readonly IUnitOfWork _unitOfWork;
        public SupplierManagerServices(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }
        public Models.Entities.Supplier CreateNew(CreateSupplierViewModel newSupplier)
        {
            var supplier = new Models.Entities.Supplier
            {
                Id = newSupplier.Id,
                AccNO = newSupplier.AccNO,
                Email = newSupplier.Email,
                Name = newSupplier.Name,
                PhoneNumber = newSupplier.PhoneNumber,
                PhoneNumber2 = newSupplier.PhoneNumber2,
                Address = newSupplier.Address,
                //TypeOfServiceId = newSupplier.TypeOfServiceId

            };
            var retSupplier = _unitOfWork.SupplierRepository.Add(supplier);
            _unitOfWork.CommitChanges();
            return retSupplier;
        }

        public Models.Entities.Supplier CreateWithServices(CreateSupplierViewModel model)
        {
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            var supplier = CreateNew(model);
            foreach (var service in model.SupplierServices)
            {
                _unitOfWork.SupplierServiceRepository.Add(new Models.Entities.SupplierServices
                {
                    SupplierId = supplier.Id,
                    TypeOfServiceId = service.TypeOfServiceId
                });
            }
            _unitOfWork.CommitChanges();
            transaction.Commit();
            return supplier;
        }

        public bool Delete(int id)
        {
            var supplierContracts = _unitOfWork.SupplierContractRepository.GetAllForSupplier(id).ToList().Any();
            var requests = _unitOfWork.RequestRepository.GetAllForSupplier(id).ToList().Any();

            if ( requests || supplierContracts )
            {
                return false;
            }
            else
            {
                _unitOfWork.SupplierRepository.Remove(id);
                _unitOfWork.CommitChanges();
                return true;
            }
        }

        public void Edit(EditSupplierViewModel supplier)
        {
            var currentSupplier = _unitOfWork.SupplierRepository.Get(supplier.Id);
            currentSupplier.AccNO = supplier.AccNO;
            currentSupplier.Email = supplier.Email;
            currentSupplier.Name = supplier.Name;
            currentSupplier.PhoneNumber = supplier.PhoneNumber;
            currentSupplier.PhoneNumber2 = supplier.PhoneNumber2;
            currentSupplier.Address = supplier.Address;
            currentSupplier.BankName = supplier.BankName;
            //currentSupplier.TypeOfServiceId = supplier.TypeOfServiceId;
            _unitOfWork.CommitChanges();
        }

        public bool EditWithServices(EditSupplierViewModel supplier)
        {
            if (!_unitOfWork.SupplierRepository.IsExist(supplier.Id)) return false;
            using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
            _unitOfWork.SupplierServiceRepository.DeleteListForSupplier(supplier.Id);
            foreach (var service in supplier.SupplierServices)
            {
                _unitOfWork.SupplierServiceRepository.Add(new Models.Entities.SupplierServices
                {
                    SupplierId = supplier.Id,
                    TypeOfServiceId = service.TypeOfServiceId
                });
            }
            Edit(supplier);
            transaction.Commit();
            return true;
        }

        public bool DeleteWithServices(int id)
        {
            var inUse = _unitOfWork.SupplierContractRepository.GetAllForSupplier(id).Any()
                        || _unitOfWork.RequestRepository.GetAllForSupplier(id).Any();
            if (inUse || !_unitOfWork.SupplierRepository.IsExist(id)) return false;
            _unitOfWork.SupplierServiceRepository.DeleteListForSupplier(id);
            _unitOfWork.SupplierRepository.Remove(id);
            _unitOfWork.CommitChanges();
            return true;
        }

        public List<ViewModels.TypeOfService.ViewTypeOfServiceViewModel> GetServiceOptions()
        {
            return _unitOfWork.TypeOfService.GetAllNotDeleted()
                .Select(service => new ViewModels.TypeOfService.ViewTypeOfServiceViewModel
                {
                    Id = service.Id,
                    Name = service.Name
                }).ToList();
        }

        public ViewSupplierViewModel Get(int id)
        {
            var supplier = _unitOfWork.SupplierRepository.GetSupplier(id);
            var vmSupplier = new ViewSupplierViewModel();

            foreach (var item in supplier.SupplierServices)
            {
                vmSupplier.SupplierServices.Add(new ViewModels.SupplierService.ViewSupplierServiceViewModel {
                     SupplierId = item.SupplierId,
                     TypeOfServiceId = item.TypeOfServiceId,
                    TypeOfServiceName = _unitOfWork.TypeOfService.Get(item.TypeOfServiceId).Name
                    //TypeOfService = new ViewModels.TypeOfService.ViewTypeOfServiceViewModel { Name = item.TypeOfService.Name }
                });
            }
            vmSupplier.Name = supplier.Name;
            vmSupplier.Id = supplier.Id;
            vmSupplier.AccNO = supplier.AccNO;
            vmSupplier.Email = supplier.Email;
            vmSupplier.PhoneNumber = supplier.PhoneNumber;
            vmSupplier.PhoneNumber2 = supplier.PhoneNumber2;
            vmSupplier.Address = supplier.Address;
            vmSupplier.BankName = supplier.BankName;

            return vmSupplier;
        }

        public List<ViewSupplierViewModel> GetAllSuppliers()
        {
            var suppliers = _unitOfWork.SupplierRepository.GetAllNotDeleted();
            List<ViewSupplierViewModel> suppliersViewModel = new List<ViewSupplierViewModel>();
            foreach (var item in suppliers)
            {
                suppliersViewModel.Add(new ViewSupplierViewModel
                {
                    Id = item.Id,
                    AccNO = item.AccNO,
                    //Service = item.TypeOfService.Name,
                    Email = item.Email,
                    Name = item.Name,
                    BankName = item.BankName,
                    PhoneNumber = item.PhoneNumber,
                    PhoneNumber2 = item.PhoneNumber2,
                    Address = item.Address,
                });

            }
            return suppliersViewModel;
        }
    }
}
