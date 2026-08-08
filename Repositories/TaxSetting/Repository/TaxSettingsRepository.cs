using Microsoft.EntityFrameworkCore;
using System;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.TaxSetting.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.TaxSetting.Repository
{
using Tax = HossamFullAuth.Models.Entities.Tax;
    public class TaxSettingsRepository : Repository<Tax>, ITaxSettingRepository
    {

        public bool IsDateExist(DateTime from, DateTime to)
        {
            return entities.Any(w => !w.IsDeleted && w.From == from && w.To == to);
        }
        public TaxSettingsRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Tax> GetRecentTaxSettings()
        {
            return entities.Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }


        public IEnumerable<Tax> GetAllNotDeletedByOwnerId(int id)
        {
            return entities.Where(a => a.OwnerId == id && a.IsDeleted == false);
        }
    }
}
