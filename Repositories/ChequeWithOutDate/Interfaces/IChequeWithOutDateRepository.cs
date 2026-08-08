using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.ChequeWithOutDate.Interfaces
{
    using ChequeWithOutDate = HossamFullAuth.Models.Entities.ChequeWithOutDate;

    public interface IChequeWithOutDateRepository : IRepository<ChequeWithOutDate>
    {
        IEnumerable<ChequeWithOutDate> GetRecentChequeWithOutDates();
        ChequeWithOutDate Get(int? chequeWithOutDateId);
        //bool InRelations(int id);
        //bool IsExist(string name);
    }
}
