using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Supplier;
using HossamFullAuth.ViewModels.TypeOfService;

namespace HossamFullAuth.Services.TypeOfService
{
    public class TypeOfServiceManagerService : ITypeOfServiceManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public TypeOfServiceManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }
        public bool CreateNew(CreateTypeOfServiceViewModel TypeOfSupplier)
        {
            var newTypeOfService = new HossamFullAuth.Models.Entities.TypeOfService
            {
                Name = TypeOfSupplier.Name,
            };
            _unitOfWork.TypeOfService.Add(newTypeOfService);
            _unitOfWork.CommitChanges();
            return true;
        }

        public void Delete(int id)
        {
            _unitOfWork.TypeOfService.Remove(id);
            _unitOfWork.CommitChanges();
        }

        public bool DeleteWithSupplierLinks(int id)
        {
            if (!_unitOfWork.TypeOfService.IsExist(id)) return false;
            _unitOfWork.SupplierServiceRepository.DeleteListForTypeOfService(id);
            _unitOfWork.TypeOfService.Remove(id);
            _unitOfWork.CommitChanges();
            return true;
        }

        public void Edit(EditTypeOfServiceViewModel typeOfService)
        {
            var selectedTypeOfSupplier = _unitOfWork.TypeOfService.Get(typeOfService.Id);
            selectedTypeOfSupplier.Name = typeOfService.Name;

            _unitOfWork.CommitChanges();
        }

        public List<ViewTypeOfServiceViewModel> GetAllTypeOfService()
        {
            var typeOfServices = _unitOfWork.TypeOfService.GetAllServices().ToList();
            var listViewModel = new List<ViewTypeOfServiceViewModel>();


            foreach (var item in typeOfServices)
            {
                var typeOfServiceVm = new ViewTypeOfServiceViewModel();

                typeOfServiceVm.Id = item.Id;
                typeOfServiceVm.Name = item.Name;
                

                foreach (var supplierService in item.SupplierServices)
                {
                    if (supplierService.Supplier.IsDeleted == false)
                    {
                        typeOfServiceVm.Suppliers.Add(new ViewSupplierViewModel
                        {
                            Name = supplierService.Supplier.Name,
                            Id = supplierService.Supplier.Id
                        });
                    }
                }

                listViewModel.Add(typeOfServiceVm);
            }

            return listViewModel;
        }

        public List<ViewSupplierViewModel> AddingSuppliersForServiceList(List<Models.Entities.Supplier> suppliers)
        {
            var listSupplierViewModel = new List<ViewSupplierViewModel>();
            foreach (var supplier in suppliers)
            {
                listSupplierViewModel.Add(new ViewSupplierViewModel() { Name = supplier.Name });
            }
            return listSupplierViewModel;
        }

        public EditTypeOfServiceViewModel GetById(int id)
        {
            var typeOfService = _unitOfWork.TypeOfService.Get(id);
            return new EditTypeOfServiceViewModel
            {
                Id = typeOfService.Id,
                Name = typeOfService.Name
            };
        }
    }
}
