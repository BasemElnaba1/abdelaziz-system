using System.Collections.Generic;

namespace HossamFullAuth.ViewModels.TaxSetting
{
    public class ViewTaxSettingViewModelCompare : IEqualityComparer<ViewTaxSettingViewModel>
    {
        public bool Equals(ViewTaxSettingViewModel x, ViewTaxSettingViewModel y)
        {
            return x != null && y != null && x.From == y.From;
        }

        public int GetHashCode(ViewTaxSettingViewModel obj)
        {
            return obj.Id;
        }

    }
}