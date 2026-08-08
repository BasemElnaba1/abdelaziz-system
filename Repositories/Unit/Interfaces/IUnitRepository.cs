using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Unit.Interfaces
{
using Unit = HossamFullAuth.Models.Entities.Unit;
    public interface IUnitRepository : IRepository<Unit>
    {
        IEnumerable<Unit> GetRecentUnit();
        IEnumerable<Unit> GetAllEmptyUnit(int projectId);
        IEnumerable<Unit> GetAllOccupiesUnits();
        IEnumerable<Unit> GetAllOccupiesUnits(int id);
        int NoVacantsUnits();
        IEnumerable<Unit> GetAllNotDeletedIncludeProjectAndOwner();
        Unit GetIncludeProjectAndOwner(int id);

        //-----------haytham---------------//
        IEnumerable<Unit> UnitsByProject(int id);

        //----------Abanob-----------------//
        IEnumerable<Unit> GetAllUnitbyProjectId(int id);
        IEnumerable<Unit> GetAllOccupiesUnitsByProject(int id);
    }
}
