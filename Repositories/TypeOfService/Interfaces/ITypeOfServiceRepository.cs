using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

namespace HossamFullAuth.Repositories.TypeOfService.Interfaces
{
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
    public interface ITypeOfServiceRepository : IRepository<Models.Entities.TypeOfService>
    {
        List<Models.Entities.TypeOfService>  GetAllServices();
    }
}
