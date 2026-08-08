using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Owner;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.Owner
{
    public class OwnerManagerService : IOwnerManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        public OwnerManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }
        
        public bool CreateNew(CreateOwnerViewModel newOwner)
        {
            _unitOfWork.OwnerRepository.Add(newOwner.OwnerViewModelToModel());
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {
            var resutl = false;
            if (!_unitOfWork.OwnerRepository.InRelations(id))
            {
                resutl = _unitOfWork.OwnerRepository.Remove(id);
                var taxes = _unitOfWork.TaxSettingsRepository.GetAllNotDeletedByOwnerId(id);
                foreach (var tax in taxes)
                {
                    _unitOfWork.TaxSettingsRepository.Remove(tax.Id);
                }

                _unitOfWork.CommitChanges();
            }

            return resutl;
        }

        public void Edit(EditOwnerViewModel owner)
        {
            var currentOwner = _unitOfWork.OwnerRepository.Get(owner.Id);
            currentOwner.Name = owner.Name;
            currentOwner.Id = owner.Id;
            currentOwner.TrnNo = owner.TrnNo;
            currentOwner.PhoneNo = owner.PhoneNumber;
            currentOwner.Address = owner.Address;
            currentOwner.OfficeNumber = owner.OfficeNumber;
            currentOwner.UpdatedDate = DateTime.Now;
            _unitOfWork.OwnerRepository.Edit(currentOwner);
            _unitOfWork.CommitChanges();
        }

        public ViewOwnerViewModel Get(int id)
        {

            if (_unitOfWork.OwnerRepository.IsExist(id))
            {
                return _unitOfWork.OwnerRepository.Get(id).OwnerModelToViewModel();
            }
            return null;
        }

        public List<ViewOwnerViewModel> GetAllOwners()
        {
            var owners = _unitOfWork.OwnerRepository.GetAllNotDeletedIncludeProjects();
            List<ViewOwnerViewModel> ownerViewModel = new List<ViewOwnerViewModel>();
            foreach (var item in owners)
            {
                var temp = item.OwnerModelToViewModel();
                temp.ProjectsCount = item.Projects.Count(p => p.IsDeleted == false);
                ownerViewModel.Add(temp);
            }

            return ownerViewModel;
        }
    }
}