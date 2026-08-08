using System;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.TaxSetting.Interfaces
{
using Tax = HossamFullAuth.Models.Entities.Tax;
    public interface ITaxSettingRepository : IRepository<Tax>
    {
        IEnumerable<Tax> GetRecentTaxSettings();
        IEnumerable<Tax> GetAllNotDeletedByOwnerId(int id);
        bool IsDateExist(DateTime from, DateTime to);

    }
}
