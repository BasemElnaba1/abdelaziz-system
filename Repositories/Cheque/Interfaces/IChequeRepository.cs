using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Cheque.Interfaces
{
using Cheque = HossamFullAuth.Models.Entities.Cheque;
    public interface IChequeRepository : IRepository<Cheque>
    {
        IEnumerable<Cheque> GetRecentCheques();
        Cheque Get(int? chequeId);
        //bool InRelations(int id);
        //bool IsExist(string name);
    }
}
