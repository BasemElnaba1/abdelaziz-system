using HossamFullAuth.ViewModels.TaxSetting;
using System.Collections.Generic;

namespace HossamFullAuth.Services.TaxSetting
{
    public interface ITaxSettingManagerService
    {
        bool CreateNew(CreateTaxSettingViewModel newDairy);
        List<ViewTaxSettingViewModel> GetAllTaxSettings(int id);
        ViewTaxSettingViewModel? Get(int id);
        bool Edit(EditTaxSettingViewModel taxSettings);
        bool Delete(int id);
    }
}
