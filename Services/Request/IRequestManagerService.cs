using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.Unit;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Services.Request
{
    public interface IRequestManagerService
    {
        List<ViewRequestViewModel> GetAllRequestForSupplier(int id);
        Models.Entities.Request CreateRequestForSupplier(CreateRequestViewModel request);
        ViewRequestViewModel Get(int id);
        void EditRequest(ViewRequestViewModel request);
        void EditNoOfPayment(int? id, int noOfPayment);
        void RemoveRequest(int id);
        ViewRequestViewModel Details(int? id);
        List<ViewUnitViewModel> UnitsByProjectId(int id);
        List<ViewRequestViewModel> GetAllRequests();
        List<ViewRequestViewModel> GetAllByUniqueId(string id);
        List<ViewModels.Request.ViewRequestReportViewModel> RequestReport(ViewModels.Request.CreateRequestReportViewModel model);

        void CheckState(int id);
        
    }
}
