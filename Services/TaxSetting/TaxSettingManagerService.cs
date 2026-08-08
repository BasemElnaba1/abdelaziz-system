using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.TaxSetting;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.TaxSetting
{
    public class TaxSettingsManagerService : ITaxSettingManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public TaxSettingsManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateTaxSettingViewModel newTaxSettings)
        {
            if (!_unitOfWork.TaxSettingsRepository.IsDateExist(newTaxSettings.From, newTaxSettings.To))
            {
                _unitOfWork.TaxSettingsRepository.Add(newTaxSettings.TaxViewModelToModel());
                return _unitOfWork.CommitChanges() > 0;
            }

            return false;
        }


        public List<ViewTaxSettingViewModel> GetAllTaxSettings(int id)
        {
            return _unitOfWork.TaxSettingsRepository.GetAllNotDeletedByOwnerId(id).Select(l => l.TaxModelToViewModel())
                .ToList();
        }

        public bool Delete(int id)
        {
            if (_unitOfWork.TaxSettingsRepository.IsExist(id))
            {
                _unitOfWork.TaxSettingsRepository.Remove(id);
                return _unitOfWork.CommitChanges() > 0;
            }

            return false;

        }

        public void Edit(EditTaxSettingViewModel taxSettings)
        {
            var currentTaxSettings = _unitOfWork.TaxSettingsRepository.Get(taxSettings.Id);
            currentTaxSettings.From = taxSettings.From;
            currentTaxSettings.To = taxSettings.To;
            currentTaxSettings.UpdatedDate = DateTime.Now;
            _unitOfWork.TaxSettingsRepository.Edit(currentTaxSettings);
            _unitOfWork.CommitChanges();
        }

        public ViewTaxSettingViewModel Get(int id)
        {
            return _unitOfWork.TaxSettingsRepository.Get(id)?.TaxModelToViewModel();
        }
    }
}