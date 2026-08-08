using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Termination.Interfaces
{
using Termination = HossamFullAuth.Models.Entities.Termination;
    public interface ITerminationRepository : IRepository<Termination>
    {
        IEnumerable<Termination> GetRecentTermination();
        Termination GetByContractId(int id);
    }
}
