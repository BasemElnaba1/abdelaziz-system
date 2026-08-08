using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.SupplierService;

namespace HossamFullAuth.Services.SupplierService
{
    public class SupplierServiceManagerService : ISupplierServiceManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public SupplierServiceManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));

        }
        public void CreateList(List<ViewSupplierServiceViewModel> list)
        {
            foreach (var item in list)
            {
                _unitOfWork.SupplierServiceRepository.Add(new Models.Entities.SupplierServices {
                     SupplierId = item.SupplierId,
                     TypeOfServiceId = item.TypeOfServiceId
                });
                _unitOfWork.CommitChanges();
            }
        }

        public void DeleteListForSupplier(int id)
        {
            _unitOfWork.SupplierServiceRepository.DeleteListForSupplier(id);
            _unitOfWork.CommitChanges();
        }

        public void DeleteListForTypeOfService(int id)
        {
            _unitOfWork.SupplierServiceRepository.DeleteListForTypeOfService(id);
            _unitOfWork.CommitChanges();
        }

        public List<ViewSupplierServiceViewModel> GetServicesForSupplier(int id)
        {
            var dbList = _unitOfWork.SupplierServiceRepository.GetServicesForSupplier(id);
            var vmlist = new List<ViewModels.SupplierService.ViewSupplierServiceViewModel>();

            foreach (var item in dbList)
            {
                vmlist.Add(new ViewSupplierServiceViewModel
                {
                    TypeOfService = new ViewModels.TypeOfService.ViewTypeOfServiceViewModel { Id = item.TypeOfService.Id, Name = item.TypeOfService.Name }
                });
            }

            return vmlist;
        }
    }
}