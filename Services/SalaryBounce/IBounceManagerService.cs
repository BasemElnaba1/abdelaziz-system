using HossamFullAuth.ViewModels.SalaryBounce;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.Services.SalaryBounce
{
    public interface IBounceManagerService
    {
        bool CreateNew(ViewBounceViewModel bounce);
        List<ViewBounceViewModel> GetAllForEmplyoee(int id);
        void Edit(ViewBounceViewModel model);
        ViewBounceViewModel GetById(int id);

        void ClearBounces(int empId , DateTime date);
        void Delete(int id);
    }
}