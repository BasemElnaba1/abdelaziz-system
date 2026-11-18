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

        public TaxSettingsManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public bool CreateNew(CreateTaxSettingViewModel newTaxSettings)
        {
            if (newTaxSettings.From < newTaxSettings.To
                && !_unitOfWork.TaxSettingsRepository.IsDateExist(newTaxSettings.From, newTaxSettings.To))
            {
                _unitOfWork.TaxSettingsRepository.Add(newTaxSettings.TaxViewModelToModel());
                return _unitOfWork.CommitChanges() > 0;
            }

            return false;
        }


        public List<ViewTaxSettingViewModel> GetAllTaxSettings(int id)
        {
            return _unitOfWork.TaxSettingsRepository.GetAllNotDeletedByOwnerId(id)
                .OrderBy(tax => tax.From).Select(l => l.TaxModelToViewModel())
                .ToList();
        }

        public bool Delete(int id)
        {
            if (_unitOfWork.TaxSettingsRepository.IsExist(id))
            {
                _unitOfWork.TaxSettingsRepository.SoftDelete(id);
                return _unitOfWork.CommitChanges() > 0;
            }

            return false;

        }

        public bool Edit(EditTaxSettingViewModel taxSettings)
        {
            var currentTaxSettings = _unitOfWork.TaxSettingsRepository.Get(taxSettings.Id);
            if (currentTaxSettings == null || taxSettings.From >= taxSettings.To) return false;
            currentTaxSettings.From = taxSettings.From;
            currentTaxSettings.To = taxSettings.To;
            currentTaxSettings.UpdatedDate = DateTime.Now;
            _unitOfWork.TaxSettingsRepository.Edit(currentTaxSettings);
            return _unitOfWork.CommitChanges() > 0;
        }

        public ViewTaxSettingViewModel? Get(int id)
        {
            return _unitOfWork.TaxSettingsRepository.Get(id)?.TaxModelToViewModel();
        }
    }
}
