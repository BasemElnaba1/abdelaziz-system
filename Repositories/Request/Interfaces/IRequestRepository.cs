using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Repositories.Request.Interfaces
{
using Request = HossamFullAuth.Models.Entities.Request;
    public interface IRequestRepository : IRepository<Models.Entities.Request>
    {
        IEnumerable<Models.Entities.Request> GetAllForSupplier(int id);
        IEnumerable<Models.Entities.Request> GetAllByUniqueId(string id);
        void EditNoOfPayment(int? id, int noOfPayment);
        bool SoftDeleteRequest(int id);
        Models.Entities.Request? GetDetails(int id);

        IEnumerable<Models.Entities.Request> RequestReport(ViewModels.Request.CreateRequestReportViewModel model);

        IList<Models.Entities.Request> GetAllRequest();
        bool HasActiveForSupplier(int supplierId);


    }
}
